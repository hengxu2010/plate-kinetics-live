// Archiving old experiments (desktop-app-standard 4.3-4; settings data.archiveAfterDays: 0 = off, 30-3650): a month folder
// of Experiments (yyyy-MM) is packed into Experiments\Archive\yyyy-MM.zip once
//   - every file in it is older than the setting's days, and the month is not this one nor the one before;
//   - no experiment in it is measuring (each .pkd says its status);
//   - the automatic backup is on, its last good backup came after the newest file of that month, and the backup holds
//     every experiment file of it as it is now (BackupJob.NotInBackup): the experiments are in the backup before they
//     leave the folder; the month's zip is backed up too, with its workbooks;
// then every entry of the zip is read back with the SHA-256 of its file, the experiments are noted in
// System\archive.json (run id, name, start, instrument, month), and only then the month's files are removed. The
// experiment list shows them as "archived" (not as deleted by the user: GET /api/experiments "archived"), and
// POST /api/experiments/unarchive?month=yyyy-MM puts a month back (a file that is there already is kept as it is).
// At most one month is archived at a time, by the process that records, once an hour at most.
//   GET /api/archive -> {"enabled", "afterDays", "months": [{"month", "file", "count", "at"}], "held": [{"month", "reason",
//   "reasonZh"}], "lastAt"}
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SAAControl
{
    public static class ExperimentArchive
    {
        public const string FolderName = "Archive", IndexName = "archive.json";
        static readonly Regex Month = new Regex(@"^\d{4}-\d{2}$", RegexOptions.CultureInvariant);
        static readonly object Gate = new object();

        static string IndexPath(DataLayout layout) => Path.Combine(layout.SystemDir, IndexName);
        public static string ZipOf(DataLayout layout, string month) => Path.Combine(layout.Experiments, FolderName, month + ".zip");

        /// <summary>The zips of the archived months (Archive\yyyy-MM.zip), in the order of the months; none without an
        /// Archive folder. Throws IOException or UnauthorizedAccessException when the folder cannot be listed.</summary>
        public static List<string> Zips(DataLayout layout)
        {
            string folder = Path.Combine(layout.Experiments, FolderName);
            if (!Directory.Exists(folder)) return new List<string>();
            return Directory.GetFiles(folder, "*.zip")
                            .Where(p => p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && Month.IsMatch(Path.GetFileNameWithoutExtension(p)))
                            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>archive.json: {"months": {"yyyy-MM": {"file", "at", "runs": [{"runId", "name", "startedAt", "instrument", "file"}]}}}.</summary>
        public static Dictionary<string, object> ReadIndex(DataLayout layout)
        {
            try
            {
                string path = IndexPath(layout);
                if (File.Exists(path) && Json.Parse(new UTF8Encoding(false, true).GetString(SafeFile.ReadAll(path))) is Dictionary<string, object> index
                    && index.TryGetValue("months", out object m) && m is Dictionary<string, object>) return index;
            }
            catch (Exception) { }
            return new Dictionary<string, object> { ["months"] = new Dictionary<string, object>() };
        }

        static Dictionary<string, object> Months(Dictionary<string, object> index) => (Dictionary<string, object>)index["months"];

        /// <summary>The experiments that are archived: run id -> what the list shows of it.</summary>
        public static Dictionary<string, Dictionary<string, object>> Runs(DataLayout layout)
        {
            var runs = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var month in Months(ReadIndex(layout)))
                if (month.Value is Dictionary<string, object> m && m.TryGetValue("runs", out object r) && r is List<object> list)
                    foreach (var run in list.OfType<Dictionary<string, object>>())
                        if (run.TryGetValue("runId", out object id) && id is string runId)
                            runs[runId] = new Dictionary<string, object>(run) { ["month"] = month.Key };
            return runs;
        }

        /// <summary>Why a month folder is not archived now; null: it may be. backupTarget: the program's folder in the backup
        /// (BackupJob.TargetOf): a month is not archived while the backup does not hold every experiment file of it as it
        /// is now (after archiving, the backup and the month's zip are the only places of an experiment).</summary>
        public static (string En, string Zh)? Held(DataLayout layout, string month, int afterDays, DateTime now, DateTime? lastGoodBackup, bool backupOn,
                                                   string backupTarget = null)
        {
            string folder = Path.Combine(layout.Experiments, month);
            if (!Month.IsMatch(month) || !Directory.Exists(folder)) return ("not a month folder", "\u4e0d\u662f\u6708\u4efd\u6587\u4ef6\u5939");
            if (string.CompareOrdinal(month, now.AddMonths(-1).ToString("yyyy'-'MM", CultureInfo.InvariantCulture)) >= 0)
                return ("this month and the one before stay", "\u672c\u6708\u548c\u4e0a\u4e2a\u6708\u7684\u5b9e\u9a8c\u4e0d\u5f52\u6863");
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            if (files.Length == 0) return ("empty", "\u6ca1\u6709\u6587\u4ef6");
            DateTime newest = files.Max(f => File.GetLastWriteTime(f));
            if (now - newest < TimeSpan.FromDays(afterDays))
                return ("changed within the last " + afterDays + " days", "\u6700\u8fd1 " + afterDays + " \u5929\u5185\u6709\u6539\u52a8");
            foreach (string pk in files.Where(f => f.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    if (PkFile.ReadFile(pk, false).Info.TryGetValue("status", out object s) && s as string == "measuring")
                        return ("an experiment in it is measuring", "\u91cc\u9762\u6709\u5b9e\u9a8c\u6b63\u5728\u6d4b\u91cf");
                }
                catch (Exception) { return ("a file in it cannot be read", "\u91cc\u9762\u6709\u6587\u4ef6\u8bfb\u4e0d\u51fa\u6765"); }
            }
            if (!backupOn)
                return ("the automatic backup is off: experiments are archived only once they are in a backup",
                        "\u81ea\u52a8\u5907\u4efd\u6ca1\u6253\u5f00\uff1a\u5b9e\u9a8c\u8981\u5148\u5907\u4efd\u8fc7\u624d\u5f52\u6863");
            if (lastGoodBackup == null || lastGoodBackup.Value < newest)
                return ("the last good backup is older than these experiments: archived after the next backup",
                        "\u6700\u8fd1\u4e00\u6b21\u6210\u529f\u7684\u5907\u4efd\u6bd4\u8fd9\u4e9b\u5b9e\u9a8c\u65e7\uff1a\u7b49\u4e0b\u4e00\u6b21\u5907\u4efd\u4ee5\u540e\u518d\u5f52\u6863");
            if (backupTarget != null)
            {
                List<string> missing = BackupJob.NotInBackup(backupTarget, layout, month);
                if (missing.Count > 0)
                {
                    string names = string.Join(", ", missing.Take(3)) + (missing.Count > 3 ? ", ..." : "");
                    // "\u5907\u4efd\u91cc\u8fd8\u6ca1\u6709\u8fd9\u4e2a\u6708 <n> \u4e2a\u5b9e\u9a8c\u7684\u5f53\u524d\u7248\u672c\uff08<names>\uff09\uff1a\u7b49\u5907\u4efd\u4e86\u5b83\u4eec\u4ee5\u540e\u518d\u5f52\u6863"
                    return ("the backup does not hold " + (missing.Count == 1 ? "1 experiment" : missing.Count + " experiments") + " of this month as " +
                            (missing.Count == 1 ? "it is" : "they are") + " now (" + names + "): archived once the backup has " + (missing.Count == 1 ? "it" : "them"),
                            "\u5907\u4efd\u91cc\u8fd8\u6ca1\u6709\u8fd9\u4e2a\u6708 " + missing.Count + " \u4e2a\u5b9e\u9a8c\u7684\u5f53\u524d\u7248\u672c\uff08" + names +
                            "\uff09\uff1a\u7b49\u5907\u4efd\u4e86\u5b83\u4eec\u4ee5\u540e\u518d\u5f52\u6863");
                }
            }
            return null;
        }

        /// <summary>Packs a month folder (checked by Held before): the zip, each entry read back with its SHA-256, the index,
        /// then the files removed. Returns how many experiments it holds. Throws when anything is not right (then the month
        /// folder stays as it was and no zip is left).</summary>
        public static int ArchiveMonth(DataLayout layout, string month)
        {
            lock (Gate)
            {
                string folder = Path.Combine(layout.Experiments, month);
                string zip = ZipOf(layout, month), part = zip + ".part";
                if (File.Exists(zip)) throw new IOException("there is an archive of " + month + " already: it is put back first");
                Directory.CreateDirectory(Path.GetDirectoryName(zip));
                var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
                var runs = new List<object>();
                try
                {
                    using (var stream = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough))
                    using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                        foreach (string file in files)
                        {
                            string name = file.Substring(folder.Length + 1).Replace('\\', '/');
                            byte[] bytes = SafeFile.ReadAll(file);
                            var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
                            entry.LastWriteTime = File.GetLastWriteTime(file);
                            using (var output = entry.Open()) output.Write(bytes, 0, bytes.Length);
                            hashes[name] = Sha(bytes);
                            if (name.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase))
                            {
                                var info = PkFile.ReadFile(file, false).Info;
                                string Text(string key) => info.TryGetValue(key, out object v) ? v as string : null;
                                string instrument = info.TryGetValue("instrument", out object i) && i is Dictionary<string, object> d
                                                    ? ((d.TryGetValue("model", out object mo) ? mo as string : "") + " " + (d.TryGetValue("serial", out object se) ? se as string : "")).Trim() : "";
                                runs.Add(new Dictionary<string, object>
                                {
                                    ["runId"] = Text("runId"), ["name"] = Text("name") ?? Path.GetFileNameWithoutExtension(file), ["startedAt"] = Text("startedAt"),
                                    ["instrument"] = instrument, ["file"] = month + "/" + name,
                                });
                            }
                        }
                    using (var check = ZipFile.OpenRead(part))
                    {
                        if (check.Entries.Count != hashes.Count) throw new IOException("the archive does not hold every file");
                        foreach (var entry in check.Entries)
                            using (var input = entry.Open())
                            using (var memory = new MemoryStream())
                            {
                                input.CopyTo(memory);
                                if (!hashes.TryGetValue(entry.FullName, out string wanted) || Sha(memory.ToArray()) != wanted)
                                    throw new IOException("the archive's copy of " + entry.FullName + " is not the same as the file");
                            }
                    }
                    File.Move(part, zip);
                }
                catch (Exception)
                {
                    try { if (File.Exists(part)) File.Delete(part); } catch (Exception) { }
                    throw;
                }
                // noted before the files go (a power cut after this: the files are there twice, never nowhere)
                var index = ReadIndex(layout);
                Months(index)[month] = new Dictionary<string, object> { ["file"] = FolderName + "/" + month + ".zip", ["at"] = Clock.Now(), ["runs"] = runs };
                SafeFile.WriteJson(IndexPath(layout), index);
                foreach (string file in files)
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); }
                    catch (Exception error) { Log.Warning("an archived file could not be removed (" + error.Message + "): " + file); }
                }
                try { foreach (string dir in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) Directory.Delete(dir); Directory.Delete(folder); }
                catch (Exception) { }
                Log.Info("the experiments of " + month + " were archived into " + zip + " (" + runs.Count + " experiments, " + files.Count + " files, each checked)");
                return runs.Count;
            }
        }

        /// <summary>POST /api/experiments/unarchive?month=: the month's files back into Experiments (a file that is there is
        /// kept as it is), each checked; then the archive and its note go. Returns how many files came back.</summary>
        public static int Unarchive(DataLayout layout, string month) => Unarchive(layout, month, out _);

        /// <summary>As Unarchive; experiments: how many experiment files (.pkd) of them came back (what the user is told:
        /// an experiment is its .pkd and its workbook).</summary>
        public static int Unarchive(DataLayout layout, string month, out int experiments)
        {
            experiments = 0;
            if (month == null || !Month.IsMatch(month)) throw new ApiError(400, "not a month: " + month);
            lock (Gate)
            {
                string zip = ZipOf(layout, month);
                if (!File.Exists(zip)) throw new ApiError(404, "there is no archive of " + month, "\u6ca1\u6709 " + month + " \u7684\u5f52\u6863");
                string folder = Path.Combine(layout.Experiments, month);
                string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
                int back = 0;
                using (var archive = ZipFile.OpenRead(zip))
                    foreach (var entry in archive.Entries)
                    {
                        string target = Path.GetFullPath(Path.Combine(folder, entry.FullName.Replace('/', '\\')));
                        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;      // (never outside the month's folder)
                        if (File.Exists(target)) continue;
                        using (var input = entry.Open())
                        using (var memory = new MemoryStream())
                        {
                            input.CopyTo(memory);
                            byte[] bytes = memory.ToArray();
                            bool experiment = target.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase);
                            SafeFile.Write(target, bytes, experiment ? (Action<byte[]>)PkFile.Validate : null, keepBackup: false);
                            try { File.SetLastWriteTime(target, entry.LastWriteTime.DateTime); } catch (Exception) { }
                            if (experiment) experiments++;
                        }
                        back++;
                    }
                var index = ReadIndex(layout);
                Months(index).Remove(month);
                SafeFile.WriteJson(IndexPath(layout), index);
                File.Delete(zip);
                Log.Info("the archive of " + month + " was put back (" + experiments + " experiments, " + back + " files)");
                return back;
            }
        }

        static string Sha(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes));
        }
    }

    /// <summary>The archiving of the process that records: once an hour it looks whether a month is due (one at a time).</summary>
    public sealed class ArchiveRunner
    {
        public static volatile ArchiveRunner Current;
        public static TimeSpan Every = TimeSpan.FromHours(1);
        readonly DataLayout layout;
        readonly SettingsStore settings;
        readonly object gate = new object();
        List<object> held = new List<object>();
        string lastAt;
        DateTime nextLook = DateTime.MinValue;

        public ArchiveRunner(DataLayout layout, SettingsStore settings)
        {
            this.layout = layout;
            this.settings = settings;
        }

        /// <summary>One look (the backup's thread calls it every minute; it acts once an hour at most).</summary>
        public void Look(DateTime now, bool force = false)
        {
            int days = settings.ArchiveAfterDays;
            // (a next look more than an hour ahead: the PC's clock was set back - looked at now, not once the clock is there again)
            if (days <= 0 || (!force && now < nextLook && nextLook - now <= Every)) return;
            nextLook = now + Every;
            var backup = BackupSettings.From(settings.Get().TryGetValue("backup", out object b) ? b : null);
            DateTime? lastGood = null;
            string target = null;
            try
            {
                if (BackupRunner.Current?.Status() is Dictionary<string, object> status)
                {
                    if (status["lastOkAt"] is string ok) lastGood = Clock.Local(ok);
                    target = status["target"] as string;
                }
            }
            catch (Exception) { }
            var stillHeld = new List<object>();
            foreach (string folder in Directory.Exists(layout.Experiments) ? Directory.GetDirectories(layout.Experiments).OrderBy(d => d, StringComparer.Ordinal) : Enumerable.Empty<string>())
            {
                string month = Path.GetFileName(folder);
                if (!Regex.IsMatch(month, @"^\d{4}-\d{2}$")) continue;
                var why = ExperimentArchive.Held(layout, month, days, now, lastGood, backup.Enabled && backup.Folder.Length > 0, target);
                if (why != null)
                {
                    if (why.Value.En != "this month and the one before stay")
                        stillHeld.Add(new Dictionary<string, object> { ["month"] = month, ["reason"] = why.Value.En, ["reasonZh"] = why.Value.Zh });
                    continue;
                }
                try
                {
                    ExperimentArchive.ArchiveMonth(layout, month);
                    lock (gate) lastAt = Clock.Now();
                }
                catch (Exception error)
                {
                    Log.Warning("the experiments of " + month + " could not be archived (" + error.Message + "): they stay where they are");
                    stillHeld.Add(new Dictionary<string, object> { ["month"] = month, ["reason"] = error.Message, ["reasonZh"] = "\u5f52\u6863\u6ca1\u505a\u6210\uff1a" + error.Message });
                }
                break;                                  // (one month at a time)
            }
            lock (gate) held = stillHeld;
        }

        /// <summary>GET /api/archive.</summary>
        public Dictionary<string, object> Status()
        {
            var months = new List<object>();
            foreach (var m in ((Dictionary<string, object>)ExperimentArchive.ReadIndex(layout)["months"]).OrderBy(x => x.Key, StringComparer.Ordinal))
                if (m.Value is Dictionary<string, object> month)
                    months.Add(new Dictionary<string, object>
                    {
                        ["month"] = m.Key, ["file"] = month.TryGetValue("file", out object f) ? f : null, ["at"] = month.TryGetValue("at", out object a) ? a : null,
                        ["count"] = (long)(month.TryGetValue("runs", out object r) && r is List<object> list ? list.Count : 0),
                    });
            lock (gate)
                return new Dictionary<string, object>
                {
                    ["enabled"] = settings.ArchiveAfterDays > 0, ["afterDays"] = (long)settings.ArchiveAfterDays, ["months"] = months,
                    ["held"] = new List<object>(held), ["lastAt"] = lastAt,
                };
        }
    }
}
