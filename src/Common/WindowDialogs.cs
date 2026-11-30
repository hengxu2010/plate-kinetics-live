// The window's own small dialogs and panels (desktop-app-standard 2.1, 2.4):
//   - CloseChoice: closing the recording program's window the first time asks what closing should do - keep the window
//     in the background (the tray icon brings it back at once) or close it - with "Remember my choice" (settings:
//     general.closeAction). Neither stops recording; the dialog says so.
//   - StartupPanel: the window cannot show its page (Windows' web control does not start, or the background service does
//     not answer): what happened in plain words, with "Try again", "Open the log folder", "Copy a report" (for whoever
//     helps) and, for the recording program, "Open in the browser". Never a blank window.
// Both speak one language, the program's dialogs' (Runtime.Say). Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Drawing;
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

    /// <summary>What the window shows instead of its page when that cannot be shown.</summary>
    public sealed class StartupPanel : Panel
    {
        readonly Label title = new Label { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 14f), Margin = new Padding(0, 0, 0, 10) };
        readonly Label text = new Label { AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(0, 0, 0, 16) };
        readonly Label note = new Label { AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = Color.DimGray, Margin = new Padding(0, 12, 0, 0) };
        readonly Button browser;

        public event Action Retry, OpenLog, CopyReport, OpenInBrowser;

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
            browser = Make("\u5728\u6d4f\u89c8\u5668\u91cc\u6253\u5f00", "Open in the browser", () => OpenInBrowser?.Invoke());
            browser.Visible = canUseBrowser;
            layout.Controls.AddRange(new Control[] { title, text, buttons, note });
            Controls.Add(layout);
        }

        /// <summary>Shows what happened (the words in the dialogs' language) over the window's page.</summary>
        public void Say(string titleZh, string titleEn, string textZh, string textEn, string noteText = "")
        {
            title.Text = Runtime.Say(titleZh, titleEn);
            text.Text = Runtime.Say(textZh, textEn);
            note.Text = noteText ?? "";
            Visible = true;
            BringToFront();
        }
    }
}
