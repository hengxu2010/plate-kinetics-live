// Moving the data folder to another place (desktop-app-standard 5.5), the background part; the settings view is the
// wizard in front of it:
//   POST /api/data/move/check {"folder"}   may it go there? {"ok", "target" (folder\PlateKineticsLive-data), "size", "free",
//                                          "problems": [{"en", "zh"}]}: a folder on a disk of this PC (not a network
//                                          folder, not inside the data folder), one that can be written, with room for
//                                          the data and 1 GB more, paths not too long, and no instrument measuring
//   POST /api/data/move {"folder"}         starts it: every file is copied and read back with the same SHA-256; files
//                                          that changed meanwhile are copied again; then - only when no instrument
//                                          measures - the program's data-location.txt names the new folder and the
//                                          service starts again there (Windows starts it after 10 s; what it misses is
//                                          caught up). The old folder stays as it was, until the user deletes it.
//   GET  /api/data/move                    how far it is: {"state": idle|copying|verifying|switching|done|failed|cancelled,
//                                          "from", "to", "files", "filesDone", "bytes", "bytesDone", "message", "messageZh",
//                                          "current" (the data folder in use), "oldFolder" (kept after a move)}
//   POST /api/data/move/cancel             stops the copy; the new folder (only what the move made) is removed
//   POST /api/data/move/delete-old {"folder", "confirm": true}   the old folder, once the user agreed (never the one in
//                                          use, never while an instrument measures, never while it holds experiments
//                                          recorded after the move)
// A move that is cut short (a power cut) leaves the old folder in use: data-location.txt is written only at the end.
// When the moved folder cannot be found at a start (a disk missing), the program records in the folder beside it
// meanwhile (Host); at a later start in the moved folder, what was recorded there is told ("data-left-behind",
// TellLeftBehind), not copied.
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace SAAControl
{
    public sealed class DataMove
    {
        public static volatile DataMove Current;
        public const string StateFile = "data-move.json";
        public static long Spare = 1L << 30;                  // room kept free beyond the data
        public const int LongestPath = 240;

        /// <summary>How the service starts again in the new folder (the host sets it: the service ends with the watchdog's
        /// code and Windows starts it again); null: the program must be started again by hand.</summary>
        public static Action Restart;

        readonly object gate = new object();
        readonly DataLayout layout;
        readonly Func<IList<string>> measuring;
        readonly string programDir;
        Thread thread;
        volatile bool cancel;
        string state = "idle", message = "", messageZh = "", to = "";
        long files, filesDone, bytes, bytesDone;
        readonly List<string> made = new List<string>();      // what this move made in the new folder

        public DataMove(DataLayout layout, string programDir, Func<IList<string>> measuring)
        {
            this.layout = layout;
            this.programDir = programDir;
            this.measuring = measuring ?? (() => new List<string>());
        }

        static Dictionary<string, object> Problem(string en, string zh) => new Dictionary<string, object> { ["en"] = en, ["zh"] = zh };

        /// <summary>The data folder the move makes in the chosen folder.</summary>
        public static string TargetIn(string folder) => Path.Combine(Path.GetFullPath(folder.Trim().Trim('"')), InstallShared.DataFolder);

        /// <summary>POST /api/data/move/check.</summary>
        public Dictionary<string, object> Check(string folder)
        {
            if (folder != null && folder.TrimEnd('\\', '/').EndsWith(InstallShared.DataFolder, StringComparison.OrdinalIgnoreCase))
                folder = Path.GetDirectoryName(folder.TrimEnd('\\', '/'));   // (the data folder's own name given: its parent is meant)
            var problems = new List<object>();
            string target = null;
            long size = 0, free = -1, longest = 0;
            try
            {
                if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder.Trim().Trim('"')))
                    throw new ArgumentException("not a full path");
                target = TargetIn(folder);
            }
            catch (Exception)
            {
                problems.Add(Problem("Choose a folder (a full path, such as D:\\Lab data).", "\u8bf7\u9009\u4e00\u4e2a\u6587\u4ef6\u5939\uff08\u5b8c\u6574\u8def\u5f84\uff0c\u6bd4\u5982 D:\\\u5b9e\u9a8c\u6570\u636e\uff09\u3002"));
                return Answer(false, null, 0, -1, problems);
            }
            string root = Path.GetFullPath(layout.Root).TrimEnd('\\');
            string chosen = Path.GetFullPath(folder.Trim().Trim('"')).TrimEnd('\\');
            if (target.TrimEnd('\\').Equals(root, StringComparison.OrdinalIgnoreCase))
                problems.Add(Problem("This is where the data folder is now.", "\u6570\u636e\u6587\u4ef6\u5939\u73b0\u5728\u5c31\u5728\u8fd9\u91cc\u3002"));
            else if ((chosen + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) || (root + "\\").StartsWith(target.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                problems.Add(Problem("The new place cannot be inside the data folder.", "\u65b0\u4f4d\u7f6e\u4e0d\u80fd\u5728\u6570\u636e\u6587\u4ef6\u5939\u91cc\u9762\u3002"));
            if (chosen.StartsWith("\\\\", StringComparison.Ordinal) || DriveKind(chosen) != DriveType.Fixed)
                problems.Add(Problem("The data folder must be on a disk of this PC (not a network folder, not a USB disk that may be unplugged).",
                                     "\u6570\u636e\u6587\u4ef6\u5939\u5fc5\u987b\u5728\u8fd9\u53f0\u7535\u8111\u81ea\u5df1\u7684\u786c\u76d8\u4e0a\uff08\u4e0d\u80fd\u662f\u7f51\u7edc\u6587\u4ef6\u5939\uff0c\u4e5f\u4e0d\u80fd\u662f\u53ef\u80fd\u88ab\u62d4\u6389\u7684 U \u76d8\uff09\u3002"));
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
                problems.Add(Problem("There is a folder " + InstallShared.DataFolder + " with files in it already: choose another place, or empty it first.",
                                     "\u90a3\u91cc\u5df2\u7ecf\u6709\u4e00\u4e2a\u88c5\u7740\u6587\u4ef6\u7684 " + InstallShared.DataFolder + " \u6587\u4ef6\u5939\uff1a\u8bf7\u6362\u4e2a\u5730\u65b9\uff0c\u6216\u8005\u5148\u628a\u5b83\u6e05\u7a7a\u3002"));
            if (!CanWrite(chosen))
                problems.Add(Problem("The program cannot write in that folder.", "\u7a0b\u5e8f\u4e0d\u80fd\u5728\u90a3\u4e2a\u6587\u4ef6\u5939\u91cc\u5199\u5165\u6587\u4ef6\u3002"));
            foreach (string file in Files(layout.Root))
            {
                try { size += new FileInfo(file).Length; } catch (Exception) { }
                longest = Math.Max(longest, file.Length - root.Length);
            }
            free = FreeBytes(chosen);
            if (free >= 0 && free < size + Spare)
                problems.Add(Problem("Not enough room there: " + Gb(size + Spare) + " needed (the data and 1 GB more), " + Gb(free) + " free.",
                                     "\u90a3\u91cc\u7684\u7a7a\u95f4\u4e0d\u591f\uff1a\u9700\u8981 " + Gb(size + Spare) + "\uff08\u6570\u636e\u52a0 1 GB \u4f59\u91cf\uff09\uff0c\u53ea\u5269 " + Gb(free) + "\u3002"));
            if (target.Length + longest > LongestPath)
                problems.Add(Problem("The path is too long for some files of the data folder: choose a folder with a shorter path.",
                                     "\u8def\u5f84\u592a\u957f\uff0c\u6709\u4e9b\u6587\u4ef6\u653e\u4e0d\u4e0b\uff1a\u8bf7\u9009\u4e00\u4e2a\u8def\u5f84\u77ed\u4e00\u70b9\u7684\u6587\u4ef6\u5939\u3002"));
            var now = measuring();
            if (now.Count > 0)
                problems.Add(Problem("An instrument is measuring (" + string.Join(", ", now) + "): the data folder is moved only while nothing measures.",
                                     "\u6709\u4eea\u5668\u6b63\u5728\u6d4b\u91cf\uff08" + string.Join("\u3001", now) + "\uff09\uff1a\u53ea\u6709\u5728\u6ca1\u6709\u4eea\u5668\u6d4b\u91cf\u65f6\u624d\u80fd\u642c\u6570\u636e\u6587\u4ef6\u5939\u3002"));
            return Answer(problems.Count == 0, target, size, free, problems);
        }

        static Dictionary<string, object> Answer(bool ok, string target, long size, long free, List<object> problems) => new Dictionary<string, object>
        {
            ["ok"] = ok, ["target"] = target, ["size"] = size, ["free"] = free, ["problems"] = problems,
        };

        static string Gb(long bytes) => (bytes / (double)(1L << 30)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB";

        static DriveType DriveKind(string path)
        {
            try { return new DriveInfo(Path.GetPathRoot(path)).DriveType; }
            catch (Exception) { return DriveType.Unknown; }
        }

        static long FreeBytes(string path)
        {
            try { return new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace; }
            catch (Exception) { return -1; }
        }

        static bool CanWrite(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string probe = Path.Combine(folder, ".pk-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Every file of the data folder that is moved (not the half-written temporary files).</summary>
        static IEnumerable<string> Files(string root)
        {
            var found = new List<string>();
            try
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    if (!file.EndsWith(SafeFile.TempSuffix, StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                        found.Add(file);
            }
            catch (Exception error) { Log.Warning("the data folder could not be listed for the move (" + error.Message + ")"); }
            return found;
        }

        /// <summary>POST /api/data/move: starts the move (refused with the check's problems, or while one runs).</summary>
        public Dictionary<string, object> Start(string folder)
        {
            lock (gate)
            {
                if (state == "copying" || state == "verifying" || state == "switching")
                    throw new ApiError(409, "the data folder is being moved already", "\u6570\u636e\u6587\u4ef6\u5939\u6b63\u5728\u642c\u79fb");
                var check = Check(folder);
                if (!(check["ok"] is bool ok) || !ok)
                    throw new ApiError(409, "the data folder cannot be moved there", "\u6570\u636e\u6587\u4ef6\u5939\u4e0d\u80fd\u642c\u5230\u90a3\u91cc",
                                       new Dictionary<string, object> { ["problems"] = check["problems"] });
                to = (string)check["target"];
                state = "copying";
                message = messageZh = "";
                files = filesDone = bytesDone = 0;
                bytes = (long)check["size"];
                cancel = false;
                made.Clear();
                thread = new Thread(Run) { IsBackground = true, Name = "data-move", Priority = ThreadPriority.BelowNormal };
                thread.Start();
                Log.Info("the data folder is being moved: " + layout.Root + " -> " + to);
                return Status();
            }
        }

        public void Cancel()
        {
            cancel = true;
            Log.Info("the move of the data folder was cancelled by the user");
        }

        /// <summary>For the tests: until the move has ended (or the time is over).</summary>
        public bool Wait(TimeSpan time) => thread == null || thread.Join(time);

        void Set(string newState, string en = null, string zh = null)
        {
            lock (gate)
            {
                state = newState;
                if (en != null) { message = en; messageZh = zh ?? en; }
            }
        }

        void Run()
        {
            string root = Path.GetFullPath(layout.Root).TrimEnd('\\');
            var copied = new Dictionary<string, (long Length, DateTime Written, string Sha)>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Directory.CreateDirectory(to);
                made.Add(to);
                // copy, then copy again what changed meanwhile (twice at most), each file read back with its SHA-256
                for (int pass = 0; pass < 3; pass++)
                {
                    var list = Files(root).ToList();
                    var changed = list.Where(f =>
                    {
                        var info = new FileInfo(f);
                        return !copied.TryGetValue(f, out var c) || c.Length != info.Length || c.Written != info.LastWriteTimeUtc;
                    }).ToList();
                    if (pass > 0 && changed.Count == 0) break;
                    lock (gate) files = list.Count;
                    foreach (string file in changed)
                    {
                        if (cancel) throw new OperationCanceledException();
                        copied[file] = CopyChecked(file, Path.Combine(to, file.Substring(root.Length + 1)));
                        lock (gate) filesDone = copied.Count;
                    }
                    if (pass == 0) Set("verifying");
                }
                // the switch: only while nothing measures
                if (cancel) throw new OperationCanceledException();
                var now = measuring();
                if (now.Count > 0)
                    throw new IOException("an instrument began measuring (" + string.Join(", ", now) + "): the data folder stays where it is, the copy is removed");
                Set("switching");
                // (empty folders are made too: System must be there for the new folder to count as a data folder)
                foreach (string dir in new[] { InstallShared.SystemFolder, InstallShared.ExperimentsFolder })
                    Directory.CreateDirectory(Path.Combine(to, dir));
                File.WriteAllText(Path.Combine(to, InstallShared.SystemFolder, StateFile),
                                  Json.Serialize(new Dictionary<string, object> { ["from"] = root, ["at"] = Clock.Now(), ["oldKept"] = true }, ensureAscii: false),
                                  new UTF8Encoding(false));
                DataLocation.Write(programDir, to);
                Log.Info("the data folder was moved to " + to + " (" + copied.Count + " files, each checked); the old folder " + root + " stays until it is deleted");
                Set("done", "The data folder was moved. " + (Restart != null ? "The service starts again there in a few seconds." : "Start the program again to use it.") +
                            " The old folder stays until you delete it.",
                    "\u6570\u636e\u6587\u4ef6\u5939\u5df2\u7ecf\u642c\u597d\u3002" + (Restart != null ? "\u540e\u53f0\u670d\u52a1\u51e0\u79d2\u949f\u540e\u5728\u65b0\u4f4d\u7f6e\u91cd\u65b0\u542f\u52a8\u3002" : "\u8bf7\u91cd\u65b0\u542f\u52a8\u7a0b\u5e8f\u4ee5\u4f7f\u7528\u65b0\u4f4d\u7f6e\u3002") +
                    "\u65e7\u6587\u4ef6\u5939\u4f1a\u4e00\u76f4\u4fdd\u7559\uff0c\u76f4\u5230\u4f60\u786e\u8ba4\u5220\u9664\u3002");
                made.Clear();
                Restart?.Invoke();
            }
            catch (Exception error)
            {
                bool byUser = error is OperationCanceledException;
                RemoveMade();
                if (byUser) Set("cancelled", "The move was cancelled; the data folder stays where it was.", "\u642c\u79fb\u5df2\u53d6\u6d88\uff0c\u6570\u636e\u6587\u4ef6\u5939\u7559\u5728\u539f\u5904\u3002");
                else
                {
                    Log.Warning("the data folder could not be moved (" + error.Message + "): it stays where it was");
                    Set("failed", "The data folder could not be moved: " + error.Message + " It stays where it was; nothing was lost.",
                        "\u6570\u636e\u6587\u4ef6\u5939\u6ca1\u80fd\u642c\u79fb\uff1a" + error.Message + " \u5b83\u7559\u5728\u539f\u5904\uff0c\u6ca1\u6709\u4e22\u4efb\u4f55\u4e1c\u897f\u3002");
                }
            }
        }

        /// <summary>A file copied and read back: the copy must have the same length and SHA-256 as the file.</summary>
        (long, DateTime, string) CopyChecked(string from, string into)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(into));
            var info = new FileInfo(from);
            DateTime written = info.LastWriteTimeUtc;
            string sha;
            using (var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var hash = SHA256.Create())
            using (var target = new FileStream(into, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough))
            {
                var buffer = new byte[1 << 16];
                int n;
                while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (cancel) throw new OperationCanceledException();
                    hash.TransformBlock(buffer, 0, n, null, 0);
                    target.Write(buffer, 0, n);
                    Interlocked.Add(ref bytesDone, n);
                }
                hash.TransformFinalBlock(new byte[0], 0, 0);
                sha = BitConverter.ToString(hash.Hash).Replace("-", "");
                target.Flush(true);
            }
            using (var back = new FileStream(into, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var hash = SHA256.Create())
                if (BitConverter.ToString(hash.ComputeHash(back)).Replace("-", "") != sha)
                    throw new IOException("the copy of " + Path.GetFileName(from) + " is not the same as the file");
            try { File.SetLastWriteTimeUtc(into, written); } catch (Exception) { }
            return (new FileInfo(into).Length, written, sha);
        }

        void RemoveMade()
        {
            foreach (string folder in made.ToList())
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (Exception error) { Log.Warning("the unfinished copy " + folder + " could not be removed (" + error.Message + ")"); }
            }
            made.Clear();
        }

        /// <summary>GET /api/data/move.</summary>
        public Dictionary<string, object> Status()
        {
            lock (gate)
            {
                var answer = new Dictionary<string, object>
                {
                    ["state"] = state, ["from"] = layout.Root, ["to"] = to, ["files"] = files, ["filesDone"] = filesDone,
                    ["bytes"] = bytes, ["bytesDone"] = Interlocked.Read(ref bytesDone), ["message"] = message, ["messageZh"] = messageZh,
                    ["current"] = layout.Root, ["oldFolder"] = OldFolder(layout), ["oldKept"] = OldFolder(layout) != null && !Acknowledged(layout),
                };
                return answer;
            }
        }

        /// <summary>The check in the shell's words (GET /api/storage/check): {"ok", "path", "freeBytes", "needBytes",
        /// "writable", "empty", "problems": [{"message", "messageZh"}]}.</summary>
        public static Dictionary<string, object> ShellCheck(Dictionary<string, object> check)
        {
            var problems = ((List<object>)check["problems"]).OfType<Dictionary<string, object>>().ToList();
            bool Has(string word) => problems.Any(p => ((string)p["en"]).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
            return new Dictionary<string, object>
            {
                ["ok"] = check["ok"], ["path"] = check["target"], ["freeBytes"] = check["free"],
                ["needBytes"] = (long)check["size"] + Spare, ["writable"] = !Has("cannot write"), ["empty"] = !Has("with files in it"),
                ["problems"] = problems.Select(p => (object)new Dictionary<string, object> { ["message"] = p["en"], ["messageZh"] = p["zh"] }).ToList(),
            };
        }

        /// <summary>POST /api/storage/move/done: the user saw that the new place works; the old folder is not offered any
        /// more (it stays where it is, the user deletes it himself).</summary>
        public void Acknowledge()
        {
            try
            {
                string path = Path.Combine(layout.SystemDir, StateFile);
                if (!File.Exists(path) || !(Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is Dictionary<string, object> moved)) return;
                moved["acknowledged"] = true;
                File.WriteAllText(path, Json.Serialize(moved, ensureAscii: false), new UTF8Encoding(false));
            }
            catch (Exception error) { Log.Warning("the end of the move could not be noted (" + error.Message + ")"); }
        }

        /// <summary>The folder the data came from at the last move, while it is still there (System\data-move.json).</summary>
        public static string OldFolder(DataLayout layout)
        {
            try
            {
                string path = Path.Combine(layout.SystemDir, StateFile);
                if (!File.Exists(path) || !(Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is Dictionary<string, object> moved)) return null;
                string from = moved.TryGetValue("from", out object f) ? f as string : null;
                return !string.IsNullOrEmpty(from) && Directory.Exists(from) && !SamePath(from, layout.Root) ? from : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>The old data folder for the window's "Show the old folder": that of the data folder in use now
        /// (data-location.txt names it after a move: a window started before the move still has the folder of before),
        /// else that of dataFolder, the one the window was given. Null: there is none, or it is gone.</summary>
        public static string OldFolderFor(string programDir, string dataFolder)
        {
            foreach (string root in new[] { DataLocation.Read(programDir), dataFolder })
            {
                if (string.IsNullOrEmpty(root)) continue;
                string old;
                try { old = OldFolder(new DataLayout(root)); } catch (Exception) { continue; }
                if (old != null) return old;
            }
            return null;
        }

        static bool Acknowledged(DataLayout layout)
        {
            try
            {
                string path = Path.Combine(layout.SystemDir, StateFile);
                return File.Exists(path) && Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is Dictionary<string, object> moved
                       && moved.TryGetValue("acknowledged", out object a) && a is bool yes && yes;
            }
            catch (Exception) { return false; }
        }

        static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        static string Counted(int n) => n == 1 ? "1 experiment" : n + " experiments";

        /// <summary>The experiment files (.pkd) of another data folder - folder: the one beside the program, where the
        /// program records while the moved one cannot be found at a start - written after the move to the data folder in
        /// use (its System\data-move.json "at") and not in the data folder in use as they are (the same file at the same
        /// place); their places in that folder's Experiments ('/' between folders). None when the data folder in use was
        /// not moved, or folder is the data folder in use.</summary>
        public static List<string> LeftBehind(DataLayout layout, string folder)
        {
            var left = new List<string>();
            try
            {
                if (string.IsNullOrEmpty(folder) || SamePath(folder, layout.Root)) return left;
                string path = Path.Combine(layout.SystemDir, StateFile);
                if (!File.Exists(path) || !(Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is Dictionary<string, object> moved)) return left;
                DateTime? at = Clock.Local(moved.TryGetValue("at", out object a) ? a as string : null);
                string experiments = Path.Combine(folder, InstallShared.ExperimentsFolder);
                if (at == null || !Directory.Exists(experiments)) return left;
                DateTime since = at.Value.ToUniversalTime();
                string root = Path.GetFullPath(experiments).TrimEnd('\\') + "\\";
                var found = new List<string>();
                SafeFile.ListFiles(experiments, "*" + PkFile.Extension, found);
                foreach (string file in found.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    string name = Path.GetFileName(file), full = Path.GetFullPath(file);
                    if (!name.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase) || name.StartsWith(".", StringComparison.Ordinal)
                        || !full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || File.GetLastWriteTimeUtc(full) <= since) continue;
                    string relative = full.Substring(root.Length);
                    if (SameFile(full, Path.Combine(layout.Experiments, relative))) continue;      // (copied in by hand already)
                    left.Add(relative.Replace('\\', '/'));
                }
            }
            catch (Exception error) { Log.Warning("the folder " + folder + " could not be looked through for experiments recorded after the move (" + error.Message + ")"); }
            return left;
        }

        /// <summary>Whether two files hold the same bytes (false when one is not there or cannot be read).</summary>
        static bool SameFile(string a, string b)
        {
            try
            {
                if (!File.Exists(a) || !File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length) return false;
                using (var sha = SHA256.Create())
                using (var x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return sha.ComputeHash(x).SequenceEqual(sha.ComputeHash(y));
            }
            catch (Exception) { return false; }
        }

        /// <summary>At a start in a moved data folder: the experiments recorded in folder (the one beside the program) while
        /// the moved one could not be found are told - the problem "data-left-behind", with how many and where they are.
        /// Nothing is copied: the user copies them in (and the old folder is not deleted while it holds them: DeleteOld).
        /// Returns how many there are.</summary>
        public static int TellLeftBehind(DataLayout layout, string folder)
        {
            List<string> left = LeftBehind(layout, folder);
            if (left.Count == 0)
            {
                Problems.Clear("data-left-behind");
                return 0;
            }
            string there = Path.Combine(folder, InstallShared.ExperimentsFolder), here = Path.Combine(layout.Root, InstallShared.ExperimentsFolder);
            Log.Warning(Counted(left.Count) + " recorded in " + there + " while the data folder " + layout.Root + " could not be found: " +
                        string.Join(", ", left.Take(10)) + (left.Count > 10 ? ", ..." : "") + " (they stay there; nothing is copied)");
            bool one = left.Count == 1;
            Problems.Set("data-left-behind", Problems.Warning,
                         Counted(left.Count) + (one ? " was" : " were") + " recorded in " + there + " while the data folder " + layout.Root + " could not be found. " +
                         (one ? "It is" : "They are") + " still there and not in the list of experiments: copy " + (one ? "it" : "them") +
                         " (with " + (one ? "its month folder" : "their month folders") + ") into " + here + ", and the program finds " + (one ? "it" : "them") + " by itself.",
                         // "\u6570\u636e\u6587\u4ef6\u5939 <root> \u627e\u4e0d\u5230\u7684\u65f6\u5019\uff0c\u6709 <n> \u4e2a\u5b9e\u9a8c\u8bb0\u5f55\u5728\u4e86 <there>\u3002\u5b83\u4eec\u8fd8\u5728\u90a3\u91cc\uff0c\u4e0d\u5728\u5b9e\u9a8c\u5217\u8868\u91cc\uff1a
                         //  \u8bf7\u628a\u5b83\u4eec\uff08\u8fde\u540c\u6708\u4efd\u6587\u4ef6\u5939\uff09\u590d\u5236\u5230 <here>\uff0c\u7a0b\u5e8f\u4f1a\u81ea\u5df1\u627e\u5230\u3002"
                         "\u6570\u636e\u6587\u4ef6\u5939 " + layout.Root + " \u627e\u4e0d\u5230\u7684\u65f6\u5019\uff0c\u6709 " + left.Count + " \u4e2a\u5b9e\u9a8c\u8bb0\u5f55\u5728\u4e86 " + there +
                         "\u3002\u5b83\u4eec\u8fd8\u5728\u90a3\u91cc\uff0c\u4e0d\u5728\u5b9e\u9a8c\u5217\u8868\u91cc\uff1a\u8bf7\u628a\u5b83\u4eec\uff08\u8fde\u540c\u6708\u4efd\u6587\u4ef6\u5939\uff09\u590d\u5236\u5230 " + here +
                         "\uff0c\u7a0b\u5e8f\u4f1a\u81ea\u5df1\u627e\u5230\u3002",
                         dismissible: true);
            return left.Count;
        }

        /// <summary>POST /api/data/move/delete-old: the old folder of the last move, once the user agreed.</summary>
        public Dictionary<string, object> DeleteOld(string folder, bool confirmed)
        {
            string old = OldFolder(layout);
            if (old == null || string.IsNullOrEmpty(folder) || !SamePath(folder, old))
                throw new ApiError(400, "that is not the old data folder of the last move", "\u90a3\u4e0d\u662f\u4e0a\u6b21\u642c\u79fb\u7559\u4e0b\u7684\u65e7\u6570\u636e\u6587\u4ef6\u5939");
            if (!confirmed) throw new ApiError(400, "send \"confirm\": true once the user agreed", "\u9700\u8981\u7528\u6237\u786e\u8ba4");
            if (SamePath(old, layout.Root)) throw new ApiError(409, "that is the data folder in use", "\u90a3\u662f\u6b63\u5728\u4f7f\u7528\u7684\u6570\u636e\u6587\u4ef6\u5939");
            var now = measuring();
            if (now.Count > 0)
                throw new ApiError(409, "an instrument is measuring: the old folder is deleted later", "\u6709\u4eea\u5668\u6b63\u5728\u6d4b\u91cf\uff0c\u7a0d\u540e\u518d\u5220\u9664\u65e7\u6587\u4ef6\u5939");
            if (!File.Exists(Path.Combine(old, "README.txt")) && !Directory.Exists(Path.Combine(old, InstallShared.SystemFolder)))
                throw new ApiError(409, "that folder does not look like a data folder: it is not deleted", "\u90a3\u4e2a\u6587\u4ef6\u5939\u770b\u8d77\u6765\u4e0d\u50cf\u6570\u636e\u6587\u4ef6\u5939\uff0c\u6ca1\u6709\u5220\u9664");
            // (experiments recorded there after the move - while the data folder could not be found - are in no other place)
            int left = LeftBehind(layout, old).Count;
            if (left > 0)
                throw new ApiError(409, "the old folder holds " + Counted(left) + " recorded after the move, while the data folder could not be found: " +
                                        "copy " + (left == 1 ? "it" : "them") + " into the Experiments folder of " + layout.Root + " first",
                                   // "\u65e7\u6587\u4ef6\u5939\u91cc\u6709 <n> \u4e2a\u642c\u79fb\u4ee5\u540e\u8bb0\u5f55\u7684\u5b9e\u9a8c\uff08\u5f53\u65f6\u627e\u4e0d\u5230\u6570\u636e\u6587\u4ef6\u5939\uff09\uff1a\u8bf7\u5148\u628a\u5b83\u4eec\u590d\u5236\u5230 <root> \u7684 Experiments \u6587\u4ef6\u5939\u91cc"
                                   "\u65e7\u6587\u4ef6\u5939\u91cc\u6709 " + left + " \u4e2a\u642c\u79fb\u4ee5\u540e\u8bb0\u5f55\u7684\u5b9e\u9a8c\uff08\u5f53\u65f6\u627e\u4e0d\u5230\u6570\u636e\u6587\u4ef6\u5939\uff09\uff1a" +
                                   "\u8bf7\u5148\u628a\u5b83\u4eec\u590d\u5236\u5230 " + layout.Root + " \u7684 Experiments \u6587\u4ef6\u5939\u91cc");
            try { Directory.Delete(old, true); }
            catch (Exception error)
            {
                throw new ApiError(500, "the old folder could not be deleted completely (" + error.Message + ")", "\u65e7\u6587\u4ef6\u5939\u6ca1\u80fd\u5168\u90e8\u5220\u6389\uff08" + error.Message + "\uff09");
            }
            Log.Info("the old data folder " + old + " was deleted (the user agreed)");
            return new Dictionary<string, object> { ["deleted"] = old };
        }
    }
}
