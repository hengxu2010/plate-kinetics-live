// What the tray tells, and how (the settings' notify section, SettingsSections.cs):
//   - every event of the runs and every problem that matters belongs to a kind: "started", "completed", "error" (stopped
//     early, interrupted, stuck, could not be saved, the backup failed, the service does not answer), "disconnected" (an
//     instrument that cannot be read), "diskLow" (the data folder's disk almost full or full), "updateAvailable";
//   - per kind the settings say: a Windows notification (system) and a sound; the shell shows its own (inApp);
//   - in the quiet hours nothing pops up and nothing sounds - the event is only kept (the window's list has it); errors may
//     be let through ("errorsAnyway");
//   - the same thing is told once in 10 minutes at most (the same kind, instrument and run, or the same problem).
// A notification has a button: "Open experiment" (a run's) or "Open window"; clicking it - or the notification, also later
// in Windows' notification centre - starts "<exe> --activate <scheme>:open?run=...|instrument=...|view=...", which the
// running window gets as a view to show ("experiment:<runId>", "instrument:<key>", "overview"). The scheme is the
// program's own (registered for the user by the tray: Toast.cs), and only these few, checked values are taken from it.
// The sound is Windows' own, played at the settings' volume.
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace SAAControl
{
    /// <summary>Whether, and how, one thing is told.</summary>
    public sealed class NotifyDecision
    {
        public bool System, Sound;
        /// <summary>Held back by the quiet hours (only kept).</summary>
        public bool Quiet;
        /// <summary>Told less than 10 minutes ago (not again).</summary>
        public bool Repeat;
        public bool Anything => System || Sound;
    }

    public sealed class NotifyRules
    {
        public static TimeSpan RepeatAfter = TimeSpan.FromMinutes(10);

        /// <summary>Windows asks for quiet now (Do not disturb / Focus, a presentation): no sound, but for errors. Tests
        /// replace it.</summary>
        public static Func<bool> SystemQuiet = SystemLook.Quiet;
        readonly Dictionary<string, DateTime> told = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        /// <summary>The kind of notification of an event of the runs (Problems.Event's kind); null: none.</summary>
        public static string KindOfEvent(string eventKind)
        {
            switch (eventKind)
            {
                case "started": return "started";
                case "completed": return "completed";
                case "stopped": case "interrupted": case "stuck": case "save-failed": return "error";
                default: return null;
            }
        }

        /// <summary>The kind of notification of a problem of /api/state (its code); null: a problem that is only shown.</summary>
        public static string KindOfProblem(string code)
        {
            switch (code)
            {
                case "unreadable": return "disconnected";
                case "disk-low": case "disk-critical": return "diskLow";
                case "backup-failed": case "storage-failed": case "recorder-stuck": return "error";
                default: return null;
            }
        }

        /// <summary>How a notification of a kind is told now. settings: GET /api/settings (null: not known yet - then as the
        /// defaults say). sameKey: what makes it the same thing (told once in RepeatAfter). Telling it is remembered.</summary>
        public NotifyDecision Decide(string kind, string sameKey, Dictionary<string, object> settings, DateTime now)
        {
            var decision = new NotifyDecision();
            if (kind == null) return decision;
            NotifyChoice choice = SettingsStore.NotifyOf(settings, kind);
            decision.System = choice.System;
            decision.Sound = choice.Sound && SettingsStore.VolumeOf(settings) > 0;
            if (!decision.Anything) return decision;
            var quiet = SettingsStore.QuietOf(settings);
            if (quiet.Enabled && SettingsStore.InQuietHours(now.TimeOfDay, quiet.From, quiet.To) && !(kind == "error" && quiet.ErrorsAnyway))
            {
                decision.Quiet = true;
                decision.System = decision.Sound = false;
                return decision;
            }
            // Windows' own quiet (Do not disturb): Windows keeps the notification in its centre silently; no sound of ours
            bool windowsQuiet = false;
            try { windowsQuiet = SystemQuiet?.Invoke() == true; } catch (Exception) { }
            if (windowsQuiet && kind != "error") decision.Sound = false;
            string key = kind + "|" + (sameKey ?? "");
            lock (told)
            {
                foreach (string old in told.Where(t => now - t.Value >= RepeatAfter).Select(t => t.Key).ToList()) told.Remove(old);
                if (told.ContainsKey(key))
                {
                    decision.Repeat = true;
                    decision.System = decision.Sound = false;
                    return decision;
                }
                told[key] = now;
            }
            return decision;
        }
    }

    /// <summary>The address a notification's button opens, and what the program takes from it.</summary>
    public static class Activation
    {
        public const string Option = "--activate";
        static readonly Regex RunId = new Regex(@"^[A-Za-z0-9_.-]{1,80}-\d{8}-\d{6}$", RegexOptions.CultureInvariant);
        static readonly Regex Key = new Regex(@"^[A-Za-z0-9_. -]{1,64}$", RegexOptions.CultureInvariant);

        /// <summary>The program's own address scheme ("platekineticslive-cfx").</summary>
        public static string Scheme(string appName) => InstallShared.AddressScheme(appName);

        /// <summary>"&lt;scheme&gt;:open?run=&lt;runId&gt;" (a run), "?instrument=&lt;key&gt;", else "?view=overview".</summary>
        public static string Address(string appName, string runId, string instrument)
        {
            string query = !string.IsNullOrEmpty(runId) && RunId.IsMatch(runId) ? "run=" + Uri.EscapeDataString(runId)
                         : !string.IsNullOrEmpty(instrument) && Key.IsMatch(instrument) ? "instrument=" + Uri.EscapeDataString(instrument)
                         : "view=overview";
            return Scheme(appName) + ":open?" + query;
        }

        /// <summary>The view an address asks for ("experiment:&lt;runId&gt;", "instrument:&lt;key&gt;", "overview"); null for an
        /// address that is not the program's, or anything else (nothing of it is used then).</summary>
        public static string ViewOf(string appName, string address)
        {
            if (string.IsNullOrEmpty(address) || address.Length > 300) return null;
            string prefix = Scheme(appName) + ":open?";
            if (!address.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
            string query = address.Substring(prefix.Length);
            int eq = query.IndexOf('=');
            if (eq <= 0 || query.IndexOf('&') >= 0) return null;
            string name = query.Substring(0, eq), value;
            try { value = Uri.UnescapeDataString(query.Substring(eq + 1)); }
            catch (Exception) { return null; }
            switch (name)
            {
                case "run": return RunId.IsMatch(value) ? "experiment:" + value : null;
                case "instrument": return Key.IsMatch(value) ? "instrument:" + value : null;
                case "view": return value == "overview" ? "overview" : null;
                default: return null;
            }
        }

        /// <summary>Whether a view a window may be asked to show is one of these (as --view and --activate give them).</summary>
        public static bool IsView(string view)
        {
            if (string.IsNullOrEmpty(view)) return false;
            if (view.StartsWith("experiment:", StringComparison.Ordinal)) return RunId.IsMatch(view.Substring(11));
            if (view.StartsWith("instrument:", StringComparison.Ordinal)) return Key.IsMatch(view.Substring(11));
            return view == "overview" || view == "settings" || view == "about" || view == "update" || view == "help";
        }
    }

    /// <summary>The text of a Windows notification (the toast's XML).</summary>
    public static class ToastXml
    {
        static string X(string text) => SecurityElement.Escape(text ?? "") ?? "";

        /// <summary>A toast with a title, a text, one button (its words) that opens the address, and no sound of its own
        /// (the tray plays the sound at the settings' volume).</summary>
        public static string Build(string title, string text, string button, string address)
        {
            var xml = new StringBuilder();
            xml.Append("<toast activationType=\"protocol\" launch=\"").Append(X(address)).Append("\">");
            xml.Append("<visual><binding template=\"ToastGeneric\">");
            xml.Append("<text>").Append(X(Clip(title, 120))).Append("</text>");
            if (!string.IsNullOrEmpty(text)) xml.Append("<text>").Append(X(Clip(text, 400))).Append("</text>");
            xml.Append("</binding></visual>");
            if (!string.IsNullOrEmpty(button))
                xml.Append("<actions><action content=\"").Append(X(Clip(button, 40))).Append("\" activationType=\"protocol\" arguments=\"")
                   .Append(X(address)).Append("\"/></actions>");
            xml.Append("<audio silent=\"true\"/>");
            xml.Append("</toast>");
            return xml.ToString();
        }

        static string Clip(string text, int length) => text == null || text.Length <= length ? text : text.Substring(0, length - 1) + "\u2026";
    }

    /// <summary>Windows' notification sounds at a volume: the .wav of Windows' Media folder with its samples scaled (16-bit
    /// PCM; anything else is played as it is).</summary>
    public static class NotifySound
    {
        public static string File(bool problem)
        {
            string media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
            string[] names = problem ? new[] { "Windows Exclamation.wav", "Windows Notify System Generic.wav" }
                                     : new[] { "Windows Notify System Generic.wav", "Windows Notify.wav", "notify.wav" };
            foreach (string name in names)
            {
                string path = Path.Combine(media, name);
                if (global::System.IO.File.Exists(path)) return path;
            }
            return null;
        }

        /// <summary>The .wav with its 16-bit PCM samples at volume percent (0-100); null when it is not such a file.</summary>
        public static byte[] Scaled(byte[] wav, int volume)
        {
            if (wav == null || wav.Length < 44 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE") return null;
            volume = Math.Max(0, Math.Min(100, volume));
            var copy = (byte[])wav.Clone();
            int at = 12;
            bool pcm16 = false;
            while (at + 8 <= copy.Length)
            {
                string id = Encoding.ASCII.GetString(copy, at, 4);
                int size = BitConverter.ToInt32(copy, at + 4);
                if (size < 0 || at + 8 + (long)size > copy.Length) size = copy.Length - at - 8;
                if (id == "fmt " && size >= 16)
                    pcm16 = BitConverter.ToInt16(copy, at + 8) == 1 && BitConverter.ToInt16(copy, at + 22) == 16;
                else if (id == "data")
                {
                    if (!pcm16) return null;
                    // loudness heard follows the square of the scale: a volume of 50 % sounds about half as loud
                    double factor = (volume / 100.0) * (volume / 100.0);
                    for (int i = at + 8; i + 1 < at + 8 + size; i += 2)
                    {
                        int sample = (int)Math.Round(BitConverter.ToInt16(copy, i) * factor);
                        short s = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sample));
                        copy[i] = (byte)(s & 0xff);
                        copy[i + 1] = (byte)((s >> 8) & 0xff);
                    }
                    return copy;
                }
                at += 8 + size + (size & 1);
            }
            return null;
        }
    }
}
