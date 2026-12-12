// The sections of settings.json from version 2 (2026-11-30), beside the items of before (Settings.cs): what the window,
// the tray, the updater and the recorder follow. Every value has a default, so GET /api/settings always has all of them.
//
//   "version": 2                                                    (kept by the program)
//   "general": {"startView": "overview"|"last", "closeAction": "ask"|"tray"|"exit", "openWindowAtSignIn": false}
//   "notify":  {"sound", "kinds" (as before), "volume": 0-100,
//               "events": {"<kind>": {"inApp", "system", "sound"}}  kinds: started, completed, error, disconnected,
//                                                                    diskLow, updateAvailable
//               "quiet": {"enabled", "from": "HH:mm", "to": "HH:mm", "errorsAnyway"}}
//   "instruments": {"<key>": {"displayName", "record": false, "readSeconds": 1-60}}   (record and readSeconds only when
//                                                                    not the default: recorded, the edition's interval)
//   "update":  {"autoCheck", "frequency": "start"|"daily"|"weekly", "channel": "stable"|"beta", "skipped": [versions],
//               "lastCheck"}                                         (lastCheck kept by the program)
//   "network": {"proxy": "system"|"none"|"manual", "proxyHost", "proxyPort", "offline"}
//   "log":     {"level": "normal"|"verbose", "verboseUntil"}         (verbose ends by itself 24 hours after it was chosen)
//   "data":    {"diskWarnGB", "diskCriticalGB", "archiveAfterDays"}
// The desktop analysis program keeps only "update", "network" and "log" (SettingsKind.Analysis).
//
// A file of an earlier version (no "version") is carried over: notify.sound and notify.kinds become notify.events. The
// old two stay and agree with the events, so a shell of before keeps working: a POST of them changes the events, a POST
// of the events changes them. Items this version does not know (a file written by a newer version) are kept in the file.
//
// Export and import (.pkset): the settings as a flat map of ids ("notify.events.error.sound": true) without paths and
// without what names the lab's instruments and people (instruments, operatorDefault, backup.folder, the proxy's address)
// unless asked for; an import first lists what it would change, then takes over only the ids the user ticked.
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SAAControl
{
    /// <summary>Whose settings: the recorder's (all sections) or the desktop analysis program's (update, network, log).</summary>
    public enum SettingsKind { Live, Analysis }

    /// <summary>How one kind of event is told: in the window, as a Windows notification, with a sound.</summary>
    public struct NotifyChoice
    {
        public bool InApp, System, Sound;
    }

    /// <summary>The network as the settings say: the proxy and the offline mode.</summary>
    public sealed class NetworkChoice
    {
        public string Proxy = "system";
        public string ProxyHost = "";
        public int ProxyPort;
        public bool Offline;
    }

    public sealed partial class SettingsStore
    {
        public const int FormatVersion = 2;
        /// <summary>What a POST adds to agree that an instrument that measures stops being recorded (not a setting).</summary>
        public const string ConfirmStop = "confirmStopRecording";
        /// <summary>The kinds of events the notifications are chosen by.</summary>
        public static readonly string[] NotifyEvents = { "started", "completed", "error", "disconnected", "diskLow", "updateAvailable" };
        /// <summary>The events of the runs (Problems.EventKinds) that are errors.</summary>
        public static readonly string[] ErrorEventKinds = { "stopped", "interrupted", "stuck", "save-failed" };
        static readonly HashSet<string> ItemByItem = new HashSet<string> { "notify", "backup", "general", "update", "network", "log", "data", "privacy" };
        public const string LiveFormat = "plate-kinetics-live-settings/2", AnalysisFormat = "plate-kinetics-analysis-settings/2";
        public const int MostSkipped = 50, MostReadSeconds = 60, MostDiskGB = 500, MostArchiveDays = 3650, FewestArchiveDays = 30;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public SettingsKind Kind { get; }

        Dictionary<string, object> unknown = new Dictionary<string, object>();     // items of a newer version's file

        static Dictionary<string, object> Choice(bool inApp, bool system, bool sound) =>
            new Dictionary<string, object> { ["inApp"] = inApp, ["system"] = system, ["sound"] = sound };

        static Dictionary<string, object> EventDefaults() => new Dictionary<string, object>
        {
            ["started"] = Choice(true, false, false),
            ["completed"] = Choice(true, true, true),
            ["error"] = Choice(true, true, true),
            ["disconnected"] = Choice(true, true, true),
            ["diskLow"] = Choice(true, true, false),
            ["updateAvailable"] = Choice(true, false, false),
        };

        /// <summary>The sections of version 2 with their defaults (for the recorder also notify's volume, events and
        /// quiet hours, put into "notify" by Defaults).</summary>
        static Dictionary<string, object> SectionDefaults(SettingsKind kind)
        {
            var sections = new Dictionary<string, object>();
            if (kind == SettingsKind.Live)
                sections["general"] = new Dictionary<string, object> { ["startView"] = "overview", ["closeAction"] = "ask", ["openWindowAtSignIn"] = false, ["language"] = "", ["titleBar"] = "system" };
            else
                sections["general"] = new Dictionary<string, object> { ["titleBar"] = "system" };
            sections["update"] = new Dictionary<string, object>
            {
                // the recorder connects nowhere by itself (its manual promises it); the analysis program checks
                ["autoCheck"] = kind == SettingsKind.Analysis, ["frequency"] = "daily", ["channel"] = "stable",
                ["skipped"] = new List<object>(), ["lastCheck"] = null,
            };
            sections["network"] = new Dictionary<string, object> { ["proxy"] = "system", ["proxyHost"] = "", ["proxyPort"] = 0L, ["offline"] = false };
            sections["log"] = new Dictionary<string, object> { ["level"] = "normal", ["verboseUntil"] = null };
            if (kind == SettingsKind.Live)
            {
                sections["data"] = new Dictionary<string, object> { ["diskWarnGB"] = 5L, ["diskCriticalGB"] = 1L, ["archiveAfterDays"] = 0L };
                // the support file keeps the experiments' names (else they are replaced by marks)
                sections["privacy"] = new Dictionary<string, object> { ["supportNames"] = false };
            }
            return sections;
        }

        // ---- reading and carrying over

        /// <summary>A file of before version 2: notify.sound and notify.kinds become notify.events (sound off: no sound for
        /// any kind; "completed" not listed: no Windows notification when a run completes; none of the errors listed: none
        /// for errors).</summary>
        static void Migrate(Dictionary<string, object> raw)
        {
            if (raw.ContainsKey("version")) return;
            if (!(raw.TryGetValue("notify", out object n) && n is Dictionary<string, object> notify) || notify.ContainsKey("events")) return;
            var events = EventDefaults();
            if (notify.TryGetValue("sound", out object s) && s is bool sound && !sound)
                foreach (var kind in events.Values.OfType<Dictionary<string, object>>()) kind["sound"] = false;
            if (notify.TryGetValue("kinds", out object k) && k is List<object> kinds)
            {
                ((Dictionary<string, object>)events["completed"])["system"] = kinds.Contains("completed");
                ((Dictionary<string, object>)events["error"])["system"] = ErrorEventKinds.Any(e => kinds.Contains(e));
            }
            notify["events"] = events;
            Log.Info("the settings of an earlier version were carried over (notifications by kind)");
        }

        /// <summary>The items of the file this version does not know (written by a newer one): kept, and written back.</summary>
        void KeepUnknown(Dictionary<string, object> raw)
        {
            var known = Defaults(Kind);
            unknown = raw.Where(item => !known.ContainsKey(item.Key) && item.Key != ConfirmStop)
                         .ToDictionary(item => item.Key, item => Copy(item.Value));
            if (Kind == SettingsKind.Analysis)
                // (an analysis program's file never takes the recorder's items)
                foreach (string live in new[] { "instruments", "notify", "keepAwake", "nextExperiment", "operatorDefault", "backup", "data", "privacy" }) unknown.Remove(live);
        }

        Dictionary<string, object> WithUnknown(Dictionary<string, object> settings)
        {
            if (unknown.Count == 0) return settings;
            var all = new Dictionary<string, object>(settings);
            foreach (var item in unknown) if (!all.ContainsKey(item.Key)) all[item.Key] = item.Value;
            return all;
        }

        // ---- merging a POST

        static void MergeDeep(Dictionary<string, object> kept, Dictionary<string, object> given)
        {
            foreach (var part in given)
            {
                if (part.Value is Dictionary<string, object> inner && kept.TryGetValue(part.Key, out object k) && k is Dictionary<string, object> keptInner)
                {
                    var copy = (Dictionary<string, object>)Copy(keptInner);
                    MergeDeep(copy, inner);
                    kept[part.Key] = copy;
                }
                else kept[part.Key] = part.Value;
            }
        }

        static readonly string[] InstrumentChoices = { "record", "readSeconds" };

        /// <summary>"instruments" posted: the map names every instrument that has a name on screen (as before: one left
        /// out loses its name); whether an instrument is recorded and how often it is looked at stay as they were unless
        /// the POST gives them.</summary>
        static void MergeInstruments(Dictionary<string, object> next, object posted)
        {
            if (!(posted is Dictionary<string, object> map)) { next["instruments"] = posted; return; }
            var kept = next.TryGetValue("instruments", out object k) ? k as Dictionary<string, object> : null;
            kept = kept ?? new Dictionary<string, object>();
            var merged = new Dictionary<string, object>();
            foreach (var entry in map)
            {
                if (!(entry.Value is Dictionary<string, object> given)) { merged[entry.Key] = entry.Value; continue; }
                var one = new Dictionary<string, object>();
                if (given.TryGetValue("displayName", out object name)) one["displayName"] = name;
                var keptOne = kept.TryGetValue(entry.Key, out object ko) ? ko as Dictionary<string, object> : null;
                foreach (string field in InstrumentChoices)
                {
                    if (given.TryGetValue(field, out object value)) one[field] = value;
                    else if (keptOne != null && keptOne.TryGetValue(field, out object keptValue)) one[field] = keptValue;
                }
                merged[entry.Key] = one;
            }
            foreach (var entry in kept)
            {
                if (merged.ContainsKey(entry.Key) || !(entry.Value is Dictionary<string, object> keptOne)) continue;
                var one = new Dictionary<string, object>();
                foreach (string field in InstrumentChoices) if (keptOne.TryGetValue(field, out object value)) one[field] = value;
                if (one.Count > 0) merged[entry.Key] = one;
            }
            next["instruments"] = merged;
        }

        /// <summary>An instrument's "record" (kept only when false) and "readSeconds" (kept only when 1-60; 0 is the
        /// edition's interval).</summary>
        static void InstrumentFields(string key, Dictionary<string, object> fields, Dictionary<string, object> one, bool strict)
        {
            var check = new Checker(strict, "instruments." + key);
            if (fields.TryGetValue("record", out object r))
            {
                if (r is bool record) { if (!record) one["record"] = false; }
                else check.Refuse("record", "must be true or false", "\u53ea\u80fd\u662f\u5f00\u6216\u5173");
            }
            if (fields.TryGetValue("readSeconds", out object s))
            {
                if (s is long seconds && seconds >= 0 && seconds <= MostReadSeconds) { if (seconds > 0) one["readSeconds"] = seconds; }
                else if (s != null) check.Refuse("readSeconds", "must be a whole number of seconds from 1 to " + MostReadSeconds + " (0: the program's own)",
                                                 "\u5fc5\u987b\u662f 1 \u5230 " + MostReadSeconds + " \u4e4b\u95f4\u7684\u6574\u6570\u79d2\uff080 \u8868\u793a\u7528\u7a0b\u5e8f\u81ea\u5df1\u7684\u95f4\u9694\uff09");
            }
        }

        /// <summary>Refuses (409) to stop recording an instrument that measures, unless the POST lists it in
        /// "confirmStopRecording" (the user was asked).</summary>
        void RefuseStopWhileMeasuring(Dictionary<string, object> next, Dictionary<string, object> posted)
        {
            if (Kind != SettingsKind.Live || Measuring == null || !posted.ContainsKey("instruments")) return;
            var confirmed = posted.TryGetValue(ConfirmStop, out object c) && c is List<object> list ? list.OfType<string>().ToList() : new List<string>();
            List<string> measuring;
            try { measuring = (Measuring() ?? Enumerable.Empty<string>()).ToList(); }
            catch (Exception) { return; }
            var stopping = measuring.Where(key => Records(current, key) && !Records(next, key) && !confirmed.Contains(key)).Distinct().ToList();
            if (stopping.Count == 0) return;
            throw new ApiError(409,
                "An instrument that is measuring would stop being recorded (" + string.Join(", ", stopping) + "): from then on this experiment is not recorded, " +
                "though the instrument goes on measuring. Ask first, then post again with \"" + ConfirmStop + "\".",
                "\u6709\u4eea\u5668\u6b63\u5728\u6d4b\u91cf\uff08" + string.Join("\u3001", stopping) + "\uff09\u3002\u5173\u6389\u5b83\u7684\u8bb0\u5f55\u4ee5\u540e\uff0c\u8fd9\u4e2a\u5b9e\u9a8c\u4ece\u73b0\u5728\u8d77\u5c31\u4e0d\u518d\u8bb0\u5f55\uff08\u4eea\u5668\u7167\u5e38\u6d4b\u91cf\uff09\u3002\u8bf7\u5148\u786e\u8ba4\u3002",
                new Dictionary<string, object> { ["measuring"] = stopping.Select(k => (object)k).ToList() });
        }

        /// <summary>What the program keeps itself: update.lastCheck stays (a POST does not set it); choosing the verbose log
        /// sets when it ends (24 hours on), choosing the normal one clears that.</summary>
        void Stamp(Dictionary<string, object> next, Dictionary<string, object> posted)
        {
            var log = Section(next, "log");
            var update = Section(next, "update");
            var keptLog = current != null ? Section(current, "log") : null;
            var keptUpdate = current != null ? Section(current, "update") : null;
            if (update != null) update["lastCheck"] = keptUpdate != null && keptUpdate.TryGetValue("lastCheck", out object lc) ? lc : null;
            if (log == null) return;
            bool choseVerbose = posted.TryGetValue("log", out object pl) && pl is Dictionary<string, object> postedLog
                                && postedLog.TryGetValue("level", out object level) && level as string == "verbose";
            if ((log["level"] as string) != "verbose") log["verboseUntil"] = null;
            else if (choseVerbose) log["verboseUntil"] = Clock.Iso(DateTime.Now + VerboseFor);
            else log["verboseUntil"] = keptLog != null && keptLog.TryGetValue("verboseUntil", out object vu) ? vu : null;
        }

        /// <summary>How long the verbose log lasts once it is chosen.</summary>
        public static TimeSpan VerboseFor = TimeSpan.FromHours(24);

        static Dictionary<string, object> Section(Dictionary<string, object> settings, string name) =>
            settings != null && settings.TryGetValue(name, out object s) ? s as Dictionary<string, object> : null;

        /// <summary>The verbose log whose 24 hours are over goes back to normal (saved; said in the log). Called in the lock.</summary>
        void ExpireVerbose()
        {
            var log = Section(current, "log");
            if (log == null || (log["level"] as string) != "verbose") return;
            DateTime? until = Clock.Local(log.TryGetValue("verboseUntil", out object u) ? u as string : null);
            if (until != null && until.Value > DateTime.Now) return;
            var next = (Dictionary<string, object>)Copy(current);
            Section(next, "log")["level"] = "normal";
            Section(next, "log")["verboseUntil"] = null;
            try { if (!readOnly) Save(next); }
            catch (Exception error) { Log.Warning("the end of the verbose log could not be saved (" + error.Message + ")"); }
            current = next;
            Log.Info("the verbose log ended (24 hours after it was chosen): the log is normal again");
            System.Threading.ThreadPool.QueueUserWorkItem(_ => RaiseChanged());
        }

        // ---- checking the sections

        /// <summary>Checks one section's values: strict (a POST) refuses a wrong value with 400 and the field's name,
        /// else (the file) the default stays.</summary>
        sealed class Checker
        {
            readonly bool strict;
            readonly string section;
            public Checker(bool strict, string section) { this.strict = strict; this.section = section; }

            public void Refuse(string field, string en, string zh)
            {
                if (!strict) return;
                string id = section + "." + field;
                throw new ApiError(400, "the setting " + id + " " + en, "\u8bbe\u7f6e\u201c" + id + "\u201d\u7684\u503c\u4e0d\u5bf9\uff1a" + zh,
                                   new Dictionary<string, object> { ["field"] = id });
            }

            public void Bool(Dictionary<string, object> given, Dictionary<string, object> into, string field)
            {
                if (!given.TryGetValue(field, out object v)) return;
                if (v is bool b) into[field] = b;
                else Refuse(field, "must be true or false", "\u53ea\u80fd\u662f\u5f00\u6216\u5173");
            }

            public void OneOf(Dictionary<string, object> given, Dictionary<string, object> into, string field, params string[] options)
            {
                if (!given.TryGetValue(field, out object v)) return;
                if (v is string s && options.Contains(s)) into[field] = s;
                else Refuse(field, "must be one of: " + string.Join(", ", options), "\u53ea\u80fd\u662f " + string.Join("\u3001", options) + " \u4e4b\u4e00");
            }

            public void Whole(Dictionary<string, object> given, Dictionary<string, object> into, string field, long min, long max)
            {
                if (!given.TryGetValue(field, out object v)) return;
                if (v is long n && n >= min && n <= max) into[field] = n;
                else Refuse(field, "must be a whole number from " + min + " to " + max,
                            "\u5fc5\u987b\u662f " + min + " \u5230 " + max + " \u4e4b\u95f4\u7684\u6574\u6570");
            }

            public void Time(Dictionary<string, object> given, Dictionary<string, object> into, string field)
            {
                if (!given.TryGetValue(field, out object v)) return;
                if (v is string s && ParseTime(s) != null) into[field] = s;
                else Refuse(field, "must be a time of day, hours and minutes (22:00)", "\u5fc5\u987b\u662f\u201c\u65f6:\u5206\u201d\u683c\u5f0f\u7684\u65f6\u95f4\uff0c\u6bd4\u5982 22:00");
            }

            public Dictionary<string, object> Given(Dictionary<string, object> raw, string name)
            {
                if (!raw.TryGetValue(name, out object v) || v == null) return null;
                if (v is Dictionary<string, object> d) return d;
                if (strict) throw new ApiError(400, name + " must be an object", "\u201c" + name + "\u201d\u5fc5\u987b\u662f\u4e00\u7ec4\u8bbe\u7f6e",
                                               new Dictionary<string, object> { ["field"] = name });
                return null;
            }
        }

        /// <summary>"HH:mm" (00:00-23:59) as a time of day; null when it is none.</summary>
        public static TimeSpan? ParseTime(string text)
        {
            var m = Regex.Match(text ?? "", @"^([01]?\d|2[0-3]):([0-5]\d)$");
            return m.Success ? new TimeSpan(int.Parse(m.Groups[1].Value, Inv), int.Parse(m.Groups[2].Value, Inv), 0) : (TimeSpan?)null;
        }

        static readonly Regex VersionPattern = new Regex(@"^v?\d{1,4}(\.\d{1,6}){1,3}(-[0-9A-Za-z.]{1,20})?$", RegexOptions.CultureInvariant);
        static readonly Regex HostPattern = new Regex(@"^[A-Za-z0-9]([A-Za-z0-9.-]{0,251}[A-Za-z0-9])?$", RegexOptions.CultureInvariant);

        /// <summary>The sections of version 2 of raw, checked, into result (which holds the defaults). For the recorder
        /// also notify's volume, events and quiet hours, and the old notify.sound and notify.kinds made to agree with them.</summary>
        void NormalizeSections(Dictionary<string, object> raw, Dictionary<string, object> posted, Dictionary<string, object> result)
        {
            bool strict = posted != null;
            if (Kind == SettingsKind.Live)
            {
                var general = (Dictionary<string, object>)result["general"];
                var check = new Checker(strict, "general");
                var given = check.Given(raw, "general");
                if (given != null)
                {
                    check.OneOf(given, general, "startView", "overview", "last");
                    check.OneOf(given, general, "closeAction", "ask", "tray", "exit");
                    check.Bool(given, general, "openWindowAtSignIn");
                    // the program's language (the tray's menu, the dialogs): "" = Windows' own
                    check.OneOf(given, general, "language", "", "zh", "en");
                    // the window's title bar: Windows' own, or the page's (TitleBar.cs); at the window's next start
                    check.OneOf(given, general, "titleBar", "system", "custom");
                }
                var privacy = (Dictionary<string, object>)result["privacy"];
                var pc = new Checker(strict, "privacy");
                var givenPrivacy = pc.Given(raw, "privacy");
                if (givenPrivacy != null) pc.Bool(givenPrivacy, privacy, "supportNames");
                NormalizeNotify(raw, posted, result);
                var data = (Dictionary<string, object>)result["data"];
                check = new Checker(strict, "data");
                given = check.Given(raw, "data");
                if (given != null)
                {
                    check.Whole(given, data, "diskWarnGB", 1, MostDiskGB);
                    check.Whole(given, data, "diskCriticalGB", 1, MostDiskGB);
                    if (given.TryGetValue("archiveAfterDays", out object a) && a is long days && days > 0 && days < FewestArchiveDays)
                        check.Refuse("archiveAfterDays", "must be 0 (off) or from " + FewestArchiveDays + " to " + MostArchiveDays + " days",
                                     "\u53ea\u80fd\u662f 0\uff08\u4e0d\u5f52\u6863\uff09\u6216 " + FewestArchiveDays + " \u5230 " + MostArchiveDays + " \u5929");
                    else check.Whole(given, data, "archiveAfterDays", 0, MostArchiveDays);
                    if ((long)data["diskCriticalGB"] >= (long)data["diskWarnGB"])
                    {
                        check.Refuse("diskCriticalGB", "must be less than the warning's " + data["diskWarnGB"] + " GB",
                                     "\u201c\u78c1\u76d8\u5feb\u6ee1\u201d\u7684\u63d0\u9192\u503c\u5fc5\u987b\u6bd4\u201c\u78c1\u76d8\u5df2\u6ee1\u201d\u7684\u5927");
                        data["diskWarnGB"] = 5L;
                        data["diskCriticalGB"] = 1L;
                    }
                }
            }

            if (Kind == SettingsKind.Analysis)
            {
                var general = (Dictionary<string, object>)result["general"];
                var g = new Checker(strict, "general");
                var givenGeneral = g.Given(raw, "general");
                if (givenGeneral != null) g.OneOf(givenGeneral, general, "titleBar", "system", "custom");
            }

            var update = (Dictionary<string, object>)result["update"];
            var u = new Checker(strict, "update");
            var givenUpdate = u.Given(raw, "update");
            if (givenUpdate != null)
            {
                u.Bool(givenUpdate, update, "autoCheck");
                u.OneOf(givenUpdate, update, "frequency", "start", "daily", "weekly");
                u.OneOf(givenUpdate, update, "channel", "stable", "beta");
                if (givenUpdate.TryGetValue("skipped", out object sk))
                {
                    if (sk is List<object> list)
                    {
                        var versions = new List<object>();
                        foreach (object item in list)
                        {
                            if (item is string v && VersionPattern.IsMatch(v.Trim())) { string t = v.Trim().TrimStart('v'); if (!versions.Contains(t)) versions.Add(t); }
                            else u.Refuse("skipped", "must list version numbers (3.23.0)", "\u53ea\u80fd\u5217\u7248\u672c\u53f7\uff08\u6bd4\u5982 3.23.0\uff09");
                        }
                        update["skipped"] = versions.Skip(Math.Max(0, versions.Count - MostSkipped)).ToList();
                    }
                    else if (sk != null) u.Refuse("skipped", "must be a list", "\u5fc5\u987b\u662f\u4e00\u4e2a\u5217\u8868");
                }
                if (givenUpdate.TryGetValue("lastCheck", out object lc) && lc is string last && Clock.Local(last) != null) update["lastCheck"] = last;
            }

            var network = (Dictionary<string, object>)result["network"];
            var n = new Checker(strict, "network");
            var givenNetwork = n.Given(raw, "network");
            if (givenNetwork != null)
            {
                n.OneOf(givenNetwork, network, "proxy", "system", "none", "manual");
                if (givenNetwork.TryGetValue("proxyHost", out object ph))
                {
                    string host = (ph as string ?? "").Trim();
                    if (host.Length == 0 || HostPattern.IsMatch(host)) network["proxyHost"] = host;
                    else n.Refuse("proxyHost", "must be a computer name or an IP address (proxy.example.org, 192.168.1.10)",
                                  "\u5fc5\u987b\u662f\u670d\u52a1\u5668\u540d\u79f0\u6216 IP \u5730\u5740\uff08\u6bd4\u5982 192.168.1.10\uff09");
                }
                n.Whole(givenNetwork, network, "proxyPort", 0, 65535);
                n.Bool(givenNetwork, network, "offline");
                if ((string)network["proxy"] == "manual" && (((string)network["proxyHost"]).Length == 0 || (long)network["proxyPort"] == 0))
                {
                    n.Refuse("proxyHost", "and the port are needed for a manual proxy", "\u8bf7\u586b\u5199\u4ee3\u7406\u670d\u52a1\u5668\u7684\u5730\u5740\u548c\u7aef\u53e3");
                    network["proxy"] = "system";
                }
            }

            var log = (Dictionary<string, object>)result["log"];
            var l = new Checker(strict, "log");
            var givenLog = l.Given(raw, "log");
            if (givenLog != null)
            {
                l.OneOf(givenLog, log, "level", "normal", "verbose");
                if (givenLog.TryGetValue("verboseUntil", out object vu) && vu is string until && Clock.Local(until) != null) log["verboseUntil"] = until;
                if ((string)log["level"] != "verbose") log["verboseUntil"] = null;
            }
        }

        /// <summary>notify's volume, events and quiet hours; then the old sound and kinds made to agree with the events.</summary>
        void NormalizeNotify(Dictionary<string, object> raw, Dictionary<string, object> posted, Dictionary<string, object> result)
        {
            bool strict = posted != null;
            var notify = (Dictionary<string, object>)result["notify"];
            var events = EventDefaults();
            var quiet = new Dictionary<string, object> { ["enabled"] = false, ["from"] = "22:00", ["to"] = "07:00", ["errorsAnyway"] = true };
            notify["volume"] = 80L;
            notify["events"] = events;
            notify["quiet"] = quiet;
            var check = new Checker(strict, "notify");
            var given = raw.TryGetValue("notify", out object g) ? g as Dictionary<string, object> : null;
            if (given == null) return;
            check.Whole(given, notify, "volume", 0, 100);
            if (given.TryGetValue("events", out object e) && e is Dictionary<string, object> givenEvents)
                foreach (var kind in givenEvents)
                {
                    if (!(events.TryGetValue(kind.Key, out object k) && k is Dictionary<string, object> into))
                    {
                        check.Refuse("events", "has no kind " + kind.Key + " (only " + string.Join(", ", NotifyEvents) + ")",
                                     "\u6ca1\u6709\u201c" + kind.Key + "\u201d\u8fd9\u79cd\u901a\u77e5");
                        continue;
                    }
                    var one = new Checker(strict, "notify.events." + kind.Key);
                    if (kind.Value is Dictionary<string, object> fields)
                        foreach (string field in new[] { "inApp", "system", "sound" }) one.Bool(fields, into, field);
                    else if (kind.Value != null) check.Refuse("events." + kind.Key, "must be an object", "\u5fc5\u987b\u662f\u4e00\u7ec4\u8bbe\u7f6e");
                }
            else if (given.TryGetValue("events", out object ev) && ev != null) check.Refuse("events", "must be an object", "\u5fc5\u987b\u662f\u4e00\u7ec4\u8bbe\u7f6e");
            if (given.TryGetValue("quiet", out object q) && q is Dictionary<string, object> givenQuiet)
            {
                var qc = new Checker(strict, "notify.quiet");
                qc.Bool(givenQuiet, quiet, "enabled");
                qc.Time(givenQuiet, quiet, "from");
                qc.Time(givenQuiet, quiet, "to");
                qc.Bool(givenQuiet, quiet, "errorsAnyway");
                if ((bool)quiet["enabled"] && ParseTime((string)quiet["from"]) == ParseTime((string)quiet["to"]))
                {
                    qc.Refuse("to", "must be another time than the start", "\u52ff\u6270\u65f6\u6bb5\u7684\u5f00\u59cb\u548c\u7ed3\u675f\u65f6\u95f4\u4e0d\u80fd\u4e00\u6837");
                    quiet["enabled"] = false;
                }
            }
            else if (given.TryGetValue("quiet", out object qq) && qq != null) check.Refuse("quiet", "must be an object", "\u5fc5\u987b\u662f\u4e00\u7ec4\u8bbe\u7f6e");

            // the old two and the events agree. A POST of the old ones (a shell of before) changes the events; anything else
            // (a POST of the events, the file) gives the old ones from the events.
            var postedNotify = posted != null && posted.TryGetValue("notify", out object pn) ? pn as Dictionary<string, object> : null;
            bool oldPosted = postedNotify != null && !postedNotify.ContainsKey("events") && (postedNotify.ContainsKey("sound") || postedNotify.ContainsKey("kinds"));
            Dictionary<string, object> Of(string kind) => (Dictionary<string, object>)events[kind];
            if (oldPosted)
            {
                if (postedNotify.ContainsKey("sound"))
                {
                    bool on = (bool)notify["sound"];
                    if (!on) foreach (string kind in NotifyEvents) Of(kind)["sound"] = false;
                    else if (NotifyEvents.All(kind => !(bool)Of(kind)["sound"]))
                        foreach (var kind in EventDefaults()) Of(kind.Key)["sound"] = ((Dictionary<string, object>)kind.Value)["sound"];
                }
                if (postedNotify.ContainsKey("kinds"))
                {
                    var kinds = (List<object>)notify["kinds"];
                    Of("completed")["system"] = kinds.Contains("completed");
                    Of("error")["system"] = ErrorEventKinds.Any(k => kinds.Contains(k));
                }
            }
            else if (strict || given.ContainsKey("events"))
            {
                notify["sound"] = NotifyEvents.Any(kind => (bool)Of(kind)["sound"]);
                var kinds = new List<object>();
                if ((bool)Of("completed")["system"]) kinds.Add("completed");
                if ((bool)Of("error")["system"]) kinds.AddRange(ErrorEventKinds);
                // (the kinds the old list had are kept in its order)
                notify["kinds"] = Problems.EventKinds.Where(k => kinds.Contains(k)).Select(k => (object)k).ToList();
            }
        }

        // ---- what the parts of the program read

        public string StartView => Text("general", "startView") ?? "overview";

        /// <summary>The window's title bar: "system" (Windows' own) or "custom" (the page's, TitleBar.cs).</summary>
        public string TitleBar => Text("general", "titleBar") == "custom" ? "custom" : "system";

        /// <summary>The program's language: "zh", "en", or "" (Windows' own).</summary>
        public string Language => Text("general", "language") ?? "";

        /// <summary>The support file keeps the experiments' names.</summary>
        public bool SupportNames => Flag("privacy", "supportNames");

        /// <summary>The language of settings as GET /api/settings gives them ("zh", "en"; null: Windows' own).</summary>
        public static string LanguageOf(Dictionary<string, object> settings) =>
            Section(settings, "general") is Dictionary<string, object> g && g.TryGetValue("language", out object l) && (l as string == "zh" || l as string == "en") ? (string)l : null;
        public string CloseAction => Text("general", "closeAction") ?? "ask";
        public bool OpenWindowAtSignIn => Flag("general", "openWindowAtSignIn");

        string Text(string section, string field)
        {
            lock (gate) return Section(current, section) is Dictionary<string, object> s && s.TryGetValue(field, out object v) ? v as string : null;
        }

        bool Flag(string section, string field)
        {
            lock (gate) return Section(current, section) is Dictionary<string, object> s && s.TryGetValue(field, out object v) && v is bool b && b;
        }

        long Number(string section, string field, long fallback)
        {
            lock (gate) return Section(current, section) is Dictionary<string, object> s && s.TryGetValue(field, out object v) && v is long n ? n : fallback;
        }

        /// <summary>How a kind of event (NotifyEvents) is told; an unknown kind: not at all.</summary>
        public NotifyChoice Notify(string kind) { lock (gate) return NotifyOf(current, kind); }

        /// <summary>How a kind of event is told by settings as GET /api/settings gives them (another process's copy: the
        /// tray's). Settings without the events (null, or an earlier version's): as the defaults, or as notify.sound and
        /// notify.kinds say.</summary>
        public static NotifyChoice NotifyOf(Dictionary<string, object> settings, string kind)
        {
            var notify = Section(settings, "notify");
            var events = notify != null && notify.TryGetValue("events", out object e) ? e as Dictionary<string, object> : null;
            if (events == null)
            {
                var carried = new Dictionary<string, object> { ["notify"] = notify != null ? Copy(notify) : new Dictionary<string, object>() };
                Migrate(carried);
                events = Section(carried, "notify")?["events"] as Dictionary<string, object> ?? EventDefaults();
            }
            if (!events.TryGetValue(kind ?? "", out object k) || !(k is Dictionary<string, object> choice)) return new NotifyChoice();
            bool F(string f) => choice.TryGetValue(f, out object v) && v is bool b && b;
            return new NotifyChoice { InApp = F("inApp"), System = F("system"), Sound = F("sound") };
        }

        /// <summary>The volume of the notifications' sound, 0-100.</summary>
        public int Volume { get { lock (gate) return VolumeOf(current); } }

        public static int VolumeOf(Dictionary<string, object> settings) =>
            Section(settings, "notify") is Dictionary<string, object> n && n.TryGetValue("volume", out object v) && v is long l && l >= 0 && l <= 100 ? (int)l : 80;

        /// <summary>The quiet hours: whether they are on, from, to (to before from: over midnight), and whether errors are
        /// told all the same.</summary>
        public (bool Enabled, TimeSpan From, TimeSpan To, bool ErrorsAnyway) Quiet { get { lock (gate) return QuietOf(current); } }

        public static (bool Enabled, TimeSpan From, TimeSpan To, bool ErrorsAnyway) QuietOf(Dictionary<string, object> settings)
        {
            var notify = Section(settings, "notify");
            var quiet = notify != null && notify.TryGetValue("quiet", out object q) ? q as Dictionary<string, object> : null;
            if (quiet == null) return (false, TimeSpan.Zero, TimeSpan.Zero, true);
            return (quiet.TryGetValue("enabled", out object e) && e is bool on && on,
                    ParseTime(quiet.TryGetValue("from", out object f) ? f as string : null) ?? TimeSpan.Zero,
                    ParseTime(quiet.TryGetValue("to", out object t) ? t as string : null) ?? TimeSpan.Zero,
                    !(quiet.TryGetValue("errorsAnyway", out object a) && a is bool any && !any));
        }

        /// <summary>Whether the window opens at sign-in, as settings of GET /api/settings say.</summary>
        public static bool OpenWindowAtSignInOf(Dictionary<string, object> settings) =>
            Section(settings, "general") is Dictionary<string, object> g && g.TryGetValue("openWindowAtSignIn", out object v) && v is bool b && b;

        /// <summary>Until when (UTC) the verbose log is on, as settings of GET /api/settings say (the tray follows it);
        /// MinValue: off or over.</summary>
        public static DateTime VerboseUntilUtcOf(Dictionary<string, object> settings)
        {
            if (!(Section(settings, "log") is Dictionary<string, object> log) || (log.TryGetValue("level", out object l) ? l as string : null) != "verbose")
                return DateTime.MinValue;
            DateTime? until = Clock.Local(log.TryGetValue("verboseUntil", out object u) ? u as string : null);
            return until != null && until.Value > DateTime.Now ? until.Value.ToUniversalTime() : DateTime.MinValue;
        }

        /// <summary>The name an instrument is shown with, as settings of GET /api/settings say; null: none.</summary>
        public static string DisplayNameOf(Dictionary<string, object> settings, string key) =>
            Section(settings, "instruments") is Dictionary<string, object> map && key != null && map.TryGetValue(key, out object v)
            && v is Dictionary<string, object> one && one.TryGetValue("displayName", out object n) ? n as string : null;

        /// <summary>Whether a time of day falls into the quiet hours [from, to) (over midnight when to is before from).</summary>
        public static bool InQuietHours(TimeSpan timeOfDay, TimeSpan from, TimeSpan to) =>
            from == to ? false : from < to ? timeOfDay >= from && timeOfDay < to : timeOfDay >= from || timeOfDay < to;

        /// <summary>Whether an instrument is recorded (the settings may turn one off).</summary>
        public bool Records(string key) { lock (gate) return Records(current, key); }

        static bool Records(Dictionary<string, object> settings, string key) =>
            !(Section(settings, "instruments") is Dictionary<string, object> map && key != null && map.TryGetValue(key, out object v)
              && v is Dictionary<string, object> one && one.TryGetValue("record", out object r) && r is bool on && !on);

        /// <summary>How often an instrument is looked at, in seconds: the settings' readSeconds, else the edition's.</summary>
        public double ReadSeconds(string key, double edition)
        {
            lock (gate)
                return Section(current, "instruments") is Dictionary<string, object> map && key != null && map.TryGetValue(key, out object v)
                       && v is Dictionary<string, object> one && one.TryGetValue("readSeconds", out object s) && s is long n && n >= 1 && n <= MostReadSeconds ? n : edition;
        }

        public bool AutoCheckUpdates => Flag("update", "autoCheck");
        public string UpdateFrequency => Text("update", "frequency") ?? "daily";
        public string UpdateChannel => Text("update", "channel") ?? "stable";
        public string LastUpdateCheck => Text("update", "lastCheck");

        public List<string> SkippedVersions
        {
            get
            {
                lock (gate)
                    return Section(current, "update") is Dictionary<string, object> u && u.TryGetValue("skipped", out object s) && s is List<object> list
                           ? list.OfType<string>().ToList() : new List<string>();
            }
        }

        public NetworkChoice Network
        {
            get
            {
                lock (gate)
                {
                    var n = Section(current, "network");
                    if (n == null) return new NetworkChoice();
                    return new NetworkChoice
                    {
                        Proxy = n.TryGetValue("proxy", out object p) ? p as string ?? "system" : "system",
                        ProxyHost = n.TryGetValue("proxyHost", out object h) ? h as string ?? "" : "",
                        ProxyPort = n.TryGetValue("proxyPort", out object port) && port is long pp ? (int)pp : 0,
                        Offline = n.TryGetValue("offline", out object o) && o is bool off && off,
                    };
                }
            }
        }

        /// <summary>The verbose log is on (and its 24 hours are not over).</summary>
        public bool VerboseLog
        {
            get
            {
                lock (gate)
                {
                    var log = Section(current, "log");
                    if (log == null || (log["level"] as string) != "verbose") return false;
                    DateTime? until = Clock.Local(log.TryGetValue("verboseUntil", out object u) ? u as string : null);
                    return until != null && until.Value > DateTime.Now;
                }
            }
        }

        /// <summary>When the verbose log ends (local time); null: it is off.</summary>
        public DateTime? VerboseUntil
        {
            get
            {
                lock (gate)
                {
                    var log = Section(current, "log");
                    if (log == null || (log["level"] as string) != "verbose") return null;
                    return Clock.Local(log.TryGetValue("verboseUntil", out object u) ? u as string : null);
                }
            }
        }

        public long DiskWarnBytes => Number("data", "diskWarnGB", 5) << 30;
        public long DiskCriticalBytes => Number("data", "diskCriticalGB", 1) << 30;
        public int ArchiveAfterDays => (int)Number("data", "archiveAfterDays", 0);

        // ---- what the program keeps itself

        /// <summary>A check for updates was made (update.lastCheck).</summary>
        public void RecordUpdateCheck(DateTime at) => Keep("update", "lastCheck", Clock.Iso(at));

        /// <summary>"Skip this version": put into update.skipped (the latest 50 are kept).</summary>
        public void SkipVersion(string version)
        {
            string v = (version ?? "").Trim().TrimStart('v');
            if (!VersionPattern.IsMatch(v)) return;
            var list = SkippedVersions;
            if (list.Contains(v)) return;
            list.Add(v);
            Update(new Dictionary<string, object> { ["update"] = new Dictionary<string, object> { ["skipped"] = list.Select(x => (object)x).ToList() } });
        }

        void Keep(string section, string field, object value)
        {
            lock (gate)
            {
                var next = (Dictionary<string, object>)Copy(current);
                var s = Section(next, section);
                if (s == null) return;
                s[field] = value;
                try { if (!readOnly) Save(next); }
                catch (Exception error) { Log.Warning("the settings could not be saved (" + error.Message + ")"); }
                current = next;
            }
        }

        /// <summary>The settings that change how the process itself works: the disk-space warnings (StorageStatus) and
        /// the verbose log (Log). Called by the program at its start and whenever the settings change.</summary>
        public void ApplyToProgram()
        {
            if (Kind == SettingsKind.Live)
            {
                StorageStatus.WarnSpace = DiskWarnBytes;
                StorageStatus.LowSpace = DiskCriticalBytes;
            }
            DateTime? until = VerboseUntil;
            Log.VerboseUntilUtc = until != null && until.Value > DateTime.Now ? until.Value.ToUniversalTime() : DateTime.MinValue;
        }

        // ---- export and import (.pkset)

        /// <summary>The ids that name the lab's instruments, people, folders and servers: exported only when asked for.</summary>
        public static bool IsPrivateId(string id) =>
            id.StartsWith("instruments.", StringComparison.Ordinal) || id == "operatorDefault" || id == "backup.folder"
            || id == "network.proxyHost" || id == "network.proxyPort";

        /// <summary>Ids that are never exported nor imported: what the program keeps itself, the plans of the next
        /// experiments, the old notification items (the events say the same).</summary>
        static bool IsKeptId(string id) =>
            id == "version" || id == "update.lastCheck" || id == "log.verboseUntil" || id.StartsWith("nextExperiment", StringComparison.Ordinal)
            || id == "notify.sound" || id == "notify.kinds";

        /// <summary>The settings as a flat map: "notify.events.error.sound" -> true (lists are values).</summary>
        public static Dictionary<string, object> Flatten(Dictionary<string, object> settings)
        {
            var flat = new Dictionary<string, object>();
            void Walk(string prefix, object value)
            {
                if (value is Dictionary<string, object> d && !(prefix.StartsWith("nextExperiment", StringComparison.Ordinal)))
                    foreach (var item in d) Walk(prefix.Length == 0 ? item.Key : prefix + "." + item.Key, item.Value);
                else if (prefix.Length > 0) flat[prefix] = Copy(value);
            }
            Walk("", settings);
            return flat;
        }

        /// <summary>The export (GET /api/settings/export): {"format", "formatVersion", "program", "version", "exportedAt",
        /// "private", "settings": {id: value}}.</summary>
        public Dictionary<string, object> Export(bool includePrivate, string program, string version)
        {
            var settings = new Dictionary<string, object>();
            foreach (var item in Flatten(Get()).OrderBy(i => i.Key, StringComparer.Ordinal))
            {
                if (IsKeptId(item.Key) || (!includePrivate && IsPrivateId(item.Key))) continue;
                settings[item.Key] = item.Value;
            }
            return new Dictionary<string, object>
            {
                ["format"] = Kind == SettingsKind.Live ? LiveFormat : AnalysisFormat, ["formatVersion"] = (long)FormatVersion,
                ["program"] = program ?? "", ["version"] = version ?? "", ["exportedAt"] = Clock.Now(), ["private"] = includePrivate,
                ["settings"] = settings,
            };
        }

        /// <summary>The ids of an export file (this version's, or the shell's of before: "plate-kinetics-live-settings/1";
        /// a bare settings object is taken as well). Throws ApiError(400) for anything else.</summary>
        static Dictionary<string, object> ImportedIds(object file)
        {
            if (file is Dictionary<string, object> f && f.TryGetValue("format", out object fm) && fm is string format)
            {
                if (!(format.StartsWith("plate-kinetics-live-settings/", StringComparison.Ordinal) || format.StartsWith("plate-kinetics-analysis-settings/", StringComparison.Ordinal))
                    || !(f.TryGetValue("settings", out object s) && s is Dictionary<string, object> ids))
                    throw new ApiError(400, "this is not a settings file of this program (" + format + ")", "\u8fd9\u4e0d\u662f\u672c\u7a0b\u5e8f\u7684\u8bbe\u7f6e\u6587\u4ef6");
                // (an export of now holds ids; a bare settings object nested in "settings" is flattened)
                return ids.Values.Any(v => v is Dictionary<string, object>) ? Flatten(ids) : ids;
            }
            if (file is Dictionary<string, object> bare && bare.Count > 0 && !bare.ContainsKey("format")) return Flatten(bare);
            throw new ApiError(400, "this is not a settings file of this program", "\u8fd9\u4e0d\u662f\u672c\u7a0b\u5e8f\u7684\u8bbe\u7f6e\u6587\u4ef6");
        }

        /// <summary>The settings a POST of these ids would make (checked as a POST is, nothing saved), and that POST.</summary>
        Dictionary<string, object> PostOf(Dictionary<string, object> ids)
        {
            var posted = new Dictionary<string, object>();
            foreach (var item in ids)
            {
                string id = item.Key;
                if (id.StartsWith("instruments.", StringComparison.Ordinal))
                {
                    // instruments.<key>.<field>: into the whole map as it is now (a POST of the map names every instrument)
                    int last = id.LastIndexOf('.');
                    if (last <= "instruments.".Length) continue;
                    string key = id.Substring("instruments.".Length, last - "instruments.".Length), field = id.Substring(last + 1);
                    if (!posted.ContainsKey("instruments"))
                        posted["instruments"] = Section(Get(), "instruments") ?? new Dictionary<string, object>();
                    var map = (Dictionary<string, object>)posted["instruments"];
                    if (!(map.TryGetValue(key, out object o) && o is Dictionary<string, object> one)) map[key] = one = new Dictionary<string, object>();
                    one[field] = Copy(item.Value);
                    continue;
                }
                string[] parts = id.Split('.');
                var at = posted;
                for (int i = 0; i < parts.Length - 1; i++)
                {
                    if (!(at.TryGetValue(parts[i], out object o) && o is Dictionary<string, object> inner)) at[parts[i]] = inner = new Dictionary<string, object>();
                    at = inner;
                }
                at[parts[parts.Length - 1]] = Copy(item.Value);
            }
            return posted;
        }

        /// <summary>What settings a POST would leave (checked as a POST is, without saving; ApiError when refused).</summary>
        Dictionary<string, object> Simulate(Dictionary<string, object> posted)
        {
            lock (gate)
            {
                var next = (Dictionary<string, object>)Copy(current);
                foreach (var item in posted)
                {
                    if (item.Key == "instruments") { MergeInstruments(next, item.Value); continue; }
                    if (ItemByItem.Contains(item.Key) && item.Value is Dictionary<string, object> parts && next.TryGetValue(item.Key, out object k) && k is Dictionary<string, object> kept)
                        MergeDeep(kept, parts);
                    else if (next.ContainsKey(item.Key)) next[item.Key] = item.Value;
                }
                return Normalize(next, posted);
            }
        }

        /// <summary>POST /api/settings/import?preview=1: what the file would change, id by id ({"changes": [{"id", "from",
        /// "to"}], "ignored": [{"id", "reason", "reasonZh"}]}); nothing is saved.</summary>
        public Dictionary<string, object> ImportPreview(object file)
        {
            var ids = ImportedIds(file);
            var now = Flatten(Get());
            var changes = new List<object>();
            var ignored = new List<object>();
            void Ignore(string id, string en, string zh) => ignored.Add(new Dictionary<string, object> { ["id"] = id, ["reason"] = en, ["reasonZh"] = zh });
            foreach (var item in ids.OrderBy(i => i.Key, StringComparer.Ordinal))
            {
                string id = item.Key;
                bool legacy = id == "notify.sound" || id == "notify.kinds";    // (the shell's export of before)
                if ((IsKeptId(id) && !legacy) || !(now.ContainsKey(id) || id.StartsWith("instruments.", StringComparison.Ordinal)))
                {
                    Ignore(id, "not a setting this program takes over", "\u4e0d\u662f\u672c\u7a0b\u5e8f\u80fd\u5bfc\u5165\u7684\u8bbe\u7f6e");
                    continue;
                }
                if (id == "backup.enabled" && item.Value is bool on && on && string.IsNullOrEmpty(Section(Get(), "backup")?["folder"] as string)
                    && !ids.ContainsKey("backup.folder"))
                {
                    Ignore(id, "the automatic backup is turned on only where a backup folder is chosen", "\u53ea\u6709\u9009\u597d\u4e86\u5907\u4efd\u6587\u4ef6\u5939\uff0c\u624d\u80fd\u6253\u5f00\u81ea\u52a8\u5907\u4efd");
                    continue;
                }
                Dictionary<string, object> after;
                try { after = Flatten(Simulate(PostOf(new Dictionary<string, object> { [id] = item.Value }))); }
                catch (ApiError error)
                {
                    Ignore(id, error.Message, error.MessageZh ?? error.Message);
                    continue;
                }
                if (legacy)
                {
                    // the old items change the events: each event that would change is listed
                    foreach (var changed in after.Where(a => a.Key.StartsWith("notify.events.", StringComparison.Ordinal)
                                                            && now.TryGetValue(a.Key, out object was) && Json.Serialize(was) != Json.Serialize(a.Value)))
                        if (!changes.OfType<Dictionary<string, object>>().Any(c => (string)c["id"] == changed.Key))
                            changes.Add(new Dictionary<string, object> { ["id"] = changed.Key, ["from"] = now[changed.Key], ["to"] = changed.Value });
                    continue;
                }
                object from = now.TryGetValue(id, out object f) ? f : null, to = after.TryGetValue(id, out object t) ? t : null;
                if (Json.Serialize(from) != Json.Serialize(to)) changes.Add(new Dictionary<string, object> { ["id"] = id, ["from"] = from, ["to"] = to });
            }
            return new Dictionary<string, object> { ["changes"] = changes, ["ignored"] = ignored };
        }

        /// <summary>The answer of a settings route: GET/POST /api/settings, GET /api/settings/defaults, GET
        /// /api/settings/export[?private=1], POST /api/settings/import[?preview=1] (body {"pkset", "ids"}, or for a preview
        /// the file itself). null: not a settings route. Throws ApiError as the routes do.</summary>
        public object Answer(string method, string path, Func<string, string> query, Dictionary<string, object> body, string program, string version)
        {
            string Q(string key) => query?.Invoke(key);
            switch (path)
            {
                case "/api/settings":
                    if (method == "GET") return Get();
                    if (method == "POST") return Update(body ?? throw new ApiError(400, "the settings must be a JSON object"));
                    throw new ApiError(405, "method not allowed");
                case "/api/settings/defaults":
                    if (method != "GET") throw new ApiError(405, "method not allowed");
                    return Defaults(Kind);
                case "/api/settings/export":
                    if (method != "GET") throw new ApiError(405, "method not allowed");
                    return Export(Q("private") == "1" || Q("private") == "true" || Q("private") == "True", program, version);
                case "/api/settings/import":
                {
                    if (method != "POST") throw new ApiError(405, "method not allowed");
                    var posted = body ?? throw new ApiError(400, "send the settings file");
                    if (Q("preview") == "1" || Q("preview") == "true" || Q("preview") == "True")
                        return ImportPreview(posted.TryGetValue("pkset", out object pk) ? pk : posted);
                    if (!posted.TryGetValue("pkset", out object file)) throw new ApiError(400, "send {\"pkset\": <the file>, \"ids\": [<the ids to take over>]}");
                    var ids = posted.TryGetValue("ids", out object i) && i is List<object> list ? list.OfType<string>() : null;
                    if (ids == null) throw new ApiError(400, "\"ids\" must list the settings to take over");
                    return Import(file, ids);
                }
                default: return null;
            }
        }

        /// <summary>POST /api/settings/import {"pkset", "ids"}: the ids chosen of what the preview listed are taken over
        /// (saved as one POST). Returns the settings as saved.</summary>
        public Dictionary<string, object> Import(object file, IEnumerable<string> chosen)
        {
            var preview = ImportPreview(file);
            var wanted = new HashSet<string>(chosen ?? Enumerable.Empty<string>());
            var take = new Dictionary<string, object>();
            foreach (var change in ((List<object>)preview["changes"]).OfType<Dictionary<string, object>>())
                if (wanted.Contains((string)change["id"])) take[(string)change["id"]] = change["to"];
            if (take.Count == 0) return Get();
            Log.Info("settings imported: " + string.Join(", ", take.Keys.OrderBy(k => k, StringComparer.Ordinal)));
            var posted = PostOf(take);
            // (an instrument that measures stops being recorded only by a choice in the view, never by an import)
            return Update(posted);
        }
    }
}

