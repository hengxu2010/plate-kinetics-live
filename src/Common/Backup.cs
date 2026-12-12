// The automatic backup of the experiment files to another place: another disk, a USB disk or a network folder that the
// user chooses in the settings ("backup": {"enabled", "folder", "keepDays"}; off until a folder is chosen and it is
// turned on). Nothing goes to a server or the internet: only into that folder.
//
// When: once a day, and again a few minutes after a run ended (completed, stopped early, interrupted); "Back up now" on
// request. A backup that failed is tried again an hour later. Only the process that records does it (the service of the
// installed program, or the program that records itself), on a thread of its own, at the program's low priority.
//
// What: every experiment file (.pkd) of the Experiments folder that is complete - it reads as an experiment file and its
// raw data have the checksum in it (PkFile.Validate) - also the file of a run still measuring, as it is at that moment;
// and the plate layouts and the settings. A file that is not complete (damaged, half written, changed by a program
// that is not ours) is not backed up: the copy of it in the backup, if there is one, stays as it was. Not the program's
// logs, web profiles and records: the experiment file holds the run's data, its analysis and its information. The months
// the program archived (Experiments\Archive\<yyyy-MM>.zip, ExperimentArchive.cs) and the list of what is in them
// (System\archive.json) are backed up too: after archiving, a month's zip is the only place of its workbooks.
//
// How much is read: a file that has the size and the time of writing it had when it was copied is not read again (the
// list keeps both). Once a week (CheckEvery), and when the user asks ("Check the backup now"), a backup is a full check:
// every file is read, and every copy in the backup is read again and compared with its checksum in the list; a copy
// that is not right is made again from the file (the damaged one goes to versions\), one that cannot be (the PC has no
// complete file of it) is named as damaged. The full check runs only while no experiment is measuring.
//
// Where: <folder>\PlateKineticsLive-backup\<PC>\<program>\
//   README.txt (in PlateKineticsLive-backup: what is where, how to restore by hand)
//   Experiments\<yyyy-MM>\<name>.pkd   the newest complete copy of every experiment file, at the same place as in the
//                                      data folder; experiments deleted from the PC stay here
//   Experiments\Archive\<yyyy-MM>.zip  the months the program archived, one zip each
//   System\settings.json, System\layouts\<id>.json, System\archive.json
//   versions\<yyyy-MM-dd_HHmmss>\...   a copy replaced by a newer one (the analysis was saved, the run went on), kept for
//                                      keepDays (14 by default), then deleted
//   backup.json                        what is in the backup: each file's checksum, run, name, status, when it was copied
// A copy counts only when it was written to the disk and read back with the same SHA-256 as the file it copies. The newest
// copy is put in place in one step (the one before goes to versions\ first), so a backup cut short leaves every file
// whole.
//
// The status (last backup, its result, the next one) is kept in System\backup-state.json and shown in /api/state
// "backup", GET /api/backup, the checks of the PC and - when a backup failed - as the problem "backup-failed" (a banner
// in the window, a notification of the tray). GET /api/backup/list lists the experiments in the backup, POST
// /api/backup/restore?file= puts one back into the Experiments folder (only one that is not there now), POST
// /api/backup/run backs up now, POST /api/backup/check backs up with the full check (once no experiment is measuring).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SAAControl
{
    /// <summary>The settings of the backup (settings.json "backup").</summary>
    public sealed class BackupSettings
    {
        public const int DefaultKeepDays = 14, MostKeepDays = 365;
        public bool Enabled;
        public string Folder = "";
        public int KeepDays = DefaultKeepDays;
        public string Every = "day";           // "day" | "week"
        public bool AfterRun = true;           // a run's end brings a backup a few minutes later

        public static BackupSettings From(object value)
        {
            var s = new BackupSettings();
            if (value is Dictionary<string, object> d)
            {
                s.Enabled = d.TryGetValue("enabled", out object e) && e is bool b && b;
                s.Folder = d.TryGetValue("folder", out object f) ? (f as string ?? "").Trim() : "";
                if (d.TryGetValue("keepDays", out object k) && k is long days && days >= 1 && days <= MostKeepDays) s.KeepDays = (int)days;
                if (d.TryGetValue("every", out object ev) && ev as string == "week") s.Every = "week";
                if (d.TryGetValue("afterRun", out object ar) && ar is bool after) s.AfterRun = after;
            }
            return s;
        }

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["enabled"] = Enabled, ["folder"] = Folder, ["keepDays"] = (long)KeepDays, ["every"] = Every, ["afterRun"] = AfterRun,
        };

        /// <summary>The time between two backups.</summary>
        public TimeSpan Interval => Every == "week" ? TimeSpan.FromDays(7) : BackupRunner.Every;

        public static Dictionary<string, object> Defaults() => new BackupSettings().ToJson();
    }

    /// <summary>Whether a backup is the full check (every file read, every copy read again and compared with its checksum):
    /// No: never; WhenDue: when the last one is a week old (and none was tried within a day); Now: this one.</summary>
    public enum BackupCheck { No, WhenDue, Now }

    /// <summary>One backup, and what is in a backup (without a timer: the tests call these).</summary>
    public static class BackupJob
    {
        public const string RootName = "PlateKineticsLive-backup", ManifestName = "backup.json", VersionsName = "versions";
        public const string ManifestFormat = "plate-kinetics-live-backup/1";
        const string StampFormat = "yyyy'-'MM'-'dd'_'HHmmss";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        /// <summary>How often a backup is the full check, and how long after one that did not get through the next is tried.</summary>
        public static TimeSpan CheckEvery = TimeSpan.FromDays(7), CheckAgain = TimeSpan.FromDays(1);
        /// <summary>A file written this short a time ago is read again at the next backup: on a disk that keeps times only
        /// to 2 seconds, a second write could leave the same time.</summary>
        static readonly TimeSpan JustWritten = TimeSpan.FromSeconds(3);

        /// <summary>The program's own folder in the backup folder: &lt;folder&gt;\PlateKineticsLive-backup\&lt;PC&gt;\&lt;program&gt;.</summary>
        public static string TargetOf(string folder, string machine, string appName) =>
            Path.Combine(Path.GetFullPath(folder), RootName, Naming.Clean(machine ?? "").Length > 0 ? Naming.Clean(machine) : "PC",
                         Naming.Clean(appName ?? "").Length > 0 ? Naming.Clean(appName) : "PlateKineticsLive");

        /// <summary>Why a folder cannot be the backup folder ((English, Chinese)); (null, null) when it can. dataRoot: the
        /// data folder (the backup must not be inside it, nor it inside the backup).</summary>
        public static (string En, string Zh) FolderProblem(string folder, string dataRoot)
        {
            folder = (folder ?? "").Trim();
            if (folder.Length == 0) return (null, null);
            if (folder.Length > 200)
                return ("the backup folder's path is too long (at most 200 characters)", "\u5907\u4efd\u6587\u4ef6\u5939\u7684\u8def\u5f84\u592a\u957f\uff08\u6700\u591a 200 \u4e2a\u5b57\u7b26\uff09");
            bool drive = folder.Length >= 3 && char.IsLetter(folder[0]) && folder[1] == ':' && (folder[2] == '\\' || folder[2] == '/');
            bool unc = folder.StartsWith(@"\\", StringComparison.Ordinal) && folder.Length > 4 && folder.IndexOf('\\', 2) > 2;
            if (!drive && !unc || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || folder.Substring(2).IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0)
                return ("the backup folder must be a full path, such as E:\\Backup or \\\\server\\share\\Backup",
                        "\u5907\u4efd\u6587\u4ef6\u5939\u8981\u5199\u5b8c\u6574\u7684\u8def\u5f84\uff0c\u4f8b\u5982 E:\\Backup \u6216 \\\\\u670d\u52a1\u5668\\\u5171\u4eab\\Backup");
            string full;
            try { full = Path.GetFullPath(folder).TrimEnd('\\'); }
            catch (Exception) { return ("not a path: " + folder, "\u4e0d\u662f\u4e00\u4e2a\u8def\u5f84\uff1a" + folder); }
            if (drive)
            {
                // a USB disk that is not plugged in, or a network drive letter: the background service sees only the PC's
                // own disks (a letter a user gave a network folder is that user's)
                try
                {
                    if (!Directory.Exists(Path.GetPathRoot(full)))
                        return ("the drive " + full.Substring(0, 2) + " is not there now (a USB disk that is not plugged in?). A network folder is given as \\\\server\\share\\folder, not by its drive letter.",
                                "\u73b0\u5728\u6ca1\u6709 " + full.Substring(0, 2) + " \u76d8\uff08U \u76d8\u6ca1\u63d2\uff1f\uff09\u3002\u7f51\u7edc\u6587\u4ef6\u5939\u8bf7\u5199\u6210 \\\\\u670d\u52a1\u5668\\\u5171\u4eab\\\u6587\u4ef6\u5939\uff0c\u4e0d\u8981\u7528\u76d8\u7b26\u3002");
                    if (new DriveInfo(full.Substring(0, 1)).DriveType == DriveType.Network)
                        return ("the drive " + full.Substring(0, 2) + " is a network drive of this user: the background service cannot see it. Give the network folder as \\\\server\\share\\folder.",
                                full.Substring(0, 2) + " \u662f\u5f53\u524d\u7528\u6237\u7684\u7f51\u7edc\u76d8\uff0c\u540e\u53f0\u670d\u52a1\u770b\u4e0d\u5230\u3002\u8bf7\u5199\u6210 \\\\\u670d\u52a1\u5668\\\u5171\u4eab\\\u6587\u4ef6\u5939\u3002");
                }
                catch (Exception) { }
            }
            if (!string.IsNullOrEmpty(dataRoot))
            {
                string data = Path.GetFullPath(dataRoot).TrimEnd('\\');
                if (Inside(full, data) || Inside(data, full))
                    return ("the backup folder must not be the data folder, inside it, or a folder that holds it",
                            "\u5907\u4efd\u6587\u4ef6\u5939\u4e0d\u80fd\u662f\u6570\u636e\u6587\u4ef6\u5939\u3001\u5b83\u91cc\u9762\u7684\u6587\u4ef6\u5939\uff0c\u4e5f\u4e0d\u80fd\u5305\u542b\u6570\u636e\u6587\u4ef6\u5939");
            }
            return (null, null);
        }

        static bool Inside(string path, string folder) =>
            path.Equals(folder, StringComparison.OrdinalIgnoreCase) || path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);

        /// <summary>Whether the backup folder is on the same disk as the data folder (a disk that fails takes both).</summary>
        public static bool SameDisk(string folder, string dataRoot)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(dataRoot)) return false;
                string a = Path.GetPathRoot(Path.GetFullPath(folder)), b = Path.GetPathRoot(Path.GetFullPath(dataRoot));
                return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        public sealed class Result
        {
            public bool Ok;
            public string Target, StartedAt, EndedAt, Message, MessageZh;
            public int Copied, Unchanged, InBackup;
            public int Archives;                    // archived months (their zips) in the backup
            public int Checked, Repaired;           // the full check: copies read again; copies that were not right and were made again
            public bool FullCheck;                  // this backup was the full check, and it got through every file
            public bool CheckWaits;                 // a full check was due or asked for, and an experiment measuring kept it off or cut it short
            public string CheckedAt;                // when the last full check got through (backup.json "checkedAt")
            public long Bytes;
            public readonly List<string> Skipped = new List<string>();        // files of the data folder that are not complete experiment files
            public readonly List<string> Failed = new List<string>();         // files that could not be copied or checked
            public readonly List<string> Damaged = new List<string>();        // copies that are not right and cannot be made again (no file on the PC)

            public Dictionary<string, object> ToJson() => new Dictionary<string, object>
            {
                ["ok"] = Ok, ["target"] = Target, ["startedAt"] = StartedAt, ["endedAt"] = EndedAt, ["message"] = Message, ["messageZh"] = MessageZh,
                ["copied"] = (long)Copied, ["unchanged"] = (long)Unchanged, ["inBackup"] = (long)InBackup, ["bytes"] = Bytes,
                ["skipped"] = Skipped.Take(20).Cast<object>().ToList(), ["skippedCount"] = (long)Skipped.Count,
                ["failed"] = Failed.Take(20).Cast<object>().ToList(), ["failedCount"] = (long)Failed.Count,
                ["archives"] = (long)Archives, ["checked"] = (long)Checked, ["repaired"] = (long)Repaired, ["fullCheck"] = FullCheck,
                ["damaged"] = Damaged.Take(20).Cast<object>().ToList(), ["damagedCount"] = (long)Damaged.Count,
            };
        }

        /// <summary>For tests: what happens between writing a copy and reading it back (a disk that changes what it holds).</summary>
        public static Action<string> AfterCopy;

        /// <summary>One backup of the data folder into &lt;folder&gt;\PlateKineticsLive-backup\&lt;machine&gt;\&lt;appName&gt;. Never
        /// throws: what went wrong is in the result. check: whether it is the full check; measuring: whether an experiment
        /// is measuring now (asked before the full check and at every file of it: it runs only while none is).</summary>
        public static Result Run(DataLayout layout, string folder, int keepDays, string appName, string machine, DateTime now,
                                 BackupCheck check = BackupCheck.No, Func<bool> measuring = null)
        {
            var result = new Result { StartedAt = Clock.Iso(now) };
            try
            {
                var (problem, problemZh) = FolderProblem(folder, layout.Root);
                if (problem != null) return Failed(result, problem, problemZh);
                result.Target = TargetOf(folder, machine, appName);
                try { Directory.CreateDirectory(result.Target); }
                catch (Exception error)
                {
                    return Failed(result, "the backup folder " + folder + " cannot be reached (" + error.Message + ")",
                                  "\u8fde\u4e0d\u4e0a\u5907\u4efd\u6587\u4ef6\u5939 " + folder + "\uff08" + error.Message + "\uff09");
                }
                using (FileStream held = Lock(result.Target, out string lockError))
                {
                    if (held == null)
                        return Failed(result, "the backup folder cannot be written (" + lockError + ")",
                                      "\u5907\u4efd\u6587\u4ef6\u5939\u5199\u4e0d\u8fdb\u53bb\uff08" + lockError + "\uff09");
                    Copy(layout, result, keepDays, now, check, measuring);
                }
                WriteReadme(Path.Combine(Path.GetFullPath(folder), RootName));
            }
            catch (Exception error)
            {
                Log.Error("the backup failed", error);
                Failed(result, "the backup failed (" + error.Message + ")", "\u5907\u4efd\u5931\u8d25\uff08" + error.Message + "\uff09");
            }
            result.EndedAt = Clock.Now();
            return result;
        }

        static Result Failed(Result result, string en, string zh)
        {
            result.Ok = false;
            result.Message = en;
            result.MessageZh = zh;
            result.EndedAt = Clock.Now();
            return result;
        }

        /// <summary>The backup's lock (no two backups into one folder at once), also the proof that it can be written.</summary>
        static FileStream Lock(string target, out string error)
        {
            error = null;
            string path = Path.Combine(target, ".backup-lock");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    error = e.Message;
                    if (e is UnauthorizedAccessException) break;
                    Thread.Sleep(1000);
                }
            }
            return null;
        }

        /// <summary>A file to back up: its place in the backup ("Experiments/2026-11/x.pkd") and its place now.</summary>
        sealed class Source
        {
            public string Relative, Path;
            public bool Experiment;
            public bool Archive;          // an archived month's zip: it can be large, so its checksum and its copy are made as streams
        }

        internal const string ArchivePrefix = "Experiments/" + ExperimentArchive.FolderName + "/";

        /// <summary>Whether a file of the backup's list is an experiment file (not an archived month's zip).</summary>
        static bool IsExperiment(string relative) =>
            relative.StartsWith("Experiments/", StringComparison.Ordinal) && relative.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase);

        static void Copy(DataLayout layout, Result result, int keepDays, DateTime now, BackupCheck check, Func<bool> measuring)
        {
            string target = result.Target;
            Dictionary<string, object> manifest = ReadManifest(target);
            var files = manifest.TryGetValue("files", out object f) && f is Dictionary<string, object> inList ? inList : new Dictionary<string, object>();
            var sources = new List<Source>();
            var listed = new List<string>();
            if (!SafeFile.ListFiles(layout.Experiments, "*" + PkFile.Extension, listed))
            {
                Failed(result, "the Experiments folder " + layout.Experiments + " cannot be read", "\u8bfb\u4e0d\u4e86 Experiments \u6587\u4ef6\u5939 " + layout.Experiments);
                return;
            }
            string experimentsRoot = Path.GetFullPath(layout.Experiments).TrimEnd('\\') + "\\";
            foreach (string path in listed)
            {
                string name = Path.GetFileName(path);
                if (!name.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase) || name.StartsWith(".", StringComparison.Ordinal)) continue;
                string fullPath = Path.GetFullPath(path);
                if (!fullPath.StartsWith(experimentsRoot, StringComparison.OrdinalIgnoreCase)) continue;
                sources.Add(new Source { Relative = "Experiments/" + fullPath.Substring(experimentsRoot.Length).Replace('\\', '/'), Path = fullPath, Experiment = true });
            }
            if (File.Exists(layout.Settings)) sources.Add(new Source { Relative = "System/settings.json", Path = layout.Settings });
            var layouts = new List<string>();
            try { if (Directory.Exists(layout.Layouts)) layouts.AddRange(Directory.GetFiles(layout.Layouts, "*.json").Where(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))); }
            catch (Exception) { }
            foreach (string path in layouts) sources.Add(new Source { Relative = "System/layouts/" + Path.GetFileName(path), Path = path });
            // the months the program archived, and the list of what is in them
            try
            {
                foreach (string zip in ExperimentArchive.Zips(layout))
                    sources.Add(new Source { Relative = ArchivePrefix + Path.GetFileName(zip), Path = zip, Archive = true });
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                result.Failed.Add("Experiments/" + ExperimentArchive.FolderName + ": " + error.Message);      // (a backup that leaves them out is no good one)
            }
            string archived = Path.Combine(layout.SystemDir, ExperimentArchive.IndexName);
            if (File.Exists(archived)) sources.Add(new Source { Relative = "System/" + ExperimentArchive.IndexName, Path = archived });

            // the full check: only while no experiment is measuring (it reads every file and every copy)
            bool Measuring()
            {
                try { return measuring != null && measuring(); }
                catch (Exception) { return false; }
            }
            bool wanted = check == BackupCheck.Now || check == BackupCheck.WhenDue && CheckDue(manifest, now);
            bool full = wanted && !Measuring();
            result.CheckWaits = wanted && !full;
            if (full) manifest["checkTriedAt"] = Clock.Iso(now);
            bool through = true;                       // (every file was gone through: the disk of the backup did not fill up)

            string stamp = now.ToString(StampFormat, Inv);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var right = new HashSet<string>(StringComparer.OrdinalIgnoreCase);    // files whose copy is right: as it was, or made by this backup
            foreach (Source source in sources)
            {
                seen.Add(source.Relative);
                if (full && Measuring())
                {
                    // an experiment began to measure: the rest as in any backup, the full check another day
                    full = false;
                    result.CheckWaits = true;
                    Log.Info("the full check of the backup stops here: an experiment is measuring (the files are backed up as usual)");
                }
                string place = Path.Combine(target, source.Relative.Replace('/', '\\'));
                var before = files.TryGetValue(source.Relative, out object k) ? k as Dictionary<string, object> : null;
                bool marked = before != null && before.ContainsKey("damaged");
                var was = Written(source.Path);
                // as it was when it was copied (the same size and time of writing), and its copy has that size: not read again
                if (!full && !marked && was.Length >= 0 && Whole(before, "size") == was.Length && Whole(before, "sourceWritten") == was.Ticks && SizeOf(place) == was.Length)
                {
                    before.Remove("goneSince");
                    right.Add(source.Relative);
                    result.Unchanged++;
                    continue;
                }
                byte[] bytes = null;
                string sha = null;
                long length = 0;
                try
                {
                    if (source.Archive) sha = FileSha(source.Path, out length);
                    else bytes = ReadSource(source.Path);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    if (!File.Exists(source.Path)) continue;          // deleted meanwhile
                    result.Failed.Add(source.Relative + ": " + error.Message);
                    continue;
                }
                Dictionary<string, object> facts;
                try { facts = source.Archive ? ArchiveFacts(source.Path) : source.Experiment ? Facts(bytes) : JsonFacts(bytes); }
                catch (Exception error)
                {
                    result.Skipped.Add(source.Relative + ": " + error.Message);
                    continue;
                }
                if (!source.Archive)
                {
                    sha = PkFile.Sha256(bytes);
                    length = bytes.LongLength;
                }
                bool known = before != null && before.TryGetValue("sha256", out object s) && s as string == sha;
                bool same = known && SizeOf(place) == length;
                bool repair = false;
                if (known && (full || marked))
                {
                    // the full check (and a copy that was found damaged before): the copy is read again and compared with its checksum
                    result.Checked++;
                    repair = !same || CopySha(place) != sha;
                    same = !repair;
                }
                if (same)
                {
                    before.Remove("goneSince");
                    before.Remove("damaged");
                    Note(before, was, source.Path);
                    right.Add(source.Relative);
                    result.Unchanged++;
                    continue;
                }
                if (!Room(target, length))
                {
                    result.Failed.Add(source.Relative + ": not enough free space");
                    Failed(result, "the backup disk is full", "\u5907\u4efd\u76d8\u6ee1\u4e86");
                    through = false;
                    break;
                }
                try
                {
                    if (source.Archive) PlaceFile(target, place, source.Relative, source.Path, sha, stamp);
                    else Place(target, place, source.Relative, bytes, sha, stamp);
                    facts["sha256"] = sha;
                    facts["size"] = length;
                    facts["at"] = Clock.Iso(now);
                    Note(facts, was, source.Path);
                    files[source.Relative] = facts;
                    right.Add(source.Relative);
                    result.Copied++;
                    result.Bytes += length;
                    if (repair)
                    {
                        result.Repaired++;
                        Log.Warning("the copy " + place + " in the backup was not the file it was written as (its checksum): it is made again from the file; " +
                                    "the copy that was there is kept in " + VersionsName + "\\" + stamp);
                    }
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException)
                {
                    result.Failed.Add(source.Relative + ": " + error.Message);
                }
            }
            // files that are not in the data folder any more stay in the backup (an experiment deleted on the PC can come back)
            foreach (var entry in files)
                if (!seen.Contains(entry.Key) && entry.Value is Dictionary<string, object> gone && !gone.ContainsKey("goneSince"))
                    gone["goneSince"] = Clock.Iso(now);
            // The full check also reads the copies that were not gone through above: of files that are not in the data folder
            // any more, or that are not complete now. One of them that is not right cannot be made again: it is marked in the
            // list ("damaged": since when) and named - as a failure by the check that finds it, with every result from then on
            // until the copy reads right again or is gone.
            var found = new List<string>();
            foreach (var entry in files.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (right.Contains(entry.Key) || !(entry.Value is Dictionary<string, object> kept)) continue;
                string place = Path.Combine(target, entry.Key.Replace('/', '\\'));
                if (full && through && Measuring())
                {
                    full = false;
                    result.CheckWaits = true;
                }
                if (!File.Exists(place)) kept.Remove("damaged");
                else if (full && through)
                {
                    result.Checked++;
                    if (CopySha(place) == (kept.TryGetValue("sha256", out object s) ? s as string : null)) kept.Remove("damaged");
                    else if (!kept.ContainsKey("damaged"))
                    {
                        kept["damaged"] = Clock.Iso(now);
                        found.Add(entry.Key);
                        Log.Warning("the copy " + place + " in the backup is not the file it was written as (its checksum), and the data folder has no complete file to make it again");
                    }
                }
                if (kept.ContainsKey("damaged")) result.Damaged.Add(entry.Key);
            }
            if (full && through)
            {
                manifest["checkedAt"] = Clock.Iso(now);
                result.FullCheck = true;
            }
            result.CheckedAt = manifest.TryGetValue("checkedAt", out object checkedAt) ? checkedAt as string : null;
            result.InBackup = files.Count(e => IsExperiment(e.Key));
            result.Archives = files.Count(e => e.Key.StartsWith(ArchivePrefix, StringComparison.Ordinal) && right.Contains(e.Key));
            manifest["format"] = ManifestFormat;
            manifest["program"] = Runtime.ProgramName;
            manifest["pc"] = Session.Machine();
            manifest["lastAt"] = Clock.Iso(now);
            manifest["files"] = files;
            SafeFile.WriteJson(Path.Combine(target, ManifestName), manifest);
            PruneVersions(target, keepDays, now);
            if (result.Message == null)
            {
                bool copied = result.Failed.Count == 0;
                result.Ok = copied && found.Count == 0;
                var en = new List<string>();
                var zh = new List<string>();
                // copies that cannot be made again: first when this backup found them (it is their failure), last from then on
                int damaged = result.Damaged.Count;
                string names = string.Join(", ", result.Damaged.Take(3)) + (damaged > 3 ? ", ..." : "");
                string damagedEn = (damaged == 1 ? "1 copy in the backup is damaged" : damaged + " copies in the backup are damaged") +
                                   " (" + names + "), and this PC has no complete file to make " + (damaged == 1 ? "it" : "them") + " again";
                // "\u5907\u4efd\u91cc\u6709 <n> \u4efd\u5df2\u7ecf\u635f\u574f\uff08<names>\uff09\uff0c\u7535\u8111\u4e0a\u6ca1\u6709\u5b8c\u6574\u7684\u539f\u6587\u4ef6\u53ef\u4ee5\u91cd\u65b0\u590d\u5236"
                string damagedZh = "\u5907\u4efd\u91cc\u6709 " + damaged + " \u4efd\u5df2\u7ecf\u635f\u574f\uff08" + names + "\uff09\uff0c\u7535\u8111\u4e0a\u6ca1\u6709\u5b8c\u6574\u7684\u539f\u6587\u4ef6\u53ef\u4ee5\u91cd\u65b0\u590d\u5236";
                if (found.Count > 0) { en.Add(damagedEn); zh.Add(damagedZh); }
                en.Add(copied
                    ? result.Copied + " files copied, " + result.Unchanged + " unchanged" + (result.Skipped.Count > 0 ? "; " + result.Skipped.Count + " files are not complete experiment files and were not backed up" : "")
                    : result.Failed.Count + " files could not be backed up: " + string.Join("; ", result.Failed.Take(3)));
                zh.Add(copied
                    ? "\u590d\u5236\u4e86 " + result.Copied + " \u4e2a\u6587\u4ef6\uff0c" + result.Unchanged + " \u4e2a\u6ca1\u6709\u53d8" + (result.Skipped.Count > 0 ? "\uff1b" + result.Skipped.Count + " \u4e2a\u6587\u4ef6\u4e0d\u662f\u5b8c\u6574\u7684\u5b9e\u9a8c\u6587\u4ef6\uff0c\u6ca1\u6709\u5907\u4efd" : "")
                    : result.Failed.Count + " \u4e2a\u6587\u4ef6\u6ca1\u80fd\u5907\u4efd\uff1a" + string.Join("\uff1b", result.Failed.Take(3)));
                if (result.Archives > 0)
                {
                    en.Add((result.Archives == 1 ? "1 archived month" : result.Archives + " archived months") + " in the backup");
                    zh.Add("\u5907\u4efd\u91cc\u6709 " + result.Archives + " \u4e2a\u5f52\u6863\u7684\u6708\u4efd");
                }
                if (result.Checked > 0)
                {
                    en.Add((result.Checked == 1 ? "1 copy" : result.Checked + " copies") + " checked, " + result.Repaired + " repaired");
                    zh.Add("\u6838\u5bf9\u4e86 " + result.Checked + " \u4efd\u5907\u4efd\uff0c\u4fee\u590d\u4e86 " + result.Repaired + " \u4efd");
                }
                if (damaged > 0 && found.Count == 0) { en.Add(damagedEn); zh.Add(damagedZh); }
                result.Message = string.Join("; ", en);
                result.MessageZh = string.Join("\uff1b", zh);
            }
        }

        /// <summary>Whether the full check is due: the last one that got through is a week old (or there was none, or its time
        /// is later than now: the PC's clock was set back), and none was tried within the last day.</summary>
        static bool CheckDue(Dictionary<string, object> manifest, DateTime now)
        {
            DateTime? done = Clock.Local(manifest.TryGetValue("checkedAt", out object c) ? c as string : null);
            DateTime? tried = Clock.Local(manifest.TryGetValue("checkTriedAt", out object t) ? t as string : null);
            if (done.HasValue && done.Value <= now && now - done.Value < CheckEvery) return false;
            return !tried.HasValue || tried.Value > now || now - tried.Value >= CheckAgain;
        }

        /// <summary>The size of a file and when it was written (UTC ticks); (-1, 0) when it cannot be told.</summary>
        static (long Length, long Ticks) Written(string path)
        {
            try
            {
                var info = new FileInfo(LongPath.Extended(path));
                return info.Exists ? (info.Length, info.LastWriteTimeUtc.Ticks) : (-1L, 0L);
            }
            catch (Exception) { return (-1L, 0L); }
        }

        /// <summary>A whole number of an entry of the list; -1 when it has none.</summary>
        static long Whole(Dictionary<string, object> entry, string name) => entry != null && entry.TryGetValue(name, out object v) && v is long n ? n : -1;

        /// <summary>With a copy, the list notes the size and the time of writing its file had ("size", "sourceWritten"): the
        /// next backup does not read a file that still has both. The time is not noted for a file that changed while it was
        /// read, or that was written only just now.</summary>
        static void Note(Dictionary<string, object> entry, (long Length, long Ticks) was, string path)
        {
            var now = Written(path);
            if (was.Length >= 0 && now.Length == was.Length && now.Ticks == was.Ticks && Whole(entry, "size") == was.Length
                && DateTime.UtcNow.Ticks - was.Ticks > JustWritten.Ticks)
                entry["sourceWritten"] = was.Ticks;
            else entry.Remove("sourceWritten");
        }

        /// <summary>The SHA-256 of a file (as PkFile.Sha256 writes it), read as a stream; length: how many bytes it has.</summary>
        static string FileSha(string path, out long length)
        {
            using (var stream = new FileStream(LongPath.Extended(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                length = stream.Position;
                return string.Concat(hash.Select(b => b.ToString("x2", Inv)));
            }
        }

        /// <summary>The SHA-256 of a copy in the backup; null when it cannot be read (it is not right then).</summary>
        static string CopySha(string place)
        {
            try { return FileSha(place, out _); }
            catch (Exception) { return null; }
        }

        /// <summary>What the backup notes of an archived month's zip; throws when it does not open as a zip.</summary>
        static Dictionary<string, object> ArchiveFacts(string path)
        {
            using (var stream = new FileStream(LongPath.Extended(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read))
                return new Dictionary<string, object> { ["month"] = Path.GetFileNameWithoutExtension(path), ["entries"] = (long)zip.Entries.Count };
        }

        /// <summary>A file of the data folder, read whole (a file being replaced just now is read again).</summary>
        static byte[] ReadSource(string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { return SafeFile.ReadAll(path); }
                catch (IOException) when (attempt < 3 && File.Exists(path)) { Thread.Sleep(500); }
            }
        }

        /// <summary>What the backup notes of an experiment file; throws when it is not a complete experiment file.</summary>
        static Dictionary<string, object> Facts(byte[] bytes)
        {
            if (bytes.LongLength > 1L << 30) throw new InvalidDataException("larger than 1 GB");
            // (gone through once: info.json, run.json with its checksum, and the analysis when there is one)
            PkFile.Contents read;
            using (var memory = new MemoryStream(bytes, false)) read = PkFile.Read(memory, true, true);
            PkFile.CheckHash(read);
            string T(string name) => read.Info.TryGetValue(name, out object v) ? v as string : null;
            return new Dictionary<string, object>
            {
                ["runId"] = T("runId"), ["experimentId"] = T("experimentId"), ["name"] = T("name") ?? T("title"), ["status"] = T("status"),
                ["startedAt"] = T("startedAt"), ["instrument"] = Instrument(read.Info),
            };
        }

        static string Instrument(Dictionary<string, object> info)
        {
            // (the model only: the list of the backup shows no serial numbers)
            if (info.TryGetValue("instrument", out object i))
            {
                if (i is string text) return text;
                if (i is Dictionary<string, object> d && d.TryGetValue("model", out object model)) return model as string;
            }
            return null;
        }

        static Dictionary<string, object> JsonFacts(byte[] bytes)
        {
            Json.Parse(new UTF8Encoding(false, true).GetString(bytes));       // (a JSON file that does not parse is not backed up)
            return new Dictionary<string, object>();
        }

        static long SizeOf(string path)
        {
            try { return File.Exists(path) ? new FileInfo(path).Length : -1; }
            catch (Exception) { return -1; }
        }

        /// <summary>The copy into its place: written to a temporary file on the disk, read back and compared (SHA-256); the
        /// copy that was there goes to versions\&lt;stamp&gt;\ first; then the new one takes its place in one step.</summary>
        static void Place(string target, string place, string relative, byte[] bytes, string sha, string stamp)
        {
            string dir = Path.GetDirectoryName(place);
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir, "." + Guid.NewGuid().ToString("N").Substring(0, 10) + SafeFile.TempSuffix);
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                AfterCopy?.Invoke(temp);
                byte[] back = SafeFile.ReadAll(temp);
                if (back.LongLength != bytes.LongLength || PkFile.Sha256(back) != sha)
                    throw new InvalidDataException("the copy read back is not the same as the file (checksum)");
                PutInPlace(target, place, relative, temp, stamp);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            }
        }

        /// <summary>As Place, for a file that can be large (an archived month's zip): copied as a stream and read back as a
        /// stream, never whole in the memory. sha: the checksum the file had when it was read before the copy.</summary>
        static void PlaceFile(string target, string place, string relative, string from, string sha, string stamp)
        {
            string dir = Path.GetDirectoryName(place);
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir, "." + Guid.NewGuid().ToString("N").Substring(0, 10) + SafeFile.TempSuffix);
            try
            {
                using (var input = new FileStream(LongPath.Extended(from), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough))
                {
                    input.CopyTo(output, 1 << 16);
                    output.Flush(true);
                }
                AfterCopy?.Invoke(temp);
                if (CopySha(temp) != sha) throw new InvalidDataException("the copy read back is not the same as the file (checksum)");
                PutInPlace(target, place, relative, temp, stamp);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            }
        }

        /// <summary>A checked copy (temp) takes its place in one step; the copy that was there goes to versions\&lt;stamp&gt;\ first.</summary>
        static void PutInPlace(string target, string place, string relative, string temp, string stamp)
        {
            if (File.Exists(place))
            {
                string old = Path.Combine(target, VersionsName, stamp, relative.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(old));
                if (File.Exists(old)) File.Delete(old);
                File.Move(place, old);
            }
            MoveInto(temp, place);
        }

        static void MoveInto(string from, string to)
        {
            const int ReplaceExisting = 0x1, WriteThrough = 0x8;
            if (!MoveFileExW(from, to, ReplaceExisting | WriteThrough))
            {
                int code = Marshal.GetLastWin32Error();
                throw new IOException(new Win32Exception(code).Message + ": '" + to + "'");
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool MoveFileExW(string existing, string target, int flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetDiskFreeSpaceExW(string folder, out ulong freeForUser, out ulong total, out ulong free);

        /// <summary>Room for a file of that size and 50 MB more (true when the free space cannot be told).</summary>
        static bool Room(string target, long size)
        {
            try
            {
                string folder = Path.GetFullPath(target).TrimEnd('\\') + "\\";
                if (!GetDiskFreeSpaceExW(folder, out ulong free, out _, out _)) return true;
                return (long)Math.Min(free, long.MaxValue) >= size + (50L << 20);
            }
            catch (Exception) { return true; }
        }

        /// <summary>The copies in versions\ older than keepDays are deleted (their folders' names are their times).</summary>
        static void PruneVersions(string target, int keepDays, DateTime now)
        {
            string versions = Path.Combine(target, VersionsName);
            if (!Directory.Exists(versions)) return;
            try
            {
                foreach (string dir in Directory.GetDirectories(versions))
                {
                    if (!DateTime.TryParseExact(Path.GetFileName(dir), StampFormat, Inv, DateTimeStyles.None, out DateTime at)) continue;
                    if (now - at <= TimeSpan.FromDays(Math.Max(1, keepDays))) continue;
                    try
                    {
                        foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
                        Directory.Delete(dir, true);
                    }
                    catch (Exception error) { Log.Warning("the earlier copies " + dir + " could not be deleted (" + error.Message + ")"); }
                }
            }
            catch (Exception error) { Log.Warning("the earlier copies in " + versions + " could not be looked through (" + error.Message + ")"); }
        }

        static Dictionary<string, object> ReadManifest(string target)
        {
            string path = Path.Combine(target, ManifestName);
            foreach (string file in new[] { path, path + SafeFile.BackupSuffix })
            {
                try
                {
                    if (File.Exists(file) && Json.Parse(new UTF8Encoding(false, true).GetString(SafeFile.ReadAll(file))) is Dictionary<string, object> found
                        && found.TryGetValue("format", out object format) && format as string == ManifestFormat)
                        return found;
                }
                catch (Exception error) { Log.Warning("the list of the backup " + file + " cannot be read (" + error.Message + ")"); }
            }
            return new Dictionary<string, object>();
        }

        // ---- what is in a backup, and putting an experiment back

        /// <summary>GET /api/backup/list: the experiments in the backup, the newest first: [{"file" (its place in the
        /// backup), "name", "runId", "status", "startedAt", "instrument", "size", "at" (copied), "goneSince", "here" (the
        /// run's file is in the data folder now)}].</summary>
        public static List<object> List(string target, Func<string, bool> here)
        {
            var items = new List<Dictionary<string, object>>();
            var manifest = ReadManifest(target);
            if (!(manifest.TryGetValue("files", out object f) && f is Dictionary<string, object> files)) return new List<object>();
            foreach (var entry in files)
            {
                if (!IsExperiment(entry.Key) || !(entry.Value is Dictionary<string, object> facts)) continue;    // (not the archived months' zips)
                string place = Path.Combine(target, entry.Key.Replace('/', '\\'));
                if (!File.Exists(place)) continue;
                string runId = facts.TryGetValue("runId", out object r) ? r as string : null;
                var item = new Dictionary<string, object>
                {
                    ["file"] = entry.Key, ["name"] = facts.TryGetValue("name", out object n) && n is string name && name.Length > 0 ? name : Path.GetFileNameWithoutExtension(entry.Key),
                    ["runId"] = runId, ["status"] = facts.TryGetValue("status", out object s) ? s : null,
                    ["startedAt"] = facts.TryGetValue("startedAt", out object st) ? st : null, ["instrument"] = facts.TryGetValue("instrument", out object i) ? i : null,
                    ["size"] = facts.TryGetValue("size", out object z) ? z : null, ["at"] = facts.TryGetValue("at", out object a) ? a : null,
                    ["goneSince"] = facts.TryGetValue("goneSince", out object g) ? g : null,
                    ["here"] = runId != null && here != null && here(runId),
                };
                items.Add(item);
            }
            return items.OrderByDescending(i => i["startedAt"] as string ?? "", StringComparer.Ordinal).ThenBy(i => i["file"] as string, StringComparer.Ordinal)
                        .Cast<object>().ToList();
        }

        /// <summary>The experiment files of a month folder (Experiments\yyyy-MM) that the backup does not hold as they are
        /// now: the list has no copy with the file's checksum, the copy is not there with the file's size, or it was found
        /// damaged. Their names; none when the backup holds them all. A month is not archived while there is one
        /// (ExperimentArchive.Held): after archiving, the backup and the month's zip are the only places of an experiment.</summary>
        public static List<string> NotInBackup(string target, DataLayout layout, string month)
        {
            var missing = new List<string>();
            var manifest = ReadManifest(target);
            var files = manifest.TryGetValue("files", out object f) && f is Dictionary<string, object> inList ? inList : new Dictionary<string, object>();
            string root = Path.GetFullPath(layout.Experiments).TrimEnd('\\') + "\\";
            var listed = new List<string>();
            SafeFile.ListFiles(Path.Combine(layout.Experiments, month), "*" + PkFile.Extension, listed);
            foreach (string path in listed.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(path), full = Path.GetFullPath(path);
                if (!name.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase) || name.StartsWith(".", StringComparison.Ordinal)) continue;
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                string relative = "Experiments/" + full.Substring(root.Length).Replace('\\', '/');
                var entry = files.TryGetValue(relative, out object k) ? k as Dictionary<string, object> : null;
                bool held = false;
                try
                {
                    long copy = SizeOf(Path.Combine(target, relative.Replace('/', '\\')));
                    var was = Written(full);
                    // (as the backup took it - the same size and time of writing - is not read again; else by its checksum)
                    held = entry != null && !entry.ContainsKey("damaged") && copy >= 0 &&
                           (was.Length >= 0 && Whole(entry, "size") == was.Length && Whole(entry, "sourceWritten") == was.Ticks && copy == was.Length
                            || entry.TryGetValue("sha256", out object s) && s as string == FileSha(full, out long length) && copy == length);
                }
                catch (Exception) { }                 // (a file that cannot be read now: not known to be in the backup)
                if (!held) missing.Add(name);
            }
            return missing;
        }

        /// <summary>POST /api/backup/restore?file=: an experiment file of the backup back into the Experiments folder, at its
        /// place there (another name when a file of another run is in that place). Only an experiment whose run has no file
        /// in the data folder now (here(runId) false): an experiment that is there is never replaced. The copy is checked
        /// as the backup checks it. Returns the restored file relative to Experiments ('/' between folders).</summary>
        public static string Restore(string target, string file, string experimentsFolder, Func<string, bool> here)
        {
            if (string.IsNullOrEmpty(file) || !file.StartsWith("Experiments/", StringComparison.Ordinal) || !file.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase)
                || file.Contains("..") || file.Contains(":") || file.Contains("\\"))
                throw new ApiError(400, "not an experiment file of the backup: " + file);
            string source = Path.Combine(target, file.Replace('/', '\\'));
            if (!File.Exists(source)) throw new ApiError(404, "the backup has no file " + file);
            byte[] bytes = SafeFile.ReadAll(source);
            Dictionary<string, object> facts;
            try { facts = Facts(bytes); }
            catch (Exception error)
            {
                throw new ApiError(409, "the copy in the backup is not a complete experiment file (" + error.Message + ")",
                                   "\u5907\u4efd\u91cc\u7684\u8fd9\u4efd\u4e0d\u662f\u5b8c\u6574\u7684\u5b9e\u9a8c\u6587\u4ef6\uff08" + error.Message + "\uff09");
            }
            string runId = facts["runId"] as string;
            if (runId != null && here != null && here(runId))
                throw new ApiError(409, "this experiment is in the data folder: it is not replaced by the copy in the backup",
                                   "\u6570\u636e\u6587\u4ef6\u5939\u91cc\u5df2\u7ecf\u6709\u8fd9\u4e2a\u5b9e\u9a8c\uff0c\u4e0d\u4f1a\u7528\u5907\u4efd\u91cc\u7684\u8986\u76d6\u5b83");
            string relative = file.Substring("Experiments/".Length);
            string root = Path.GetFullPath(experimentsFolder).TrimEnd('\\');
            string place = Path.GetFullPath(Path.Combine(root, relative.Replace('/', '\\')));
            if (!place.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) throw new ApiError(400, "not a place in the Experiments folder: " + file);
            if (File.Exists(place))
            {
                string stem = Path.Combine(Path.GetDirectoryName(place), Path.GetFileNameWithoutExtension(place));
                for (int n = 2; File.Exists(place) && n < 1000; n++) place = stem + " (" + n + ")" + PkFile.Extension;
            }
            SafeFile.Write(place, bytes, PkFile.Validate, keepBackup: false);
            Log.Info("the experiment file " + file + " was restored from the backup " + target + " to " + place);
            return place.Substring(root.Length + 1).Replace('\\', '/');
        }

        // ---- README.txt in PlateKineticsLive-backup

        static void WriteReadme(string folder)
        {
            try
            {
                string path = Path.Combine(folder, "README.txt");
                byte[] bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(ReadmeText.Replace("\n", "\r\n"))).ToArray();
                if (File.Exists(path) && SafeFile.ReadAll(path).SequenceEqual(bytes)) return;
                SafeFile.Write(path, bytes, null, keepBackup: false);
            }
            catch (Exception error) { Log.Warning("README.txt of the backup could not be written (" + error.Message + ")"); }
        }

        public const string ReadmeText =
            "Plate Kinetics Live \u81ea\u52a8\u5907\u4efd\n" +
            "\n" +
            "\u8fd9\u91cc\u662f Plate Kinetics Live \u81ea\u52a8\u5907\u4efd\u7684\u5b9e\u9a8c\u6587\u4ef6\u3002\u6bcf\u53f0\u7535\u8111\u3001\u6bcf\u4e2a\u7a0b\u5e8f\u4e00\u4e2a\u6587\u4ef6\u5939\uff1a<\u7535\u8111\u540d>\\<\u7a0b\u5e8f\u540d>\\\u3002\n" +
            "  Experiments\\   \u6bcf\u4e2a\u5b9e\u9a8c\u6587\u4ef6\uff08.pkd\uff09\u6700\u65b0\u7684\u4e00\u4efd\uff0c\u548c\u6570\u636e\u6587\u4ef6\u5939\u91cc\u7684\u4f4d\u7f6e\u4e00\u6837\uff1b\u7535\u8111\u4e0a\u5220\u6389\u7684\u5b9e\u9a8c\u8fd9\u91cc\u7559\u7740\u3002\n" +
            "  Experiments\\Archive\\   \u7a0b\u5e8f\u5f52\u6863\u7684\u6708\u4efd\uff0c\u6bcf\u4e2a\u6708\u4e00\u4e2a zip\uff08\u91cc\u9762\u662f\u90a3\u4e2a\u6708\u7684\u5b9e\u9a8c\u6587\u4ef6\u548c Excel \u6587\u4ef6\uff09\u3002\n" +
            "  System\\        \u8bbe\u7f6e\uff08settings.json\uff09\u548c\u5e03\u5c40\u5e93\uff08layouts\\\uff09\u3002\n" +
            "  versions\\      \u88ab\u65b0\u7248\u672c\u66ff\u6362\u4e0b\u6765\u7684\u65e7\u4efd\uff08\u6309\u5907\u4efd\u7684\u65f6\u95f4\u5206\u6587\u4ef6\u5939\uff09\uff0c\u4fdd\u7559\u8bbe\u7f6e\u91cc\u7684\u5929\u6570\uff08\u9ed8\u8ba4 14 \u5929\uff09\u3002\n" +
            "  backup.json    \u5907\u4efd\u91cc\u6709\u4ec0\u4e48\uff1a\u6bcf\u4e2a\u6587\u4ef6\u7684\u6821\u9a8c\u503c\u3001\u5b9e\u9a8c\u540d\u3001\u590d\u5236\u65f6\u95f4\u3002\n" +
            "\u53ea\u5907\u4efd\u5b8c\u6574\u7684\u5b9e\u9a8c\u6587\u4ef6\uff1b\u6bcf\u4e00\u4efd\u590d\u5236\u540e\u90fd\u8bfb\u56de\u6765\u6838\u5bf9\u8fc7\u6821\u9a8c\u503c\u3002\n" +
            "\n" +
            "\u600e\u4e48\u6062\u590d\u4e00\u4e2a\u5b9e\u9a8c\n" +
            "  \u5728\u7a0b\u5e8f\u91cc\uff1a\u8bbe\u7f6e \u2192 \u81ea\u52a8\u5907\u4efd \u2192 \u4ece\u5907\u4efd\u6062\u590d\u2026\uff0c\u9009\u4e2d\u5b9e\u9a8c\uff0c\u70b9\u201c\u6062\u590d\u201d\u3002\n" +
            "  \u624b\u5de5\uff1a\u628a Experiments\\<\u5e74-\u6708>\\<\u540d\u5b57>.pkd \u590d\u5236\u5230\u7a0b\u5e8f\u6570\u636e\u6587\u4ef6\u5939\u7684 Experiments\\<\u5e74-\u6708>\\ \u91cc\uff1b\u7a0b\u5e8f\u4f1a\u81ea\u5df1\u627e\u5230\u5b83\u3002\n" +
            "  \u8981\u66f4\u65e9\u7684\u7248\u672c\uff0c\u5c31\u5230 versions\\<\u65f6\u95f4>\\Experiments\\ \u91cc\u627e\u3002\u4e5f\u53ef\u4ee5\u76f4\u63a5\u53cc\u51fb .pkd \u5728\u5206\u6790\u8f6f\u4ef6\u91cc\u6253\u5f00\u3002\n" +
            "  \u5f52\u6863\u7684\u6708\u4efd\uff1a\u628a Experiments\\Archive\\<\u5e74-\u6708>.zip \u89e3\u538b\u5230\u7a0b\u5e8f\u6570\u636e\u6587\u4ef6\u5939\u7684 Experiments\\<\u5e74-\u6708>\\ \u91cc\u3002\n" +
            "  \u8bf7\u4e0d\u8981\u5728\u8fd9\u4e2a\u6587\u4ef6\u5939\u91cc\u6539\u52a8\u6587\u4ef6\uff0c\u5148\u590d\u5236\u51fa\u53bb\u518d\u7528\u3002\n" +
            "\n" +
            "\n" +
            "Plate Kinetics Live automatic backup\n" +
            "\n" +
            "The experiment files Plate Kinetics Live backs up by itself, one folder per PC and program: <PC>\\<program>\\.\n" +
            "  Experiments\\   the newest copy of every experiment file (.pkd), at the same place as in the data folder; experiments\n" +
            "                 deleted on the PC stay here.\n" +
            "  Experiments\\Archive\\   the months the program archived, one zip each (the month's experiment files and workbooks).\n" +
            "  System\\        the settings (settings.json) and the plate layouts (layouts\\).\n" +
            "  versions\\      copies replaced by newer ones (in folders by the time of the backup), kept for the days of the\n" +
            "                 settings (14 by default).\n" +
            "  backup.json    what is in the backup: each file's checksum, the experiment's name, when it was copied.\n" +
            "Only complete experiment files are backed up; every copy was read back and its checksum compared.\n" +
            "\n" +
            "How to restore an experiment\n" +
            "  In the program: Settings > Automatic backup > Restore from backup..., choose the experiment, Restore.\n" +
            "  By hand: copy Experiments\\<year-month>\\<name>.pkd into the Experiments\\<year-month>\\ folder of the program's data\n" +
            "  folder; the program finds it by itself. Earlier versions are in versions\\<time>\\Experiments\\. A .pkd also opens\n" +
            "  in the analysis program with a double-click.\n" +
            "  An archived month: unpack Experiments\\Archive\\<year-month>.zip into Experiments\\<year-month>\\ of the data folder.\n" +
            "  Please change nothing in this folder: copy a file out first, then use it.\n";
    }

    /// <summary>The backups of the program that records: once a day, after a run ended, on request; and their status.</summary>
    public sealed class BackupRunner
    {
        /// <summary>The runner of the process that records (null in a window that only shows the service's page).</summary>
        public static volatile BackupRunner Current;
        public static TimeSpan Every = TimeSpan.FromHours(24), RetryAfter = TimeSpan.FromHours(1), AfterRunEnd = TimeSpan.FromMinutes(2),
                               FirstLook = TimeSpan.FromMinutes(2), LookEvery = TimeSpan.FromMinutes(1);
        static readonly string[] EndKinds = { "completed", "stopped", "interrupted" };

        readonly DataLayout layout;
        readonly SettingsStore settings;
        readonly string appName, stateFile;
        readonly object gate = new object();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        Thread thread;
        Dictionary<string, object> last;           // System\backup-state.json
        volatile bool running, asked;
        volatile bool checkAsked;                  // "Check the backup now": the next backup is the full check (once no experiment is measuring)
        DateTime? runEndedUtc;                     // a run ended: a backup is due AfterRunEnd later
        /// <summary>A time of the status this much later than now is no time to count from: the PC's clock was set back.</summary>
        static readonly TimeSpan ClockSlack = TimeSpan.FromMinutes(5);
        long lastEvent;

        public BackupRunner(DataLayout layout, SettingsStore settings, string appName)
        {
            this.layout = layout;
            this.settings = settings;
            this.appName = appName;
            stateFile = Path.Combine(layout.SystemDir, "backup-state.json");
            last = ReadState();
            foreach (var e in Problems.Events().OfType<Dictionary<string, object>>())
                if (e.TryGetValue("id", out object id) && id is long n && n > lastEvent) lastEvent = n;
        }

        Dictionary<string, object> ReadState()
        {
            foreach (string path in new[] { stateFile, stateFile + SafeFile.BackupSuffix })
            {
                try
                {
                    if (File.Exists(path) && Json.Parse(new UTF8Encoding(false, true).GetString(SafeFile.ReadAll(path))) is Dictionary<string, object> found) return found;
                }
                catch (Exception) { }
            }
            return new Dictionary<string, object>();
        }

        public void Start()
        {
            Current = this;
            thread = new Thread(Loop) { IsBackground = true, Name = "backup", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        public void Stop()
        {
            stop.Set();
            wake.Set();
            try { thread?.Join(TimeSpan.FromSeconds(5)); } catch (Exception) { }
            if (Current == this) Current = null;
        }

        /// <summary>"Back up now": false when it is off, has no folder, or runs already. check: "Check the backup now" - the
        /// backup is the full check (every copy read again); while an experiment is measuring it is a backup as usual, and
        /// the full check follows once none is.</summary>
        public bool RunNow(bool check = false)
        {
            var s = Settings();
            if (!s.Enabled || s.Folder.Length == 0 || running) return false;
            if (check) checkAsked = true;
            asked = true;
            wake.Set();
            return true;
        }

        public BackupSettings Settings() => BackupSettings.From(settings.Get().TryGetValue("backup", out object b) ? b : null);

        /// <summary>Whether an experiment is measuring now (the settings are told by the program that records).</summary>
        public bool MeasuringNow()
        {
            try { return settings.Measuring != null && (settings.Measuring() ?? Enumerable.Empty<string>()).Any(); }
            catch (Exception) { return false; }
        }

        void Loop()
        {
            if (stop.WaitOne(FirstLook)) return;
            while (!stop.WaitOne(0))
            {
                try { Look(DateTime.Now); }
                catch (Exception error) { Log.Warning("the look of the backup failed (" + error.Message + ")"); }
                // the archiving of old experiments looks on the same thread (after the backup: it needs a good one)
                try { ArchiveRunner.Current?.Look(DateTime.Now); }
                catch (Exception error) { Log.Error("the look for a due backup failed", error); }
                WaitHandle.WaitAny(new WaitHandle[] { stop, wake }, LookEvery);
            }
        }

        /// <summary>One look: a backup when one is due (also called by the tests).</summary>
        public void Look(DateTime now)
        {
            NoteRunEnds();
            var s = Settings();
            if (!s.Enabled || s.Folder.Length == 0)
            {
                Problems.Clear("backup-failed");
                asked = checkAsked = false;
                return;
            }
            string why = Due(s, now);
            if (why == null) return;
            asked = false;
            bool check = checkAsked;
            DateTime? endedBefore = runEndedUtc;
            running = true;
            BackupJob.Result result;
            // (the full check: when it was asked for, else when the last one is a week old - and only while nothing measures)
            try { result = BackupJob.Run(layout, s.Folder, s.KeepDays, appName, Session.Machine(), now, check ? BackupCheck.Now : BackupCheck.WhenDue, MeasuringNow); }
            finally { running = false; }
            if (check && !result.CheckWaits) checkAsked = false;         // (done, or the backup failed: said either way)
            if (result.Ok && endedBefore == runEndedUtc) runEndedUtc = null;
            Record(result, why, s);
        }

        void NoteRunEnds()
        {
            foreach (var e in Problems.Events().OfType<Dictionary<string, object>>())
            {
                if (!(e.TryGetValue("id", out object id) && id is long n) || n <= lastEvent) continue;
                lastEvent = n;
                if (e.TryGetValue("kind", out object kind) && Array.IndexOf(EndKinds, kind as string) >= 0) runEndedUtc = DateTime.UtcNow;
            }
        }

        /// <summary>Why a backup is due now ("asked", "clock", "again", "check", "run-ended", "daily", "new-folder"); null:
        /// not due.</summary>
        string Due(BackupSettings s, DateTime now)
        {
            if (asked) return "asked";
            string target = BackupJob.TargetOf(s.Folder, Session.Machine(), appName);
            DateTime? lastAt = Time(last, "lastAt"), lastOk = Time(last, "lastOkAt");
            bool sameTarget = string.Equals(Text(last, "target"), target, StringComparison.OrdinalIgnoreCase);
            bool failed = lastAt.HasValue && !(last.TryGetValue("ok", out object ok) && ok is bool b && b);
            // The PC's clock was set back (a wrong clock put right, a flat battery): the time of the last backup is later
            // than now and says nothing - counted from it, no backup would be due until the clock reaches it again. (After
            // that backup the last time is now's; a good one before it keeps its time until a backup is good again.)
            if (sameTarget && Ahead(lastAt, now)) return "clock";
            if (failed && sameTarget && now - lastAt.Value < RetryAfter) return null;
            if (!sameTarget) return "new-folder";
            if (failed) return "again";                // (a backup that failed is tried again an hour later)
            if (checkAsked && !MeasuringNow()) return "check";       // (asked for while an experiment was measuring: now)
            if (s.AfterRun && runEndedUtc.HasValue && DateTime.UtcNow - runEndedUtc.Value >= AfterRunEnd) return "run-ended";
            if (!lastOk.HasValue || now - lastOk.Value >= s.Interval) return "daily";
            return null;
        }

        /// <summary>Whether a time of the status is later than now by more than a clock's small corrections.</summary>
        static bool Ahead(DateTime? time, DateTime now) => time.HasValue && time.Value - now > ClockSlack;

        static DateTime? Time(Dictionary<string, object> d, string name) => Clock.Local(Text(d, name));

        static string Text(Dictionary<string, object> d, string name) => d != null && d.TryGetValue(name, out object v) ? v as string : null;

        void Record(BackupJob.Result result, string why, BackupSettings s)
        {
            var state = result.ToJson();
            state["why"] = why;
            state["lastAt"] = result.StartedAt;
            bool sameTarget = Text(last, "target") == result.Target;
            state["lastOkAt"] = result.Ok ? result.StartedAt : sameTarget ? Text(last, "lastOkAt") : null;
            // (a backup that did not get to the backup's list - the folder is not there - knows no check: the one known stays)
            state["checkedAt"] = result.CheckedAt ?? (sameTarget ? Text(last, "checkedAt") : null);
            lock (gate) last = state;
            try { SafeFile.WriteJson(stateFile, state); }
            catch (Exception error) { Log.Warning("the backup's status could not be saved in " + stateFile + " (" + error.Message + ")"); }
            if (result.Ok)
            {
                Log.Info("backup (" + why + ") into " + result.Target + ": " + result.Message);
                Problems.Clear("backup-failed");
            }
            else
            {
                Log.Warning("the backup (" + why + ") into " + (result.Target ?? s.Folder) + " failed: " + result.Message);
                string lastGood = Text(state, "lastOkAt");
                string goodEn = lastGood != null ? " The last good backup: " + Shown(lastGood) + "." : " There is no good backup yet.";
                string goodZh = lastGood != null ? "\u4e0a\u4e00\u6b21\u6210\u529f\u7684\u5907\u4efd\uff1a" + Shown(lastGood) + "\u3002" : "\u8fd8\u6ca1\u6709\u6210\u529f\u7684\u5907\u4efd\u3002";
                Problems.Set("backup-failed", Problems.Warning,
                             "The automatic backup failed: " + result.Message + "." + goodEn + " It is tried again in an hour.",
                             "\u81ea\u52a8\u5907\u4efd\u5931\u8d25\uff1a" + result.MessageZh + "\u3002" + goodZh + "\u4e00\u5c0f\u65f6\u540e\u518d\u8bd5\u3002");
            }
        }

        static string Shown(string iso)
        {
            DateTime? t = Clock.Local(iso);
            return t.HasValue ? t.Value.ToString("yyyy'-'MM'-'dd' 'HH':'mm", CultureInfo.InvariantCulture) : iso;
        }

        /// <summary>/api/state "backup" and GET /api/backup: the settings, the last backup and its result, the next one.</summary>
        public Dictionary<string, object> Status()
        {
            var s = Settings();
            Dictionary<string, object> l;
            lock (gate) l = last;
            string target = s.Folder.Length > 0 ? SafeTarget(s.Folder) : null;
            bool sameTarget = target != null && string.Equals(Text(l, "target"), target, StringComparison.OrdinalIgnoreCase);
            var status = new Dictionary<string, object>
            {
                ["enabled"] = s.Enabled, ["folder"] = s.Folder, ["keepDays"] = (long)s.KeepDays, ["target"] = target, ["running"] = running,
                ["sameDisk"] = BackupJob.SameDisk(s.Folder, layout.Root),
                ["lastAt"] = sameTarget ? Text(l, "lastAt") : null, ["lastOkAt"] = sameTarget ? Text(l, "lastOkAt") : null,
                ["ok"] = sameTarget && l.TryGetValue("ok", out object ok) ? ok : null,
                ["message"] = sameTarget ? Text(l, "message") : null, ["messageZh"] = sameTarget ? Text(l, "messageZh") : null,
                ["copied"] = sameTarget && l.TryGetValue("copied", out object c) ? c : null, ["inBackup"] = sameTarget && l.TryGetValue("inBackup", out object i) ? i : null,
                // what the card of the backup names: the archived months in it, the files left out as not complete (their
                // places in the data folder, the first 20), the copies found damaged, when every copy was last read again
                ["archives"] = sameTarget && l.TryGetValue("archives", out object ar) ? ar : null,
                ["skipped"] = Names(sameTarget ? l : null, "skipped"), ["skippedCount"] = sameTarget && l.TryGetValue("skippedCount", out object sc) ? sc : 0L,
                ["damaged"] = Names(sameTarget ? l : null, "damaged"), ["damagedCount"] = sameTarget && l.TryGetValue("damagedCount", out object dc) ? dc : 0L,
                ["checkedAt"] = sameTarget ? Text(l, "checkedAt") : null,
                ["checkWaits"] = checkAsked && !asked && !running,       // "Check the backup now" waits for the experiment that is measuring
            };
            if (s.Enabled && s.Folder.Length > 0)
            {
                DateTime? lastOk = sameTarget ? Time(l, "lastOkAt") : null;
                DateTime? lastAt = sameTarget ? Time(l, "lastAt") : null;
                DateTime next = lastOk.HasValue ? lastOk.Value + s.Interval : DateTime.Now;
                if (lastAt.HasValue && status["ok"] is bool b && !b) next = lastAt.Value + RetryAfter;
                if (Ahead(lastAt, DateTime.Now)) next = DateTime.Now;      // (the clock was set back: due at once)
                if (s.AfterRun && runEndedUtc.HasValue) next = new[] { next, (runEndedUtc.Value + AfterRunEnd).ToLocalTime() }.Min();
                status["nextAt"] = Clock.Iso(next < DateTime.Now ? DateTime.Now : next);
            }
            lock (zipGate) status["zip"] = new Dictionary<string, object>(zip);
            return status;
        }

        /// <summary>The files a list of the status names ("&lt;place&gt;: &lt;why&gt;" or "&lt;place&gt;"): their places alone.</summary>
        static List<object> Names(Dictionary<string, object> state, string name)
        {
            var names = new List<object>();
            if (state != null && state.TryGetValue(name, out object v) && v is List<object> list)
                foreach (string item in list.OfType<string>())
                {
                    int colon = item.IndexOf(": ", StringComparison.Ordinal);
                    names.Add(colon > 0 ? item.Substring(0, colon) : item);
                }
            return names;
        }

        // ---- "Back up now into a zip" (POST /api/backup/zip {folder}): the experiments, the archived months, the layouts
        //      and the settings in one zip file in a folder the user chooses; every entry read back with the SHA-256 of its file

        readonly object zipGate = new object();
        Dictionary<string, object> zip = new Dictionary<string, object> { ["state"] = "idle" };
        Thread zipThread;

        /// <summary>POST /api/backup/zip: starts it ({"state": "running"}); its progress is /api/state "backup"."zip":
        /// {"state": idle|running|done|failed, "done", "total", "file", "message", "messageZh"}.</summary>
        public Dictionary<string, object> StartZip(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ApiError(400, "choose the folder for the zip", "\u8bf7\u9009\u62e9\u653e zip \u7684\u6587\u4ef6\u5939");
            var (en, zh) = BackupJob.FolderProblem(folder.Trim(), layout.Root);
            if (en != null) throw new ApiError(400, en, zh);
            lock (zipGate)
            {
                if (zip["state"] as string == "running") throw new ApiError(409, "a zip is being made already", "\u6b63\u5728\u6253\u5305");
                zip = new Dictionary<string, object> { ["state"] = "running", ["done"] = 0L, ["total"] = 0L, ["file"] = null, ["message"] = "", ["messageZh"] = "" };
                string target = folder.Trim();
                zipThread = new Thread(() => MakeZip(target)) { IsBackground = true, Name = "backup-zip", Priority = ThreadPriority.BelowNormal };
                zipThread.Start();
                return new Dictionary<string, object>(zip);
            }
        }

        /// <summary>For the tests: until the zip is made.</summary>
        public bool WaitZip(TimeSpan time) => zipThread == null || zipThread.Join(time);

        void MakeZip(string folder)
        {
            string part = null;
            try
            {
                Directory.CreateDirectory(folder);
                var sources = new List<(string Name, string Path)>();
                foreach (string file in Directory.Exists(layout.Experiments) ? Directory.GetFiles(layout.Experiments, "*" + PkFile.Extension, SearchOption.AllDirectories) : new string[0])
                    sources.Add(("Experiments/" + file.Substring(layout.Experiments.TrimEnd('\\').Length + 1).Replace('\\', '/'), file));
                if (File.Exists(layout.Settings)) sources.Add(("System/settings.json", layout.Settings));
                if (Directory.Exists(layout.Layouts))
                    foreach (string file in Directory.GetFiles(layout.Layouts, "*.json")) sources.Add(("System/layouts/" + Path.GetFileName(file), file));
                // the months the program archived (their zips: the only place of their workbooks), and the list of them
                foreach (string file in ExperimentArchive.Zips(layout)) sources.Add((BackupJob.ArchivePrefix + Path.GetFileName(file), file));
                string archived = Path.Combine(layout.SystemDir, ExperimentArchive.IndexName);
                if (File.Exists(archived)) sources.Add(("System/" + ExperimentArchive.IndexName, archived));
                lock (zipGate) zip["total"] = (long)sources.Count;
                string name = InstallShared.DisplayName(appName) + " backup " + DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
                string path = Path.Combine(folder, name + ".zip");
                for (int n = 2; File.Exists(path) && n < 100; n++) path = Path.Combine(folder, name + " (" + n + ").zip");
                part = path + ".part";
                var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
                var skipped = new List<string>();
                using (var stream = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough))
                using (var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create))
                {
                    long done = 0;
                    foreach (var (entryName, file) in sources)
                    {
                        if (entryName.StartsWith(BackupJob.ArchivePrefix, StringComparison.Ordinal))
                        {
                            // (an archived month's zip can be large: copied as a stream, its checksum made on the way; it is
                            // packed already. One that cannot be opened is left out and named; one that fails half way
                            // fails the whole zip: no entry is left half written.)
                            FileStream input;
                            try { input = new FileStream(LongPath.Extended(file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16); }
                            catch (Exception) { skipped.Add(entryName); continue; }
                            using (input)
                            using (var output = archive.CreateEntry(entryName, System.IO.Compression.CompressionLevel.NoCompression).Open())
                            using (var sha = System.Security.Cryptography.SHA256.Create())
                            {
                                var buffer = new byte[1 << 16];
                                int n;
                                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                                {
                                    sha.TransformBlock(buffer, 0, n, null, 0);
                                    output.Write(buffer, 0, n);
                                }
                                sha.TransformFinalBlock(new byte[0], 0, 0);
                                hashes[entryName] = BitConverter.ToString(sha.Hash);
                            }
                            lock (zipGate) zip["done"] = ++done;
                            continue;
                        }
                        byte[] bytes;
                        try { bytes = SafeFile.ReadAll(file); }
                        catch (Exception) { skipped.Add(entryName); continue; }
                        // (an experiment file that is not complete - half written, damaged - is not put in)
                        if (entryName.StartsWith("Experiments/", StringComparison.Ordinal))
                            try { PkFile.Validate(bytes); } catch (Exception) { skipped.Add(entryName); continue; }
                        var entry = archive.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);
                        using (var output = entry.Open()) output.Write(bytes, 0, bytes.Length);
                        using (var sha = System.Security.Cryptography.SHA256.Create()) hashes[entryName] = BitConverter.ToString(sha.ComputeHash(bytes));
                        lock (zipGate) zip["done"] = ++done;
                    }
                    var readme = archive.CreateEntry("README.txt");
                    using (var writer = new StreamWriter(readme.Open(), new UTF8Encoding(true)))
                        writer.Write(("A backup of " + InstallShared.DisplayName(appName) + " (" + Clock.Now() + "): the experiment files (Experiments), the archived months (Experiments/Archive), the settings and the plate layouts (System).\n" +
                                      "To restore an experiment, copy its .pkd back into the program's Experiments folder; an archived month: unpack its zip into Experiments/<year-month>.\n" +
                                      "\u8fd9\u662f\u4e00\u4efd\u5907\u4efd\uff1a\u5b9e\u9a8c\u6587\u4ef6\uff08Experiments\uff09\u3001\u5f52\u6863\u7684\u6708\u4efd\uff08Experiments/Archive\uff09\u3001\u8bbe\u7f6e\u548c\u5e03\u5c40\uff08System\uff09\u3002\u8981\u6062\u590d\u4e00\u4e2a\u5b9e\u9a8c\uff0c\u628a\u5b83\u7684 .pkd \u590d\u5236\u56de\u7a0b\u5e8f\u7684 Experiments \u6587\u4ef6\u5939\uff1b\u5f52\u6863\u7684\u6708\u4efd\uff1a\u628a\u5b83\u7684 zip \u89e3\u538b\u5230 Experiments/<\u5e74-\u6708>\u3002\n" +
                                      (skipped.Count > 0 ? "\nnot in it (not complete or not readable): " + string.Join(", ", skipped) + "\n" : "")).Replace("\n", "\r\n"));
                }
                // read back: every entry with the SHA-256 of its file
                using (var check = System.IO.Compression.ZipFile.OpenRead(part))
                    foreach (var entry in check.Entries)
                    {
                        if (!hashes.TryGetValue(entry.FullName, out string wanted)) continue;
                        using (var input = entry.Open())
                        using (var sha = System.Security.Cryptography.SHA256.Create())
                            if (BitConverter.ToString(sha.ComputeHash(input)) != wanted) throw new IOException("the zip's copy of " + entry.FullName + " is not the same as the file");
                    }
                File.Move(part, path);
                part = null;
                Log.Info("a backup zip was made: " + path + " (" + hashes.Count + " files" + (skipped.Count > 0 ? ", " + skipped.Count + " not complete" : "") + ")");
                lock (zipGate)
                {
                    zip["state"] = "done";
                    zip["file"] = path;
                    zip["message"] = hashes.Count + " files in " + Path.GetFileName(path) + (skipped.Count > 0 ? "; " + skipped.Count + " not complete, not in it" : "");
                    zip["messageZh"] = "\u5df2\u6253\u5305 " + hashes.Count + " \u4e2a\u6587\u4ef6\u5230 " + Path.GetFileName(path) + (skipped.Count > 0 ? "\uff1b" + skipped.Count + " \u4e2a\u4e0d\u5b8c\u6574\u7684\u6ca1\u6709\u653e\u8fdb\u53bb" : "");
                }
            }
            catch (Exception error)
            {
                if (part != null) try { File.Delete(part); } catch (Exception) { }
                Log.Warning("the backup zip could not be made (" + error.Message + ")");
                lock (zipGate)
                {
                    zip["state"] = "failed";
                    zip["message"] = "The zip could not be made: " + error.Message;
                    zip["messageZh"] = "\u6ca1\u80fd\u6253\u5305\uff1a" + error.Message;
                }
            }
        }

        string SafeTarget(string folder)
        {
            try { return BackupJob.TargetOf(folder, Session.Machine(), appName); }
            catch (Exception) { return null; }
        }

        /// <summary>GET /api/backup/list.</summary>
        public Dictionary<string, object> List(Func<string, bool> here)
        {
            var s = Settings();
            if (s.Folder.Length == 0) throw new ApiError(409, "no backup folder is chosen", "\u8fd8\u6ca1\u6709\u9009\u5907\u4efd\u6587\u4ef6\u5939");
            string target = SafeTarget(s.Folder) ?? throw new ApiError(400, "not a path: " + s.Folder);
            if (!Directory.Exists(target))
                throw new ApiError(404, "there is no backup in " + s.Folder + " (yet), or the folder cannot be reached",
                                   s.Folder + " \u91cc\u8fd8\u6ca1\u6709\u5907\u4efd\uff0c\u6216\u8005\u8fde\u4e0d\u4e0a\u8fd9\u4e2a\u6587\u4ef6\u5939");
            return new Dictionary<string, object> { ["target"] = target, ["items"] = BackupJob.List(target, here) };
        }

        /// <summary>The backup folder that is set, as a place to read from (ApiError when there is none, or no backup yet).</summary>
        string ReadableTarget()
        {
            var s = Settings();
            if (s.Folder.Length == 0) throw new ApiError(409, "no backup folder is chosen", "\u8fd8\u6ca1\u6709\u9009\u5907\u4efd\u6587\u4ef6\u5939");
            string target = SafeTarget(s.Folder) ?? throw new ApiError(400, "not a path: " + s.Folder);
            if (!Directory.Exists(target))
                throw new ApiError(404, "there is no backup in " + s.Folder + " (yet), or the folder cannot be reached",
                                   s.Folder + " \u91cc\u8fd8\u6ca1\u6709\u5907\u4efd\uff0c\u6216\u8005\u8fde\u4e0d\u4e0a\u8fd9\u4e2a\u6587\u4ef6\u5939");
            return target;
        }

        /// <summary>GET /api/backup/preview: what the backup holds, before anything is restored - the experiments ("here":
        /// the data folder has it, it is never replaced), the plate layouts ("here": one of that id is in the library,
        /// "same": with the same content) and whether the settings are there (GET /api/backup/settings gives them, for the
        /// import's list of changes).</summary>
        public Dictionary<string, object> Preview(Func<string, bool> here, LayoutStore layouts)
        {
            string target = ReadableTarget();
            var items = BackupJob.List(target, here);
            var layoutItems = new List<object>();
            string folder = Path.Combine(target, InstallShared.SystemFolder, "layouts");
            try
            {
                if (Directory.Exists(folder))
                    foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        string id = Path.GetFileNameWithoutExtension(path);
                        var saved = ReadLayout(path);
                        if (saved == null || !LayoutStore.IsId(id)) continue;
                        var mine = layouts?.Get(id);
                        layoutItems.Add(new Dictionary<string, object>
                        {
                            ["id"] = id, ["name"] = saved.TryGetValue("name", out object n) ? n : id, ["here"] = mine != null,
                            ["same"] = mine != null && SameLayout(mine, saved),
                        });
                    }
            }
            catch (Exception error) { Log.Warning("the layouts of the backup could not be listed (" + error.Message + ")"); }
            return new Dictionary<string, object>
            {
                ["target"] = target, ["experiments"] = items, ["layouts"] = layoutItems,
                ["settings"] = File.Exists(Path.Combine(target, InstallShared.SystemFolder, "settings.json")),
                ["conflicts"] = (long)(items.OfType<Dictionary<string, object>>().Count(i => i["here"] is bool h && h) + layoutItems.OfType<Dictionary<string, object>>().Count(l => (bool)l["here"] && !(bool)l["same"])),
            };
        }

        static Dictionary<string, object> ReadLayout(string path)
        {
            try { return LayoutStore.Normalize(Json.Parse(new UTF8Encoding(false, true).GetString(SafeFile.ReadAll(path))) as Dictionary<string, object>, false); }
            catch (Exception) { return null; }
        }

        static bool SameLayout(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            Dictionary<string, object> Plain(Dictionary<string, object> l) => l.Where(e => e.Key != "id" && e.Key != "updatedAt").ToDictionary(e => e.Key, e => e.Value);
            return Json.Serialize(Plain(a)) == Json.Serialize(Plain(LayoutStore.Normalize(b, false)));
        }

        /// <summary>GET /api/backup/settings: the settings in the backup (for POST /api/settings/import?preview=1).</summary>
        public Dictionary<string, object> SettingsInBackup()
        {
            string file = Path.Combine(ReadableTarget(), InstallShared.SystemFolder, "settings.json");
            if (!File.Exists(file)) throw new ApiError(404, "the backup holds no settings", "\u5907\u4efd\u91cc\u6ca1\u6709\u8bbe\u7f6e");
            try { return Json.Parse(new UTF8Encoding(false, true).GetString(SafeFile.ReadAll(file))) as Dictionary<string, object> ?? throw new FormatException("not an object"); }
            catch (Exception error) when (!(error is ApiError))
            {
                throw new ApiError(409, "the settings in the backup cannot be read (" + error.Message + ")", "\u5907\u4efd\u91cc\u7684\u8bbe\u7f6e\u8bfb\u4e0d\u51fa\u6765");
            }
        }

        /// <summary>POST /api/backup/restore {"files": [...], "layouts": [ids], "layoutConflict": "skip" | "copy" |
        /// "replace"}: what the user ticked of the preview. An experiment the data folder has is never replaced (skipped,
        /// said why); a layout whose id is in the library is skipped, kept as a copy beside it ("<name> (backup)"), or -
        /// only when the user chose so - replaces it (the one before stays as layouts\<id>.json.bak). Answers
        /// {"restored": [files], "layouts": [{"id", "as"}], "skipped": [{"item", "reason", "reasonZh"}]}.</summary>
        public Dictionary<string, object> RestoreMany(Dictionary<string, object> body, Func<string, bool> here, LayoutStore layouts)
        {
            string target = ReadableTarget();
            var files = body.TryGetValue("files", out object f) && f is List<object> fl ? fl.OfType<string>().Distinct().ToList() : new List<string>();
            var ids = body.TryGetValue("layouts", out object l) && l is List<object> ll ? ll.OfType<string>().Distinct().ToList() : new List<string>();
            string conflict = body.TryGetValue("layoutConflict", out object c) ? c as string ?? "skip" : "skip";
            if (conflict != "skip" && conflict != "copy" && conflict != "replace")
                throw new ApiError(400, "layoutConflict must be skip, copy or replace");
            var restored = new List<object>();
            var restoredLayouts = new List<object>();
            var skipped = new List<object>();
            void Skip(string item, string en, string zh) => skipped.Add(new Dictionary<string, object> { ["item"] = item, ["reason"] = en, ["reasonZh"] = zh });
            foreach (string file in files)
            {
                try { restored.Add(BackupJob.Restore(target, file, layout.Experiments, here)); }
                catch (ApiError error) { Skip(file, error.Message, error.MessageZh ?? error.Message); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    Skip(file, "it could not be written (" + error.Message + ")", "\u6ca1\u80fd\u5199\u5165\uff08" + error.Message + "\uff09");
                }
            }
            foreach (string id in ids)
            {
                string path = Path.Combine(target, InstallShared.SystemFolder, "layouts", id + ".json");
                var saved = LayoutStore.IsId(id) && File.Exists(path) ? ReadLayout(path) : null;
                if (saved == null) { Skip("layout " + id, "the backup has no such layout", "\u5907\u4efd\u91cc\u6ca1\u6709\u8fd9\u4e2a\u5e03\u5c40"); continue; }
                var mine = layouts.Get(id);
                if (mine != null && SameLayout(mine, saved)) { Skip("layout " + id, "the same layout is in the library", "\u5e03\u5c40\u5e93\u91cc\u5df2\u6709\u4e00\u6837\u7684\u5e03\u5c40"); continue; }
                if (mine != null && conflict == "skip")
                {
                    Skip("layout " + id, "a layout of that id is in the library (kept as it is)", "\u5e03\u5c40\u5e93\u91cc\u5df2\u6709\u540c\u4e00\u4e2a\u5e03\u5c40\uff08\u4fdd\u7559\u539f\u6837\uff09");
                    continue;
                }
                var copy = new Dictionary<string, object>(saved);
                if (mine != null && conflict == "copy")
                {
                    copy["id"] = "";
                    copy["name"] = (saved["name"] as string ?? id) + Runtime.Say("\uff08\u5907\u4efd\uff09", " (backup)");
                }
                else copy["id"] = id;
                string savedAs = layouts.Save(copy);
                Log.Info("the layout " + id + " was restored from the backup" + (savedAs != id ? " as " + savedAs : mine != null ? " (it replaced the one in the library)" : ""));
                restoredLayouts.Add(new Dictionary<string, object> { ["id"] = id, ["as"] = savedAs });
            }
            Log.Info("restored from the backup: " + restored.Count + " experiment(s), " + restoredLayouts.Count + " layout(s); " + skipped.Count + " skipped");
            return new Dictionary<string, object> { ["restored"] = restored, ["layouts"] = restoredLayouts, ["skipped"] = skipped };
        }

        /// <summary>POST /api/backup/restore?file=.</summary>
        public Dictionary<string, object> Restore(string file, Func<string, bool> here)
        {
            var s = Settings();
            if (s.Folder.Length == 0) throw new ApiError(409, "no backup folder is chosen", "\u8fd8\u6ca1\u6709\u9009\u5907\u4efd\u6587\u4ef6\u5939");
            string target = SafeTarget(s.Folder) ?? throw new ApiError(400, "not a path: " + s.Folder);
            try { return new Dictionary<string, object> { ["file"] = BackupJob.Restore(target, file, layout.Experiments, here) }; }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                throw new ApiError(500, "the experiment could not be restored (" + error.Message + ")", "\u5b9e\u9a8c\u6ca1\u80fd\u6062\u590d\uff08" + error.Message + "\uff09");
            }
        }

        /// <summary>The check of the PC (GET /api/health "checks").</summary>
        public IEnumerable<Dictionary<string, object>> Checks()
        {
            var status = Status();
            if (!(status["enabled"] is bool on) || !on)
            {
                yield return Health.Check("backup", false, "The automatic backup is off: the experiments are only on this PC's disk.",
                                          "\u81ea\u52a8\u5907\u4efd\u6ca1\u6709\u6253\u5f00\uff1a\u5b9e\u9a8c\u53ea\u5728\u8fd9\u53f0\u7535\u8111\u7684\u786c\u76d8\u4e0a\u3002");
                yield break;
            }
            string lastOk = status["lastOkAt"] as string;
            bool good = status["ok"] is bool ok && ok;
            if (good)
                yield return Health.Check("backup", true, "The last backup " + Shown(lastOk) + " is good.",
                                          "\u4e0a\u6b21\u5907\u4efd " + Shown(lastOk) + " \u6b63\u5e38\u3002");
            else if (status["lastAt"] == null)
                yield return Health.Check("backup", true, "The automatic backup is on; the first backup comes within a few minutes.",
                                          "\u81ea\u52a8\u5907\u4efd\u5df2\u6253\u5f00\uff0c\u51e0\u5206\u949f\u5185\u505a\u7b2c\u4e00\u6b21\u5907\u4efd\u3002");
            else
                yield return Health.Check("backup", false, "The last backup failed: " + status["message"],
                                          "\u4e0a\u6b21\u5907\u4efd\u5931\u8d25\uff1a" + status["messageZh"]);
            if (status["sameDisk"] is bool same && same)
                yield return Health.Check("backup-disk", false, "The backup folder is on the same disk as the data: a disk that fails takes both.",
                                          "\u5907\u4efd\u6587\u4ef6\u5939\u548c\u6570\u636e\u5728\u540c\u4e00\u5757\u76d8\u4e0a\uff1a\u76d8\u574f\u4e86\u4e24\u4efd\u4e00\u8d77\u6ca1\u3002");
        }
    }
}
