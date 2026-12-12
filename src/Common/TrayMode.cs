// The tray of the installed program: "<exe> --tray", started at every sign-in for every user of the PC (the installer's
// entry in HKLM\...\Run), one per user session. It shows a Windows notification (a toast on Windows 10 and 11), with a
// sound when the settings say so, for each new event the service reports in /api/state "events" - a run completed,
// stopped early, was interrupted, is stuck, could not be saved - of the kinds the settings list (GET /api/settings:
// notify.sound, notify.kinds); and one when the service has not answered for 3 minutes (nothing records then). Its icon
// shows how things stand (TrayStatus: a green dot while an instrument measures, amber for a warning, red for an error or
// a service that does not answer); its menu has a line for every instrument, opens the window (also at its settings,
// at About, at the check for updates), the data folder and the log folder; "Close this icon" ends only the icon - the
// service keeps recording. A click on the icon or a notification opens the window. It only reads the local
// API, with the token the service keeps in System\api-token (the PC's users may read it), and is never needed for
// recording.
//
// It follows the program: when an update replaces the program file, or the service runs the program from another
// folder (a move), it starts that program's tray and ends; an uninstall tells it to end (the Global event
// InstallShared.TrayQuitEvent, looked for every 2 s). Which events it has shown is kept per user (System\users\<user>\
// tray.json, else %LOCALAPPDATA%\<name>\tray.json), so that a sign-in shows what happened since (up to 12 hours back)
// and nothing twice. Its log, tray.log, is kept beside tray.json (Log: the same size limit and rotation; the verbose
// lines while the settings' log.level is "verbose"), and "Pack a report" takes it with the window's.
//
// Entry: TrayMode.Run(appName, port, dataDir); Host dispatches "--tray" to it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace SAAControl
{
    public static class TrayMode
    {
        /// <summary>Runs the tray until it is told to end (Quit, an uninstall, a newer program file taking over). One per
        /// user session: a second start ends at once. dataDir: the program's data folder (null: the one beside it).</summary>
        public static int Run(string appName, int port, string dataDir)
        {
            string exe = Application.ExecutablePath;
            if (string.IsNullOrEmpty(dataDir) || !Directory.Exists(dataDir)) dataDir = InstallShared.DataFolderIn(Path.GetDirectoryName(exe));
            Mutex single = null;
            bool mine = false;
            try
            {
                single = new Mutex(false, @"Local\" + appName + "-tray");
                // a tray handing over to a newer program file ends within moments: wait for it
                try { mine = single.WaitOne(TimeSpan.FromSeconds(20)); }
                catch (AbandonedMutexException) { mine = true; }
                if (!mine) return 0;
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                }
                catch (InvalidOperationException) { }
                using (var tray = new Tray(appName, port, dataDir, exe))
                    Application.Run(tray);
                return 0;
            }
            catch (Exception error)
            {
                try { Console.Error.WriteLine("the tray failed: " + error.Message); } catch (Exception) { }
                return 1;
            }
            finally
            {
                if (mine) try { single.ReleaseMutex(); } catch (Exception) { }
                single?.Dispose();
            }
        }
    }

    /// <summary>The tray icon, its menu, its notifications and the looks at the service.</summary>
    sealed class Tray : ApplicationContext
    {
        const int LookEvery = 5;                  // ticks of 2 s: the service is asked every 10 s
        static readonly TimeSpan Recent = TimeSpan.FromHours(12), SilentFor = TimeSpan.FromMinutes(3), SettingsEvery = TimeSpan.FromSeconds(60);
        // "the service does not answer" after SilentFor of looks without an answer (18 looks of 10 s), counted in looks:
        // the clock jumps after a standby or when it is set, and the first look then is not minutes of silence
        static readonly int LooksSilent = (int)Math.Ceiling(SilentFor.TotalSeconds / (LookEvery * 2.0));

        readonly string appName, shown, exe, dataDir;
        readonly int port;
        bool chinese => Runtime.Chinese;           // (the program's language: settings general.language, else Windows')
        readonly NotifyIcon icon;
        readonly Control invoker = new Control();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 2000 };
        readonly TrayMemory memory;
        readonly string startIdentity;
        int ticks, missingLooks;
        string replacedBy;                         // the program file's identity after a replacement, until it is settled
        volatile bool looking;
        bool firstAnswer = true, ending;
        readonly SilentLooks silence = new SilentLooks(LooksSilent);
        DateTime settingsAt = DateTime.MinValue;
        Dictionary<string, object> settings;
        readonly Dictionary<string, Icon> icons = new Dictionary<string, Icon>(StringComparer.Ordinal);    // by TrayStatus
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly ToolStripSeparator instrumentsEnd = new ToolStripSeparator();
        readonly List<ToolStripItem> instrumentLines = new List<ToolStripItem>();
        string shownStatus = "", shownLines = "";
        readonly NotifyRules rules = new NotifyRules();   // quiet hours, once in 10 minutes
        bool toasts;                                      // Windows' notifications can be used (else the balloons)
        string balloonView;                               // what a click on the last balloon opens
        readonly bool atSignIn;                           // started by the sign-in (the window may open with it)
        bool signInDone;

        public Tray(string appName, int port, string dataDir, string exe)
        {
            this.appName = appName;
            this.port = port;
            this.dataDir = dataDir;
            this.exe = exe;
            shown = InstallShared.DisplayName(appName);
            memory = TrayMemory.Load(dataDir, appName);
            if (memory.Folder != null) Log.Open(Path.Combine(memory.Folder, "tray.log"));
            Log.Info("the tray started");
            startIdentity = FileIdentity(exe);
            // Windows' notifications with a button need the sender and the program's address scheme in this user's registry
            toasts = Toast.Register(appName, exe);
            atSignIn = SignInStart();
            invoker.CreateControl();

            BuildMenu();
            Icon plain = LoadIcon(exe);
            icons[TrayStatus.Normal] = plain;
            icons[TrayStatus.Measuring] = TrayStatus.WithDot(plain, Color.FromArgb(0x2e, 0x9d, 0x4b));
            icons[TrayStatus.Warning] = TrayStatus.WithDot(plain, Color.FromArgb(0xe0, 0x9b, 0x12));
            icons[TrayStatus.Error] = TrayStatus.WithDot(plain, Color.FromArgb(0xd0, 0x35, 0x2b));
            SetLines(new List<string> { Say("\u6b63\u5728\u8fde\u63a5\u540e\u53f0\u670d\u52a1\u2026", "Connecting to the background service\u2026") });
            icon = new NotifyIcon { Icon = plain, Text = Clip(shown, 63), ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenWindow(); };
            icon.BalloonTipClicked += (s, e) => OpenWindow(balloonView);

            timer.Tick += (s, e) => Tick();
            timer.Start();
            Look();
        }

        string Say(string zh, string en) => chinese ? zh : en;

        /// <summary>The menu, in the program's language (made again when the language changes).</summary>
        void BuildMenu()
        {
            foreach (ToolStripItem old in menu.Items.Cast<ToolStripItem>().ToList())
            {
                menu.Items.Remove(old);
                if (old != instrumentsEnd) old.Dispose();
            }
            instrumentLines.Clear();
            var open = new ToolStripMenuItem(Say("\u6253\u5f00\u7a97\u53e3", "Open window"), null, (s, e) => OpenWindow());
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(instrumentsEnd);              // (the instruments' lines go before it: SetLines)
            menu.Items.Add(new ToolStripMenuItem(Say("\u6253\u5f00\u6570\u636e\u6587\u4ef6\u5939", "Open data folder"), null, (s, e) => OpenDataFolder()));
            menu.Items.Add(new ToolStripMenuItem(Say("\u8bbe\u7f6e", "Settings"), null, (s, e) => OpenWindow("settings")));
            menu.Items.Add(new ToolStripMenuItem(Say("\u67e5\u770b\u65e5\u5fd7", "Show the logs"), null, (s, e) => OpenLogFolder()));
            menu.Items.Add(new ToolStripMenuItem(Say("\u68c0\u67e5\u66f4\u65b0", "Check for updates"), null, (s, e) => OpenWindow("update")));
            menu.Items.Add(new ToolStripMenuItem(Say("\u5173\u4e8e", "About"), null, (s, e) => OpenWindow("about")));
            menu.Items.Add(new ToolStripSeparator());
            // only the icon ends: the background service goes on recording (it is never stopped from here)
            menu.Items.Add(new ToolStripMenuItem(Say("\u5173\u6389\u8fd9\u4e2a\u56fe\u6807\uff08\u540e\u53f0\u670d\u52a1\u7167\u5e38\u8bb0\u5f55\uff09",
                                                     "Close this icon (the background service keeps recording)"), null, (s, e) => End()));
            string lines = shownLines;
            shownLines = "";
            if (lines.Length > 0) SetLines(lines.Split('\n').ToList());
        }

        void Tick()
        {
            if (ending) return;
            try
            {
                if (EventWaitHandle.TryOpenExisting(InstallShared.TrayQuitEvent(appName), EventWaitHandleRights.Synchronize, out EventWaitHandle quit))
                    using (quit)
                        if (quit.WaitOne(0))
                        {
                            End();
                            return;
                        }
            }
            catch (Exception) { }
            if (++ticks % LookEvery != 0) return;
            Follow();
            if (!ending) Look();
        }

        // ---- following the program: an update replaces its file, a move puts it into another folder ----

        void Follow()
        {
            try
            {
                string target = InstallShared.ServiceExe(appName);
                if (target != null && File.Exists(target) && !InstallShared.SameFile(target, exe) && ServiceSettled())
                {
                    HandOver(target);                   // the service runs the program from another folder now
                    return;
                }
                if (!File.Exists(exe))
                {
                    if (++missingLooks >= 3 && target == null) End();       // uninstalled
                    return;
                }
                missingLooks = 0;
                string now = FileIdentity(exe);
                if (now == null || now == startIdentity)
                {
                    replacedBy = null;                  // the same file (an update that failed put it back)
                    return;
                }
                if (now != replacedBy)
                {
                    replacedBy = now;                   // replaced just now: once more, in case the update is still going on
                    return;
                }
                if (ServiceSettled() && InstallShared.IsManagedExe(exe)) HandOver(exe);
            }
            catch (Exception) { }
        }

        /// <summary>The service is not being changed: it runs, or there is none.</summary>
        bool ServiceSettled()
        {
            try
            {
                using (var sc = new ServiceController(appName)) return sc.Status == ServiceControllerStatus.Running;
            }
            catch (Exception) { return true; }
        }

        void HandOver(string program)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(program, InstallShared.TrayOption) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(program) })) { }
            }
            catch (Exception) { return; }              // this one stays
            End();
        }

        // ---- the looks at the service (on a worker thread; the results come back to this one) ----

        void Look()
        {
            if (looking || ending) return;
            looking = true;
            bool wantSettings = DateTime.UtcNow - settingsAt > SettingsEvery;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Dictionary<string, object> state = null, newSettings = null;
                try
                {
                    string token = ReadToken(dataDir);
                    state = Get("/api/state", token) as Dictionary<string, object>;
                    if (state != null && wantSettings) newSettings = Get("/api/settings", token) as Dictionary<string, object>;
                }
                catch (Exception) { }
                try { invoker.BeginInvoke(new Action(() => Answered(state, newSettings))); }
                catch (Exception) { looking = false; }
            });
        }

        object Get(string path, string token)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + path);
                request.Proxy = null;
                request.Timeout = 5000;
                request.ReadWriteTimeout = 5000;
                if (token != null) request.Headers["X-SAA-Token"] = token;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    return Json.Parse(reader.ReadToEnd());
            }
            catch (Exception) { return null; }
        }

        static string ReadToken(string dataDir)
        {
            try
            {
                string file = InstallShared.TokenFile(dataDir);
                return file == null ? null : File.ReadAllText(file).Trim();
            }
            catch (Exception) { return null; }
        }

        void Answered(Dictionary<string, object> state, Dictionary<string, object> newSettings)
        {
            looking = false;
            if (ending) return;
            if (newSettings != null)
            {
                settings = newSettings;
                settingsAt = DateTime.UtcNow;
                Log.VerboseUntilUtc = SettingsStore.VerboseUntilUtcOf(newSettings);
                // the program's language changed (settings general.language): the menu speaks it from now on
                string language = SettingsStore.LanguageOf(newSettings);
                if (language != Runtime.Language)
                {
                    Runtime.Language = language;
                    BuildMenu();
                }
            }
            if (state == null)
            {
                // (never "restart the PC": that would end a run the instrument software is measuring)
                if (silence.Failed())
                    Tell("error", "service-silent", shown + ": " + Say("\u540e\u53f0\u670d\u52a1\u6ca1\u6709\u56de\u5e94", "the service does not answer"),
                         Say("\u5df2\u7ecf 3 \u5206\u949f\u6ca1\u6709\u56de\u5e94\uff0c\u73b0\u5728\u53ef\u80fd\u6ca1\u6709\u5728\u8bb0\u5f55\u3002\u8bf7\u6253\u5f00\u7a97\u53e3\u67e5\u770b\u3002\u4eea\u5668\u6b63\u5728\u6d4b\u91cf\u65f6\u8bf7\u4e0d\u8981\u91cd\u65b0\u542f\u52a8\u7535\u8111\u3002",
                             "It has not answered for 3 minutes and may not be recording. Open the window to check. Do not restart the PC while an instrument is measuring."),
                         true, null, null);
                SetTip(Say("\u540e\u53f0\u670d\u52a1\u6ca1\u6709\u56de\u5e94", "The service does not answer"));
                if (silence.Count >= silence.Limit)
                {
                    SetStatus(TrayStatus.Error);
                    SetLines(new List<string> { Say("\u540e\u53f0\u670d\u52a1\u6ca1\u6709\u56de\u5e94\uff0c\u53ef\u80fd\u6ca1\u6709\u5728\u8bb0\u5f55", "The service does not answer: it may not be recording") });
                }
                return;
            }
            silence.Answered();
            // the window at sign-in, when the settings say so (once, and only for a start by the sign-in: not after an update)
            if (!signInDone && settings != null)
            {
                signInDone = true;
                if (atSignIn && SettingsStore.OpenWindowAtSignInOf(settings)) OpenWindow();
            }

            var fresh = new List<Dictionary<string, object>>();
            if (state.TryGetValue("events", out object list) && list is List<object> events)
                foreach (Dictionary<string, object> item in events.OfType<Dictionary<string, object>>())
                {
                    string key = EventKey(item);
                    if (memory.Contains(key)) continue;
                    memory.Add(key);
                    if (!IsRecent(Text(item, "at"))) continue;      // shown long ago, or before this user's last sign-in window
                    if (NotifyRules.KindOfEvent(Text(item, "kind")) != null) fresh.Add(item);
                }
            if (fresh.Count > 0) Show(fresh);
            // the problems that are told (a backup that failed, an instrument that cannot be read, a disk almost full):
            // each once each time it begins (its "since")
            bool told = false;
            if (state.TryGetValue("problems", out object problemList) && problemList is List<object> problems)
                foreach (Dictionary<string, object> problem in problems.OfType<Dictionary<string, object>>())
                {
                    string code = Text(problem, "code"), kind = NotifyRules.KindOfProblem(code);
                    if (kind == null) continue;
                    string instrument = Text(problem, "instrument");
                    string key = "problem|" + code + "|" + (instrument.Length > 0 ? instrument + "|" : "") + Text(problem, "since");
                    if (memory.Contains(key)) continue;
                    memory.Add(key);
                    told = true;
                    string text = chinese && Text(problem, "messageZh").Length > 0 ? Text(problem, "messageZh") : Text(problem, "message");
                    Tell(kind, code + "|" + instrument, (instrument.Length > 0 ? InstrumentName(instrument) : shown) + ": " + ProblemTitle(code), text,
                         true, null, instrument.Length > 0 ? instrument : null);
                }
            if (firstAnswer || fresh.Count > 0 || told) memory.Save();
            firstAnswer = false;
            SetTip(Summary(state));
            SetStatus(TrayStatus.Of(state));
            SetLines(TrayStatus.Lines(state, InstrumentName, chinese));
        }

        /// <summary>What makes an event the same event across restarts of the service (whose ids may start again).</summary>
        static string EventKey(Dictionary<string, object> item) =>
            Text(item, "at") + "|" + Text(item, "kind") + "|" + Text(item, "instrument") + "|" + Text(item, "runId") + "|" + Text(item, "id");

        static bool IsRecent(string at)
        {
            if (!DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTimeOffset when)) return true;
            return DateTimeOffset.Now - when <= Recent;
        }

        static string Text(Dictionary<string, object> item, string name) =>
            item != null && item.TryGetValue(name, out object value) && value != null ? Convert.ToString(value, CultureInfo.InvariantCulture) : "";

        Dictionary<string, object> Notifying() =>
            settings != null && settings.TryGetValue("notify", out object n) ? n as Dictionary<string, object> : null;

        string KindText(string kind)
        {
            switch (kind)
            {
                case "completed": return Say("\u5df2\u5b8c\u6210", "completed");
                case "stopped": return Say("\u63d0\u524d\u505c\u6b62", "stopped early");
                case "interrupted": return Say("\u4e2d\u65ad", "interrupted");
                case "stuck": return Say("\u957f\u65f6\u95f4\u6ca1\u6709\u65b0\u6570\u636e", "no new data");
                case "save-failed": return Say("\u6ca1\u80fd\u4fdd\u5b58", "could not be saved");
                case "started": return Say("\u5f00\u59cb\u6d4b\u91cf", "started");
                default: return kind;
            }
        }

        string ProblemTitle(string code)
        {
            switch (code)
            {
                case "unreadable": return Say("\u8bfb\u4e0d\u5230\u4eea\u5668\u7684\u6570\u636e", "the instrument cannot be read");
                case "disk-low": return Say("\u78c1\u76d8\u5feb\u6ee1\u4e86", "the disk is almost full");
                case "disk-critical": return Say("\u78c1\u76d8\u5df2\u6ee1", "the disk is full");
                case "backup-failed": return Say("\u81ea\u52a8\u5907\u4efd\u5931\u8d25", "the backup failed");
                case "storage-failed": return Say("\u5b9e\u9a8c\u6587\u4ef6\u6ca1\u80fd\u4fdd\u5b58", "the experiment files could not be saved");
                case "recorder-stuck": return Say("\u8bb0\u5f55\u7a0b\u5e8f\u6ca1\u6709\u53cd\u5e94", "the recorder does not look at the instrument");
                default: return code;
            }
        }

        string InstrumentName(string key)
        {
            try
            {
                if (settings != null && settings.TryGetValue("instruments", out object all) && all is Dictionary<string, object> instruments &&
                    instruments.TryGetValue(key, out object one) && one is Dictionary<string, object> instrument)
                {
                    string name = Text(instrument, "displayName");
                    if (name.Length > 0) return name;
                }
            }
            catch (Exception) { }
            return key;
        }

        string Title(Dictionary<string, object> item)
        {
            string instrument = Text(item, "instrument");
            return (instrument.Length > 0 ? InstrumentName(instrument) : shown) + ": " + KindText(Text(item, "kind"));
        }

        string Message(Dictionary<string, object> item)
        {
            string message = chinese ? Text(item, "messageZh") : "";
            if (message.Length == 0) message = Text(item, "message");
            string name = Text(item, "name");
            if (name.Length > 0 && message.IndexOf(name, StringComparison.Ordinal) < 0) message = name + (message.Length > 0 ? "\n" + message : "");
            return message;
        }

        /// <summary>New events of the runs: each as the settings say for its kind (a Windows notification, a sound; nothing
        /// in the quiet hours; not again within 10 minutes). Several at once make one notification.</summary>
        void Show(List<Dictionary<string, object>> fresh)
        {
            var notified = new List<Dictionary<string, object>>();
            bool sound = false, problem = false;
            foreach (var item in fresh)
            {
                string kind = NotifyRules.KindOfEvent(Text(item, "kind"));
                var decision = rules.Decide(kind, Text(item, "kind") + "|" + Text(item, "instrument") + "|" + Text(item, "runId"), settings, DateTime.Now);
                Log.Detail("tray: the event " + Text(item, "kind") + " of " + Text(item, "instrument") + ": " +
                           (decision.Quiet ? "kept (quiet hours)" : decision.Repeat ? "not again (told within 10 minutes)" : (decision.System ? "notified" : "not notified") + (decision.Sound ? ", with a sound" : "")));
                if (decision.System) notified.Add(item);
                sound |= decision.Sound;
                problem |= kind == "error";
            }
            if (notified.Count == 1)
                Notify(Title(notified[0]), Message(notified[0]), problem, Text(notified[0], "runId"), Text(notified[0], "instrument"));
            else if (notified.Count > 1)
                Notify(shown + ": " + Say(notified.Count + " \u6761\u65b0\u6d88\u606f", notified.Count + " new notifications"),
                       string.Join("\n", notified.Select(e => Title(e) + (Text(e, "name").Length > 0 ? " - " + Text(e, "name") : ""))), problem, null, null);
            if (sound) PlaySound(problem);
        }

        /// <summary>One thing of a kind, told as the settings say (Show for the events of the runs).</summary>
        void Tell(string kind, string sameKey, string title, string text, bool problem, string runId, string instrument)
        {
            var decision = rules.Decide(kind, sameKey, settings, DateTime.Now);
            Log.Detail("tray: " + kind + " (" + sameKey + "): " + (decision.Quiet ? "kept (quiet hours)" : decision.Repeat ? "not again" : decision.System ? "notified" : "not notified"));
            if (decision.System) Notify(title, text, problem, runId, instrument);
            if (decision.Sound) PlaySound(problem);
        }

        /// <summary>A Windows notification with its button ("Open experiment" for a run, else "Open window"); the tray's
        /// balloon where Windows' notifications cannot be used.</summary>
        void Notify(string title, string text, bool problem, string runId, string instrument)
        {
            string address = Activation.Address(appName, runId, instrument);
            string view = Activation.ViewOf(appName, address);
            if (toasts)
            {
                string button = !string.IsNullOrEmpty(runId) ? Say("\u6253\u5f00\u5b9e\u9a8c", "Open experiment")
                              : !string.IsNullOrEmpty(instrument) ? Say("\u67e5\u770b\u4eea\u5668", "Show instrument") : Say("\u6253\u5f00\u7a97\u53e3", "Open window");
                if (Toast.Show(appName, ToastXml.Build(title, text, button, address))) return;
                toasts = false;                         // (this Windows does not take them: the balloons from now on)
            }
            balloonView = view == "overview" ? null : view;
            if (!SilentBalloon(title, text, problem))
                try { icon.ShowBalloonTip(15000, Clip(title, 63), Clip(text.Length > 0 ? text : " ", 255), problem ? ToolTipIcon.Warning : ToolTipIcon.Info); }
                catch (Exception) { }
        }

        /// <summary>Windows' notification sound at the settings' volume (Windows' own sound where the file cannot be scaled).</summary>
        void PlaySound(bool problem)
        {
            int volume = SettingsStore.VolumeOf(settings);
            if (volume <= 0) return;
            try
            {
                string file = NotifySound.File(problem);
                byte[] scaled = file != null ? NotifySound.Scaled(File.ReadAllBytes(file), volume) : null;
                if (scaled != null)
                {
                    var player = new SoundPlayer(new MemoryStream(scaled));
                    player.Play();                      // (played on its own thread; the stream stays with the player)
                    return;
                }
            }
            catch (Exception) { }
            try { (problem ? SystemSounds.Exclamation : SystemSounds.Asterisk).Play(); } catch (Exception) { }
        }

        /// <summary>The tray was started by the user's sign-in: within 3 minutes of the start of Explorer in this session
        /// (an update or a move starts it again later, and then no window opens by itself).</summary>
        static bool SignInStart()
        {
            try
            {
                int session = Process.GetCurrentProcess().SessionId;
                DateTime me = Process.GetCurrentProcess().StartTime;
                foreach (Process explorer in Process.GetProcessesByName("explorer"))
                    using (explorer)
                    {
                        try { if (explorer.SessionId == session && (me - explorer.StartTime).Duration() < TimeSpan.FromMinutes(3)) return true; }
                        catch (Exception) { }
                    }
            }
            catch (Exception) { }
            return false;
        }

        string Summary(Dictionary<string, object> state)
        {
            var measuring = new List<string>();
            if (state.TryGetValue("instruments", out object list) && list is List<object> instruments)
                foreach (Dictionary<string, object> instrument in instruments.OfType<Dictionary<string, object>>())
                    if (Text(instrument, "state") == "measuring") measuring.Add(InstrumentName(Text(instrument, "key")));
            string problem = "";
            if (state.TryGetValue("problems", out object p) && p is List<object> problems)
            {
                var worst = problems.OfType<Dictionary<string, object>>().FirstOrDefault(x => Text(x, "severity") == "error");
                if (worst != null) problem = chinese && Text(worst, "messageZh").Length > 0 ? Text(worst, "messageZh") : Text(worst, "message");
            }
            if (problem.Length > 0) return "! " + problem;
            return measuring.Count > 0 ? Say("\u6b63\u5728\u6d4b\u91cf\uff1a", "Measuring: ") + string.Join(", ", measuring)
                                       : Say("\u6ca1\u6709\u6b63\u5728\u6d4b\u91cf\u7684\u5b9e\u9a8c", "Nothing is measuring");
        }

        void SetTip(string status)
        {
            try { icon.Text = Clip(shown + "\n" + status, 63); } catch (Exception) { }
        }

        /// <summary>The icon for how things stand (TrayStatus).</summary>
        void SetStatus(string status)
        {
            if (status == shownStatus || !icons.TryGetValue(status, out Icon next)) return;
            shownStatus = status;
            try { icon.Icon = next; } catch (Exception) { }
        }

        /// <summary>The menu's lines of the instruments (read only), before the commands.</summary>
        void SetLines(List<string> lines)
        {
            string joined = string.Join("\n", lines);
            if (joined == shownLines) return;
            shownLines = joined;
            foreach (ToolStripItem old in instrumentLines) { menu.Items.Remove(old); old.Dispose(); }
            instrumentLines.Clear();
            int at = menu.Items.IndexOf(instrumentsEnd);
            foreach (string line in lines)
            {
                var item = new ToolStripMenuItem(Clip(line, 120)) { Enabled = false };
                menu.Items.Insert(at++, item);
                instrumentLines.Add(item);
            }
        }

        static string Clip(string text, int length) => text.Length <= length ? text : text.Substring(0, length - 1) + "\u2026";

        // ---- the menu ----

        /// <summary>The window; view: the part it opens at ("settings", "about", "update": About with a check for
        /// updates), null for where it is.</summary>
        void OpenWindow(string view = null)
        {
            try
            {
                var start = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
                if (view != null && Activation.IsView(view)) start.Arguments = "--view \"" + view + "\"";
                using (Process.Start(start)) { }
            }
            catch (Exception) { }
        }

        /// <summary>Explorer on the program's log folder (System\log of the data folder; the users may read it).</summary>
        void OpenLogFolder()
        {
            try
            {
                string logs = Path.Combine(dataDir, InstallShared.SystemFolder, "log");
                if (!Directory.Exists(logs)) logs = dataDir;
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                using (Process.Start(new ProcessStartInfo(explorer, "\"" + logs + "\"") { UseShellExecute = false })) { }
            }
            catch (Exception) { }
        }

        void OpenDataFolder()
        {
            try
            {
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                using (Process.Start(new ProcessStartInfo(explorer, "\"" + dataDir + "\"") { UseShellExecute = false })) { }
            }
            catch (Exception) { }
        }

        void End()
        {
            if (ending) return;
            ending = true;
            Log.Info("the tray ended");
            timer.Stop();
            try
            {
                icon.Visible = false;
                icon.Dispose();
            }
            catch (Exception) { }
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                try { icon.Dispose(); } catch (Exception) { }
                foreach (Icon made in icons.Values) try { made.Dispose(); } catch (Exception) { }
                menu.Dispose();
                invoker.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- a notification without Windows' own sound (the tray plays its own, as the settings say) ----

        const int NIM_MODIFY = 1, NIF_INFO = 0x10, NIIF_INFO = 1, NIIF_WARNING = 2, NIIF_NOSOUND = 0x10;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NotifyIconData
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState;
            public int dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern bool Shell_NotifyIcon(int message, ref NotifyIconData data);

        /// <summary>The notification through the icon's own window (the one WinForms made), with NIIF_NOSOUND; false
        /// when that window cannot be reached (then NotifyIcon shows it, with Windows' sound).</summary>
        bool SilentBalloon(string title, string text, bool warning)
        {
            try
            {
                var window = typeof(NotifyIcon).GetField("window", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(icon) as NativeWindow;
                object id = typeof(NotifyIcon).GetField("id", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(icon);
                if (window == null || window.Handle == IntPtr.Zero || !(id is int number)) return false;
                var data = new NotifyIconData
                {
                    cbSize = Marshal.SizeOf(typeof(NotifyIconData)),
                    hWnd = window.Handle,
                    uID = number,
                    uFlags = NIF_INFO,
                    szTip = "",
                    szInfo = Clip(text.Length > 0 ? text : " ", 255),
                    uTimeoutOrVersion = 15000,
                    szInfoTitle = Clip(title, 63),
                    dwInfoFlags = (warning ? NIIF_WARNING : NIIF_INFO) | NIIF_NOSOUND,
                };
                return Shell_NotifyIcon(NIM_MODIFY, ref data);
            }
            catch (Exception) { return false; }
        }

        // ---- the program file's identity (a replaced file is another file) and its icon ----

        [StructLayout(LayoutKind.Sequential)]
        struct ByHandleFileInformation
        {
            public uint FileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime, LastAccessTime, LastWriteTime;
            public uint VolumeSerialNumber, FileSizeHigh, FileSizeLow, NumberOfLinks, FileIndexHigh, FileIndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation info);

        /// <summary>Which file is at the path now (volume and file index), or null.</summary>
        public static string FileIdentity(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    if (GetFileInformationByHandle(stream.SafeFileHandle, out ByHandleFileInformation info))
                        return info.VolumeSerialNumber.ToString("x8") + ":" + info.FileIndexHigh.ToString("x8") + info.FileIndexLow.ToString("x8");
            }
            catch (Exception) { }
            return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, int[] ids, uint count, uint flags);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        /// <summary>The program's icon in the size the notification area uses (sharp at any scale), else the program's.</summary>
        static Icon LoadIcon(string exe)
        {
            try
            {
                int size = SystemInformation.SmallIconSize.Width;
                var handles = new IntPtr[1];
                var ids = new int[1];
                if (PrivateExtractIcons(exe, 0, size, size, handles, ids, 1, 0) == 1 && handles[0] != IntPtr.Zero)
                    try
                    {
                        using (Icon shared = Icon.FromHandle(handles[0])) return (Icon)shared.Clone();
                    }
                    finally { DestroyIcon(handles[0]); }
            }
            catch (Exception) { }
            try { return Icon.ExtractAssociatedIcon(exe) ?? SystemIcons.Application; }
            catch (Exception) { return SystemIcons.Application; }
        }
    }

    /// <summary>How things stand, for the tray's icon and its menu: an error (a problem that is an error), a warning (a
    /// problem that is a warning: a failed backup, little disk space, ...), an instrument measuring, or nothing to say.</summary>
    public static class TrayStatus
    {
        public const string Normal = "normal", Measuring = "measuring", Warning = "warning", Error = "error";

        static string Text(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out object v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";

        /// <summary>The keys of the instruments that measure now, as /api/state says.</summary>
        public static List<string> MeasuringKeys(Dictionary<string, object> state)
        {
            var keys = new List<string>();
            if (state != null && state.TryGetValue("instruments", out object i) && i is List<object> instruments)
                foreach (var x in instruments.OfType<Dictionary<string, object>>())
                    if (Text(x, "state") == "measuring" && Text(x, "key").Length > 0) keys.Add(Text(x, "key"));
            return keys;
        }

        public static string Of(Dictionary<string, object> state)
        {
            if (state == null) return Error;
            var problems = state.TryGetValue("problems", out object p) && p is List<object> list ? list.OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
            if (problems.Any(x => Text(x, "severity") == Problems.Error)) return Error;
            if (problems.Any(x => Text(x, "severity") == Problems.Warning)) return Warning;
            if (state.TryGetValue("instruments", out object i) && i is List<object> instruments
                && instruments.OfType<Dictionary<string, object>>().Any(x => Text(x, "state") == "measuring")) return Measuring;
            return Normal;
        }

        /// <summary>A line per instrument: its name and how it stands ("Reader 1: measuring, cycle 12 of 300").</summary>
        public static List<string> Lines(Dictionary<string, object> state, Func<string, string> name, bool chinese)
        {
            var lines = new List<string>();
            if (state != null && state.TryGetValue("instruments", out object i) && i is List<object> instruments)
                foreach (var instrument in instruments.OfType<Dictionary<string, object>>())
                {
                    string key = Text(instrument, "key");
                    string what;
                    var run = instrument.TryGetValue("run", out object r) ? r as Dictionary<string, object> : null;
                    switch (Text(instrument, "state"))
                    {
                        case "measuring":
                            long done = ExperimentInfo.Number(run != null && run.TryGetValue("cyclesComplete", out object c) ? c : null);
                            long planned = ExperimentInfo.Number(run != null && run.TryGetValue("plannedCycles", out object pc) ? pc : null);
                            what = chinese ? "\u6b63\u5728\u6d4b\u91cf\uff08\u7b2c " + done + (planned > 0 ? "/" + planned : "") + " \u8f6e\uff09"
                                           : "measuring, cycle " + done + (planned > 0 ? " of " + planned : "");
                            break;
                        case "finished": what = chinese ? "\u5df2\u7ed3\u675f" : "finished"; break;
                        case "unreadable": what = chinese ? "\u65e0\u6cd5\u8bfb\u53d6" : "cannot be read"; break;
                        default: what = chinese ? "\u7a7a\u95f2" : "idle"; break;
                    }
                    lines.Add((name != null ? name(key) : key) + (chinese ? "\uff1a" : ": ") + what);
                }
            if (lines.Count == 0) lines.Add(chinese ? "\u6ca1\u6709\u627e\u5230\u4eea\u5668" : "No instrument found");
            return lines;
        }

        /// <summary>The program's icon with a dot of a colour at its lower right.</summary>
        public static Icon WithDot(Icon plain, Color color)
        {
            int size = plain.Width > 0 ? plain.Width : 16;
            using (var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.DrawIcon(plain, new Rectangle(0, 0, size, size));
                    int d = Math.Max(6, size * 9 / 16);
                    var dot = new Rectangle(size - d, size - d, d - 1, d - 1);
                    using (var fill = new SolidBrush(color)) g.FillEllipse(fill, dot);
                    using (var ring = new Pen(Color.White, Math.Max(1f, size / 16f))) g.DrawEllipse(ring, dot);
                }
                IntPtr handle = bitmap.GetHicon();
                try { using (Icon made = Icon.FromHandle(handle)) return (Icon)made.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);
    }

    /// <summary>Which events this user's tray has shown: their keys, newest last (at most 300), in System\users\&lt;user&gt;\
    /// tray.json where the program keeps its users' folders, else in %LOCALAPPDATA%\&lt;name&gt;\tray.json.</summary>
    sealed class TrayMemory
    {
        const int Keep = 300;
        readonly string file;
        readonly List<string> keys = new List<string>();
        readonly HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);

        TrayMemory(string file) { this.file = file; }

        /// <summary>The folder of tray.json (the tray's log is kept beside it); null: none could be made.</summary>
        public string Folder => file == null ? null : Path.GetDirectoryName(file);

        public static TrayMemory Load(string dataDir, string appName)
        {
            var memory = new TrayMemory(Place(dataDir, appName));
            try
            {
                if (memory.file != null && File.Exists(memory.file) &&
                    Json.Parse(File.ReadAllText(memory.file, Encoding.UTF8)) is Dictionary<string, object> saved &&
                    saved.TryGetValue("shown", out object list) && list is List<object> shown)
                    foreach (string key in shown.OfType<string>()) memory.Add(key);
            }
            catch (Exception) { }
            return memory;
        }

        /// <summary>The user's own folder in System\users when the program keeps one for its users (made here if need
        /// be: each user may make his own), else %LOCALAPPDATA%\name.</summary>
        static string Place(string dataDir, string appName)
        {
            try
            {
                string users = Path.Combine(dataDir, InstallShared.SystemFolder, InstallShared.UsersFolder);
                // the folder the program keeps for this user (DataLayout.UserFolderName: the name as a file name, else "user")
                string user = Naming.Clean(Environment.UserName ?? "");
                if (user.Length == 0) user = "user";
                if (Directory.Exists(users) && user.Length > 0)
                {
                    string own = Path.Combine(users, user);
                    Directory.CreateDirectory(own);
                    string probe = Path.Combine(own, "tray-" + Guid.NewGuid().ToString("N") + ".tmp");
                    using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                    return Path.Combine(own, "tray.json");
                }
            }
            catch (Exception) { }
            try
            {
                string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appName);
                Directory.CreateDirectory(local);
                return Path.Combine(local, "tray.json");
            }
            catch (Exception) { return null; }
        }

        public bool Contains(string key) => known.Contains(key);

        public void Add(string key)
        {
            if (!known.Add(key)) return;
            keys.Add(key);
            while (keys.Count > Keep)
            {
                known.Remove(keys[0]);
                keys.RemoveAt(0);
            }
        }

        public void Save()
        {
            if (file == null) return;
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var value = new Dictionary<string, object> { ["shown"] = keys.Cast<object>().ToList(), ["savedAt"] = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture) };
                File.WriteAllText(temp, Json.Serialize(value, ensureAscii: false), new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            catch (Exception) { }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            }
        }
    }
}