namespace SAAControl
{
    /// <summary>What the settings say about recording an instrument (instruments.&lt;key&gt;.record and readSeconds), for the
    /// watchers of the three editions: an instrument that is not recorded is not looked at, and /api/state shows it as
    /// "state": "off" with "recording": false (every instrument has "recording" and "readSeconds").</summary>
    public static class Recording
    {
        public static bool On(string key) => Runtime.Settings?.Records(key) ?? true;

        /// <summary>How often the instrument is looked at (seconds): the settings', else the edition's.</summary>
        public static double Every(string key, double edition) => Runtime.Settings?.ReadSeconds(key, edition) ?? edition;

        /// <summary>An instrument's entry of /api/state as the settings make it (changed in place).</summary>
        public static void Mark(Dictionary<string, object> entry, string key, double edition)
        {
            if (entry == null) return;
            bool on = On(key);
            entry["recording"] = on;
            entry["readSeconds"] = Every(key, edition);
            if (on) return;
            entry["state"] = "off";
            entry["message"] = "Not recorded: turned off in the settings.";
            entry["messageZh"] = "\u4e0d\u8bb0\u5f55\uff1a\u5728\u8bbe\u7f6e\u91cc\u5173\u6389\u4e86\u3002";
        }

        static readonly HashSet<string> SaidOff = new HashSet<string>();

        /// <summary>Logs once when an instrument stops or starts being recorded by the settings. Returns whether it is recorded.</summary>
        public static bool Check(string key)
        {
            bool on = On(key);
            lock (SaidOff)
            {
                if (!on && SaidOff.Add(key ?? "")) Log.Info("the instrument " + key + " is not recorded: it was turned off in the settings");
                else if (on && SaidOff.Remove(key ?? "")) Log.Info("the instrument " + key + " is recorded again (turned on in the settings); what it measured meanwhile is caught up");
            }
            return on;
        }
    }
}
