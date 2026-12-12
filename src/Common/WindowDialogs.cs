// The window's own small dialogs and panels (desktop-app-standard 2.1, 2.4):
//   - CloseChoice: closing the recording program's window the first time asks what closing should do - keep the window
//     in the background (the tray icon brings it back at once) or close it - with "Remember my choice" (settings:
//     general.closeAction). Neither stops recording; the dialog says so.
//   - StartupPanel: the window cannot show its page (Windows' web control does not start, or the background service does
//     not answer): what happened in plain words, with "Try again", "Open the log folder", "Copy a report" (for whoever
//     helps), "Get WebView2 from Microsoft" when WebView2 is not installed at all and, for the recording program, "Open
//     in the browser". Never a blank window.
//   - FileQuestion: a question about a file that can lose data - it was changed elsewhere since it was opened here; its
//     raw data do not have their checksum - with buttons that say what they do ("Save as...", "Overwrite", "Cancel";
//     "Open anyway", "Cancel"), the words of the page's own questions. Never Yes / No: Windows words those in its own
//     language, and a habitual "Yes" would overwrite a colleague's changes.
//   - NoteStrip: a strip along the bottom of the window, drawn by Windows - for when the page cannot draw (it does not
//     answer): what is going on and one button. Never a dialog; the window takes it away by itself.
//   - WaitingWindow: the installed program starts while its background service is not there yet (just after Windows
//     started): a small window says so within a second, until the program's window opens.
// All speak one language, the program's dialogs' (Runtime.Say). Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SAAControl
{
    public static class CloseChoice
    {
        public const string Tray = "tray", Exit = "exit", Cancel = "cancel";

        /// <summary>Asks; returns (Tray | Exit | Cancel, whether to remember it).</summary>
        public static (string Choice, bool Remember) Ask(IWin32Window owner, string title)
        {
            using (var form = new Form
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = SystemFonts.MessageBoxFont, Padding = new Padding(16),
            })
            {
                var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
                layout.Controls.Add(new Label
                {
                    AutoSize = true, MaximumSize = new Size(460, 0), Margin = new Padding(0, 0, 0, 12),
                    // "Close the window: what should happen? The background service keeps recording either way."
                    Text = Runtime.Say("\u5173\u95ed\u7a97\u53e3\uff1a\u8981\u600e\u4e48\u505a\uff1f\u4e0d\u7ba1\u9009\u54ea\u4e00\u4e2a\uff0c\u540e\u53f0\u670d\u52a1\u90fd\u7167\u5e38\u8bb0\u5f55\u3002",
                                       "Closing the window: what should happen? Either way the background service keeps recording."),
                });
                var tray = new RadioButton
                {
                    AutoSize = true, Checked = true, Margin = new Padding(0, 0, 0, 4),
                    // "Keep it in the background (it comes back at once from the icon at the bottom right)"
                    Text = Runtime.Say("\u653e\u5230\u540e\u53f0\uff08\u4ece\u53f3\u4e0b\u89d2\u7684\u56fe\u6807\u7acb\u523b\u5c31\u80fd\u6253\u5f00\uff09",
                                       "Keep it in the background (it comes back at once from the icon at the bottom right)"),
                };
                var exit = new RadioButton
                {
                    AutoSize = true, Margin = new Padding(0, 0, 0, 12),
                    // "Close the window (it takes a few seconds to open again)"
                    Text = Runtime.Say("\u5173\u95ed\u7a97\u53e3\uff08\u518d\u6253\u5f00\u8981\u7b49\u51e0\u79d2\uff09",
                                       "Close the window (it takes a few seconds to open again)"),
                };
                var remember = new CheckBox
                {
                    AutoSize = true, Margin = new Padding(0, 0, 0, 12),
                    // "Remember my choice (Settings > General can change it)"
                    Text = Runtime.Say("\u8bb0\u4f4f\u6211\u7684\u9009\u62e9\uff08\u4ee5\u540e\u53ef\u4ee5\u5728\u201c\u8bbe\u7f6e \u2192 \u5e38\u89c4\u201d\u91cc\u6539\uff09",
                                       "Remember my choice (Settings > General can change it)"),
                };
                var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
                var cancel = new Button { Text = Runtime.Say("\u53d6\u6d88", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
                var ok = new Button { Text = Runtime.Say("\u786e\u5b9a", "OK"), DialogResult = DialogResult.OK, AutoSize = true };
                buttons.Controls.Add(cancel);
                buttons.Controls.Add(ok);
                layout.Controls.AddRange(new Control[] { tray, exit, remember, buttons });
                form.Controls.Add(layout);
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                if (form.ShowDialog(owner) != DialogResult.OK) return (Cancel, false);
                return (tray.Checked ? Tray : Exit, remember.Checked);
            }
        }
    }

    public static class FileQuestion
    {
        public const string SaveAs = "as", Overwrite = "over", Open = "open", Cancel = "cancel";

        /// <summary>The file changed since this window read or wrote it: SaveAs (the button Enter presses), Overwrite or
        /// Cancel (also Esc and the window's X). keepsBak: whether the version before stays beside the file.</summary>
        public static string Changed(IWin32Window owner, string title, string file, bool keepsBak)
        {
            using (Question form = ChangedForm(title, file, keepsBak, DpiOf(owner))) return Answer(form, owner);
        }

        /// <summary>The raw data of an experiment file do not have the checksum in it: Open or Cancel (Enter, Esc, X).</summary>
        public static string Checksum(IWin32Window owner, string title, string file)
        {
            using (Question form = ChecksumForm(title, file, DpiOf(owner))) return Answer(form, owner);
        }

        public static Question ChangedForm(string title, string file, bool keepsBak, int dpi = 96) => Build(title,
            // "This file was changed by another program or person after it was opened here:"
            Runtime.Say("\u8fd9\u4e2a\u6587\u4ef6\u5728\u6253\u5f00\u4ee5\u540e\u88ab\u522b\u7684\u7a0b\u5e8f\u6216\u522b\u4eba\u6539\u8fc7\uff1a",
                        "This file was changed by another program or person after it was opened here:"),
            file,
            // "Overwrite loses the other changes (the version before stays as a hidden .bak | no copy is kept: "Keep the
            // version before" is off). Save as... saves your work as a new file."
            keepsBak ? Runtime.Say("\u201c\u8986\u76d6\u201d\u4f1a\u4e22\u6389\u522b\u4eba\u7684\u6539\u52a8\uff08\u4e0a\u4e00\u7248\u7559\u5728\u540c\u540d\u7684\u9690\u85cf .bak \u6587\u4ef6\u91cc\uff09\u3002\u201c\u53e6\u5b58\u4e3a\u2026\u201d\u628a\u4f60\u7684\u5de5\u4f5c\u5b58\u6210\u4e00\u4e2a\u65b0\u6587\u4ef6\u3002",
                                   "\"Overwrite\" loses the other changes (the version before stays as a hidden .bak). \"Save as\u2026\" saves your work as a new file.")
                     : Runtime.Say("\u201c\u8986\u76d6\u201d\u4f1a\u4e22\u6389\u522b\u4eba\u7684\u6539\u52a8\uff0c\u800c\u4e14\u4e0d\u7559\u4e0a\u4e00\u7248\uff1a\u201c\u4fdd\u7559\u4e0a\u4e00\u7248\u201d\u5df2\u5173\u95ed\u3002\u201c\u53e6\u5b58\u4e3a\u2026\u201d\u628a\u4f60\u7684\u5de5\u4f5c\u5b58\u6210\u4e00\u4e2a\u65b0\u6587\u4ef6\u3002",
                                   "\"Overwrite\" loses the other changes, and no copy is kept: \"Keep the version before\" is off. \"Save as\u2026\" saves your work as a new file."),
            dpi, SaveAs,
            new[] { SaveAs, Runtime.Say("\u53e6\u5b58\u4e3a\u2026", "Save as\u2026") },
            new[] { Overwrite, Runtime.Say("\u8986\u76d6", "Overwrite") },
            new[] { Cancel, Runtime.Say("\u53d6\u6d88", "Cancel") });

        public static Question ChecksumForm(string title, string file, int dpi = 96) => Build(title,
            // "The raw data in this file were changed after the run (their checksum does not match):"
            Runtime.Say("\u8fd9\u4e2a\u6587\u4ef6\u91cc\u7684\u539f\u59cb\u6570\u636e\u5728\u8bb0\u5f55\u4ee5\u540e\u88ab\u6539\u8fc7\uff08\u6821\u9a8c\u503c\u5bf9\u4e0d\u4e0a\uff09\uff1a",
                        "The raw data in this file were changed after the run (their checksum does not match):"),
            file, Runtime.Say("\u4ecd\u7136\u6253\u5f00\u5417\uff1f", "Open it anyway?"),
            dpi, Cancel,
            new[] { Open, Runtime.Say("\u4ecd\u7136\u6253\u5f00", "Open anyway") },
            new[] { Cancel, Runtime.Say("\u53d6\u6d88", "Cancel") });

        /// <summary>A question's form: its buttons from left to right (Tag: the answer each gives), and the answer of
        /// the button that was clicked (Cancel until then).</summary>
        public sealed class Question : Form
        {
            public Button[] Line = new Button[0];
            public string Chosen = Cancel;
        }

        static int DpiOf(IWin32Window owner) => owner is Control control ? control.DeviceDpi : 96;

        static string Answer(Question form, IWin32Window owner) => form.ShowDialog(owner) == DialogResult.OK ? form.Chosen : Cancel;

        // the form: a warning sign, what happened, the file's name and under it its folder (each on one line; one too
        // long for it ends in "..." and shows whole when the mouse rests on it), what the buttons do, the buttons from
        // left to right - enterKey's is the one Enter presses, Cancel's the one of Esc and the X
        static Question Build(string title, string lead, string file, string tail, int dpi, string enterKey, params string[][] buttons)
        {
            int S(int px) => px * dpi / 96;
            var form = new Question
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = SystemFonts.MessageBoxFont, Padding = new Padding(S(16)),
            };
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            row.Controls.Add(new PictureBox
            {
                Image = SystemIcons.Warning.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(S(32), S(32)), Margin = new Padding(0, 0, S(14), 0),
            });
            var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            int width = S(460);
            layout.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, S(6)), Text = lead, UseMnemonic = false });
            string name = file ?? "", folder = "";
            try { name = System.IO.Path.GetFileName(file); folder = System.IO.Path.GetDirectoryName(file) ?? ""; } catch (Exception) { }
            int lineHeight = TextRenderer.MeasureText("Xg", form.Font).Height + S(2);
            Label OneLine(string text, int below) => new Label
            {
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Text = text, Size = new Size(width, lineHeight), Margin = new Padding(0, 0, 0, below),
            };
            layout.Controls.Add(OneLine(name, folder.Length > 0 ? 0 : S(12)));
            if (folder.Length > 0) layout.Controls.Add(OneLine(folder, S(12)));
            layout.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, S(16)), Text = tail, UseMnemonic = false });
            var line = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            var made = new Button[buttons.Length];
            for (int i = buttons.Length - 1; i >= 0; i--)          // (the line fills from the right)
            {
                string key = buttons[i][0];
                var button = new Button
                {
                    Text = buttons[i][1], Tag = key, AutoSize = true, UseMnemonic = false, MinimumSize = new Size(S(88), S(26)),
                    Margin = new Padding(S(8), 0, 0, 0), DialogResult = key == Cancel ? DialogResult.Cancel : DialogResult.OK,
                };
                button.Click += (s, e) => form.Chosen = key;
                made[i] = button;
                line.Controls.Add(button);
                if (key == enterKey) form.AcceptButton = button;
                if (key == Cancel) form.CancelButton = button;
            }
            for (int i = 0; i < made.Length; i++) made[i].TabIndex = i;
            layout.Controls.Add(line);
            row.Controls.Add(layout);
            form.Controls.Add(row);
            form.Line = made;
            form.Shown += (s, e) => (form.AcceptButton as Button)?.Select();
            return form;
        }
    }

    /// <summary>A note along the bottom of the window with one button, drawn by Windows itself.</summary>
    public sealed class NoteStrip : Panel
    {
        readonly Label text = new Label { AutoSize = false, UseMnemonic = false };
        readonly Button action = new Button { AutoSize = true, UseMnemonic = false };

        /// <summary>The button was clicked.</summary>
        public event Action Clicked;

        public NoteStrip()
        {
            Dock = DockStyle.Bottom;
            Visible = false;
            BackColor = SystemColors.Info;
            ForeColor = SystemColors.InfoText;
            Font = SystemFonts.MessageBoxFont;
            action.BackColor = SystemColors.Control;
            action.ForeColor = SystemColors.ControlText;
            action.Click += (s, e) => Clicked?.Invoke();
            Controls.Add(text);
            Controls.Add(action);
        }

        /// <summary>Shows the note (the words in the dialogs' language) with its button.</summary>
        public void Say(string zh, string en, string buttonZh, string buttonEn)
        {
            text.Text = Runtime.Say(zh, en);
            action.Text = Runtime.Say(buttonZh, buttonEn);
            Visible = true;
            SendToBack();                  // (docked before the page: the page gets the room that is left above it)
            Arrange();
        }

        public string Words => text.Text;
        public string ButtonWords => action.Text;

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Arrange();
        }

        // the words at the left, wrapped as the width allows; the button at the right; as high as both need
        void Arrange()
        {
            int pad = 10 * DeviceDpi / 96;
            Size button = action.GetPreferredSize(Size.Empty);
            button = new Size(Math.Max(button.Width + 2 * pad, 88 * DeviceDpi / 96), Math.Max(button.Height, 26 * DeviceDpi / 96));
            int room = Math.Max(120, ClientSize.Width - 3 * pad - button.Width);
            Size words = TextRenderer.MeasureText(text.Text.Length > 0 ? text.Text : "X", Font, new Size(room, 0), TextFormatFlags.WordBreak);
            int height = Math.Max(words.Height, button.Height) + 2 * pad;
            text.Bounds = new Rectangle(pad, (height - words.Height) / 2, room, words.Height);
            action.Bounds = new Rectangle(Math.Max(pad, ClientSize.Width - pad - button.Width), (height - button.Height) / 2, button.Width, button.Height);
            if (Height != height) Height = height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawLine(SystemPens.ControlDark, 0, 0, Width, 0);      // (a line between the page and the note)
        }
    }

    /// <summary>The small window of a start that waits for the background service. It lives on a thread of its own, so
    /// that it is drawn and can be moved while the start waits.</summary>
    public sealed class WaitingWindow : IDisposable
    {
        readonly ManualResetEvent done = new ManualResetEvent(false);
        volatile bool cancelled;

        /// <summary>The user closed the waiting window: this start of the program is not wanted any more.</summary>
        public bool Cancelled => cancelled;

        /// <summary>The window, once the wait has lasted this long (a start that waits less shows none). Windows' visual
        /// styles must be set before (the first window of the process).</summary>
        public static WaitingWindow After(int milliseconds, string title)
        {
            var waiting = new WaitingWindow();
            var thread = new Thread(() =>
            {
                try
                {
                    if (waiting.done.WaitOne(milliseconds)) return;        // over before it was worth a window
                    using (Form form = Build(title))
                    using (var look = new System.Windows.Forms.Timer { Interval = 150 })
                    {
                        // (the window's own thread closes it when the wait is over)
                        look.Tick += (s, e) => { if (waiting.done.WaitOne(0)) { look.Stop(); form.Close(); } };
                        form.FormClosing += (s, e) => { if (!waiting.done.WaitOne(0)) waiting.cancelled = true; };
                        look.Start();
                        Application.Run(form);
                    }
                }
                catch (Exception) { }                  // (no waiting window: the start goes on without it)
            }) { IsBackground = true, Name = "waiting" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return waiting;
        }

        /// <summary>The form (not shown): the program's name, "Waiting for the background service", what goes on.</summary>
        public static Form Build(string title)
        {
            var form = new Form
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterScreen, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = SystemFonts.MessageBoxFont, BackColor = Color.White, Padding = new Padding(28, 24, 28, 24),
            };
            try { form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(480, 0), Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 14f), Margin = new Padding(0, 0, 0, 10),
                Text = Runtime.Say("\u6b63\u5728\u7b49\u540e\u53f0\u670d\u52a1", "Waiting for the background service"),
            });
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 0, 0, 14),
                // "The background service has not answered yet (so it is just after a start of Windows or an update). The
                // program's window opens by itself once it answers - half a minute at most. Recording is not affected."
                Text = Runtime.Say("\u540e\u53f0\u670d\u52a1\u8fd8\u6ca1\u6709\u56de\u5e94\uff08\u521a\u5f00\u673a\u6216\u521a\u66f4\u65b0\u65f6\u4f1a\u8fd9\u6837\uff09\u3002\u7b49\u5b83\u56de\u5e94\u4ee5\u540e\uff0c\u7a0b\u5e8f\u7684\u7a97\u53e3\u4f1a\u81ea\u5df1\u6253\u5f00\uff0c\u6700\u591a\u7b49\u534a\u5206\u949f\u3002",
                                   "The background service has not answered yet (so it is just after a start of Windows or an update). The program's window opens by itself once it answers - half a minute at most."),
            });
            layout.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Size = new Size(480, 6), Margin = new Padding(0) });
            form.Controls.Add(layout);
            return form;
        }

        /// <summary>The wait is over: the window goes (when it was shown at all).</summary>
        public void Dispose() => done.Set();
    }

    /// <summary>What the window shows instead of its page when that cannot be shown.</summary>
    public sealed class StartupPanel : Panel
    {
        readonly Label title = new Label { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 14f), Margin = new Padding(0, 0, 0, 10) };
        readonly Label text = new Label { AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(0, 0, 0, 16) };
        readonly Label note = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = Color.DimGray, Margin = new Padding(0, 12, 0, 0) };
        readonly Button browser, download;

        public event Action Retry, OpenLog, CopyReport, OpenInBrowser;

        /// <summary>Microsoft's page of the WebView2 Runtime (the installer's link too).</summary>
        public const string WebView2Link = "https://developer.microsoft.com/microsoft-edge/webview2/";

        public StartupPanel(bool canUseBrowser)
        {
            Dock = DockStyle.Fill;
            BackColor = Color.White;
            Font = SystemFonts.MessageBoxFont;
            Visible = false;
            var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Location = new Point(48, 48) };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            Button Make(string zh, string en, Action click)
            {
                var b = new Button { Text = Runtime.Say(zh, en), AutoSize = true, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 0, 8, 0) };
                b.Click += (s, e) => click();
                buttons.Controls.Add(b);
                return b;
            }
            Make("\u91cd\u8bd5", "Try again", () => Retry?.Invoke());
            Make("\u6253\u5f00\u65e5\u5fd7\u6587\u4ef6\u5939", "Open the log folder", () => OpenLog?.Invoke());
            Make("\u590d\u5236\u95ee\u9898\u8bf4\u660e\uff08\u53d1\u7ed9\u6280\u672f\u652f\u6301\uff09", "Copy a report (for support)", () => CopyReport?.Invoke());
            // "Get WebView2 from Microsoft": only while the panel says it is not installed
            download = Make("\u4ece\u5fae\u8f6f\u83b7\u53d6 WebView2", "Get WebView2 from Microsoft", OpenDownload);
            download.Visible = false;
            browser = Make("\u5728\u6d4f\u89c8\u5668\u91cc\u6253\u5f00", "Open in the browser", () => OpenInBrowser?.Invoke());
            browser.Visible = canUseBrowser;
            layout.Controls.AddRange(new Control[] { title, text, buttons, note });
            Controls.Add(layout);
        }

        /// <summary>Shows what happened (the words in the dialogs' language) over the window's page; offerDownload: the
        /// button to Microsoft's page of WebView2 is shown (it is not installed).</summary>
        public void Say(string titleZh, string titleEn, string textZh, string textEn, string noteText = "", bool offerDownload = false)
        {
            title.Text = Runtime.Say(titleZh, titleEn);
            text.Text = Runtime.Say(textZh, textEn);
            note.Text = noteText ?? "";
            download.Visible = OffersDownload = offerDownload;
            Visible = true;
            BringToFront();
        }

        /// <summary>Whether the button to Microsoft's page of WebView2 is offered now.</summary>
        public bool OffersDownload { get; private set; }

        /// <summary>The words when Windows' web control did not start: (title zh, title en, text zh, text en). installed:
        /// WebView2 is on this PC and failed to start (repair it), else it is not there (get it from Microsoft);
        /// recordsElsewhere: the background service records apart from this window.</summary>
        public static (string TitleZh, string TitleEn, string TextZh, string TextEn) WebControlWords(bool installed, bool recordsElsewhere)
        {
            // "\u540e\u53f0\u670d\u52a1\u7167\u5e38\u8bb0\u5f55\uff0c\u4e0d\u53d7\u5f71\u54cd\u3002" / "The background service keeps recording."
            string keepsZh = recordsElsewhere ? "\u540e\u53f0\u670d\u52a1\u7167\u5e38\u8bb0\u5f55\uff0c\u4e0d\u53d7\u5f71\u54cd\u3002" : "";
            string keepsEn = recordsElsewhere ? " The background service keeps recording." : "";
            if (installed)
                // "Windows \u7684\u7f51\u9875\u7ec4\u4ef6\uff08WebView2\uff09\u6ca1\u6709\u542f\u52a8\u3002... \u8bf7\u5148\u70b9\u201c\u91cd\u8bd5\u201d\uff1b\u5982\u679c\u8fd8\u662f\u4e0d\u884c\uff0c\u8bf7\u5728 Windows \u8bbe\u7f6e \u2192 \u5e94\u7528\u91cc\u4fee\u590d\u6216\u91cd\u65b0\u5b89\u88c5 \u201cMicrosoft Edge WebView2 Runtime\u201d\u3002"
                return ("\u7a97\u53e3\u91cc\u7684\u9875\u9762\u6ca1\u80fd\u663e\u793a", "The window cannot show its page",
                        "Windows \u7684\u7f51\u9875\u7ec4\u4ef6\uff08WebView2\uff09\u6ca1\u6709\u542f\u52a8\u3002" + keepsZh +
                        "\n\u8bf7\u5148\u70b9\u201c\u91cd\u8bd5\u201d\uff1b\u5982\u679c\u8fd8\u662f\u4e0d\u884c\uff0c\u8bf7\u5728 Windows \u8bbe\u7f6e \u2192 \u5e94\u7528\u91cc\u4fee\u590d\u6216\u91cd\u65b0\u5b89\u88c5 \u201cMicrosoft Edge WebView2 Runtime\u201d\u3002",
                        "Windows' web component (WebView2) did not start." + keepsEn +
                        "\nClick Try again; if it stays so, repair or reinstall \"Microsoft Edge WebView2 Runtime\" in Windows Settings > Apps.");
            // "\u8fd9\u53f0\u7535\u8111\u6ca1\u6709\u5b89\u88c5 Windows \u7684\u7f51\u9875\u7ec4\u4ef6\uff08WebView2\uff09\u3002... \u8bf7\u70b9\u201c\u4ece\u5fae\u8f6f\u83b7\u53d6 WebView2\u201d\uff0c\u5728\u6253\u5f00\u7684\u7f51\u9875\u4e0a\u4e0b\u8f7d\u5e76\u5b89\u88c5 WebView2 Runtime\uff0c\u88c5\u597d\u540e\u518d\u70b9\u201c\u91cd\u8bd5\u201d\u3002"
            return ("\u7a97\u53e3\u91cc\u7684\u9875\u9762\u6ca1\u80fd\u663e\u793a", "The window cannot show its page",
                    "\u8fd9\u53f0\u7535\u8111\u6ca1\u6709\u5b89\u88c5 Windows \u7684\u7f51\u9875\u7ec4\u4ef6\uff08WebView2\uff09\u3002" + keepsZh +
                    "\n\u8bf7\u70b9\u201c\u4ece\u5fae\u8f6f\u83b7\u53d6 WebView2\u201d\uff0c\u5728\u6253\u5f00\u7684\u7f51\u9875\u4e0a\u4e0b\u8f7d\u5e76\u5b89\u88c5 WebView2 Runtime\uff0c\u88c5\u597d\u540e\u518d\u70b9\u201c\u91cd\u8bd5\u201d\u3002",
                    "Windows' web component (WebView2) is not installed on this PC." + keepsEn +
                    "\nClick Get WebView2 from Microsoft, download and install the WebView2 Runtime on that page, then click Try again.");
        }

        /// <summary>Whether the WebView2 Runtime is on this PC (Windows can name its version).</summary>
        public static bool WebView2Installed(Func<string> version)
        {
            try { return !string.IsNullOrEmpty(version()); }
            catch (Exception) { return false; }
        }

        void OpenDownload()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(WebView2Link) { UseShellExecute = true }); }
            catch (Exception error) { Log.Warning("Microsoft's page of WebView2 could not be opened (" + error.Message + ")"); }
        }
    }
}
