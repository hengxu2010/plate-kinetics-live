// GET /api/diagnostics (and the desktop analysis program's {cmd: "api", path: "/api/diagnostics"}): the start-up self-check
// in one answer - the checks of the PC as GET /api/health has them (the data folder can be written, the free space, the
// service, the instrument software's version: Health.Checks), whether the settings file had to be repaired at the start,
// the newest crash report (Watchdog: System\log\crash-*.txt, with the last lines of the log) and the instruments that
// measure now. The settings view shows it as "Checks of this PC". Pure ASCII source.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SAAControl
{
    /// <summary>The crash reports (crash-yyyyMMdd-HHmmss.txt) of a folder.</summary>
    public static class CrashReports
    {
        /// <summary>How many lines of the log a crash report ends with.</summary>
        public const int LogLines = 200;
        public const int Kept = 30;
        const string RunningMark = "running.mark";

        /// <summary>A crash report in a folder: crash-yyyyMMdd-HHmmss.txt with the time, the program and its version,
        /// Windows, what happened and the last 200 lines of the log (the newest 30 reports are kept). Returns its path,
        /// or null. Never throws.</summary>
        public static string Write(string folder, string kind, string details)
        {
            try
            {
                if (string.IsNullOrEmpty(folder)) return null;
                System.IO.Directory.CreateDirectory(folder);
                DateTime now = DateTime.Now;
                string stamp = now.ToString("yyyyMMdd'-'HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                string path = System.IO.Path.Combine(folder, "crash-" + stamp + ".txt");
                for (int n = 2; System.IO.File.Exists(path) && n < 100; n++) path = System.IO.Path.Combine(folder, "crash-" + stamp + "-" + n + ".txt");
                var text = new System.Text.StringBuilder();
                text.Append(kind).Append("\r\n");
                text.Append("time: ").Append(Clock.Iso(now)).Append("\r\n");
                text.Append("program: ").Append(Runtime.ProgramName).Append(' ').Append(Experiments.ProgramVersion()).Append(" (").Append(Runtime.Edition).Append(")\r\n");
                text.Append("Windows: ").Append(Environment.OSVersion.VersionString).Append("\r\n\r\n");
                text.Append((details ?? "(no details)").Replace("\r\n", "\n").Replace("\n", "\r\n")).Append("\r\n");
                text.Append("\r\nthe last lines of the log:\r\n").Append(Log.Tail(LogLines)).Append("\r\n");
                System.IO.File.WriteAllText(path, text.ToString(), new System.Text.UTF8Encoding(false));
                foreach (var old in System.IO.Directory.GetFiles(folder, "crash-*.txt").Select(p => new System.IO.FileInfo(p)).OrderByDescending(f => f.LastWriteTimeUtc).Skip(Kept))
                    try { old.Delete(); } catch (Exception) { }
                return path;
            }
            catch (Exception) { return null; }
        }

        /// <summary>A window's process begins: true when the one before it did not end cleanly (its mark is still there).</summary>
        public static bool BeginRun(string userDir)
        {
            try
            {
                string mark = System.IO.Path.Combine(userDir, RunningMark);
                bool unclean = System.IO.File.Exists(mark);
                System.IO.File.WriteAllText(mark, Clock.Now());
                return unclean;
            }
            catch (Exception) { return false; }
        }

        /// <summary>The window's process ends cleanly.</summary>
        public static void EndRun(string userDir)
        {
            try { System.IO.File.Delete(System.IO.Path.Combine(userDir, RunningMark)); } catch (Exception) { }
        }

        /// <summary>A window's process writes a crash report for an error nothing caught (and logs it).</summary>
        public static void Watch(string userDir)
        {
            string folder = FolderIn(userDir);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                if (e.IsTerminating) Log.Critical("an unexpected error ends the program", e.ExceptionObject as Exception);
                else Log.Error("an unexpected error was not caught", e.ExceptionObject as Exception);
                Write(folder, e.IsTerminating ? "unexpected error" : "unexpected error (the program went on)", e.ExceptionObject?.ToString());
            };
            System.Windows.Forms.Application.ThreadException += (s, e) =>
            {
                Log.Error("an unexpected error in the window", e.Exception);
                Write(folder, "unexpected error in the window (the program went on)", e.Exception?.ToString());
            };
        }
        /// <summary>The analysis program's folder of crash reports (in its user folder).</summary>
        public static string FolderIn(string userDir) => System.IO.Path.Combine(userDir ?? "", "crash");

        /// <summary>The newest report of the last 30 days: {"file", "path", "at", "kind" (its first line)}; null: none.</summary>
        public static Dictionary<string, object> Newest(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder)) return null;
                var crash = System.IO.Directory.GetFiles(folder, "crash-*.txt").Select(p => new System.IO.FileInfo(p))
                                  .Where(f => DateTime.Now - f.LastWriteTime < TimeSpan.FromDays(30))
                                  .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                if (crash == null) return null;
                return new Dictionary<string, object>
                {
                    ["file"] = crash.Name, ["path"] = crash.FullName, ["at"] = Clock.Iso(crash.LastWriteTime),
                    ["kind"] = System.IO.File.ReadLines(crash.FullName).FirstOrDefault() ?? "",
                };
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>"Pack a report" (desktop-app-standard 12): one zip on the desktop for whoever helps - the window's logs and
    /// crash reports, the settings, the versions - with every file path cut to its file type and the user's and the PC's
    /// names replaced, so that no experiment's name and no person's name is in it. Nothing is sent anywhere.</summary>
    public static class ReportPack
    {
        static readonly System.Text.RegularExpressions.Regex FilePath = new System.Text.RegularExpressions.Regex(
            @"(?:[A-Za-z]:\\|\\\\)[^\r\n""<>|*?]*?\.([A-Za-z0-9]{1,6})(?=[\s""')\],;]|$)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>A text with its file paths as "&lt;file&gt;.ext" and the user's and the PC's names as marks.</summary>
        public static string Clean(string text) => Clean(text, new[] { Environment.UserName, Environment.MachineName });

        /// <summary>Clean with these names: each replaced (any case) where it stands as a whole word, so that a user "lab"
        /// leaves "available" as it is; a name shorter than 3 characters or too common to be anyone's (Redactor.IsCommon:
        /// "user", "admin", "test" ...) is left.</summary>
        public static string Clean(string text, IEnumerable<string> names)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            string cleaned = FilePath.Replace(text, m => "<file>." + m.Groups[1].Value);
            foreach (string name in names ?? Enumerable.Empty<string>())
                if (!string.IsNullOrEmpty(name) && name.Length >= 3 && !Redactor.IsCommon(name))
                    cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"(?<![\p{L}\p{N}_])" + System.Text.RegularExpressions.Regex.Escape(name) + @"(?![\p{L}\p{N}_])", "<name>",
                                                                           System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            return cleaned;
        }

        /// <summary>Writes the zip into folder; returns its path. files: (the name in the zip, the file); texts: (the name,
        /// its text). Logs and reports are cleaned (Clean); a file that cannot be read is named in the README.</summary>
        public static string Write(string folder, string program, IEnumerable<(string Name, string Path)> files, IEnumerable<(string Name, string Text)> texts)
        {
            System.IO.Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture);
            string path = System.IO.Path.Combine(folder, program + " report " + stamp + ".zip");
            for (int n = 2; System.IO.File.Exists(path) && n < 100; n++) path = System.IO.Path.Combine(folder, program + " report " + stamp + " (" + n + ").zip");
            var missing = new List<string>();
            using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
            {
                void Add(string name, string text)
                {
                    var entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
                    using (var writer = new System.IO.StreamWriter(entry.Open(), new System.Text.UTF8Encoding(false))) writer.Write(text);
                }
                foreach (var (name, text) in texts ?? Enumerable.Empty<(string, string)>()) Add(name, Clean(text));
                foreach (var (name, file) in files ?? Enumerable.Empty<(string, string)>())
                {
                    try
                    {
                        using (var stream = new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                        using (var reader = new System.IO.StreamReader(stream, System.Text.Encoding.UTF8))
                            Add(name, Clean(reader.ReadToEnd()));
                    }
                    catch (Exception error) { missing.Add(name + " (" + error.Message + ")"); }
                }
                Add("README.txt",
                    "A report of " + program + " for whoever helps (made " + Clock.Now() + ").\r\n" +
                    "It holds the program's logs and crash reports, its settings and the versions; file paths are cut to their type and\r\n" +
                    "the names of the user and the PC are replaced. No experiment and no measured data are in it.\r\n" +
                    "\u8fd9\u662f\u7ed9\u6280\u672f\u652f\u6301\u7684\u95ee\u9898\u62a5\u544a\uff1a\u7a0b\u5e8f\u7684\u65e5\u5fd7\u3001\u5d29\u6e83\u8bb0\u5f55\u3001\u8bbe\u7f6e\u548c\u7248\u672c\u3002\u6587\u4ef6\u8def\u5f84\u548c\u7528\u6237\u540d\u3001\u7535\u8111\u540d\u90fd\u5df2\u53bb\u6389\uff0c\u91cc\u9762\u6ca1\u6709\u4efb\u4f55\u5b9e\u9a8c\u548c\u6d4b\u91cf\u6570\u636e\u3002\r\n" +
                    (missing.Count > 0 ? "\r\nnot readable: " + string.Join(", ", missing) + "\r\n" : ""));
            }
            Log.Info("a report was packed: " + path);
            return path;
        }
    }

    /// <summary>The settings as each version left them (desktop-app-standard 1.2): when a new version starts, the settings
    /// file is copied to settings.json.bak-&lt;the version before&gt; first; the newest 3 such copies are kept.</summary>
    public static class SettingsVersions
    {
        public const int Kept = 3;

        /// <summary>Returns the version before when a copy was made; null when nothing was to do.</summary>
        public static string Keep(string settingsFile, string version)
        {
            try
            {
                string mark = settingsFile + ".version";
                string now = CommandLine.ShortVersion(version ?? "");
                string before = System.IO.File.Exists(mark) ? System.IO.File.ReadAllText(mark).Trim() : null;
                if (before == now) return null;
                string copied = null;
                if (before != null && System.Text.RegularExpressions.Regex.IsMatch(before, @"^[0-9][0-9A-Za-z.\-]{0,30}$") && System.IO.File.Exists(settingsFile))
                {
                    string copy = settingsFile + ".bak-" + before;
                    System.IO.File.Copy(settingsFile, copy, true);
                    System.IO.File.SetLastWriteTimeUtc(copy, DateTime.UtcNow);    // (a copy keeps the file's own time: "newest" is when it was kept)
                    copied = before;
                    var all = System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(settingsFile), System.IO.Path.GetFileName(settingsFile) + ".bak-*")
                                       .Select(f => new System.IO.FileInfo(f)).OrderByDescending(f => f.LastWriteTimeUtc).ToList();
                    foreach (var old in all.Skip(Kept)) try { old.Delete(); } catch (Exception) { }
                    Log.Info("the settings of version " + before + " were kept as " + System.IO.Path.GetFileName(copy));
                }
                System.IO.File.WriteAllText(mark, now);
                return copied;
            }
            catch (Exception error)
            {
                Log.Warning("the settings of the version before could not be kept (" + error.Message + ")");
                return null;
            }
        }
    }

    public static class Diagnostics
    {
        /// <summary>The longest data folder path that still leaves room for the experiment files' names (Excel opens no
        /// workbook whose path is longer than 218 characters: Naming shortens the names, but only so far).</summary>
        public const int LongestDataPath = 150;

        /// <summary>The check of the PC "data-path": the data folder's own path is short enough.</summary>
        public static Dictionary<string, object> DataPathCheck(string root)
        {
            int length = (root ?? "").Length;
            bool ok = length <= LongestDataPath;
            return Health.Check("data-path", ok,
                ok ? "The data folder's path is short enough (" + length + " characters)."
                   : "The data folder's path is long (" + length + " characters): the experiment files' names are shortened and Excel may not open their workbooks. Move the data folder to a shorter path (Settings > Data).",
                ok ? "\u6570\u636e\u6587\u4ef6\u5939\u7684\u8def\u5f84\u957f\u5ea6\u5408\u9002\uff08" + length + " \u4e2a\u5b57\u7b26\uff09\u3002"
                   : "\u6570\u636e\u6587\u4ef6\u5939\u7684\u8def\u5f84\u592a\u957f\uff08" + length + " \u4e2a\u5b57\u7b26\uff09\uff1a\u5b9e\u9a8c\u6587\u4ef6\u540d\u4f1a\u88ab\u622a\u77ed\uff0cExcel \u53ef\u80fd\u6253\u4e0d\u5f00\u5b83\u4eec\u7684\u8868\u683c\u3002\u8bf7\u628a\u6570\u636e\u6587\u4ef6\u5939\u642c\u5230\u8def\u5f84\u77ed\u4e00\u70b9\u7684\u5730\u65b9\uff08\u8bbe\u7f6e \u2192 \u6570\u636e\uff09\u3002");
        }

        public static Dictionary<string, object> Build(Experiments experiments, List<string> measuring)
        {
            Dictionary<string, object> health = null;
            try { if (experiments != null) health = Health.Build(experiments); }
            catch (Exception error) { Log.Warning("the checks of the PC could not be made (" + error.Message + ")"); }
            return new Dictionary<string, object>
            {
                ["health"] = health,
                ["settingsProblem"] = experiments?.Settings?.LoadProblem,
                ["lastStart"] = Watchdog.LastStart(),
                ["lastCrash"] = Watchdog.LastCrash(),
                ["measuring"] = (measuring ?? new List<string>()).Select(k => (object)k).ToList(),
                ["logVerbose"] = Log.Verbose,
                // the last warnings and errors of the program's log (the checks of the PC show them)
                ["recentProblems"] = Log.RecentProblems(20).Select(l => (object)l).ToList(),
            };
        }
    }
}
