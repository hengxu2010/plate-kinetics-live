// Going back to the version before an update (desktop-app-standard 1.3, 11-3; G3.4-3). An update keeps the whole version
// it replaces (ProgramSnapshot: <program folder>\.previous-version). The new version
//   - counts its starts while it is not confirmed (.previous-version\starts.txt: "<version> <count> <first start>");
//   - confirms itself once its recorder has run for 60 seconds (.previous-version\confirmed.txt = its version);
//   - when it is started for the third time within 10 minutes without having confirmed itself (it ends with an error each
//     time: Windows starts the service again after 10, 30, 60 s), it puts the kept version back by itself and Windows'
//     next start runs that one; System\rolled-back.json says so (the version before shows it as a problem).
// And by hand: "<exe> --rollback" (as administrator; About > Go back to the version before): the service stopped, the kept
// version put back, the service started again. PKHost.rollback = {"version"} when there is a version to go back to.
// Pure ASCII source.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SAAControl
{
    public static class Rollback
    {
        public const string Option = "--rollback";
        public const int FailedStarts = 3;
        public static TimeSpan Within = TimeSpan.FromMinutes(10), ConfirmAfter = TimeSpan.FromSeconds(60);
        const string StartsName = "starts.txt", ConfirmedName = "confirmed.txt";

        static string Kept(string programDir) => ProgramSnapshot.PathOf(programDir);

        /// <summary>The version that is kept to go back to (its exe's version); null: none.</summary>
        public static string KeptVersion(string programDir, string exeName)
        {
            try
            {
                if (!ProgramSnapshot.Exists(programDir)) return null;
                string exe = Path.Combine(Kept(programDir), exeName);
                if (!File.Exists(exe)) return null;
                var info = FileVersionInfo.GetVersionInfo(exe);
                return CommandLine.ShortVersion(info.FileVersion ?? info.ProductVersion ?? "");
            }
            catch (Exception) { return null; }
        }

        /// <summary>A version that came with an update and has not confirmed itself yet.</summary>
        public static bool Unconfirmed(string programDir, string version)
        {
            if (!ProgramSnapshot.Exists(programDir)) return false;
            try
            {
                string confirmed = Path.Combine(Kept(programDir), ConfirmedName);
                return !File.Exists(confirmed) || File.ReadAllText(confirmed).Trim() != CommandLine.ShortVersion(version);
            }
            catch (Exception) { return false; }
        }

        /// <summary>One more start of an unconfirmed version; returns how many there were within 10 minutes (this one too).</summary>
        public static int CountStart(string programDir, string version, DateTime now)
        {
            string file = Path.Combine(Kept(programDir), StartsName);
            string v = CommandLine.ShortVersion(version);
            int count = 0;
            DateTime first = now;
            try
            {
                if (File.Exists(file))
                {
                    var parts = File.ReadAllText(file).Trim().Split(' ');
                    if (parts.Length == 3 && parts[0] == v && int.TryParse(parts[1], out int n)
                        && DateTime.TryParseExact(parts[2], "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime at)
                        && now - at < Within && now >= at)
                    {
                        count = n;
                        first = at;
                    }
                }
                count++;
                File.WriteAllText(file, v + " " + count + " " + first.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture));
            }
            catch (Exception) { count = Math.Max(count, 1); }
            return count;
        }

        /// <summary>The version runs well: it is not put back any more.</summary>
        public static void Confirm(string programDir, string version)
        {
            try
            {
                if (!ProgramSnapshot.Exists(programDir)) return;
                File.WriteAllText(Path.Combine(Kept(programDir), ConfirmedName), CommandLine.ShortVersion(version));
                string starts = Path.Combine(Kept(programDir), StartsName);
                if (File.Exists(starts)) File.Delete(starts);
                Log.Info("version " + CommandLine.ShortVersion(version) + " runs well after its update: it is kept (the version before stays kept for a manual going back)");
            }
            catch (Exception error) { Log.Warning("the update could not be confirmed (" + error.Message + ")"); }
        }

        /// <summary>Puts the kept version back (ProgramSnapshot.PutBack) and notes it in the data folder (System\rolled-back.json:
        /// {"from", "to", "at", "why"}). Returns how many files went back; throws when it cannot.</summary>
        public static int PutBack(string programDir, string appName, string fromVersion, string why, string systemDir)
        {
            string to = KeptVersion(programDir, appName + ".exe") ?? "";
            var manifest = InstallShared.ReadManifest(programDir, appName);
            int back = ProgramSnapshot.PutBack(programDir, appName, manifest != null ? manifest.Files : new List<string>());
            try
            {
                // the version put back is the one that runs now: its "confirmed" so that it is never put back again by itself
                File.WriteAllText(Path.Combine(Kept(programDir), ConfirmedName), to);
                if (systemDir != null)
                    File.WriteAllText(Path.Combine(systemDir, "rolled-back.json"),
                                      Json.Serialize(new Dictionary<string, object> { ["from"] = CommandLine.ShortVersion(fromVersion), ["to"] = to, ["at"] = Clock.Now(), ["why"] = why }, ensureAscii: false),
                                      new UTF8Encoding(false));
            }
            catch (Exception) { }
            Log.Warning("version " + CommandLine.ShortVersion(fromVersion) + " was replaced by the kept version " + to + " (" + why + "): " + back + " files put back");
            return back;
        }

        /// <summary>The note of a going back (System\rolled-back.json) once: as a problem the page shows; the note goes.</summary>
        public static void ShowNote(string systemDir)
        {
            try
            {
                string path = Path.Combine(systemDir, "rolled-back.json");
                if (!File.Exists(path) || !(Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is Dictionary<string, object> note)) return;
                string from = note.TryGetValue("from", out object f) ? f as string : "?", to = note.TryGetValue("to", out object t) ? t as string : "?";
                Problems.Set("rolled-back", Problems.Warning,
                             "Version " + from + " did not start properly, so the program went back to version " + to + " by itself. Recording goes on; the log says why.",
                             "\u7248\u672c " + from + " \u6ca1\u80fd\u6b63\u5e38\u542f\u52a8\uff0c\u7a0b\u5e8f\u5df2\u81ea\u52a8\u9000\u56de\u5230\u7248\u672c " + to + "\u3002\u8bb0\u5f55\u7167\u5e38\u8fdb\u884c\uff1b\u539f\u56e0\u89c1\u65e5\u5fd7\u3002",
                             dismissible: true);
                File.Delete(path);
            }
            catch (Exception) { }
        }
    }
}
