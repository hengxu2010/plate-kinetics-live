// The program's own window (replaces the Edge --app window of the Python programs): a WinForms window with
// Windows' own web control (WebView2) showing the local page http://127.0.0.1:<port>/. Each Windows user's window keeps
// its size in its own folder (System\users\<user>) and its web profile (what the page saves: language, analysis
// settings, its autosave) where WebProfile says: the installed program's in the user's own local application data, kept
// small (no add-on downloads, caches removed before each start); at its first start the profile of an earlier version
// is carried over.
//
// The window and its page talk through the web control's messages:
//   page -> window   {cmd: "openFolder", file}       Explorer on the Experiments folder ("Open data folder"), or on the
//                                                    folder of one of its files with the file selected ("Show in folder";
//                                                    file relative to Experiments, '/' between folders)
//                    {cmd: "recycle", file}          the .pkd (and its .xlsx) to the Recycle Bin; answered {cmd: "recycled",
//                                                    file, ok, error}
//                    {cmd: "currentExperiment", file} the experiment the page shows (file relative to Experiments, "" for
//                                                    none): every export's "Save as" dialog opens in its folder (or in
//                                                    the one chosen last while it is shown: Exports)
//                    {cmd: "revealLastExport"}       Explorer on the file the last export was saved to (its folder while
//                                                    it is being written); the page names no file
//                    {cmd: "saveAnalysisTo", path, analysis}  a .pkd opened from outside Experiments: the window writes the
//                                                    analysis into it; answered {cmd: "analysisSaved", path, ok, savedAt, error}
//                                                    (+ savedTo, name: the file was changed elsewhere and the user chose
//                                                    "Save as" in the window's question; path stays the one asked for)
//                    {cmd: "openOldDataFolder"}      Explorer on the data folder of before the last move (DataMove);
//                                                    answered {cmd: "oldDataFolderOpened", ok, error, errorZh}
//                    {cmd: "help", lang}             the manual
//   window -> page   {cmd: "downloadSaved", name, suggested, ok}  the Save dialog of a download ended (ok false: cancelled)
//                    {cmd: "openRun", name, run, path, analysis, info}  an experiment file (.pkd) was opened (a double-click
//                                                    on it): its run as GET /api/run gives one, its saved analysis (or null)
//                    {cmd: "focus"}                  the window was brought to the front by a second start
//                    {cmd: "showView", view}         show a part of the shell: "settings", "about", "update" (About and a
//                                                    check for updates), "help" (the tray's menu: "<exe> --view <view>")
// Before the page's own script runs, window.PKHost = {window: true, user, pc, edition, recordsHere} tells the page where
// it is shown.
//
// The messages of the desktop features (project files, PDF, autosave, updates) stand at "Desktop features" below. What
// the page asks there is not believed - it shows data from files of other people: the window writes without a dialog
// only into project files it handed out itself, opens and shows in Explorer only files of its own lists (HostGrants.cs),
// hands only web and mail links to Windows, and installs only the update its own check found (Updater.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SAAControl
{
    public sealed class MainWindow : Form
    {
        readonly string appName;
        readonly string url;
        readonly string userDir;               // this Windows user's window folder
        readonly string profile;               // the web control's folder in it
        readonly IList<string> carryOverFrom;
        readonly string placementFile, firstPlacement;
        WebView2 view;
        bool closeConfirmed;                   // the page has been left (or may be): the window may close
        bool closeAsked;                       // the page is being asked whether it may be left
        bool stopAsked;                        // the user agreed that closing stops recording
        string restartAfterClose;              // gone back to this version by hand: the window starts again once closed
        readonly Timer closeTimeout = new Timer { Interval = 8000 };
        ulong? pageNavigation;                 // the latest navigation to the page itself
        readonly Timer reload = new Timer { Interval = 3000 };    // the page could not be loaded: it is tried again
        readonly List<string> toOpen = new List<string>();        // experiment files to show once the page is there
        bool pageReady;                        // the page has loaded
        readonly Timer opening = new Timer { Interval = 700 };    // (the page's own start is given a moment)
        readonly List<string> toOpenLocal = new List<string>();   // local files/folders to open in standalone desktop mode
        string currentFolder;                  // the folder of the experiment the page shows: downloads are saved there
        string currentFile;                    // that experiment's file (null: none shown)
        string lastExportFolder;               // last folder chosen in SaveFileDialog (PDF/project exports)
        readonly Exports exports = new Exports();  // where an export's Save dialog starts; the file the last one went to
        double savedZoom = 1.0;                // persisted WebView2 ZoomFactor
        bool isFullscreen;
        FormBorderStyle prevBorderStyle = FormBorderStyle.Sizable;
        FormWindowState prevWindowState = FormWindowState.Normal;
        Rectangle prevBounds;
        CoreWebView2Environment wvEnv;         // shared WebView2 environment (reused for hidden PrintToPdfAsync)
        bool updateCheckStarted;
        UpdateResult pendingUpdate;            // what this window's own last check found: the only thing "Update now" installs
        bool installingUpdate;                 // an update is being downloaded (a second "Update now" does nothing)
        readonly System.Threading.CancellationTokenSource gone = new System.Threading.CancellationTokenSource();   // the window closed: a download ends
        string hostScript;                     // the script that sets window.PKHost (made again when a setting in it changes)
        readonly HostGrants grants = new HostGrants();            // the project files this window handed to the page
        readonly LatestFile autosave;          // the page's autosave copy, written in the background
        readonly PageFailures failures = new PageFailures();     // the web control's failures (it is repaired a few times)
        bool gaveUp;                           // too many of them: the window says so and waits for "Try again"

        /// <summary>The Experiments folder of the program's data folder (the page asks the window to open it in Explorer).</summary>
        public string ExperimentsFolder { get; set; }

        /// <summary>This process records (the program without its service): closing the window stops recording, so the
        /// user is asked first.</summary>
        public bool RecordsHere { get; set; }

        /// <summary>True for standalone Plate Kinetics Analysis (and Live installed in Analysis-only mode).</summary>
        public bool Standalone { get; set; }

        /// <summary>True when running in Analysis-only mode (drives GitHub updater repo selection).</summary>
        public bool AnalysisOnly { get; set; }

        /// <summary>Optional virtual host name mapped to VirtualHostFolder (avoids binding any local TCP port).</summary>
        public string VirtualHostName { get; set; }

        /// <summary>Local folder mapped to VirtualHostName.</summary>
        public string VirtualHostFolder { get; set; }

        /// <summary>Current app version string for GitHub update checks.</summary>
        public string CurrentVersion { get; set; }

        // "Leave this page? Unsaved changes may be lost." (asked instead of Edge's "Leave site?")
        const string LeaveQuestion = "\u79bb\u5f00\u6b64\u9875\uff1f\u672a\u4fdd\u5b58\u7684\u66f4\u6539\u53ef\u80fd\u4f1a\u4e22\u5931\u3002\n" +
                                     "Leave this page? Unsaved changes may be lost.";
        // "Closing this window stops recording: runs that are measuring are not recorded until the program is started
        // again (the instrument software goes on). Close it anyway?"
        const string StopQuestion = "\u5173\u95ed\u8fd9\u4e2a\u7a97\u53e3\u4f1a\u505c\u6b62\u8bb0\u5f55\uff1a\u5728\u518d\u6b21\u542f\u52a8\u672c\u7a0b\u5e8f\u4e4b\u524d\uff0c" +
                                    "\u6b63\u5728\u6d4b\u91cf\u7684\u5b9e\u9a8c\u4e0d\u4f1a\u88ab\u8bb0\u5f55\uff08\u4eea\u5668\u8f6f\u4ef6\u7167\u5e38\u8fd0\u884c\uff09\u3002\u4ecd\u7136\u5173\u95ed\u5417\uff1f\n\n" +
                                    "Closing this window stops recording: runs that are measuring are not recorded until the program is started " +
                                    "again (the instrument software goes on). Close it anyway?";

        /// <summary>Set when the web control could not be started (the window shows why: StartupPanel).</summary>
        public Exception StartFailure { get; private set; }

        /// <summary>The user chose "Open in the browser" after the page could not be shown: the host opens it there.</summary>
        public bool BrowserFallback { get; private set; }

        /// <summary>The folders and files of the window's commands (the host sets them): the program's log folder, its
        /// settings file, its data folder, and the file of the local server's token (the recording program).</summary>
        public string LogFolder { get; set; }
        public string SettingsFilePath { get; set; }
        public string DataFolder { get; set; }
        public string TokenFile { get; set; }

        /// <summary>The desktop analysis program's settings (it has no local server: the page reaches them with
        /// {cmd: "api"}); null in the recording program.</summary>
        public SettingsStore ProgramSettings { get; set; }

        /// <summary>"custom": the page draws the title bar (TitleBar.cs); "system": Windows' own. Set before the window shows.</summary>
        public string TitleBarMode { get; set; } = "system";

        bool customFrame;                      // the page's title bar is in use
        CaptionButtons caption;                // its minimize, maximize and close buttons

        /// <summary>The background service had not answered yet when the window was made (the installed program, just after
        /// Windows started): the window opens with "Waiting for the background service" instead of an empty page.</summary>
        public bool WaitsForService { get; set; }

        /// <summary>The window's process before this one did not end cleanly: the page is told once it is there.</summary>
        public bool LastRunUnclean { get; set; }

        bool closeChoiceAsked;                 // the user chose what closing does just now (no second note)
        StartupPanel startupPanel;             // why the page is not there, instead of a blank window
        int loadFailures;                      // loads of the page in a row that failed

        /// <param name="userDir">this Windows user's window folder (System\users\&lt;user&gt;)</param>
        /// <param name="profile">the web control's folder in it: "webview" for the program's own window, another for a
        /// window opened on another running instance</param>
        /// <param name="carryOverFrom">profiles of earlier versions, the first that is there is carried over (null: none)</param>
        /// <param name="firstPlacement">the window's size and place of an earlier version, used while this user has none</param>
        public MainWindow(string appName, string url, string userDir, string profile = "webview", IList<string> carryOverFrom = null, string firstPlacement = null)
        {
            this.appName = appName;
            this.url = url;
            this.userDir = userDir;
            this.profile = profile;
            this.carryOverFrom = carryOverFrom ?? new List<string>();
            this.firstPlacement = firstPlacement;
            placementFile = Path.Combine(userDir, profile == "webview" ? "window.json" : profile + "-window.json");
            autosave = new LatestFile(AutosaveFilePath);
            Text = InstallShared.DisplayName(appName);   // the program's name stays the window's title (the page's names the analysis page)
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            var area = Screen.PrimaryScreen.WorkingArea;
            // the window counts the screen's own pixels (it follows the screen's scale, see app.manifest), the Edge
            // window's sizes were for a screen at 100 %: they grow with the scale, but never beyond the screen
            Size Scaled(int width, int height) =>
                new Size(Math.Min(width * DeviceDpi / 96, area.Width), Math.Min(height * DeviceDpi / 96, area.Height));
            Size = Scaled(1500, 950);              // the Edge window's first size
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = WindowPlacement.Minimum(DeviceDpi, area);
            RestorePlacement();
            // (3.24.3) full screen is never restored: nothing on the screen said how to leave it; a window that was in full
            // screen opens maximized (RestorePlacement)
            view = NewView();
            Controls.Add(view);
            Load += async (s, e) =>
            {
                // (the start waited for the service in vain: the window says at once what it waits for, not after 3 loads)
                if (WaitsForService) ShowStartupProblem(false, "the background service did not answer when the window opened");
                await StartAsync();
            };
            FormClosing += OnClosing;
            closeTimeout.Tick += (s, e) => { closeTimeout.Stop(); closeConfirmed = true; Close(); };   // a page that does not answer
            slowTimer.Tick += (s, e) => OfferReload();
            reload.Tick += (s, e) =>
            {
                reload.Stop();
                if (closeAsked || closeConfirmed || IsDisposed) return;
                try { view.CoreWebView2?.Navigate(url); } catch (Exception) { }
            };
            opening.Tick += (s, e) =>
            {
                opening.Stop();
                if (!pageReady || closeAsked || closeConfirmed || IsDisposed) return;
                var files = toOpen.ToList();
                toOpen.Clear();
                foreach (string file in files) ShowRun(file);
                ShowPendingView();
                if (toOpenLocal.Count > 0)
                {
                    var local = toOpenLocal.ToList();
                    toOpenLocal.Clear();
                    SendLocalPaths(local);
                }
            };
            AllowDrop = true;
            DragEnter += (s, e) =>
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += (s, e) =>
            {
                if (e.Data != null && e.Data.GetData(DataFormats.FileDrop) is string[] dropped && dropped.Length > 0)
                    OpenLocalPaths(dropped);
            };
        }

        static WebView2 NewView() => new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.White };

        /// <summary>A request of a second start that is a part of the shell to show, not a file: "view:settings".</summary>
        public const string ViewPrefix = "view:";
        string pendingView;                    // a part of the shell to show once the page is there

        /// <summary>Show experiment files (.pkd) or project files (.pkproj) in the page, once it is there; a request
        /// "view:settings" shows that part of the shell.</summary>
        public void Open(IEnumerable<string> files)
        {
            foreach (string file in files ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(file)) continue;
                if (file.StartsWith(ViewPrefix, StringComparison.Ordinal))
                {
                    pendingView = file.Substring(ViewPrefix.Length);
                    if (pageReady && IsHandleCreated) opening.Start();       // (the shell is given its moment, as for files)
                    continue;
                }
                if (file.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase) && !Standalone && !PkFile.IsProject(file)) toOpen.Add(file);
                else toOpenLocal.Add(file);
            }
            if ((toOpen.Count > 0 || toOpenLocal.Count > 0) && pageReady && IsHandleCreated) opening.Start();
        }

        /// <summary>Open local files or folders (.pkd, .pkproj, .json, .xlsx, .csv, .txt, .qps, .ruc) in standalone mode.</summary>
        public void OpenLocalPaths(IEnumerable<string> paths)
        {
            foreach (string p in paths ?? Enumerable.Empty<string>())
                if (!string.IsNullOrWhiteSpace(p)) toOpenLocal.Add(p);
            if (toOpenLocal.Count > 0 && pageReady && IsHandleCreated) opening.Start();
        }

        void ShowPendingView()
        {
            if (pendingView == null) return;
            Post(new Dictionary<string, object> { ["cmd"] = "showView", ["view"] = pendingView });
            pendingView = null;
        }

        void Post(Dictionary<string, object> message)
        {
            try { view.CoreWebView2?.PostWebMessageAsJson(Json.Serialize(message, ensureAscii: false)); }
            catch (Exception error) { Log.Warning("a message to the page could not be sent (" + error.Message + ")"); }
        }

        /// <summary>The run of an experiment file to the page: {cmd: "openRun", name: the file's name, run, path, analysis, info}.
        /// The file is read on a thread of the pool (a large run must not hold the window), then shown on the window's.</summary>
        void ShowRun(string file)
        {
            Task.Run(() =>
            {
                PkFile.Contents read = null;
                Exception failed = null;
                try { read = PkFile.ReadFile(file, true, true); }
                catch (Exception error) { failed = error; }
                try { BeginInvoke(new Action(() => ShowRead(file, read, failed))); }
                catch (Exception) { }                  // (the window went meanwhile)
            });
        }

        void ShowRead(string file, PkFile.Contents read, Exception failed)
        {
            try
            {
                if (failed != null) throw failed;
                if (!ChecksumOk(file, read)) return;
                Taskbar.AddRecent(file);
                grants.GrantExperiment(file);
                Post(new Dictionary<string, object>
                {
                    ["cmd"] = "openRun", ["name"] = Path.GetFileNameWithoutExtension(file), ["run"] = read.Run, ["path"] = file,
                    ["analysis"] = read.Analysis, ["info"] = read.Info,
                });
                Log.Info("the experiment file " + file + " is shown in the page");
            }
            catch (Exception error)
            {
                Log.Warning("the experiment file " + file + " cannot be shown (" + error.Message + ")");
                string why = error is NewerFormatException newer ? newer.MessageZh + "\n" + error.Message : error.Message;
                // "This file cannot be opened:" (in the language of the program's dialogs and its tray)
                if (error is NewerFormatException newerFile) why = Runtime.Say(newerFile.MessageZh, error.Message);
                MessageBox.Show(this, Runtime.Say("\u65e0\u6cd5\u6253\u5f00\u8fd9\u4e2a\u6587\u4ef6\uff1a\n", "This file cannot be opened:\n") + file +
                                "\n\n" + why, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>An experiment file whose raw data do not have the checksum in it (they were changed after the run): the
        /// user is asked whether to open it all the same. True: open it.</summary>
        bool ChecksumOk(string file, PkFile.Contents read)
        {
            try
            {
                PkFile.CheckHash(read);
                return true;
            }
            catch (InvalidDataException)
            {
                Log.Warning("the raw data of " + file + " do not have their checksum: they were changed after the run");
                // "The raw data in this file were changed after the run (their checksum does not match). Open it anyway?",
                // with the buttons "Open anyway" and "Cancel" (WindowDialogs.cs)
                return FileQuestion.Checksum(this, Text, file) == FileQuestion.Open;
            }
        }

        /// <summary>The file changed since this window read or wrote it: FileQuestion.SaveAs, Overwrite or Cancel - a question
        /// with buttons of these names, as the page asks it in a browser (WindowDialogs.cs).
        /// keepsBak: whether the version before stays beside it (a project file: as "Keep the version before" says).</summary>
        string AskChanged(string file, bool keepsBak = true) => FileQuestion.Changed(this, Text, file, keepsBak);

        /// <summary>Explorer on the Experiments folder, or on the folder of one of its files with the file selected.</summary>
        void OpenFolder(string file)
        {
            string folder = ExperimentsFolder;
            if (string.IsNullOrEmpty(folder)) return;
            string arguments;
            if (string.IsNullOrWhiteSpace(file))
            {
                try { Directory.CreateDirectory(folder); } catch (Exception) { }
                arguments = "\"" + (Directory.Exists(folder) ? folder : Path.GetDirectoryName(folder)) + "\"";
            }
            else
            {
                string full = Experiments.ResolveIn(folder, file);
                if (full == null) return;              // not in Experiments: not opened
                if (File.Exists(full)) arguments = "/select,\"" + full + "\"";
                else if (Directory.Exists(full)) arguments = "\"" + full + "\"";
                else if (Directory.Exists(Path.GetDirectoryName(full))) arguments = "\"" + Path.GetDirectoryName(full) + "\"";
                else return;
            }
            try { Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = true }); }
            catch (Exception error) { Log.Warning("Explorer could not be opened (" + error.Message + ")"); }
        }

        /// <summary>Settings > Data > "Show the old folder": Explorer on the data folder of before the last move, as the program
        /// knows it (the page's word for a path is not taken). Answered {cmd: "oldDataFolderOpened", ok, error, errorZh}.</summary>
        void OpenOldDataFolder()
        {
            string old = DataMove.OldFolderFor(Files.ProgramDir, DataFolder);
            if (old != null) OpenInExplorer(old);
            else Log.Warning("the old data folder was asked for, but there is none (deleted or moved)");
            Post(new Dictionary<string, object>
            {
                ["cmd"] = "oldDataFolderOpened", ["ok"] = old != null,
                ["error"] = old != null ? null : "The old data folder is not there any more (it was deleted or moved).",
                // "The old data folder is not there any more (it was deleted or moved)."
                ["errorZh"] = old != null ? null : "\u65e7\u7684\u6570\u636e\u6587\u4ef6\u5939\u5df2\u7ecf\u4e0d\u5728\u4e86\uff08\u88ab\u5220\u9664\u6216\u79fb\u8d70\u4e86\uff09\u3002",
            });
        }

        /// <summary>An experiment of Experiments (its .pkd and .xlsx, with their .bak) to the Recycle Bin.</summary>
        void Recycle(string file)
        {
            string full = Experiments.ResolveIn(ExperimentsFolder, file ?? "");
            string error = null;
            if (full == null || !full.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase)) error = "not a .pkd file in the Experiments folder";
            else if (!File.Exists(full)) error = "the file is not there";
            else
            {
                var files = Experiments.Companions(full);
                if (!RecycleBin.Send(files)) error = "the files could not be moved to the Recycle Bin";
                else Log.Info("moved to the Recycle Bin: " + string.Join(", ", files.Select(Path.GetFileName)));
            }
            Post(new Dictionary<string, object> { ["cmd"] = "recycled", ["file"] = file, ["ok"] = error == null, ["error"] = error });
        }

        /// <summary>The analysis into a .pkd that lies outside Experiments (opened from a stick, a share, an e-mail): the
        /// window, as the user, writes it (raw data copied byte for byte). One in Experiments is the program's to write
        /// (POST /api/analysis), so that its copy in System stays the same.</summary>
        void SaveAnalysisTo(string path, Dictionary<string, object> analysis)
        {
            string error = null, savedAt = null;
            try
            {
                if (string.IsNullOrWhiteSpace(path) || analysis == null) error = "no file or no analysis";
                else
                {
                    string full = Path.GetFullPath(path);
                    string inside = string.IsNullOrEmpty(ExperimentsFolder) ? null : Path.GetFullPath(ExperimentsFolder).TrimEnd('\\') + "\\";
                    if (!full.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) error = "not a .pkd file";
                    else if (inside != null && full.StartsWith(inside, StringComparison.OrdinalIgnoreCase)) error = "inside the Experiments folder: saved by the program (POST /api/analysis)";
                    else if (!grants.MayWriteAnalysis(full))
                    {
                        // (only an experiment file this window opened: the page's word for a path is not taken)
                        error = "not an experiment file this window opened";
                        Log.Warning("the page asked to save an analysis into " + full + ", which this window did not open: not saved");
                    }
                    else
                    {
                        if (grants.ChangedSince(full))
                        {
                            string choice = AskChanged(full);
                            // (Save as: answered under the path the page asked about, which it waits for; savedTo says where)
                            if (choice == FileQuestion.SaveAs) { SaveExperimentAs(full, Path.GetFileName(full), analysis, null, path); return; }
                            if (choice != FileQuestion.Overwrite)
                            {
                                Post(new Dictionary<string, object> { ["cmd"] = "analysisSaved", ["path"] = path, ["ok"] = false, ["cancelled"] = true });
                                return;
                            }
                        }
                        var read = PkFile.ReadFile(full, true, false, true);
                        var kept = Experiments.Normalized(analysis, Session.UserOnMachine(Session.ThisUser()));
                        SafeFile.Write(full, PkFile.WithAnalysis(read, kept), PkFile.Validate, keepBackup: true, hideBackup: true);
                        grants.Stamp(full);
                        savedAt = kept["savedAt"] as string;
                        Log.Info("the analysis was saved into " + full);
                    }
                }
            }
            catch (Exception failure)
            {
                error = failure is NewerFormatException newer ? newer.Message : failure.Message;
                Log.Warning("the analysis could not be saved into " + path + " (" + failure.Message + ")");
            }
            Post(new Dictionary<string, object> { ["cmd"] = "analysisSaved", ["path"] = path, ["ok"] = error == null, ["savedAt"] = savedAt, ["error"] = error });
        }

        /// <summary>"Save as" of an experiment (the page: a workspace that is one experiment): asks where, and writes the
        /// experiment file at source there with the page's analysis - raw data copied byte for byte, as SaveAnalysisTo
        /// does it; never into the Experiments folder (the program's to write). given: the file as the page holds it, for
        /// one whose place the window does not know (dropped on the page). Answered {cmd: "analysisSaved", path, savedTo,
        /// name, ok, savedAt, cancelled, error}: path is replyPath when given (the file the page asked to save into, whose
        /// answer it waits for), savedTo the file written.</summary>
        /// <summary>Where a "Save as" dialog begins (the page's settings: documents, desktop, downloads); null: the folder of
        /// the last save.</summary>
        static string StartFolder(string startIn)
        {
            try
            {
                switch (startIn)
                {
                    case "documents": return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    case "desktop": return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    case "downloads":
                        if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out IntPtr path) == 0)
                            try { return Marshal.PtrToStringUni(path); } finally { Marshal.FreeCoTaskMem(path); }
                        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                    default: return null;
                }
            }
            catch (Exception) { return null; }
        }

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        void SaveExperimentAs(string source, string suggestedName, Dictionary<string, object> analysis, string startIn = null, string replyPath = null,
                              byte[] given = null)
        {
            string error = null, savedAt = null, target = null;
            try
            {
                if (analysis == null || (given == null && (string.IsNullOrWhiteSpace(source) || !File.Exists(source))))
                    throw new InvalidOperationException("no experiment file or no analysis");
                string from = given == null ? Path.GetFullPath(source) : null;
                string name = "experiment.pkd";
                try { if (!string.IsNullOrWhiteSpace(suggestedName)) name = Path.GetFileName(suggestedName); } catch (Exception) { }
                using (var dlg = new SaveFileDialog
                {
                    // (DefaultExt "pkd": a bare name typed becomes a .pkd, never an old .pk the program no longer opens)
                    FileName = name, OverwritePrompt = true, AddExtension = true, DefaultExt = "pkd", RestoreDirectory = true,
                    Filter = FileTypes.Pkd,
                })
                {
                    string first = StartFolder(startIn);
                    if (first != null && Directory.Exists(first)) dlg.InitialDirectory = first;
                    else if (lastExportFolder != null && Directory.Exists(lastExportFolder)) dlg.InitialDirectory = lastExportFolder;
                    else if (from != null) { try { dlg.InitialDirectory = Path.GetDirectoryName(from); } catch (Exception) { } }
                    if (dlg.ShowDialog(this) != DialogResult.OK)
                    {
                        Post(new Dictionary<string, object> { ["cmd"] = "analysisSaved", ["ok"] = false, ["cancelled"] = true, ["path"] = replyPath ?? source });
                        return;
                    }
                    target = Path.GetFullPath(dlg.FileName);
                }
                string inside = string.IsNullOrEmpty(ExperimentsFolder) ? null : Path.GetFullPath(ExperimentsFolder).TrimEnd('\\') + "\\";
                if (inside != null && target.StartsWith(inside, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("inside the Experiments folder: that is the program's to write");
                PkFile.Contents read;
                if (given == null) read = PkFile.ReadFile(from, true, false, true);
                else { using (var bytes = new MemoryStream(given, false)) read = PkFile.Read(bytes, true, false, true); }
                var kept = Experiments.Normalized(analysis, Session.UserOnMachine(Session.ThisUser()));
                SafeFile.Write(target, PkFile.WithAnalysis(read, kept), PkFile.Validate, keepBackup: File.Exists(target), hideBackup: true);
                grants.GrantExperiment(target);
                savedAt = kept["savedAt"] as string;
                lastExportFolder = Path.GetDirectoryName(target);
                RememberRecent(target);
                Log.Info("the experiment " + (from ?? suggestedName) + " was saved with its analysis as " + target);
            }
            catch (Exception failure)
            {
                error = failure is NewerFormatException newer ? newer.Message : failure.Message;
                Log.Warning("the experiment could not be saved as a new file (" + failure.Message + ")");
            }
            Post(new Dictionary<string, object> { ["cmd"] = "analysisSaved", ["path"] = replyPath ?? target ?? source, ["savedTo"] = error == null ? target : null,
                ["name"] = target != null ? Path.GetFileName(target) : null, ["ok"] = error == null, ["savedAt"] = savedAt, ["error"] = error });
        }

        /// <summary>"Choose..." of the backup folder (Settings): Windows' folder dialog. A folder on a network drive letter is
        /// given as its network path (\\server\share\...): the background service does not see a user's drive letters.
        /// Answered {cmd: "backupFolderPicked", path} (path null: cancelled).</summary>
        void PickBackupFolder(string start)
        {
            string chosen = null;
            try
            {
                using (var dialog = new FolderBrowserDialog
                {
                    ShowNewFolderButton = true,
                    // "Choose the backup folder: another disk, a USB disk or a network folder"
                    Description = Runtime.Say("\u9009\u62e9\u5907\u4efd\u6587\u4ef6\u5939\uff1a\u53e6\u4e00\u5757\u786c\u76d8\u3001U \u76d8\u6216\u7f51\u7edc\u6587\u4ef6\u5939",
                                              "Choose the backup folder: another disk, a USB disk or a network folder"),
                })
                {
                    try { if (!string.IsNullOrWhiteSpace(start) && Directory.Exists(start)) dialog.SelectedPath = start; } catch (Exception) { }
                    if (dialog.ShowDialog(this) == DialogResult.OK) chosen = NetworkPath(dialog.SelectedPath);
                }
            }
            catch (Exception error) { Log.Warning("the folder dialog could not be shown (" + error.Message + ")"); }
            Post(new Dictionary<string, object> { ["cmd"] = "backupFolderPicked", ["path"] = chosen });
        }

        /// <summary>A path on a network drive letter as its network path (\\server\share\...); any other path as it is.</summary>
        public static string NetworkPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 2 || path[1] != ':') return path;
            try
            {
                var buffer = new System.Text.StringBuilder(1024);
                int size = buffer.Capacity;
                if (WNetGetConnectionW(path.Substring(0, 2), buffer, ref size) == 0 && buffer.Length > 0)
                    return buffer.ToString().TrimEnd('\\') + path.Substring(2);
            }
            catch (Exception) { }
            return path;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        static extern int WNetGetConnectionW(string localName, System.Text.StringBuilder remoteName, ref int length);

        /// <summary>A message of the page (only of the program's own page).</summary>
        void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                if (!e.Source.StartsWith(url, StringComparison.OrdinalIgnoreCase)) return;
                if (!(Json.Parse(e.WebMessageAsJson) is Dictionary<string, object> message)) return;
                if (!message.TryGetValue("cmd", out object cmd) || !(cmd is string command)) return;
                string Field(string key) => message.TryGetValue(key, out object v) ? v as string : null;
                switch (command)
                {
                    case "openFolder": OpenFolder(Field("file")); break;
                    case "openOldDataFolder": BeginInvoke(new Action(OpenOldDataFolder)); break;
                    case "recycle": Recycle(Field("file")); break;
                    case "currentExperiment":
                    {
                        string full = string.IsNullOrWhiteSpace(Field("file")) ? null : Experiments.ResolveIn(ExperimentsFolder, Field("file"));
                        currentFolder = full != null ? Path.GetDirectoryName(full) : null;
                        currentFile = full;
                        break;
                    }
                    case "saveAnalysisTo":
                    {
                        string target = Field("path");
                        var analysis = message.TryGetValue("analysis", out object a) ? a as Dictionary<string, object> : null;
                        BeginInvoke(new Action(() => SaveAnalysisTo(target, analysis)));
                        break;
                    }
                    case "language":
                    {
                        // the program's language (the page's choice): the window's dialogs speak it
                        string lang = Field("lang");
                        Runtime.Language = lang == "zh" || lang == "en" ? lang : null;
                        break;
                    }
                    case "help":
                        if (!Help.Open(Field("lang"), Field("topic")))
                            // "The manual is not there (the Help folder beside the program)."
                            MessageBox.Show(this, Runtime.Say("\u627e\u4e0d\u5230\u8bf4\u660e\u4e66\uff08\u7a0b\u5e8f\u65c1\u8fb9\u7684 Help \u6587\u4ef6\u5939\uff09\u3002",
                                                              "The manual is not there (the Help folder beside the program)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        break;
                    case "pageReady":
                        OnPageReadyMessage();
                        break;
                    case "exportPdf":
                    {
                        bool landscape = message.TryGetValue("landscape", out object ls) && ls is bool b && b;
                        var _ = ExportPdfAsync(Field("html"), Field("filename"), landscape, Field("pageSize") == "Letter" ? "Letter" : "A4");
                        break;
                    }
                    case "openLogFolder":
                        BeginInvoke(new Action(() => OpenInExplorer(LogFolder ?? userDir)));
                        break;
                    case "openSettingsFile":
                        BeginInvoke(new Action(OpenSettingsFile));
                        break;
                    case "openDataFolder":
                        BeginInvoke(new Action(() => OpenInExplorer(DataFolder)));
                        break;
                    case "pickFolder":
                    {
                        string purpose = Field("purpose"), start = Field("path");
                        BeginInvoke(new Action(() => PickFolder(purpose, start)));
                        break;
                    }
                    case "titleBar":
                    {
                        Color Read(string key, Color fallback)
                        {
                            try { return message.TryGetValue(key, out object c) && c is string text && System.Text.RegularExpressions.Regex.IsMatch(text, "^#[0-9a-fA-F]{6}$") ? ColorTranslator.FromHtml(text) : fallback; }
                            catch (Exception) { return fallback; }
                        }
                        Color background = Read("background", SystemColors.Control), foreground = Read("foreground", SystemColors.ControlText);
                        BeginInvoke(new Action(() =>
                        {
                            if (caption == null) return;
                            caption.Theme(background, foreground);
                            BackColor = background;            // (the strip above the page)
                        }));
                        break;
                    }
                    case "clearCache":
                    {
                        // the web control's caches (privacy; the page's own saved settings and autosave stay)
                        var core = view.CoreWebView2;
                        if (core != null)
                        {
                            var kinds = CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage | CoreWebView2BrowsingDataKinds.ServiceWorkers;
                            var cleared = core.Profile.ClearBrowsingDataAsync(kinds);
                            cleared.ContinueWith(t => BeginInvoke(new Action(() => Post(new Dictionary<string, object> { ["cmd"] = "cacheCleared", ["ok"] = !t.IsFaulted }))));
                            Log.Info("the web control's caches were cleared (asked by the page)");
                        }
                        break;
                    }
                    case "rollback":
                        BeginInvoke(new Action(RollBack));
                        break;
                    case "packReport":
                    {
                        // {preview: true}: what would go in, listed first ({cmd: "reportPreview"}); nothing is written
                        bool preview = message.TryGetValue("preview", out object pr) && pr is bool p && p;
                        BeginInvoke(new Action(() => PackReport(preview)));
                        break;
                    }
                    case "pageError":
                    {
                        // a failure of the page that none of it handled (the page said it in plain words): its technical
                        // text, for "Pack a report" - one line, cut to 2000 characters (the page sends 20 at most)
                        string text = (Field("text") ?? "").Replace("\r", " ").Replace("\n", " | ");
                        Log.Warning("the page: " + (text.Length > 2000 ? text.Substring(0, 2000) : text));
                        break;
                    }
                    case "restartService":
                        BeginInvoke(new Action(RestartService));
                        break;
                    case "api":
                        BeginInvoke(new Action(() => AnswerApi(message)));
                        break;
                    case "pickBackupFolder":
                    {
                        string start = Field("path");
                        BeginInvoke(new Action(() => PickBackupFolder(start)));
                        break;
                    }
                    case "pickProjectFile":
                        BeginInvoke(new Action(PickProjectFile));
                        break;
                    case "pickDataFiles":
                        BeginInvoke(new Action(PickDataFiles));
                        break;
                    case "openRecent":
                    {
                        // only a file of the list the window keeps itself, or one it handed out in this session (F5 reads
                        // a project again after it left the list): the page's word for a path is not taken. What cannot
                        // be opened is said to the page ({cmd: "openRecentFailed"}), which then waits no more.
                        string recent = Field("path");
                        if (HostGrants.InList(recent, RecentPaths()) || grants.Granted(recent)) OpenRecent(recent);
                        else if (!string.IsNullOrWhiteSpace(recent))
                        {
                            Log.Warning("the page asked to open a file that is not among the recent files: not opened");
                            TellOpenFailed(recent, "This file is not among the recent files: open it with Open.",
                                           "\u8fd9\u4e2a\u6587\u4ef6\u4e0d\u5728\u6700\u8fd1\u6253\u5f00\u7684\u6587\u4ef6\u91cc\uff0c\u8bf7\u7528\u201c\u6253\u5f00\u201d\u6253\u5f00\u5b83\u3002");
                        }
                        break;
                    }
                    case "revealFile":
                        // only a recent file, or a project file the window handed out
                        if (grants.MayReveal(Field("path"), RecentPaths())) RevealFile(Field("path"));
                        else if (!string.IsNullOrWhiteSpace(Field("path"))) Log.Warning("the page asked to show a file in Explorer that this window did not hand out: not shown");
                        break;
                    case "revealLastExport":
                    {
                        // only the file this window saved last (the page names none); its folder while it is being written
                        var shown = exports.Reveal();
                        if (shown != null) RevealFile(shown.Value.Path);       // (a file selected; a folder opened)
                        break;
                    }
                    case "pinRecent":
                    case "removeRecent":
                    case "recentMax":
                    {
                        string recentPath = Field("path");
                        object value = command == "recentMax" ? (message.TryGetValue("n", out object n) ? n : null) : message.TryGetValue("pinned", out object pv) ? pv : null;
                        BeginInvoke(new Action(() => ChangeRecent(command, recentPath, value)));
                        break;
                    }
                    case "clearRecent":
                    {
                        // the pinned files stay (the question says so): only the others leave the list
                        var pinnedOnly = LoadRecent().Where(d => (bool)d["pinned"]).ToList();
                        SaveRecent(pinnedOnly);
                        TellRecent(pinnedOnly);
                        break;
                    }
                    case "saveProjectFile":
                    {
                        string startIn = Field("startIn");
                        // (keepPrevious false: the version before is not kept beside the file - the page's setting)
                        keepPrevious = !(message.TryGetValue("keepPrevious", out object kp) && kp is bool keep && !keep);
                        // notInto: the files of the projects open in the page ("Save a copy of this dataset..." never goes there)
                        var notInto = message.TryGetValue("notInto", out object ni) && ni is List<object> nl ? nl.OfType<string>().ToList() : null;
                        BeginInvoke(new Action(() => SaveProjectFile(Field("path"), Field("suggestedName"), Field("text"), Field("base64"), startIn, notInto)));
                    }
                        break;
                    case "saveExperimentAs":
                        {
                            var analysis = message.TryGetValue("analysis", out object an) ? an as Dictionary<string, object> : null;
                            string source = Field("source"), suggested = Field("suggestedName"), startIn = Field("startIn");
                            // (no source: the file as the page holds it - one dropped on the page)
                            byte[] given = null;
                            try { if (string.IsNullOrWhiteSpace(source) && Field("base64") != null) given = Convert.FromBase64String(Field("base64")); }
                            catch (FormatException) { }
                            BeginInvoke(new Action(() => SaveExperimentAs(source, suggested, analysis, startIn, null, given)));
                        }
                        break;
                    case "autosaveWrite":
                        autosave.Write(Field("json"));     // (the whole project: written in the background)
                        break;
                    case "zoom":
                    {
                        bool reset = message.TryGetValue("reset", out object r) && r is bool rb && rb;
                        double delta = message.TryGetValue("delta", out object d) && d != null ? Convert.ToDouble(d) : 0;
                        // {to: 1.25}: the zoom as a value (the page's setting), else a step or the reset
                        double? to = message.TryGetValue("to", out object t) && t != null ? Convert.ToDouble(t, System.Globalization.CultureInfo.InvariantCulture) : (double?)null;
                        BeginInvoke(new Action(() => ApplyZoom(to ?? (reset ? 1.0 : savedZoom + delta))));
                        break;
                    }
                    case "toggleFullscreen":
                        BeginInvoke(new Action(ToggleFullscreen));
                        break;
                    case "taskbar":
                    {
                        // the button's progress bar (an export of the page): {progress: 0-100 | null, state}
                        int? percent = message.TryGetValue("progress", out object pr) && pr != null ? (int?)Convert.ToInt32(Convert.ToDouble(pr)) : null;
                        string state = Field("state") ?? Taskbar.Normal;
                        BeginInvoke(new Action(() => Taskbar.Progress(Handle, percent, state)));
                        break;
                    }
                    case "attention":
                    {
                        // the button's badge: {level: "none" | "warning" | "error", count}
                        string level = Field("level") ?? "none";
                        int count = message.TryGetValue("count", out object c) && c != null ? Convert.ToInt32(Convert.ToDouble(c)) : 0;
                        BeginInvoke(new Action(() => Taskbar.Badge(Handle, level, count)));
                        break;
                    }
                    case "checkUpdate":
                    {
                        bool manual = message.TryGetValue("manual", out object mn) && mn is bool mb && mb;
                        var _ = RunUpdateCheckAsync(manual);
                        break;
                    }
                    case "installUpdate":
                    {
                        // (only the version is read: an address or a hash in the message is not looked at)
                        var _ = RunInstallUpdateAsync(Field("version"));
                        break;
                    }
                    case "dismissUpdate":
                    {
                        // "Skip this version": into the settings' skipped versions too (the settings view lists them)
                        string skipped = Field("version");
                        Updater.DismissVersion(appName, skipped);
                        Task.Run(() => SkipVersion(skipped));
                        break;
                    }
                    case "cancelUpdate":
                        try { updateCancel?.Cancel(); } catch (Exception) { }
                        break;
                    case "setAutoUpdate":
                    {
                        if (message.TryGetValue("on", out object ao) && ao is bool autoOn)
                        {
                            Updater.SetAutoCheck(appName, autoOn);
                            if (prefs != null) prefs.AutoCheck = autoOn;
                            Task.Run(() => ChangeSettings(new Dictionary<string, object> { ["update"] = new Dictionary<string, object> { ["autoCheck"] = autoOn } }));
                            var _ = RenewHostInfoAsync();      // (a page loaded again reads the setting from window.PKHost)
                        }
                        break;
                    }
                }
            }
            catch (Exception error) { Log.Warning("a message of the page could not be handled (" + error.Message + ")"); }
        }

        /// <summary>The web control's own right-click menu (where the page shows none of its own): cut, copy, paste, select
        /// all, copy or save an image stay; the browser's items - Back, Refresh, Save as, Print, Inspect ... - are taken
        /// out (ContextMenus in WindowRules.cs). With nothing left there is no menu.</summary>
        void OnContextMenu(object sender, CoreWebView2ContextMenuRequestedEventArgs e)
        {
            try
            {
                var items = e.MenuItems;
                var kept = ContextMenus.Kept(items.Select(item => new KeyValuePair<string, bool>(item.Name, item.Kind == CoreWebView2ContextMenuItemKind.Separator)).ToList());
                for (int i = items.Count - 1; i >= 0; i--)
                    if (!kept.Contains(i)) items.RemoveAt(i);
                if (items.Count == 0) e.Handled = true;
            }
            catch (Exception error)
            {
                // (no menu rather than the browser's)
                Log.Warning("the right-click menu could not be made (" + error.Message + ")");
                try { e.Handled = true; } catch (Exception) { }
            }
        }

        /// <summary>Every download (an export, a figure, a copy of the page) asks where it goes: a "Save as" dialog in the
        /// folder chosen last for an export while the same experiment is shown, else the experiment's folder, else
        /// Experiments (Exports, the PDF's too). Shown after the event has returned; a deferral holds the download
        /// meanwhile.</summary>
        void OnDownload(object sender, CoreWebView2DownloadStartingEventArgs e)
        {
            var deferral = e.GetDeferral();
            string suggested = e.ResultFilePath;
            Action ask = () =>
            {
                string name = "download", saved = null;
                try
                {
                    name = Path.GetFileName(suggested) ?? "download";
                    string extension = Path.GetExtension(name);
                    string folder = exports.StartFolder(currentFile, currentFolder, ExperimentsFolder);
                    using (var dialog = new SaveFileDialog
                    {
                        FileName = name, OverwritePrompt = true, AddExtension = true, RestoreDirectory = true,
                        Filter = FileTypes.Download(extension),
                    })
                    {
                        if (folder != null) dialog.InitialDirectory = folder;
                        if (dialog.ShowDialog(this) == DialogResult.OK)
                        {
                            e.ResultFilePath = dialog.FileName;
                            e.Handled = true;          // (no download bubble: the user chose the place)
                            saved = Path.GetFileName(dialog.FileName);
                            exports.Saved(dialog.FileName, currentFile);
                            Log.Info("a download is saved as " + dialog.FileName);
                        }
                        else e.Cancel = true;
                    }
                }
                catch (Exception error) { Log.Warning("the download could not be asked about (" + error.Message + ")"); }
                finally { try { deferral.Complete(); } catch (Exception) { } }
                // the page says "Exported" only now, and nothing when the dialog was cancelled
                Post(new Dictionary<string, object> { ["cmd"] = "downloadSaved", ["name"] = saved ?? name, ["suggested"] = name, ["ok"] = saved != null });
            };
            try { BeginInvoke(ask); }
            catch (Exception) { try { deferral.Complete(); } catch (Exception) { } }
        }

        /// <summary>A process of the web control failed (PageFailures in WindowRules.cs says what is done): a page whose
        /// own process ended - out of memory, a crash - is loaded again, a web control whose browser process ended is
        /// made again (5 such repairs in 10 minutes; then the window says that it stopped, with "Try again"). A page that
        /// only does not answer - a long import or fit - is never loaded again by itself: it is waited for, and after
        /// half a minute a strip of the window offers "Reload". What the web control repairs by itself is only logged.</summary>
        void OnProcessFailed(WebView2 failed, CoreWebView2ProcessFailedEventArgs e)
        {
            string kind = e.ProcessFailedKind.ToString();
            BeginInvoke(new Action(() =>
            {
                // (failed != view: a web control that was replaced meanwhile)
                if (closeAsked || closeConfirmed || IsDisposed || failed != view) return;
                string action = failures.Next(kind, DateTime.UtcNow);
                switch (action)
                {
                    case PageFailures.Wait:
                        WatchSlowPage();
                        break;
                    case PageFailures.Reload:
                        Log.Warning("the page's process ended (" + kind + "): the page is loaded again");
                        PageAnswers();
                        try { view.CoreWebView2?.Navigate(url); } catch (Exception) { }
                        break;
                    case PageFailures.Recreate:
                        Log.Warning("the web control's process ended (" + kind + "): the web control is made again");
                        RemakeView();
                        break;
                    case PageFailures.GiveUp:
                        Log.Error("the web control failed " + failures.Count + " times in " + PageFailures.Minutes + " minutes (the last: " + kind + "); it is not made again by itself: the window says so");
                        PageAnswers();
                        gaveUp = true;
                        ShowStartupProblem(false, "the web control failed " + failures.Count + " times in " + PageFailures.Minutes + " minutes (the last: " + kind + ")", keepsFailing: true);
                        break;
                    default:
                        Log.Warning("a helper process of the web control ended (" + kind + "): the web control starts it again by itself");
                        break;
                }
            }));
        }

        /// <summary>The web control made again (its browser process ended, the user's "Reload" of a page that does not
        /// answer, "Try again"), and the page loaded in it.</summary>
        void RemakeView()
        {
            PageAnswers();
            try
            {
                var old = view;
                Controls.Remove(old);
                try { old.Dispose(); } catch (Exception) { }
                view = NewView();
                Controls.Add(view);
                pageReady = false;
                var _ = StartAsync();
            }
            catch (Exception error) { Log.Error("the web control could not be made again", error); }
        }

        // ---- a page that does not answer (the web control says so again and again while it lasts)

        Task<string> slowProbe;                // a question to the page: answered once the page answers again
        NoteStrip slowStrip;                   // "The page does not answer ... Reload", along the bottom of the window
        readonly Timer slowTimer = new Timer { Interval = PageFailures.PatienceSeconds * 1000 };

        /// <summary>The page does not answer: nothing is thrown away. The page is asked something; while no answer comes
        /// for half a minute, the window's strip offers to load the page again, and it goes by itself once the answer is
        /// there.</summary>
        void WatchSlowPage()
        {
            if (slowProbe != null) return;         // watched already
            Task<string> probe;
            try { probe = view.CoreWebView2.ExecuteScriptAsync("1"); }
            catch (Exception) { return; }
            Log.Warning("the page does not answer (a long import or fit?): it is waited for, not loaded again");
            slowProbe = probe;
            slowTimer.Start();
            var _ = AwaitSlowPageAsync(probe);
        }

        async Task AwaitSlowPageAsync(Task<string> probe)
        {
            try { await probe; }
            catch (Exception) { }                  // (the page's process ended instead: the web control says that itself)
            if (slowProbe != probe || IsDisposed) return;
            Log.Info("the page answers again");
            PageAnswers();
        }

        /// <summary>The page answers (or is loaded anew): no watch, no strip.</summary>
        void PageAnswers()
        {
            slowProbe = null;
            slowTimer.Stop();
            if (slowStrip != null && slowStrip.Visible) slowStrip.Visible = false;
        }

        void OfferReload()
        {
            slowTimer.Stop();
            if (slowProbe == null || closeAsked || closeConfirmed || IsDisposed) return;
            if (slowStrip == null)
            {
                slowStrip = new NoteStrip();
                slowStrip.Clicked += () =>
                {
                    Log.Warning("the user loads the page again: it did not answer");
                    RemakeView();
                };
                Controls.Add(slowStrip);
            }
            bool service = !RecordsHere && !Standalone && !AnalysisOnly;
            // "The page has not answered for half a minute (a large import or fit can take longer). You can wait: this
            // note goes away once it answers. Or load the page again - changes that are not saved yet may be lost.
            // [Recording goes on either way.]"
            slowStrip.Say("\u9875\u9762\u5df2\u7ecf\u534a\u5206\u949f\u6ca1\u6709\u53cd\u5e94\u4e86\uff08\u5bfc\u5165\u6216\u62df\u5408\u5f88\u5927\u7684\u6570\u636e\u65f6\u4f1a\u66f4\u4e45\uff09\u3002\u53ef\u4ee5\u7ee7\u7eed\u7b49\uff0c\u5b83\u6062\u590d\u4ee5\u540e\u8fd9\u6761\u63d0\u793a\u4f1a\u81ea\u5df1\u6d88\u5931\uff1b\u4e5f\u53ef\u4ee5\u91cd\u65b0\u8f7d\u5165\u9875\u9762\uff0c\u8fd8\u6ca1\u4fdd\u5b58\u7684\u6539\u52a8\u53ef\u80fd\u4f1a\u4e22\u5931\u3002" +
                          (service ? "\u8bb0\u5f55\u4e0d\u53d7\u5f71\u54cd\u3002" : ""),
                          "The page has not answered for half a minute (a large import or fit can take longer). You can wait: this note goes away once it answers. " +
                          "Or load the page again - changes that are not saved yet may be lost." + (service ? " Recording goes on either way." : ""),
                          "\u91cd\u65b0\u8f7d\u5165", "Reload");
        }

        /// <summary>Closing the window leaves the page first, as closing the Edge window did: the page gets its chance to
        /// warn about unsaved work ("Leave site?") and to finish saving. Windows shutting down is never held up. A window
        /// that records (the program without its service) asks first whether recording may stop.</summary>
        void OnClosing(object sender, FormClosingEventArgs e)
        {
            if (!closeConfirmed) SavePlacement();
            if (closeConfirmed || view.CoreWebView2 == null || e.CloseReason == CloseReason.WindowsShutDown
                || e.CloseReason == CloseReason.TaskManagerClosing || StartFailure != null) return;
            // the recording program's window (the service records): what closing does is the user's choice (settings:
            // general.closeAction); neither choice stops recording
            if (e.CloseReason == CloseReason.UserClosing && !RecordsHere && !Standalone && !AnalysisOnly && !closeAsked && restartAfterClose == null)
            {
                string action = ReadCloseAction();
                if (action == "ask")
                {
                    var (choice, remember) = CloseChoice.Ask(this, Text);
                    if (choice == CloseChoice.Cancel) { e.Cancel = true; return; }
                    closeChoiceAsked = true;
                    if (remember) SaveCloseAction(choice);
                    action = choice;
                }
                if (action == "tray")
                {
                    e.Cancel = true;
                    Hide();
                    Log.Info("the window went to the background (the tray icon or the Start menu brings it back)");
                    return;
                }
            }
            if (RecordsHere && !stopAsked && !closeAsked)
            {
                if (MessageBox.Show(this, OneLanguage(StopQuestion), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                stopAsked = true;
            }
            if (closeAsked)
            {
                // closing again while the page has not let go for a while: the page is stuck, close anyway
                if ((DateTime.UtcNow - closeAskedAt).TotalSeconds > 8) { closeConfirmed = true; return; }
                e.Cancel = true;
                return;
            }
            e.Cancel = true;
            closeAsked = true;
            closeAskedAt = DateTime.UtcNow;
            closeTimeout.Start();              // stopped as soon as the page starts leaving (it may then ask "Leave site?")
            view.CoreWebView2.Navigate("about:blank");
        }

        DateTime closeAskedAt;

        /// <summary>What closing the window does (settings: general.closeAction "ask", "tray", "exit"), asked of the service
        /// at the moment of closing (2 s at most; "ask" when it does not answer).</summary>
        string ReadCloseAction()
        {
            var settings = ServiceCall("GET", "api/settings", null, 2000) as Dictionary<string, object>;
            string action = settings != null && settings.TryGetValue("general", out object g) && g is Dictionary<string, object> general
                            && general.TryGetValue("closeAction", out object a) ? a as string : null;
            return action == "tray" || action == "exit" ? action : "ask";
        }

        /// <summary>"Remember my choice": the service keeps it (in the background; a failure is only logged).</summary>
        void SaveCloseAction(string choice)
        {
            var body = new Dictionary<string, object> { ["general"] = new Dictionary<string, object> { ["closeAction"] = choice } };
            Task.Run(() =>
            {
                if (ServiceCall("POST", "api/settings", body, 5000) == null) Log.Warning("the choice of what closing the window does could not be kept");
            });
        }

        /// <summary>A request to the local server of the recording program (with its token); null when it does not answer.</summary>
        object ServiceCall(string method, string path, object body, int milliseconds)
        {
            try
            {
                string token = TokenFile != null && File.Exists(TokenFile) ? File.ReadAllText(TokenFile).Trim() : null;
                if (token == null || !url.StartsWith("http://127.0.0.1:", StringComparison.Ordinal)) return null;
                var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url + path);
                request.Method = method;
                request.Proxy = null;
                request.Timeout = milliseconds;
                request.ReadWriteTimeout = milliseconds;
                request.Headers["X-SAA-Token"] = token;
                if (body != null)
                {
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(Json.Serialize(body, ensureAscii: false));
                    request.ContentType = "application/json";
                    request.ContentLength = bytes.Length;
                    using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                }
                using (var response = (System.Net.HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), System.Text.Encoding.UTF8))
                    return Json.Parse(reader.ReadToEnd());
            }
            catch (Exception error)
            {
                Log.Detail("the local server did not answer " + method + " /" + path + " (" + error.Message + ")");
                return null;
            }
        }

        // ---- the window's commands of the settings view: logs, settings file, data folder, a folder, the service

        void OpenInExplorer(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) folder = userDir;
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                using (Process.Start(new ProcessStartInfo(explorer, "\"" + folder + "\"") { UseShellExecute = false })) { }
            }
            catch (Exception error) { Log.Warning("Explorer could not be opened (" + error.Message + ")"); }
        }

        /// <summary>The settings file in Notepad (for those who know what they do; the view says that the program takes
        /// changes made there at its next start).</summary>
        void OpenSettingsFile()
        {
            string file = SettingsFilePath;
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) { OpenInExplorer(file != null ? Path.GetDirectoryName(file) : null); return; }
            try
            {
                string notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe");
                using (Process.Start(new ProcessStartInfo(notepad, "\"" + file + "\"") { UseShellExecute = false })) { }
            }
            catch (Exception error) { Log.Warning("the settings file could not be opened (" + error.Message + ")"); }
        }

        /// <summary>A folder the page asks for (purpose: what for; "dataMove": a new place of the data folder).</summary>
        void PickFolder(string purpose, string start)
        {
            string chosen = null;
            try
            {
                using (var dialog = new FolderBrowserDialog
                {
                    ShowNewFolderButton = true,
                    Description = purpose == "dataMove"
                        // "Choose the new place of the data folder (a folder of its own; the experiments are copied into it)"
                        ? Runtime.Say("\u9009\u62e9\u6570\u636e\u6587\u4ef6\u5939\u7684\u65b0\u4f4d\u7f6e\uff08\u5355\u72ec\u7684\u4e00\u4e2a\u6587\u4ef6\u5939\uff0c\u5b9e\u9a8c\u4f1a\u590d\u5236\u5230\u91cc\u9762\uff09",
                                      "Choose the new place of the data folder (a folder of its own; the experiments are copied into it)")
                        : Runtime.Say("\u9009\u62e9\u6587\u4ef6\u5939", "Choose a folder"),
                })
                {
                    try { if (!string.IsNullOrWhiteSpace(start) && Directory.Exists(start)) dialog.SelectedPath = start; } catch (Exception) { }
                    if (dialog.ShowDialog(this) == DialogResult.OK) chosen = NetworkPath(dialog.SelectedPath);
                }
            }
            catch (Exception error) { Log.Warning("the folder dialog could not be shown (" + error.Message + ")"); }
            Post(new Dictionary<string, object> { ["cmd"] = "folderPicked", ["purpose"] = purpose ?? "", ["path"] = chosen });
        }

        /// <summary>Restarting the background service: the user is told what it means (recording pauses for some seconds,
        /// what is missed is caught up; which instruments measure now), then Windows asks for the administrator.</summary>
        void RestartService()
        {
            void Answer(bool ok, bool cancelled, string en, string zh) =>
                Post(new Dictionary<string, object> { ["cmd"] = "serviceRestarted", ["ok"] = ok, ["cancelled"] = cancelled, ["error"] = en, ["errorZh"] = zh });
            if (Standalone || AnalysisOnly) { Answer(false, false, "this program has no background service", "\u8fd9\u4e2a\u7a0b\u5e8f\u6ca1\u6709\u540e\u53f0\u670d\u52a1"); return; }
            var service = ServiceCall("GET", "api/service", null, 3000) as Dictionary<string, object>;
            var measuring = service != null && service.TryGetValue("measuring", out object m) && m is List<object> list ? list.OfType<string>().ToList() : new List<string>();
            // "Restart the background service? Recording stops for about 10 seconds; readings missed meanwhile are filled in
            // from the instrument software's files afterwards - nothing is lost. [N instruments are measuring now: ...]
            // Windows will ask for the administrator's confirmation."
            string zh = "\u8981\u91cd\u542f\u540e\u53f0\u670d\u52a1\u5417\uff1f\n\n\u8bb0\u5f55\u4f1a\u505c\u5927\u7ea6 10 \u79d2\uff1b\u8fd9\u671f\u95f4\u6f0f\u6389\u7684\u8bfb\u6570\uff0c\u4e4b\u540e\u4f1a\u4ece\u4eea\u5668\u8f6f\u4ef6\u7684\u6587\u4ef6\u91cc\u8865\u56de\uff0c\u4e0d\u4f1a\u4e22\u6570\u636e\u3002" +
                        (measuring.Count > 0 ? "\n\n\u73b0\u5728\u6709 " + measuring.Count + " \u53f0\u4eea\u5668\u6b63\u5728\u6d4b\u91cf\uff1a" + string.Join("\u3001", measuring) + "\u3002\u4eea\u5668\u672c\u8eab\u4e0d\u4f1a\u53d7\u5f71\u54cd\u3002" : "") +
                        "\n\nWindows \u4f1a\u8bf7\u4f60\u786e\u8ba4\u7ba1\u7406\u5458\u6743\u9650\u3002";
            string en = "Restart the background service?\n\nRecording stops for about 10 seconds; readings missed meanwhile are filled in from the instrument software's files afterwards - nothing is lost." +
                        (measuring.Count > 0 ? "\n\n" + measuring.Count + " instrument(s) are measuring now: " + string.Join(", ", measuring) + ". The instruments themselves are not affected." : "") +
                        "\n\nWindows will ask for the administrator's confirmation.";
            if (MessageBox.Show(this, Runtime.Say(zh, en), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                measuring.Count > 0 ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes)
            {
                Answer(false, true, "", "");
                return;
            }
            Task.Run(() =>
            {
                try
                {
                    using (var process = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--restart-service") { UseShellExecute = true, Verb = "runas" }))
                    {
                        if (process == null || !process.WaitForExit(120000))
                        {
                            BeginInvoke(new Action(() => Answer(false, false, "the restart did not finish within 2 minutes", "\u91cd\u542f\u5728 2 \u5206\u949f\u5185\u6ca1\u6709\u5b8c\u6210")));
                            return;
                        }
                        bool ok = process.ExitCode == 0;
                        Log.Info("the background service was restarted by the user" + (ok ? "" : ": it failed (exit code " + process.ExitCode + ")"));
                        BeginInvoke(new Action(() => Answer(ok, false, ok ? "" : "the service did not start again (see the log)",
                                                            ok ? "" : "\u670d\u52a1\u6ca1\u6709\u91cd\u65b0\u542f\u52a8\uff08\u8bf7\u770b\u65e5\u5fd7\uff09")));
                    }
                }
                catch (System.ComponentModel.Win32Exception error) when (error.NativeErrorCode == 1223)
                {
                    BeginInvoke(new Action(() => Answer(false, true, "", "")));          // the user said no to Windows' question
                }
                catch (Exception error)
                {
                    Log.Warning("the service could not be restarted (" + error.Message + ")");
                    BeginInvoke(new Action(() => Answer(false, false, error.Message, "\u91cd\u542f\u5931\u8d25\uff1a" + error.Message)));
                }
            });
        }

        /// <summary>"Pack a report": one zip on the desktop (ReportPack) with this window's logs and crash reports, the
        /// settings, the versions - and, for the recording program, the service's logs and crash reports. Explorer shows it.</summary>
        void PackReport(bool preview = false)
        {
            try
            {
                var files = new List<(string, string)>();
                void AddFrom(string folder, string pattern, string into, int most)
                {
                    try
                    {
                        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                        foreach (var file in Directory.GetFiles(folder, pattern).Select(f => new FileInfo(f)).OrderByDescending(f => f.LastWriteTimeUtc).Take(most))
                            files.Add((into + file.Name, file.FullName));
                    }
                    catch (Exception) { }
                }
                AddFrom(userDir, "*.log*", "window/", 6);
                AddFrom(CrashReports.FolderIn(userDir), "crash-*.txt", "window/crash/", 10);
                if (!Standalone && !AnalysisOnly)
                {
                    AddFrom(LogFolder, "*.log", "service/", 4);
                    AddFrom(LogFolder, "crash-*.txt", "service/crash/", 10);
                }
                string webView = "?";
                try { webView = CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch (Exception) { }
                var texts = new List<(string, string)>
                {
                    ("versions.txt", InstallShared.DisplayName(appName) + " " + (CurrentVersion ?? AnalysisRunner.ProgramVersion()) + " (" + Runtime.Edition + ")\r\n" +
                                     "Windows " + Environment.OSVersion.VersionString + ", " + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit") + "\r\n" +
                                     "WebView2 " + webView + "\r\n.NET " + Environment.Version + "\r\n" +
                                     "language " + System.Globalization.CultureInfo.CurrentUICulture.Name + ", screen scale " + DeviceDpi * 100 / 96 + " %\r\n"),
                };
                if (ProgramSettings != null) texts.Add(("settings.json", Json.Serialize(ProgramSettings.Get(), ensureAscii: false)));
                else if (ServiceCall("GET", "api/diagnostics", null, 3000) is Dictionary<string, object> diagnostics) texts.Add(("diagnostics.json", Json.Serialize(diagnostics, ensureAscii: false)));
                if (preview)
                {
                    Post(new Dictionary<string, object>
                    {
                        ["cmd"] = "reportPreview", ["files"] = files.Select(f => (object)f.Item1).Concat(texts.Select(t => (object)t.Item1)).ToList(),
                        ["note"] = "file paths are cut to their type, the user's and the PC's names replaced; no experiment in it",
                        ["noteZh"] = "\u6587\u4ef6\u8def\u5f84\u3001\u7528\u6237\u540d\u548c\u7535\u8111\u540d\u90fd\u4f1a\u53bb\u6389\uff0c\u91cc\u9762\u6ca1\u6709\u5b9e\u9a8c\u6570\u636e",
                    });
                    return;
                }
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string path = ReportPack.Write(Directory.Exists(desktop) ? desktop : userDir, InstallShared.DisplayName(appName), files, texts);
                Post(new Dictionary<string, object> { ["cmd"] = "reportPacked", ["ok"] = true, ["path"] = path, ["name"] = Path.GetFileName(path) });
                try
                {
                    string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    using (Process.Start(new ProcessStartInfo(explorer, "/select,\"" + path + "\"") { UseShellExecute = false })) { }
                }
                catch (Exception) { }
            }
            catch (Exception error)
            {
                Log.Warning("the report could not be packed (" + error.Message + ")");
                Post(new Dictionary<string, object> { ["cmd"] = "reportPacked", ["ok"] = false, ["error"] = error.Message,
                                                      ["errorZh"] = error.Message });
            }
        }

        /// <summary>PKHost.rollback: {"version"} of the version kept by the last update, when there is one to go back to.</summary>
        Dictionary<string, object> RollbackInfo()
        {
            string kept = Rollback.KeptVersion(Files.ProgramDir, Path.GetFileName(Application.ExecutablePath));
            string now = CommandLine.ShortVersion(CurrentVersion ?? AnalysisRunner.ProgramVersion());
            return kept != null && kept != now ? new Dictionary<string, object> { ["version"] = kept } : null;
        }

        /// <summary>"Go back to the version before" (About): asked, then Windows asks for the administrator ("--rollback").</summary>
        void RollBack()
        {
            void Answer(bool ok, bool cancelled, string en, string zh) =>
                Post(new Dictionary<string, object> { ["cmd"] = "rolledBack", ["ok"] = ok, ["cancelled"] = cancelled, ["error"] = en, ["errorZh"] = zh });
            string kept = RollbackInfo()?["version"] as string;
            if (kept == null) { Answer(false, false, "there is no version to go back to", "\u6ca1\u6709\u53ef\u4ee5\u9000\u56de\u7684\u7248\u672c"); return; }
            string en = "Go back to version " + kept + "?\n\nThe program stops for about 10 seconds and starts again; an experiment that is measuring loses nothing (missed readings are filled in). Windows will ask for the administrator's confirmation.";
            if (MessageBox.Show(this, Runtime.Say("\u8981\u9000\u56de\u5230\u4e0a\u4e00\u4e2a\u7248\u672c " + kept + " \u5417\uff1f\n\n\u7a0b\u5e8f\u4f1a\u505c\u5927\u7ea6 10 \u79d2\u518d\u542f\u52a8\uff1b\u6b63\u5728\u6d4b\u7684\u5b9e\u9a8c\u4e0d\u4f1a\u4e22\uff0c\u6f0f\u6389\u7684\u8bfb\u6570\u4e4b\u540e\u4f1a\u8865\u4e0a\u3002Windows \u4f1a\u8bf7\u4f60\u786e\u8ba4\u7ba1\u7406\u5458\u6743\u9650\u3002", en), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                Answer(false, true, "", "");
                return;
            }
            Task.Run(() =>
            {
                try
                {
                    using (var process = Process.Start(new ProcessStartInfo(Application.ExecutablePath, Rollback.Option) { UseShellExecute = true, Verb = "runas" }))
                    {
                        bool done = process != null && process.WaitForExit(180000) && process.ExitCode == 0;
                        BeginInvoke(new Action(() =>
                        {
                            Answer(done, false, done ? "" : "going back failed (see the log)", done ? "" : "\u9000\u56de\u5931\u8d25\uff08\u8bf7\u770b\u65e5\u5fd7\uff09");
                            if (!done) return;
                            // the window starts again by itself, as after an update (the page has said so): it closes - the
                            // page may still warn about unsaved work, closing to the tray does not apply - and once its
                            // process has ended the version put back is started (OnFormClosed)
                            Log.Info("went back to version " + kept + " by hand: the window closes and starts again");
                            restartAfterClose = kept;
                            stopAsked = true;          // (a window that records: the question said that the program stops for a moment)
                            Close();
                        }));
                    }
                }
                catch (System.ComponentModel.Win32Exception error) when (error.NativeErrorCode == 1223) { BeginInvoke(new Action(() => Answer(false, true, "", ""))); }
                catch (Exception error) { BeginInvoke(new Action(() => Answer(false, false, error.Message, error.Message))); }
            });
        }

        /// <summary>{cmd: "api"} of the desktop analysis program's page: the settings routes and the diagnostics, with the
        /// same bodies and answers as the recording program's local server ({cmd: "apiResult", id, status, body}).</summary>
        void AnswerApi(Dictionary<string, object> message)
        {
            object id = message.TryGetValue("id", out object i) ? i : null;
            string method = message.TryGetValue("method", out object me) ? (me as string ?? "GET").ToUpperInvariant() : "GET";
            string path = message.TryGetValue("path", out object pa) ? pa as string ?? "" : "";
            var query = message.TryGetValue("query", out object q) ? q as Dictionary<string, object> : null;
            var body = message.TryGetValue("body", out object b) ? b as Dictionary<string, object> : null;
            int status = 200;
            object answer;
            try
            {
                if (ProgramSettings == null) throw new ApiError(404, "not found");
                string Query(string key) => query != null && query.TryGetValue(key, out object v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : null;
                if (path == "/api/diagnostics")
                    answer = new Dictionary<string, object>
                    {
                        ["health"] = null, ["settingsProblem"] = ProgramSettings.LoadProblem, ["lastStart"] = null,
                        ["lastCrash"] = CrashReports.Newest(CrashReports.FolderIn(userDir)), ["measuring"] = new List<object>(), ["logVerbose"] = Log.Verbose,
                    };
                else answer = ProgramSettings.Answer(method, path, Query, body, InstallShared.DisplayName(appName), CurrentVersion ?? AnalysisRunner.ProgramVersion())
                              ?? throw new ApiError(404, "not found");
            }
            catch (ApiError error)
            {
                status = error.Status;
                var fields = new Dictionary<string, object> { ["error"] = error.Message };
                if (error.MessageZh != null) fields["errorZh"] = error.MessageZh;
                if (error.Fields != null) foreach (var f in error.Fields) fields[f.Key] = f.Value;
                answer = fields;
            }
            catch (Exception error)
            {
                status = 500;
                answer = new Dictionary<string, object> { ["error"] = error.Message };
            }
            Post(new Dictionary<string, object> { ["cmd"] = "apiResult", ["id"] = id, ["status"] = (long)status, ["body"] = answer });
        }

        // ---- the page cannot be shown: why, and what can be done (never a blank window)

        string problemDetail;                  // what the panel is about now (for "Copy a report")

        void ShowStartupProblem(bool webControl, string detail, bool keepsFailing = false)
        {
            problemDetail = detail;
            if (startupPanel == null)
            {
                startupPanel = new StartupPanel(!Standalone && !AnalysisOnly);
                startupPanel.Retry += RetryStart;
                startupPanel.OpenLog += () => OpenInExplorer(LogFolder ?? userDir);
                startupPanel.CopyReport += () =>
                {
                    try
                    {
                        Clipboard.SetText(StartupReport(problemDetail));
                        MessageBox.Show(this, Runtime.Say("\u95ee\u9898\u8bf4\u660e\u5df2\u590d\u5236\uff0c\u53ef\u4ee5\u7c98\u8d34\u5230\u90ae\u4ef6\u6216\u804a\u5929\u91cc\u53d1\u7ed9\u6280\u672f\u652f\u6301\u3002",
                                                          "The report was copied: paste it into a mail or a chat for whoever supports you."), Text);
                    }
                    catch (Exception) { }
                };
                startupPanel.OpenInBrowser += () =>
                {
                    BrowserFallback = true;
                    closeConfirmed = true;
                    Close();
                };
                Controls.Add(startupPanel);
            }
            if (webControl)
            {
                // WebView2 is there and did not start (repair it), or it is not installed (get it from Microsoft: a
                // portable program on an older Windows 10)
                bool installed = StartupPanel.WebView2Installed(() => CoreWebView2Environment.GetAvailableBrowserVersionString());
                var words = StartupPanel.WebControlWords(installed, !(RecordsHere || Standalone || AnalysisOnly));
                startupPanel.Say(words.TitleZh, words.TitleEn, words.TextZh, words.TextEn, detail, offerDownload: !installed);
            }
            else if (keepsFailing)
                // "The page keeps failing: it failed several times within 10 minutes, so the window no longer loads it
                // again by itself. [The background service keeps recording.] Click Try again; if it stays so, close the
                // program and start it again [the recording programs: click Open in the browser - nobody is told to close
                // a program that may be recording], or send the report to whoever supports you."
                startupPanel.Say("\u9875\u9762\u4e00\u518d\u51fa\u9519",
                                 "The page keeps failing",
                                 "\u9875\u9762\u5728 10 \u5206\u949f\u5185\u51fa\u9519\u4e86\u597d\u51e0\u6b21\uff0c\u7a97\u53e3\u4e0d\u518d\u81ea\u52a8\u91cd\u65b0\u8f7d\u5165\u5b83\u3002" + (RecordsHere || Standalone || AnalysisOnly ? "" : "\u540e\u53f0\u670d\u52a1\u7167\u5e38\u8bb0\u5f55\uff0c\u4e0d\u53d7\u5f71\u54cd\u3002") +
                                 "\n\u8bf7\u5148\u70b9\u201c\u91cd\u8bd5\u201d\uff1b\u5982\u679c\u8fd8\u662f\u4e0d\u884c\uff0c" +
                                 (Standalone || AnalysisOnly ? "\u8bf7\u5173\u6389\u7a0b\u5e8f\u518d\u6253\u5f00" : "\u8bf7\u70b9\u201c\u5728\u6d4f\u89c8\u5668\u91cc\u6253\u5f00\u201d") +
                                 "\uff0c\u6216\u8005\u628a\u95ee\u9898\u8bf4\u660e\u53d1\u7ed9\u6280\u672f\u652f\u6301\u3002",
                                 "The page failed several times within 10 minutes, so the window no longer loads it again by itself." + (RecordsHere || Standalone || AnalysisOnly ? "" : " The background service keeps recording.") +
                                 "\nClick Try again; if it stays so, " + (Standalone || AnalysisOnly ? "close the program and start it again" : "click Open in the browser") +
                                 ", or send the report to whoever supports you.",
                                 detail);
            else
                // "Waiting for the background service: the window tries again every 3 seconds. ..."
                startupPanel.Say("\u6b63\u5728\u7b49\u540e\u53f0\u670d\u52a1",
                                 "Waiting for the background service",
                                 "\u540e\u53f0\u670d\u52a1\u8fd8\u6ca1\u6709\u56de\u5e94\uff08\u521a\u5f00\u673a\u6216\u521a\u66f4\u65b0\u65f6\u4f1a\u8fd9\u6837\uff09\u3002\u7a97\u53e3\u6bcf 3 \u79d2\u81ea\u52a8\u91cd\u8bd5\uff0c\u8fde\u4e0a\u4ee5\u540e\u8fd9\u4e2a\u63d0\u793a\u4f1a\u81ea\u5df1\u6d88\u5931\u3002" +
                                 "\n\u5982\u679c\u51e0\u5206\u949f\u540e\u8fd8\u662f\u8fd9\u6837\uff0c\u8bf7\u6253\u5f00\u65e5\u5fd7\u6587\u4ef6\u5939\u770b\u770b\uff0c\u6216\u8005\u628a\u95ee\u9898\u8bf4\u660e\u53d1\u7ed9\u6280\u672f\u652f\u6301\u3002\u4eea\u5668\u6b63\u5728\u6d4b\u91cf\u65f6\u8bf7\u4e0d\u8981\u91cd\u542f\u7535\u8111\u3002",
                                 "The background service has not answered yet (so it is just after a start of Windows or an update). The window tries again every 3 seconds; this note goes away once it answers." +
                                 "\nIf it stays so for some minutes, open the log folder, or send the report to whoever supports you. Do not restart the PC while an instrument is measuring.",
                                 detail);
        }

        void HideStartupProblem()
        {
            if (startupPanel != null && startupPanel.Visible) startupPanel.Visible = false;
        }

        /// <summary>"Try again": the web control made again (it did not start, or it kept failing), or the page loaded now.</summary>
        void RetryStart()
        {
            HideStartupProblem();
            if (StartFailure != null || gaveUp)
            {
                // (the web control did not start, or kept failing: a new one, and its failures are counted anew)
                StartFailure = null;
                gaveUp = false;
                failures.Clear();
                RemakeView();
                return;
            }
            loadFailures = 0;
            try { view.CoreWebView2?.Navigate(url); } catch (Exception) { }
        }

        /// <summary>The report "Copy a report" puts on the clipboard: what failed and where, without the user's files.</summary>
        string StartupReport(string detail)
        {
            string webView = "?";
            try { webView = CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch (Exception e) { webView = "not available (" + e.Message + ")"; }
            return InstallShared.DisplayName(appName) + " " + (CurrentVersion ?? AnalysisRunner.ProgramVersion()) + " (" + Runtime.Edition + ")\r\n" +
                   "time: " + Clock.Now() + "\r\n" +
                   "Windows: " + Environment.OSVersion.VersionString + "\r\n" +
                   "WebView2: " + webView + "\r\n" +
                   "problem: " + (StartFailure != null ? "the web control did not start: " + StartFailure.Message
                                  : gaveUp ? "the page kept failing" : "the page did not load (" + loadFailures + " tries)") + "\r\n" +
                   (string.IsNullOrEmpty(detail) ? "" : "detail: " + detail + "\r\n") +
                   "log: " + (Log.CurrentFile ?? "") + "\r\n";
        }

        void OnLeft(bool left)
        {
            if (!closeAsked) return;
            closeAsked = false;
            closeTimeout.Stop();
            if (!left)
            {
                stopAsked = false;             // the user chose to stay on the page
                restartAfterClose = null;      // (and the window stays: it is not started again)
                return;
            }
            closeConfirmed = true;
            if (!closeChoiceAsked) TellServiceGoesOn();
            BeginInvoke(new Action(Close));
        }

        /// <summary>A text of two paragraphs, Chinese then English (the window's older constants): the one of the program's
        /// dialogs and its tray.</summary>
        static string OneLanguage(string both)
        {
            int at = both.IndexOf("\n\n", StringComparison.Ordinal);
            return at < 0 ? both : Runtime.Chinese ? both.Substring(0, at) : both.Substring(at + 2);
        }

        /// <summary>The window of the installed program closes for the first time for this user: it says that the background
        /// service goes on recording, and how the window comes back (once; userDir\closed-once.txt remembers it).</summary>
        void TellServiceGoesOn()
        {
            if (RecordsHere || Standalone || AnalysisOnly) return;
            try
            {
                string mark = Path.Combine(userDir, "closed-once.txt");
                if (File.Exists(mark)) return;
                File.WriteAllText(mark, DateTime.Now.ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss", System.Globalization.CultureInfo.InvariantCulture));
                // "The window closes; the background service goes on recording. The window comes back from the Start menu or
                // the program's icon at the bottom right of the taskbar. (This is said once.)"
                MessageBox.Show(this, Runtime.Say("\u7a97\u53e3\u5173\u4e86\uff0c\u540e\u53f0\u670d\u52a1\u7167\u5e38\u8bb0\u5f55\u3002\n\u8981\u518d\u6253\u5f00\u7a97\u53e3\uff1a\u5f00\u59cb\u83dc\u5355\uff0c\u6216\u4efb\u52a1\u680f\u53f3\u4e0b\u89d2\u7684\u7a0b\u5e8f\u56fe\u6807\u3002\n\n\uff08\u8fd9\u4e2a\u63d0\u793a\u53ea\u663e\u793a\u4e00\u6b21\u3002\uff09",
                                                  "The window closes; the background service goes on recording.\nThe window comes back from the Start menu or the program's icon at the bottom right of the taskbar.\n\n(This is said once.)"),
                                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception) { }
        }

        /// <summary>The page's own dialogs - "Leave site?" when it holds unsaved work, alert, confirm, prompt - as this
        /// window's message boxes. They are shown after the event has returned (a deferral holds the page meanwhile):
        /// the web control must not wait inside its own event.</summary>
        void OnScriptDialog(object sender, CoreWebView2ScriptDialogOpeningEventArgs e)
        {
            var kind = e.Kind;
            bool leaving = kind == CoreWebView2ScriptDialogKind.Beforeunload;
            if (leaving) closeTimeout.Stop();  // the user is asked now: no forced close while the question is open
            var deferral = e.GetDeferral();
            Action ask = () =>
            {
                try
                {
                    if (closeConfirmed || IsDisposed) return;   // the window is closing anyway
                    // (LeaveQuestion is two lines, Chinese then English: the one of the program's dialogs)
                    string text = leaving ? Runtime.Say(LeaveQuestion.Split('\n')[0], LeaveQuestion.Split('\n')[1]) : e.Message;
                    if (kind == CoreWebView2ScriptDialogKind.Prompt && !string.IsNullOrEmpty(e.DefaultText)) text += "\n\n" + e.DefaultText;
                    var buttons = kind == CoreWebView2ScriptDialogKind.Alert ? MessageBoxButtons.OK : MessageBoxButtons.OKCancel;
                    if (MessageBox.Show(this, text, Text, buttons, leaving ? MessageBoxIcon.Warning : MessageBoxIcon.None) == DialogResult.OK)
                    {
                        if (kind == CoreWebView2ScriptDialogKind.Prompt) e.ResultText = e.DefaultText;   // a message box takes no input
                        if (kind != CoreWebView2ScriptDialogKind.Alert) e.Accept();
                    }
                    else if (leaving)
                    {
                        closeAsked = false;    // the user stays on the page: the window stays open
                        stopAsked = false;
                        closeTimeout.Stop();
                    }
                }
                catch (Exception) { }          // the window or the web control went away meanwhile
                finally { try { deferral.Complete(); } catch (Exception) { } }
            };
            try { BeginInvoke(ask); }
            catch (Exception) { try { deferral.Complete(); } catch (Exception) { } }
        }

        /// <summary>The size, place, maximized and full-screen state and zoom of last time (this user's window.json, else
        /// the earlier version's), fitted to the screens there are now (WindowPlacement.Fit).</summary>
        void RestorePlacement()
        {
            var primary = Screen.PrimaryScreen.WorkingArea;
            foreach (string file in new[] { placementFile, firstPlacement })
            {
                WindowPlacement placement = null;
                try
                {
                    if (!string.IsNullOrEmpty(file) && File.Exists(file))
                        placement = WindowPlacement.From(Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>);
                }
                catch (Exception) { }
                if (placement == null) continue;
                Rectangle fitted = WindowPlacement.Fit(placement.Bounds, Screen.AllScreens.Select(x => x.WorkingArea).ToList(), primary, MinimumSize);
                if (fitted.Location != placement.Bounds.Location)
                    Log.Info("the window's place of last time is on no screen now: it opens in the middle of the main screen");
                StartPosition = FormStartPosition.Manual;
                Bounds = fitted;
                if (placement.Maximized || placement.Fullscreen) WindowState = FormWindowState.Maximized;
                savedZoom = placement.Zoom;
                return;
            }
        }

        void SavePlacement()
        {
            try
            {
                var placement = new WindowPlacement
                {
                    Bounds = isFullscreen ? prevBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds),
                    // (a minimized window counts as what it comes back to)
                    Maximized = isFullscreen ? prevWindowState == FormWindowState.Maximized
                                             : WindowPlacement.OpensMaximized(WindowState == FormWindowState.Maximized, WindowState == FormWindowState.Minimized, RestoresMaximized()),
                    Fullscreen = isFullscreen, Zoom = savedZoom,
                };
                Directory.CreateDirectory(userDir);
                File.WriteAllText(placementFile, Json.Serialize(placement.ToJson()));
            }
            catch (Exception) { }
        }

        /// <summary>Whether Windows brings this (minimized) window back maximized.</summary>
        bool RestoresMaximized()
        {
            try
            {
                var placement = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };
                return IsHandleCreated && GetWindowPlacement(Handle, ref placement) && (placement.flags & 0x2) != 0;      // WPF_RESTORETOMAXIMIZED
            }
            catch (Exception) { return false; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPLACEMENT
        {
            public int length, flags, showCmd;
            public Point minPosition, maxPosition;
            public Rectangle normalPosition;       // (left, top, right, bottom: only its size in memory matters here)
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetWindowPlacement(IntPtr window, ref WINDOWPLACEMENT placement);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool ShowWindow(IntPtr window, int command);

        // ---- Desktop features: native PDF, recent files, batch open, direct save, local autosave, zoom, fullscreen, GitHub updater ----
        //
        // The updates (Updater.cs):
        //   page -> window   {cmd: "checkUpdate", manual: true}   {cmd: "installUpdate", version}   {cmd: "dismissUpdate", version}
        //                    {cmd: "setAutoUpdate", on}             the check at the window's start, on or off
        //   window -> page   {cmd: "updateInfo", available, manual, version, notes, url, canInstall, auto, error, errorZh,
        //                     state: absent | "downloading" | "installing" | "error", progress: 0-100, code, assetUrl,
        //                     lastCheck: when a check was made (ISO; absent offline and for the steps of an update)}
        // and window.PKHost.autoUpdate. "installUpdate" names only the version: what is installed is what this window's own
        // check found (pendingUpdate), and only where that can work - an installed program whose window does not record by
        // itself (canInstall); elsewhere the page links to the release page.

        static readonly HashSet<string> SupportedDataExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pkd", ".pkproj", ".pka", ".json", ".xlsx", ".xls", ".csv", ".tsv", ".txt", ".qps", ".qpsx", ".pcrd", ".ruc"
        };

        string RecentFilePath => Path.Combine(userDir, "recent.json");
        string AutosaveFilePath => Path.Combine(userDir, "autosave.json");

        void OnPageReadyMessage()
        {
            TellRecent(LoadRecent());
            // (a page loaded again: the autosave it gave last is on the disk before it is read back)
            if (Standalone) autosave.Complete(TimeSpan.FromSeconds(3));
            if (Standalone && File.Exists(AutosaveFilePath) && toOpenLocal.Count == 0)
            {
                try
                {
                    string json = File.ReadAllText(AutosaveFilePath, System.Text.Encoding.UTF8);
                    if (!string.IsNullOrWhiteSpace(json))
                        Post(new Dictionary<string, object> { ["cmd"] = "autosaveRestored", ["json"] = json });
                }
                catch (Exception) { }
            }
            if (toOpenLocal.Count > 0) opening.Start();
            TellTitleBar();
            TellNewVersion();
            // the last run of the window ended unexpectedly: the page says so (once), with "Pack a report"
            if (LastRunUnclean)
            {
                LastRunUnclean = false;
                Post(new Dictionary<string, object>
                {
                    ["cmd"] = "lastRunEnded", ["unclean"] = true, ["crash"] = CrashReports.Newest(CrashReports.FolderIn(userDir)),
                });
            }
            // the installer started the program again after a silent update that failed: the page says so, once (and
            // this start does not check by itself: the answer would take the place of that notice)
            int? failedCode = Updater.FailedUpdate;
            if (failedCode != null)
            {
                Updater.FailedUpdate = null;
                updateCheckStarted = true;
                Log.Warning("a silent update failed (the installer ended with code " + failedCode.Value + "): the page is told");
                Post(Updater.FailedInfo(appName, ForAnalysis, failedCode.Value, AutoUpdate));
            }
            if (!updateCheckStarted)
            {
                updateCheckStarted = true;
                var _ = DelayedUpdateCheckAsync();
            }
        }

        /// <summary>The analysis programs (the standalone one, an analysis-only installation) follow their own releases
        /// and check for them at the start unless the user switched that off; the recorder checks only when asked.</summary>
        bool ForAnalysis => AnalysisOnly || Standalone;
        bool AutoUpdate => prefs?.AutoCheck ?? Updater.AutoCheck(appName, ForAnalysis);

        UpdatePrefs prefs;                     // the settings' choices about updates and the network, as last read
        System.Threading.CancellationTokenSource updateCancel;    // "Cancel" of a download (or the window closing)

        /// <summary>The settings' choices about updates and the network: the analysis program's own settings, the recording
        /// program's from its service (2 s at most; its defaults when it does not answer). Not on the window's thread.</summary>
        UpdatePrefs ReadPrefs()
        {
            if (ProgramSettings != null) return UpdatePrefs.From(ProgramSettings.Get(), true);
            var read = UpdatePrefs.From(ServiceCall("GET", "api/settings", null, 2000) as Dictionary<string, object>, ForAnalysis);
            read.LastCheck = Updater.LastCheck(appName);
            return read;
        }

        /// <summary>Changes settings: the analysis program's own, or the recording program's through its service. Not on the
        /// window's thread; a failure is logged.</summary>
        void ChangeSettings(Dictionary<string, object> change)
        {
            try
            {
                if (ProgramSettings != null) ProgramSettings.Update(change);
                else if (ServiceCall("POST", "api/settings", change, 5000) == null) Log.Warning("the settings could not be changed (the service did not answer)");
            }
            catch (Exception error) { Log.Warning("the settings could not be changed (" + error.Message + ")"); }
        }

        void SkipVersion(string version)
        {
            if (string.IsNullOrWhiteSpace(version)) return;
            try
            {
                if (ProgramSettings != null) { ProgramSettings.SkipVersion(version); return; }
                var list = ReadPrefs().Skipped;
                string v = version.Trim().TrimStart('v', 'V');
                if (list.Contains(v)) return;
                list.Add(v);
                ChangeSettings(new Dictionary<string, object> { ["update"] = new Dictionary<string, object> { ["skipped"] = list.Select(x => (object)x).ToList() } });
            }
            catch (Exception error) { Log.Warning("the skipped version could not be kept (" + error.Message + ")"); }
        }

        /// <summary>The check at the window's start, when it is switched on (never for a recorder whose user did not
        /// switch it on: an instrument PC connects nowhere by itself). Nothing leaves this method unlogged.</summary>
        async Task DelayedUpdateCheckAsync()
        {
            try
            {
                await Task.Delay(6000);
                while (!IsDisposed && !closeConfirmed)
                {
                    var read = await Task.Run(() => ReadPrefs());
                    prefs = read;
                    if (!closeAsked && read.Due(DateTime.Now)) await RunUpdateCheckAsync(false);
                    await Task.Delay(TimeSpan.FromHours(1), gone.Token);
                }
            }
            catch (TaskCanceledException) { }
            catch (Exception error) { Log.Warning("the check for updates at the start failed (" + error.Message + ")"); }
        }

        async Task RunUpdateCheckAsync(bool manual)
        {
            try
            {
                string ver = !string.IsNullOrWhiteSpace(CurrentVersion) ? CurrentVersion : AnalysisRunner.ProgramVersion();
                prefs = await Task.Run(() => ReadPrefs());
                Updater.Prefs = prefs;
                UpdateResult res = await Updater.CheckAsync(appName, ver, ForAnalysis, manual);
                string checkedAt = null;
                if (!prefs.Network.Offline)
                {
                    // (when the check was made, for the frequency of the next one)
                    DateTime now = DateTime.Now;
                    prefs.LastCheck = now;
                    checkedAt = Clock.Iso(now);
                    var _ = Task.Run(() =>
                    {
                        if (ProgramSettings != null) ProgramSettings.RecordUpdateCheck(now);
                        else Updater.RecordCheck(appName, now);
                    });
                }
                if (IsDisposed || closeConfirmed) return;
                if (string.IsNullOrEmpty(res.Error)) pendingUpdate = res;
                else Log.Warning("the check for updates failed (" + res.Error + ")");
                var info = Updater.Info(res, manual, Updater.CanInstallHere(res, Runtime.Edition, RecordsHere), AutoUpdate);
                // (when it was checked: the shell of an instrument program shows "Last checked" from it - the settings of
                // its service never get this window's check)
                if (checkedAt != null) info["lastCheck"] = checkedAt;
                Post(info);
            }
            catch (Exception error)
            {
                Log.Warning("the check for updates failed (" + error.Message + ")");
                if (manual && !IsDisposed) Post(Updater.Info(null, true, false, AutoUpdate, null, -1, new UpdateProblem(error.Message)));
            }
        }

        /// <summary>"Update now" for a version: the page only names it. Installed is what this window's own check found,
        /// when it is that version and this window may install it (Updater.InstallRefusal); the window closes once the
        /// installer runs (it starts the program again).</summary>
        async Task RunInstallUpdateAsync(string version)
        {
            try
            {
                if (installingUpdate) return;      // (the download runs: the page shows its progress)
                UpdateResult update = pendingUpdate;
                bool auto = AutoUpdate, here = Updater.CanInstallHere(update, Runtime.Edition, RecordsHere);
                UpdateProblem refused = Updater.InstallRefusal(update, version, Runtime.Edition, RecordsHere);
                if (refused != null)
                {
                    Log.Warning("the page asked for an update that is not installed: " + refused.Message);
                    if (update == null || update.Version.Length == 0)
                        update = new UpdateResult
                        {
                            Version = version == null ? "" : version.Substring(0, Math.Min(40, version.Length)),
                            ReleaseUrl = Updater.ReleasesPage(Updater.RepoFor(appName, ForAnalysis)),
                        };
                    Post(Updater.Info(update, false, here, auto, "error", -1, refused));
                    return;
                }
                installingUpdate = true;
                UpdateProblem failed;
                updateCancel?.Dispose();
                updateCancel = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(gone.Token);
                var cancelled = updateCancel.Token;
                prefs = await Task.Run(() => ReadPrefs());
                Updater.Prefs = prefs;
                try
                {
                    Post(Updater.Info(update, false, true, auto, "downloading", 0));
                    failed = await Updater.DownloadAndInstallAsync(appName, update, ForAnalysis, percent =>
                    {
                        // (called on a thread of the pool; the window may have gone meanwhile)
                        try
                        {
                            if (!IsDisposed && IsHandleCreated)
                                BeginInvoke(new Action(() =>
                                {
                                    Post(Updater.Info(update, false, true, auto, "downloading", percent));
                                    Taskbar.Progress(Handle, percent);
                                }));
                        }
                        catch (Exception) { }
                    }, cancelled);
                }
                finally
                {
                    installingUpdate = false;
                    try { if (!IsDisposed) Taskbar.Progress(Handle, null); } catch (Exception) { }
                }
                if (IsDisposed || gone.IsCancellationRequested) return;
                if (failed != null)
                {
                    bool byUser = cancelled.IsCancellationRequested;
                    Log.Warning("the update to version " + update.Version + (byUser ? " was cancelled" : " failed: " + failed.Message));
                    var info = Updater.Info(update, false, here, auto, "error", -1, failed);
                    if (byUser) info["cancelled"] = true;
                    Post(info);
                    return;
                }
                Post(Updater.Info(update, false, true, auto, "installing"));
                // Installer launched with /S /RELAUNCH: close this window cleanly so files update without locking
                closeConfirmed = true;
                BeginInvoke(new Action(Close));
            }
            catch (Exception error) { Log.Warning("the update could not be installed (" + error.Message + ")"); }
        }

        /// <summary>window.PKHost: where the page is shown - the program's window, for which user - and what the window can do.</summary>
        Dictionary<string, object> HostInfo() => new Dictionary<string, object>
        {
            ["window"] = true, ["desktop"] = true, ["standalone"] = Standalone, ["analysisOnly"] = AnalysisOnly,
            ["nativePdf"] = true, ["updater"] = true, ["autoUpdate"] = AutoUpdate, ["appName"] = appName, ["zoomTo"] = true, ["zoom"] = savedZoom,
            ["recentPins"] = true, ["pdfPageSize"] = true, ["saveStartIn"] = true, ["helpTopics"] = true, ["downloadSaved"] = true, ["oldDataFolder"] = true, ["revealLastExport"] = true, ["system"] = SystemLook.Read(), ["clearCache"] = true, ["rollback"] = RollbackInfo(), ["trayAtSignIn"] = Standalone || AnalysisOnly ? "none" : SystemLook.TrayAtSignIn(appName), ["titleBar"] = customFrame || TitleBarMode == "custom" ? "custom" : "system",
            ["version"] = !string.IsNullOrWhiteSpace(CurrentVersion) ? CurrentVersion : AnalysisRunner.ProgramVersion(),
            ["user"] = Session.ThisUser(), ["pc"] = Session.Machine(), ["edition"] = Runtime.Edition, ["recordsHere"] = RecordsHere,
        };

        /// <summary>window.PKHost for the pages loaded from now on (a setting in it changed): the script that sets it is
        /// made again, then the earlier one is taken away.</summary>
        async Task RenewHostInfoAsync()
        {
            try
            {
                var core = view.CoreWebView2;
                if (core == null) return;
                string earlier = hostScript;
                hostScript = await core.AddScriptToExecuteOnDocumentCreatedAsync("window.PKHost = " + Json.Serialize(HostInfo()) + ";");
                if (earlier != null) core.RemoveScriptToExecuteOnDocumentCreated(earlier);
            }
            catch (Exception error) { Log.Warning("window.PKHost could not be renewed for the page (" + error.Message + ")"); }
        }

        /// <summary>A link of the page that leaves the program goes to Windows (the default browser, the mail program) only
        /// as a web or mail address: anything else - a file, a program, another scheme - Windows would open or run just
        /// the same, so it is dropped.</summary>
        void OpenExternally(string uri)
        {
            string link = HostGrants.ExternalLink(uri);
            if (link == null)
            {
                var shown = new System.Text.StringBuilder();
                foreach (char c in uri ?? "")
                    if (c > ' ' && c <= '~' && shown.Length < 80) shown.Append(c);
                Log.Warning("a link of the page was not opened (only http, https and mailto addresses are handed to Windows): " + shown);
                return;
            }
            try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
            catch (Exception error) { Log.Warning("a link of the page could not be opened (" + error.Message + ")"); }
        }

        /// <summary>The window is gone: a download of an update ends, and the page's last autosave is on the disk before
        /// the process ends (waited for, 3 s at most).</summary>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { gone.Cancel(); } catch (Exception) { }
            if (!autosave.Complete(TimeSpan.FromSeconds(3))) Log.Warning("the page's last autosave was not written within 3 s");
            // after going back by hand: the version put back starts once this process has ended
            if (restartAfterClose != null)
                try
                {
                    int pid;
                    using (Process me = Process.GetCurrentProcess()) pid = me.Id;
                    Rollback.StartAfterExit(pid, Application.ExecutablePath, "");
                }
                catch (Exception error) { Log.Warning("the window could not be started again after going back (" + error.Message + ")"); }
            base.OnFormClosed(e);
        }

        /// <summary>The page's report as a PDF file the user chooses (nobody waits for this task: whatever goes wrong is
        /// logged and told to the page here).</summary>
        async Task ExportPdfAsync(string html, string filename, bool landscape, string pageSize = "A4")
        {
            try { await WritePdfAsync(html, filename, landscape, pageSize); }
            catch (Exception error) { PdfFailed(error); }
        }

        /// <summary>The PDF was not written: logged, and told to the page in English and in Chinese apart (errorEn,
        /// errorZh: what happened and what to do; error: the English, for a page of before).</summary>
        void PdfFailed(Exception error)
        {
            Log.Warning("native PDF export failed: " + error.Message);
            var (en, zh) = PdfProblem.Words(error);
            Post(new Dictionary<string, object> { ["cmd"] = "pdfExported", ["ok"] = false, ["error"] = en, ["errorEn"] = en, ["errorZh"] = zh });
        }

        async Task WritePdfAsync(string html, string filename, bool landscape, string pageSize = "A4")
        {
            if (string.IsNullOrEmpty(html) || wvEnv == null)
            {
                PdfFailed(PdfProblem.Unavailable());
                return;
            }
            string savePath = null;
            var pickDone = new TaskCompletionSource<string>();
            BeginInvoke(new Action(() =>
            {
                try
                {
                    string name = string.IsNullOrWhiteSpace(filename) ? "report.pdf" : Path.GetFileName(filename);
                    if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) name += ".pdf";
                    string initDir = exports.StartFolder(currentFile, currentFolder, ExperimentsFolder);
                    using (var dlg = new SaveFileDialog
                    {
                        FileName = name, OverwritePrompt = true, AddExtension = true, DefaultExt = "pdf", RestoreDirectory = true,
                        Filter = FileTypes.Pdf,
                    })
                    {
                        if (initDir != null) dlg.InitialDirectory = initDir;
                        pickDone.TrySetResult(dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null);
                    }
                }
                catch (Exception ex) { pickDone.TrySetException(ex); }
            }));
            try { savePath = await pickDone.Task; }
            catch (Exception ex)
            {
                PdfFailed(ex);
                return;
            }
            if (string.IsNullOrEmpty(savePath))
            {
                Post(new Dictionary<string, object> { ["cmd"] = "pdfExported", ["ok"] = false, ["cancelled"] = true });
                return;
            }
            lastExportFolder = Path.GetDirectoryName(savePath);     // (the project's Save dialog may start there, as before)
            exports.Saved(savePath, currentFile);
            WebView2 hidden = null;
            try
            {
                var pdfDone = new TaskCompletionSource<bool>();
                BeginInvoke(new Action(async () =>
                {
                    // the report as a file of its own in the user's folder, shown from there: NavigateToString takes 2 MB
                    // at most, and the report of a 384-well plate is larger (the byte order mark settles its encoding)
                    string page = Path.Combine(userDir, "pdf-" + Guid.NewGuid().ToString("N") + ".html");
                    try
                    {
                        Directory.CreateDirectory(userDir);
                        foreach (string left in Directory.GetFiles(userDir, "pdf-*.html"))     // (of an export that was cut short)
                        {
                            try { if (DateTime.UtcNow - File.GetLastWriteTimeUtc(left) > TimeSpan.FromHours(1)) File.Delete(left); }
                            catch (Exception) { }
                        }
                        File.WriteAllText(page, html, new System.Text.UTF8Encoding(true));
                        hidden = new WebView2 { Visible = false, Width = landscape ? 1123 : 794, Height = landscape ? 794 : 1123 };
                        Controls.Add(hidden);
                        await Within(hidden.EnsureCoreWebView2Async(wvEnv), 60000, PdfProblem.EngineLate);
                        // (the report is a finished document: as a local file it runs no script)
                        hidden.CoreWebView2.Settings.IsScriptEnabled = false;
                        var navDone = new TaskCompletionSource<bool>();
                        hidden.CoreWebView2.NavigationCompleted += (s, ev) => navDone.TrySetResult(ev.IsSuccess);
                        hidden.CoreWebView2.Navigate(new Uri(page).AbsoluteUri);
                        await Within(navDone.Task, 60000, PdfProblem.LayoutLate);
                        if (!navDone.Task.Result) throw PdfProblem.NotLoaded();
                        await Task.Delay(120);
                        var ps = hidden.CoreWebView2.Environment.CreatePrintSettings();
                        ps.Orientation = landscape ? CoreWebView2PrintOrientation.Landscape : CoreWebView2PrintOrientation.Portrait;
                        // the paper (inches): A4 or US Letter
                        ps.PageWidth = pageSize == "Letter" ? 8.5 : 8.27;
                        ps.PageHeight = pageSize == "Letter" ? 11.0 : 11.69;
                        ps.ShouldPrintBackgrounds = true;
                        ps.ShouldPrintHeaderAndFooter = false;
                        // CSS @page sets exact A4 margins (13mm 14mm / 10mm 12mm); keep WebView2 margins 0 to avoid double margins
                        ps.MarginTop = 0; ps.MarginBottom = 0; ps.MarginLeft = 0; ps.MarginRight = 0;
                        Task<bool> print = hidden.CoreWebView2.PrintToPdfAsync(savePath, ps);
                        await Within(print, 120000, PdfProblem.PrintLate);
                        pdfDone.TrySetResult(print.Result);
                    }
                    catch (Exception ex) { pdfDone.TrySetException(ex); }
                    finally
                    {
                        if (hidden != null)
                        {
                            try { Controls.Remove(hidden); hidden.Dispose(); } catch (Exception) { }
                        }
                        try { File.Delete(page); } catch (Exception) { }
                    }
                }));
                // (false: Windows' PDF printer did not write the file - mostly the same file open in a PDF viewer)
                if (!await pdfDone.Task) throw PdfProblem.NotWritten();
                Post(new Dictionary<string, object> { ["cmd"] = "pdfExported", ["ok"] = true, ["path"] = savePath, ["name"] = Path.GetFileName(savePath), ["error"] = "" });
                Log.Info("exported native PDF to " + savePath);
            }
            catch (Exception ex) { PdfFailed(ex); }
        }

        /// <summary>Chinese and English in one text, for a message to the page that has one field for it (a project that
        /// is not saved; the PDF's say each apart: PdfProblem).</summary>
        static string Both(string zh, string en) => zh + " / " + en;

        /// <summary>Waits for a step of the web control, that long at most: then the problem late makes (the step is given
        /// up; an error it still meets later is looked at, so that none stays unseen).</summary>
        static async Task Within(Task step, int milliseconds, Func<Exception> late)
        {
            if (await Task.WhenAny(step, Task.Delay(milliseconds)) != step)
            {
                var _ = step.ContinueWith(given => given.Exception, TaskContinuationOptions.OnlyOnFaulted);
                throw late();
            }
            await step;
        }

        /// <summary>The recent files (recent.json: {"max", "items": [{"path", "pinned"}]}; a list of before is read too): each
        /// with its name, whether it is there now ("exists"; one that is not stays listed, greyed, until removed) and
        /// whether it is pinned (pinned ones first; never dropped for newer ones).</summary>
        List<Dictionary<string, object>> LoadRecent()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                if (!File.Exists(RecentFilePath)) return list;
                object read = Json.Parse(File.ReadAllText(RecentFilePath, System.Text.Encoding.UTF8));
                var items = read is Dictionary<string, object> file && file.TryGetValue("items", out object i) ? i as List<object> : read as List<object>;
                if (read is Dictionary<string, object> withMax && withMax.TryGetValue("max", out object m) && m is long max && max >= 5 && max <= 50) recentMax = (int)max;
                foreach (object o in items ?? new List<object>())
                    if (o is Dictionary<string, object> d && d.TryGetValue("path", out object p) && p is string ps && ps.Length > 0
                        && !list.Any(x => string.Equals(x["path"] as string, ps, StringComparison.OrdinalIgnoreCase)))
                        list.Add(new Dictionary<string, object>
                        {
                            ["path"] = ps, ["name"] = Path.GetFileName(ps), ["exists"] = File.Exists(ps),
                            ["pinned"] = d.TryGetValue("pinned", out object pn) && pn is bool pinned && pinned,
                        });
            }
            catch (Exception) { }
            return list.OrderByDescending(x => (bool)x["pinned"]).ToList();
        }

        int recentMax = 10;

        void SaveRecent(List<Dictionary<string, object>> list)
        {
            try
            {
                // the pinned ones always, the others as many as the setting keeps
                var kept = list.Where(x => x.TryGetValue("pinned", out object p) && p is bool b && b).ToList();
                kept.AddRange(list.Where(x => !(x.TryGetValue("pinned", out object p) && p is bool b && b)).Take(Math.Max(0, recentMax - kept.Count)));
                list.Clear();
                list.AddRange(kept);
                Directory.CreateDirectory(userDir);
                var file = new Dictionary<string, object>
                {
                    ["max"] = (long)recentMax,
                    ["items"] = kept.Select(x => (object)new Dictionary<string, object> { ["path"] = x["path"], ["pinned"] = x.TryGetValue("pinned", out object p) && p is bool b && b }).ToList(),
                };
                File.WriteAllText(RecentFilePath, Json.Serialize(file, ensureAscii: false), new System.Text.UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        void TellRecent(List<Dictionary<string, object>> list) =>
            Post(new Dictionary<string, object> { ["cmd"] = "recentFiles", ["items"] = list.Cast<object>().ToList(), ["max"] = (long)recentMax });

        IEnumerable<string> RecentPaths() => LoadRecent().Select(d => d["path"] as string);

        void RememberRecent(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            string full = Path.GetFullPath(path);
            var list = LoadRecent();
            bool pinned = list.Any(d => string.Equals(d["path"] as string, full, StringComparison.OrdinalIgnoreCase) && (bool)d["pinned"]);
            list = list.Where(d => !string.Equals(d["path"] as string, full, StringComparison.OrdinalIgnoreCase)).ToList();
            list.Insert(pinned ? 0 : list.Count(d => (bool)d["pinned"]), new Dictionary<string, object> { ["path"] = full, ["name"] = Path.GetFileName(full), ["exists"] = true, ["pinned"] = pinned });
            SaveRecent(list);
            Taskbar.AddRecent(full);
            TellRecent(list);
        }

        /// <summary>{cmd: "pinRecent", path, pinned}, {cmd: "removeRecent", path}, {cmd: "recentMax", n}: only files of the
        /// list the window keeps itself.</summary>
        void ChangeRecent(string command, string path, object value)
        {
            var list = LoadRecent();
            var item = list.FirstOrDefault(d => string.Equals(d["path"] as string, path ?? "", StringComparison.OrdinalIgnoreCase));
            if (command == "recentMax")
            {
                if (value == null) return;
                recentMax = Math.Max(5, Math.Min(50, Convert.ToInt32(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture))));
            }
            else if (item == null) return;
            else if (command == "pinRecent") item["pinned"] = value is bool on && on;
            else if (command == "removeRecent") list.Remove(item);
            list = list.OrderByDescending(x => (bool)x["pinned"]).ToList();
            SaveRecent(list);
            TellRecent(list);
        }

        /// <summary>{cmd: "openRecent", path} of a file the window knows: opened as when it was first opened; one that is
        /// gone or cannot be read is said to the page instead.</summary>
        void OpenRecent(string path)
        {
            string full = HostGrants.Full(path);
            try
            {
                if (!File.Exists(full)) throw new FileNotFoundException("the file is not there", full);
                // (tried as it is read then: a workbook that is open in Excel can be read)
                using (new FileStream(LongPath.Extended(full), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { }
            }
            catch (Exception error)
            {
                Log.Warning("a recent file cannot be opened (" + error.Message + ")");
                var (en, zh) = FileProblem.OpenWords(error);     // (the words of opening: nothing was to be saved)
                TellOpenFailed(path, en, zh);
                return;
            }
            OpenLocalPaths(new[] { full });
        }

        /// <summary>{cmd: "openRecentFailed", path, error, errorEn, errorZh}: the file asked for was not opened, and why.</summary>
        void TellOpenFailed(string path, string en, string zh) =>
            Post(new Dictionary<string, object> { ["cmd"] = "openRecentFailed", ["path"] = path ?? "", ["error"] = Runtime.Say(zh, en), ["errorEn"] = en, ["errorZh"] = zh });

        void RevealFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string full = Path.GetFullPath(path);
                string args = File.Exists(full) ? "/select,\"" + full + "\"" : Directory.Exists(full) ? "\"" + full + "\"" : null;
                if (args != null) Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
            }
            catch (Exception) { }
        }

        void PickProjectFile()
        {
            using (var dlg = new OpenFileDialog
            {
                Multiselect = false, RestoreDirectory = true,
                Filter = FileTypes.Projects,
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.FileName))
                    SendLocalPaths(new[] { dlg.FileName });
            }
        }

        void PickDataFiles()
        {
            using (var dlg = new OpenFileDialog
            {
                Multiselect = true, RestoreDirectory = true,
                Filter = FileTypes.Data,
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.FileNames.Length > 0)
                    SendLocalPaths(dlg.FileNames);
            }
        }

        /// <summary>The project of a project .pkd; null for an experiment, and for a file that is no zip (its reading as an
        /// experiment then says what is wrong).</summary>
        static string ProjectTextOrNull(string path)
        {
            try { return PkFile.ProjectText(path); }
            catch (Exception) { return null; }
        }

        /// <summary>Files and folders (a double-click, a drop on the window, the Open dialogs, the command line) to the page:
        /// {cmd: "openLocalBatch", files}. One that cannot be read - gone, held by another program, damaged, of a newer
        /// version - is said to the page with the reason ({cmd: "openLocalFailed"}), never only logged.</summary>
        void SendLocalPaths(IEnumerable<string> rawPaths)
        {
            var files = new List<string>();
            var failed = new List<object>();       // {name, errorEn, errorZh} of each file that was not opened
            void Failed(string path, Exception error)
            {
                Log.Warning("could not read local file " + path + ": " + error.Message);
                var (en, zh) = FileProblem.OpenWords(error);
                string name = path;
                try { name = Path.GetFileName(path.TrimEnd('\\', '/')); } catch (Exception) { }
                failed.Add(new Dictionary<string, object> { ["name"] = string.IsNullOrEmpty(name) ? path : name, ["errorEn"] = en, ["errorZh"] = zh });
            }
            foreach (string raw in rawPaths ?? Enumerable.Empty<string>())
            {
                try
                {
                    string full = Path.GetFullPath(raw);
                    if (Directory.Exists(full))
                    {
                        foreach (string f in Directory.GetFiles(full).OrderBy(x => x))
                            if (SupportedDataExts.Contains(Path.GetExtension(f))) files.Add(f);
                    }
                    else if (File.Exists(full))
                    {
                        files.Add(full);
                    }
                    else Failed(full, new FileNotFoundException("the file is not there", full));
                }
                catch (Exception error) { Failed(raw, error); }
            }
            var batch = new List<object>();
            foreach (string full in files)
            {
                try
                {
                    string ext = Path.GetExtension(full).ToLowerInvariant();
                    string name = Path.GetFileName(full);
                    if (ext == InstallShared.OldPkExtension)
                    {
                        // a file of before (.pk): not opened - the page says to rename it .pkd (only the name changes)
                        batch.Add(new Dictionary<string, object> { ["kind"] = "oldpk", ["name"] = name, ["path"] = full });
                        continue;
                    }
                    string project = ext == ".pkd" ? ProjectTextOrNull(full) : null;
                    if (project != null)
                    {
                        // a project .pkd: the page opens it as a project, and Save may write it back
                        batch.Add(new Dictionary<string, object>
                        {
                            ["kind"] = "project", ["name"] = name, ["path"] = full, ["text"] = project,
                        });
                        grants.GrantProject(full);
                    }
                    else if (ext == ".pkd")
                    {
                        var read = PkFile.ReadFile(full, true, true);
                        if (!ChecksumOk(full, read)) continue;
                        grants.GrantExperiment(full);
                        batch.Add(new Dictionary<string, object>
                        {
                            ["kind"] = "pk", ["name"] = name, ["path"] = full,
                            ["run"] = read.Run, ["analysis"] = read.Analysis, ["info"] = read.Info,
                        });
                    }
                    else if (ext == ".pkproj" || ext == ".pka" || ext == ".json")
                    {
                        batch.Add(new Dictionary<string, object>
                        {
                            ["kind"] = "project", ["name"] = name, ["path"] = full,
                            ["text"] = SafeFile.ReadText(full),
                        });
                        grants.Grant(full);        // "Save" may write it back without a dialog
                    }
                    else
                    {
                        // (read as the experiment files are: a workbook that is still open in Excel opens all the same)
                        byte[] bytes = SafeFile.ReadAll(full);
                        batch.Add(new Dictionary<string, object>
                        {
                            ["kind"] = "data", ["name"] = name, ["path"] = full,
                            ["dataBase64"] = Convert.ToBase64String(bytes),
                            // the file's own date (milliseconds since 1970): the page records it as the date of the
                            // source; the File it makes of the bytes would carry the moment of the import
                            ["modified"] = new DateTimeOffset(File.GetLastWriteTimeUtc(full)).ToUnixTimeMilliseconds(),
                        });
                    }
                    RememberRecent(full);
                }
                catch (Exception ex) { Failed(full, ex); }
            }
            if (batch.Count > 0)
                Post(new Dictionary<string, object> { ["cmd"] = "openLocalBatch", ["files"] = batch });
            if (failed.Count > 0)
                Post(new Dictionary<string, object> { ["cmd"] = "openLocalFailed", ["files"] = failed });
        }

        /// <summary>"Save" of the project. Written without a dialog only into a project file (.pkproj, .pka, .json) this
        /// window handed out itself - one it opened for the page, or one a "Save as" dialog of it returned; for any other
        /// path, as for none, the user chooses the place. notInto: paths never written ("Save a copy of this dataset...": the
        /// files of the projects open in the page).</summary>
        void SaveProjectFile(string existingPath, string suggestedName, string text, string base64 = null, string startIn = null,
                             List<string> notInto = null)
        {
            byte[] bytes;
            try { bytes = base64 != null ? Convert.FromBase64String(base64) : text != null ? new System.Text.UTF8Encoding(false).GetBytes(text) : null; }
            catch (FormatException) { bytes = null; }
            if (bytes == null) return;
            try
            {
                // a project larger than the page opens: refused before anything is written
                var (tooLarge, tooLargeZh) = HostGrants.TooLarge(bytes);
                if (tooLarge != null)
                {
                    Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = false, ["error"] = Runtime.Say(tooLargeZh, tooLarge) });
                    return;
                }
                string target = grants.MayWrite(existingPath) ? HostGrants.Full(existingPath) : null;
                // someone else changed the file since this window opened or saved it: asked (overwrite, save as, cancel)
                if (target != null && grants.ChangedSince(target))
                {
                    string choice = AskChanged(target, keepPrevious);            // (it says whether the version before is kept)
                    if (choice == FileQuestion.Cancel)
                    {
                        Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = false, ["cancelled"] = true });
                        return;
                    }
                    if (choice == FileQuestion.SaveAs)
                    {
                        suggestedName = Path.GetFileName(target);
                        target = null;
                    }
                }
                if (target == null)
                {
                    if (!string.IsNullOrWhiteSpace(existingPath))
                        Log.Warning("the page asked to save into a file this window did not hand out: the place is asked for");
                    // a recent file this window did not hand out in this session (the work of before a restart): the
                    // dialog opens on it, so Enter and the question about replacing it save over it - the page's word
                    // for a path alone writes nowhere
                    string known = !string.IsNullOrWhiteSpace(existingPath) && !grants.MayWrite(existingPath) && HostGrants.InList(existingPath, RecentPaths())
                        ? HostGrants.Full(existingPath) : null;
                    string knownDir = known != null ? Path.GetDirectoryName(known) : null;
                    string name = "project.pkd";
                    try { if (known != null) name = Path.GetFileName(known); else if (!string.IsNullOrWhiteSpace(suggestedName)) name = Path.GetFileName(suggestedName); } catch (Exception) { }
                    using (var dlg = new SaveFileDialog
                    {
                        FileName = name,
                        // (DefaultExt "pkd": a bare name typed becomes a .pkd, never an old .pk the program no longer opens)
                        OverwritePrompt = true, AddExtension = true, DefaultExt = "pkd", RestoreDirectory = true,
                        Filter = FileTypes.Pkd + "|" + FileTypes.All,
                    })
                    {
                        string first = StartFolder(startIn);
                        if (knownDir != null && Directory.Exists(knownDir)) dlg.InitialDirectory = knownDir;
                        else if (first != null && Directory.Exists(first)) dlg.InitialDirectory = first;
                        else if (lastExportFolder != null && Directory.Exists(lastExportFolder)) dlg.InitialDirectory = lastExportFolder;
                        if (dlg.ShowDialog(this) != DialogResult.OK)
                        {
                            Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = false, ["cancelled"] = true });
                            return;
                        }
                        target = dlg.FileName;
                    }
                }
                string full = Path.GetFullPath(target);
                // a copy of a dataset never takes the place of the file of a project open in the page (that file would
                // then hold the one dataset, and the page would still say all is saved)
                if (notInto != null && HostGrants.InList(full, notInto))
                {
                    Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = false,
                        ["error"] = Both("\u8fd9\u662f\u4e00\u4e2a\u5df2\u6253\u5f00\u9879\u76ee\u7684\u6587\u4ef6\uff0c\u8bf7\u7ed9\u526f\u672c\u6362\u4e00\u4e2a\u540d\u5b57",
                                         "That is the file of a project that is open: choose another name for the copy") });
                    return;
                }
                // an experiment file holds measured data: a project never takes its place
                if (File.Exists(full) && PkFile.IsExperiment(full))
                {
                    Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = false,
                        ["error"] = "\u8fd9\u662f\u5b9e\u9a8c\u6587\u4ef6\uff08\u539f\u59cb\u6570\u636e\uff09\uff0c\u4e0d\u80fd\u7528\u9879\u76ee\u8986\u76d6\u5b83\uff0c\u8bf7\u6362\u4e00\u4e2a\u540d\u5b57 / "
                                    + "That is an experiment file (measured data): a project cannot replace it - choose another name" });
                    return;
                }
                // power-safe: written to the disk and read back before it takes the place of the file, whose version
                // before stays beside it (hidden .bak) as "Keep the version before" says (the overwrite question says so too)
                SafeFile.Write(full, bytes, null, keepBackup: keepPrevious, hideBackup: true);
                if (!keepPrevious)
                    try { if (File.Exists(full + SafeFile.BackupSuffix)) { File.SetAttributes(full + SafeFile.BackupSuffix, FileAttributes.Normal); File.Delete(full + SafeFile.BackupSuffix); } }
                    catch (Exception) { }
                grants.GrantProject(full);       // the user chose it (or it was handed out as a project): the next "Save" writes there
                lastExportFolder = Path.GetDirectoryName(full);
                RememberRecent(full);
                Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = true, ["path"] = full, ["name"] = Path.GetFileName(full) });
            }
            catch (Exception ex)
            {
                // what happened and what to do (read-only, no permission, disk full, in use, the folder gone)
                var (en, zh) = FileProblem.Words(ex);
                Log.Warning("a project file could not be saved (" + ex.Message + ")");
                Post(new Dictionary<string, object> { ["cmd"] = "projectSaved", ["ok"] = false, ["error"] = Runtime.Say(zh, en), ["errorEn"] = en, ["errorZh"] = zh });
            }
        }

        void ApplyZoom(double factor)
        {
            savedZoom = Math.Max(WindowPlacement.MinZoom, Math.Min(WindowPlacement.MaxZoom, Math.Round(factor, 2)));
            try { if (view != null) view.ZoomFactor = savedZoom; } catch (Exception) { }
            SavePlacement();
            TellZoom();
        }

        void ToggleFullscreen()
        {
            if (!isFullscreen)
            {
                prevBorderStyle = FormBorderStyle;
                prevWindowState = WindowState;
                prevBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
                isFullscreen = true;
                LayoutCaption();
                // (3.24.3) the page shows a way out ("Leave full screen (F11)")
                if (pageReady) Post(new Dictionary<string, object> { ["cmd"] = "fullscreenChanged", ["on"] = true });
            }
            else
            {
                FormBorderStyle = prevBorderStyle;
                WindowState = prevWindowState;
                if (prevWindowState == FormWindowState.Normal && prevBounds.Width > 0) Bounds = prevBounds;
                isFullscreen = false;
                LayoutCaption();
                if (pageReady) Post(new Dictionary<string, object> { ["cmd"] = "fullscreenChanged", ["on"] = false });
            }
        }

        async Task StartAsync()
        {
            try
            {
                // the web profile (see WebProfile): installed, in the user's own local application data; only what the
                // page keeps is left from one start to the next, and Edge downloads no add-on components into it
                string folder = WebProfile.Folder(userDir, profile, Runtime.Edition == "installed", InstallShared.DisplayName(appName));
                try
                {
                    string moved = WebProfile.MoveOld(Path.Combine(userDir, profile), folder);
                    if (moved != null) Log.Info(moved);
                }
                catch (Exception error) { Log.Warning("the window's web profile could not be moved to " + folder + " (" + error.Message + ")"); }
                string source = carryOverFrom.FirstOrDefault(Directory.Exists);
                if (source != null) CarryOverEdgeProfile(source, Path.Combine(folder, "EBWebView"), appName);
                try
                {
                    long freed = WebProfile.Trim(folder);
                    if (freed >= 1048576) Log.Info("the window's web profile: " + (freed / 1048576) + " MB of caches and add-ons removed");
                }
                catch (Exception error) { Log.Warning("the window's web profile could not be trimmed (" + error.Message + ")"); }
                var env = await CoreWebView2Environment.CreateAsync(null, folder, new CoreWebView2EnvironmentOptions(WebProfile.BrowserArguments));
                wvEnv = env;
                await view.EnsureCoreWebView2Async(env);
                var core = view.CoreWebView2;
                if (!string.IsNullOrEmpty(VirtualHostName) && !string.IsNullOrEmpty(VirtualHostFolder) && Directory.Exists(VirtualHostFolder))
                    core.SetVirtualHostNameToFolderMapping(VirtualHostName, VirtualHostFolder, CoreWebView2HostResourceAccessKind.Allow);
                try { if (Math.Abs(savedZoom - 1.0) > 0.005) view.ZoomFactor = savedZoom; } catch (Exception) { }
                // Ctrl+plus, Ctrl+minus, Ctrl+0 and Ctrl+wheel (the web control's own) are remembered for the next start
                var zoomed = view;
                zoomed.ZoomFactorChanged += (s, e) =>
                {
                    try { savedZoom = Math.Max(WindowPlacement.MinZoom, Math.Min(WindowPlacement.MaxZoom, Math.Round(zoomed.ZoomFactor, 2))); } catch (Exception) { }
                    TellZoom();
                };
                core.Settings.AreDevToolsEnabled = false;
                if (customFrame)
                    try { core.Settings.IsNonClientRegionSupportEnabled = true; }      // (CSS app-region: drag moves the window)
                    catch (Exception error) { Log.Warning("the page's title bar cannot move the window here (" + error.Message + ")"); }
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = true;
                // the page's dialogs are this window's own (see OnScriptDialog): "Stay" must keep the window open
                core.Settings.AreDefaultScriptDialogsEnabled = false;
                core.ScriptDialogOpening += OnScriptDialog;
                // no script from the internet in the program's window (the page is self-contained): G16.0-8
                try
                {
                    core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.Script);
                    core.WebResourceRequested += (s, e) =>
                    {
                        try
                        {
                            var at = new Uri(e.Request.Uri);
                            if (!HostGrants.LocalScript(at, url)) e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
                        }
                        catch (Exception) { }
                    };
                }
                catch (Exception error) { Log.Warning("remote scripts could not be kept out (" + error.Message + ")"); }
                core.WebMessageReceived += OnWebMessage;
                core.DownloadStarting += OnDownload;
                var watched = view;
                core.ProcessFailed += (s, e) => OnProcessFailed(watched, e);
                // a right-click the page does not handle itself: the editing items only, no browser menu (OnContextMenu)
                try { core.ContextMenuRequested += OnContextMenu; }
                catch (Exception error) { Log.Warning("the web control's own right-click menu stays as it is (" + error.Message + ")"); }
                // where the page is shown: the program's window, for which user
                hostScript = await core.AddScriptToExecuteOnDocumentCreatedAsync("window.PKHost = " + Json.Serialize(HostInfo()) + ";");
                // a shared room needs the website's server: in the window (the desktop program's https://app.platekinetics.local
                // has none) the page's Share button would only fail, so it is not shown - as the program's shell hides it
                await core.AddScriptToExecuteOnDocumentCreatedAsync(
                    "document.addEventListener('DOMContentLoaded', function () { var s = document.createElement('style');" +
                    " s.textContent = '#btnShare { display: none !important; }'; document.head.appendChild(s); });");
                // links that open a new window (a shared room's web address) go to the default browser
                core.NewWindowRequested += (s, e) =>
                {
                    e.Handled = true;
                    OpenExternally(e.Uri);
                };
                // leaving the page for about:blank is how the window closes (see OnClosing)
                core.NavigationCompleted += (s, e) =>
                {
                    if (closeAsked)
                    {
                        // (a load of the page itself that the closing cut short is no answer)
                        if (e.NavigationId != pageNavigation) OnLeft(e.IsSuccess && core.Source == "about:blank");
                        return;
                    }
                    // the page could not be loaded (the service may still be starting): try again in 3 s, until it loads
                    if (!e.IsSuccess && !closeConfirmed && e.NavigationId == pageNavigation
                        && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    {
                        reload.Start();
                        if (++loadFailures == 3) ShowStartupProblem(false, "the page " + url + " did not load: " + e.WebErrorStatus);
                    }
                    // the page is there: experiment files waiting to be shown go to it
                    if (e.IsSuccess && e.NavigationId == pageNavigation)
                    {
                        pageReady = true;
                        loadFailures = 0;
                        HideStartupProblem();
                        if (toOpen.Count > 0 || toOpenLocal.Count > 0 || pendingView != null) opening.Start();
                    }
                };
                core.NavigationStarting += (s, e) =>
                {
                    if (closeAsked && e.Uri == "about:blank") { closeTimeout.Stop(); return; }   // the page answers: no forced close
                    bool own = e.Uri.StartsWith(url, StringComparison.OrdinalIgnoreCase);
                    if (own) { pageNavigation = e.NavigationId; reload.Stop(); pageReady = false; }
                    // the page must not wander off to another site inside the program's window
                    if (closeAsked || e.Uri == "about:blank" || own) return;
                    e.Cancel = true;
                    OpenExternally(e.Uri);
                };
                core.Navigate(url);
                // the jump list (right-click on the taskbar button): the recent files and the common commands
                if (!jumpListMade)
                {
                    jumpListMade = true;
                    Taskbar.JumpList(Application.ExecutablePath, Standalone || AnalysisOnly ? Taskbar.AnalysisTasks() : Taskbar.LiveTasks());
                }
            }
            catch (Exception error)
            {
                StartFailure = error;
                Log.Error("the window's web control could not be started: the window says why", error);
                BeginInvoke(new Action(() => ShowStartupProblem(true, error.Message)));
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetForegroundWindow(IntPtr window);

        bool jumpListMade;
        double toldZoom = -1;
        bool keepPrevious = true;              // a project file's version before stays beside it (hidden .bak)

        /// <summary>Windows' look changed (accent, text size, contrast, theme): the page is told.</summary>
        void TellSystemLook()
        {
            if (!pageReady) return;
            var look = SystemLook.Read();
            look["cmd"] = "systemLook";
            Post(look);
        }

        /// <summary>The first start of this version for this user: the page shows what changed ({cmd: "updatedTo"}).</summary>
        void TellNewVersion()
        {
            try
            {
                string mark = Path.Combine(userDir, "seen-version.txt");
                string now = CommandLine.ShortVersion(CurrentVersion ?? AnalysisRunner.ProgramVersion());
                string before = File.Exists(mark) ? File.ReadAllText(mark).Trim() : null;
                if (before == now) return;
                File.WriteAllText(mark, now);
                if (before != null && Updater.IsNewer(now, before))
                    Post(new Dictionary<string, object> { ["cmd"] = "updatedTo", ["from"] = before, ["to"] = now });
            }
            catch (Exception) { }
        }

        // ---- the page's title bar (TitleBar.cs)

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (TitleBarMode != "custom" || customFrame) return;
            customFrame = true;
            caption = new CaptionButtons(this) { Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Controls.Add(caption);
            caption.BringToFront();
            LayoutCaption();
            // the frame without Windows' caption (WM_NCCALCSIZE below)
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0020 | 0x0002 | 0x0001 | 0x0004 | 0x0010);   // FRAMECHANGED | NOMOVE | NOSIZE | NOZORDER | NOACTIVATE
            Log.Info("the window draws its own title bar (settings: general.titleBar)");
        }

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr window);

        /// <summary>The buttons at the top right, the thin strip above the page (the top resize border; none when maximized).</summary>
        void LayoutCaption()
        {
            if (!customFrame || caption == null) return;
            bool maximized = IsHandleCreated && IsZoomed(Handle);
            int strip = maximized || isFullscreen ? 0 : CustomFrame.TopStrip * DeviceDpi / 96;
            if (Padding.Top != strip) Padding = new Padding(0, strip, 0, 0);
            int width = 3 * CaptionButtons.ButtonWidth * DeviceDpi / 96, height = strip + CaptionButtons.BarHeight * DeviceDpi / 96;
            caption.Bounds = new Rectangle(ClientSize.Width - width, 0, width, height);
            caption.Visible = !isFullscreen;
            caption.Invalidate();
            TellTitleBar();
        }

        /// <summary>{cmd: "titleBarInfo"}: what the page's bar needs to fit the window's buttons.</summary>
        void TellTitleBar()
        {
            if (!pageReady) return;
            Post(new Dictionary<string, object>
            {
                ["cmd"] = "titleBarInfo", ["mode"] = customFrame ? "custom" : "system", ["height"] = (long)CaptionButtons.BarHeight,
                ["buttonsWidth"] = (long)(3 * CaptionButtons.ButtonWidth), ["top"] = (long)(customFrame && !(IsHandleCreated && IsZoomed(Handle)) && !isFullscreen ? CustomFrame.TopStrip : 0),
                ["maximized"] = IsHandleCreated && IsZoomed(Handle), ["active"] = ContainsFocus || Form.ActiveForm == this, ["fullscreen"] = isFullscreen,
            });
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutCaption();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            LayoutCaption();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (caption != null) caption.Active = true;
            TellTitleBar();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (caption != null) caption.Active = false;
            TellTitleBar();
        }

        protected override void WndProc(ref Message m)
        {
            // Windows' look changed (WM_SETTINGCHANGE, WM_DWMCOLORIZATIONCOLORCHANGED, WM_THEMECHANGED, WM_SYSCOLORCHANGE)
            if ((m.Msg == 0x1A || m.Msg == 0x320 || m.Msg == 0x31A || m.Msg == 0x15) && pageReady) BeginInvoke(new Action(TellSystemLook));
            // Windows ends the session (shut down, restart, sign out): the place and the last autosave are written first
            if (m.Msg == 0x11) { SavePlacement(); autosave.Complete(TimeSpan.FromSeconds(2)); }      // WM_QUERYENDSESSION
            if (customFrame && m.Msg == CustomFrame.WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
            {
                int top = CustomFrame.ReadTop(m.LParam);
                base.WndProc(ref m);
                CustomFrame.WriteTop(m.LParam, top + (IsZoomed(Handle) ? CustomFrame.MaximizedFrame(DeviceDpi) : 0));
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
            if (customFrame && m.Msg == CustomFrame.WM_NCHITTEST && !IsZoomed(Handle) && !isFullscreen)
            {
                Point at = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                m.Result = (IntPtr)CustomFrame.TopHit(at.X, at.Y, ClientSize.Width, CustomFrame.TopStrip * DeviceDpi / 96, 16 * DeviceDpi / 96, (int)m.Result);
            }
        }

        /// <summary>{cmd: "zoomChanged", zoom}: the page's zoom setting shows the zoom as it is (Ctrl+wheel changes it too).</summary>
        void TellZoom()
        {
            if (Math.Abs(toldZoom - savedZoom) < 0.001 || !pageReady) return;
            toldZoom = savedZoom;
            Post(new Dictionary<string, object> { ["cmd"] = "zoomChanged", ["zoom"] = savedZoom });
        }

        /// <summary>The jump list's "Open files..." (the desktop analysis program): the dialog, once the window is there.</summary>
        public void RequestPick()
        {
            if (IsHandleCreated) BeginInvoke(new Action(PickDataFiles));
            else Load += (s, e) => BeginInvoke(new Action(PickDataFiles));
        }

        /// <summary>Bring the window to the front (a second start of the program asks for this) and tell the page.</summary>
        public void ShowToFront()
        {
            // a minimized window comes back as it was before (SW_RESTORE: maximized when it was), never made small
            if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9);
            Show();
            Activate();
            BringToFront();
            try { SetForegroundWindow(Handle); } catch (Exception) { }
            if (pageReady) Post(new Dictionary<string, object> { ["cmd"] = "focus" });
        }

        const int CarryOverTries = 5;          // starts that try the carry-over before it is given up

        /// <summary>The window of an earlier version kept its web profile elsewhere (the Python programs: the Edge profile
        /// "browser"; the window up to 2.2: one "webview" for every user). Before the web control first starts, a copy of
        /// that profile becomes this user's own (the same web engine, the same address), so what the page saved there -
        /// language, analysis settings, its autosave - is still there. The old profile is left as it was. Caches are not
        /// copied. The carry-over is done only once the copy is in place: until then a marker beside it stays and the next
        /// start tries again (the profile the web control made meanwhile is put aside, not deleted).</summary>
        public static void CarryOverEdgeProfile(string edgeProfile, string webviewProfile, string appName = null)
        {
            string pending = webviewProfile + ".carry-over";   // begun, not done yet; holds the number of tries
            if (!Directory.Exists(edgeProfile) || (Directory.Exists(webviewProfile) && !File.Exists(pending))) return;
            try
            {
                // two starts at the same moment must not copy into the same folder: the second waits, then finds it done
                string name = "Local\\" + (appName ?? Path.GetFileNameWithoutExtension(Application.ExecutablePath)) + "-carry-over";
                using (var gate = new System.Threading.Mutex(false, name))
                {
                    bool owned;
                    try { owned = gate.WaitOne(60000); }
                    catch (System.Threading.AbandonedMutexException) { owned = true; }   // the other start ended without letting go
                    if (!owned)
                    {
                        Log.Warning("another start is still carrying over the old Edge profile; this window does not wait for it");
                        return;
                    }
                    try { CarryOver(edgeProfile, webviewProfile, pending); }
                    finally { gate.ReleaseMutex(); }
                }
            }
            catch (Exception error) { Log.Error("carrying over the old Edge profile failed", error); }
        }

        static void CarryOver(string edgeProfile, string webviewProfile, string pending)
        {
            if (!Directory.Exists(edgeProfile) || (Directory.Exists(webviewProfile) && !File.Exists(pending))) return;   // done meanwhile
            int tries = 0;
            try { if (File.Exists(pending)) int.TryParse(File.ReadAllText(pending).Trim(), out tries); } catch (Exception) { }
            if (tries >= CarryOverTries)
            {
                try { File.Delete(pending); } catch (Exception) { }
                Log.Error("carrying over the old Edge profile failed at " + tries + " starts; it is not tried again");
                return;
            }
            string partial = webviewProfile + ".copying", aside = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(pending));
                File.WriteAllText(pending, (tries + 1).ToString());
                if (Directory.Exists(partial)) Directory.Delete(partial, true);
                CopyTree(new DirectoryInfo(edgeProfile), new DirectoryInfo(partial));
                if (Directory.Exists(webviewProfile))
                {
                    // the profile the web control made after an earlier try had failed
                    aside = webviewProfile + ".unused-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    Retried(() => Directory.Move(webviewProfile, aside));
                }
                Retried(() => Directory.Move(partial, webviewProfile));
            }
            catch (Exception error)
            {
                Log.Error("carrying over the old Edge profile failed (try " + (tries + 1) + " of " + CarryOverTries
                          + "); the window starts with a new one", error);
                try { if (aside != null && !Directory.Exists(webviewProfile)) Directory.Move(aside, webviewProfile); } catch (Exception) { }
                try { if (Directory.Exists(partial)) Directory.Delete(partial, true); } catch (Exception) { }
                return;
            }
            try { Retried(() => File.Delete(pending)); }
            catch (Exception error) { Log.Error("the carry-over marker " + pending + " could not be removed: the next start carries the profile over again", error); }
            Log.Info("the window's settings were carried over from the old Edge profile (" + edgeProfile + ")"
                     + (aside != null ? "; the window's profile of the earlier start is kept in " + aside : ""));
        }

        /// <summary>A rename or delete that a virus scanner or the search indexer may hold up for a moment (it still has a
        /// file just written open): tried up to 10 times, 300 ms apart.</summary>
        static void Retried(Action action)
        {
            for (int i = 1; ; i++)
            {
                try { action(); return; }
                catch (Exception error) when (i < 10 && (error is IOException || error is UnauthorizedAccessException))
                {
                    System.Threading.Thread.Sleep(300);
                }
            }
        }

        static readonly string[] Skip = { "Cache", "Code Cache", "GPUCache", "GrShaderCache", "ShaderCache", "DawnCache",
                                          "DawnGraphiteCache", "DawnWebGPUCache", "GraphiteDawnCache", "Crashpad", "BrowserMetrics",
                                          "Service Worker" };

        static void CopyTree(DirectoryInfo from, DirectoryInfo to)
        {
            to.Create();
            foreach (var f in from.GetFiles())
            {
                if (f.Name.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) || f.Name == "lockfile" || f.Name == "LOCK") continue;
                try { f.CopyTo(Path.Combine(to.FullName, f.Name), false); }
                catch (IOException) { }               // a file still in use (should not be: the old program is closed)
            }
            foreach (var d in from.GetDirectories())
            {
                if (Skip.Contains(d.Name, StringComparer.OrdinalIgnoreCase)) continue;
                CopyTree(d, new DirectoryInfo(Path.Combine(to.FullName, d.Name)));
            }
        }
    }
}
