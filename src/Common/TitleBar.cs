// The window's own title bar (desktop-app-standard 0.1, G5.0-5), when the settings choose it (general.titleBar:
// "custom"; "system" keeps Windows' own). The page (the shell in the recording program, the analysis page in the desktop
// program) draws the bar - the program's name, the command search box, its colours - and marks it with the CSS
// "app-region: drag": Windows' web control then lets it move the window, maximize it with a double-click and open the
// system menu with a right-click (CoreWebView2Settings.IsNonClientRegionSupportEnabled). The three buttons at the right are
// the window's own (CaptionButtons): they answer Windows' hit test as minimize, maximize and close, so they behave as
// Windows' own buttons do - Windows 11 shows its snap layouts when the mouse rests on maximize. Windows' frame stays: the
// window keeps its shadow, its resize borders (a thin strip at the top is the top border) and Aero snap.
//   page -> window  {cmd: "titleBar", background: "#rrggbb", foreground: "#rrggbb"}   the buttons' colours (the bar's)
//   window -> page  {cmd: "titleBarInfo", mode: "custom"|"system", height, buttonsWidth (CSS pixels at zoom 1), top
//                   (the resize strip above the page, device-independent pixels), maximized, active}
// and window.PKHost.titleBar ("custom" | "system"). The page draws its bar height/zoom CSS pixels high and leaves
// buttonsWidth/zoom free at its right.
// Pure ASCII source.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SAAControl
{
    /// <summary>The window's minimize, maximize and close buttons over the page's title bar.</summary>
    public sealed class CaptionButtons : Control
    {
        public const int ButtonWidth = 46, BarHeight = 32;            // device-independent pixels (as Windows 11 draws them)
        const int HTCLIENT = 1, HTMINBUTTON = 8, HTMAXBUTTON = 9, HTCLOSE = 20;
        const int WM_NCHITTEST = 0x84, WM_NCMOUSEMOVE = 0xA0, WM_NCLBUTTONDOWN = 0xA1, WM_NCLBUTTONUP = 0xA2,
                  WM_NCLBUTTONDBLCLK = 0xA3, WM_NCRBUTTONUP = 0xA5, WM_NCMOUSELEAVE = 0x2A2, WM_MOUSELEAVE = 0x2A3;
        readonly Form owner;
        int hover = -1, pressed = -1;
        Color back = SystemColors.Control, fore = SystemColors.ControlText;
        bool active = true;

        public CaptionButtons(Form owner)
        {
            this.owner = owner;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        /// <summary>Which button a point of the control is on (0 minimize, 1 maximize, 2 close; -1 none).</summary>
        public static int ButtonAt(int x, int y, int width, int height)
        {
            if (y < 0 || y >= height || x < 0 || x >= width || width <= 0) return -1;
            int index = x * 3 / width;
            return Math.Max(0, Math.Min(2, index));
        }

        /// <summary>The colours of the page's title bar ("#rrggbb"); the active and inactive look.</summary>
        public void Theme(Color background, Color foreground)
        {
            back = background;
            fore = foreground;
            Invalidate();
        }

        public bool Active { get => active; set { active = value; Invalidate(); } }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_NCHITTEST:
                {
                    // Windows' own answers: minimize, maximize (Windows 11: the snap layouts), close
                    Point at = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                    int button = ButtonAt(at.X, at.Y, Width, Height);
                    m.Result = (IntPtr)(button == 0 ? HTMINBUTTON : button == 1 ? HTMAXBUTTON : button == 2 ? HTCLOSE : HTCLIENT);
                    return;
                }
                case WM_NCMOUSEMOVE:
                {
                    int button = HitToButton((int)m.WParam);
                    if (button != hover) { hover = button; Invalidate(); }
                    var track = new TrackMouse { Size = Marshal.SizeOf(typeof(TrackMouse)), Flags = 0x2 | 0x10, Window = Handle };   // LEAVE | NONCLIENT
                    TrackMouseEvent(ref track);
                    return;
                }
                case WM_NCMOUSELEAVE:
                case WM_MOUSELEAVE:
                    if (hover != -1 || pressed != -1) { hover = -1; pressed = -1; Invalidate(); }
                    return;
                case WM_NCLBUTTONDOWN:
                case WM_NCLBUTTONDBLCLK:
                    pressed = HitToButton((int)m.WParam);
                    Invalidate();
                    return;                                // (Windows' own drawing of the old buttons is not wanted)
                case WM_NCLBUTTONUP:
                {
                    int button = HitToButton((int)m.WParam);
                    bool same = button >= 0 && button == pressed;
                    pressed = -1;
                    Invalidate();
                    if (same) Press(button);
                    return;
                }
                case WM_NCRBUTTONUP:
                    // a right-click on the buttons: the window's system menu, as on Windows' own title bar
                    ShowSystemMenu(owner, Cursor.Position);
                    return;
            }
            base.WndProc(ref m);
        }

        static int HitToButton(int hit) => hit == HTMINBUTTON ? 0 : hit == HTMAXBUTTON ? 1 : hit == HTCLOSE ? 2 : -1;

        void Press(int button)
        {
            if (button == 0) owner.WindowState = FormWindowState.Minimized;
            else if (button == 1) owner.WindowState = owner.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            else if (button == 2) owner.Close();
        }

        /// <summary>The system menu of a window at a point of the screen (Restore, Move, Size, Minimize, Maximize, Close).</summary>
        public static void ShowSystemMenu(Form form, Point screen)
        {
            try
            {
                IntPtr menu = GetSystemMenu(form.Handle, false);
                if (menu == IntPtr.Zero) return;
                int command = TrackPopupMenuEx(menu, 0x100 | 0x2, screen.X, screen.Y, form.Handle, IntPtr.Zero);   // RETURNCMD | RIGHTBUTTON
                if (command != 0) PostMessage(form.Handle, 0x112, (IntPtr)command, IntPtr.Zero);                     // WM_SYSCOMMAND
            }
            catch (Exception) { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(back);
            int width = Width / 3;
            bool dark = back.GetBrightness() < 0.5f;
            Color glyphColor = active ? fore : Color.FromArgb(150, fore);
            string family = FontFamilyExists("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
            using (var font = new Font(family, 7.5f, FontStyle.Regular, GraphicsUnit.Point))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                for (int i = 0; i < 3; i++)
                {
                    var cell = new Rectangle(i * width, 0, i == 2 ? Width - 2 * width : width, Height);
                    Color glyph = glyphColor;
                    if (i == hover || i == pressed)
                    {
                        Color fill = i == 2 ? Color.FromArgb(i == pressed ? 0xE8 : 0xFF, 0xC4, 0x2B, 0x1C)
                                   : dark ? Color.FromArgb(i == pressed ? 0x22 : 0x18, 255, 255, 255) : Color.FromArgb(i == pressed ? 0x24 : 0x14, 0, 0, 0);
                        using (var brush = new SolidBrush(fill)) g.FillRectangle(brush, cell);
                        if (i == 2) glyph = Color.White;
                    }
                    string text = i == 0 ? "\ue921" : i == 1 ? (owner.WindowState == FormWindowState.Maximized ? "\ue923" : "\ue922") : "\ue8bb";
                    using (var brush = new SolidBrush(glyph)) g.DrawString(text, font, brush, cell, format);
                }
        }

        static bool FontFamilyExists(string name)
        {
            try { using (var f = new FontFamily(name)) return true; }
            catch (ArgumentException) { return false; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TrackMouse
        {
            public int Size, Flags;
            public IntPtr Window;
            public int HoverTime;
        }

        [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TrackMouse track);
        [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr window, bool revert);
        [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr parameters);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }

    /// <summary>What the window needs of Windows for its own title bar: the frame without its caption.</summary>
    public static class CustomFrame
    {
        public const int WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84, HTCLIENT = 1, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;

        /// <summary>The strip at the top that is the window's top resize border (device-independent pixels).</summary>
        public const int TopStrip = 4;

        /// <summary>The thickness of the frame Windows puts outside the screen when a window is maximized (pixels).</summary>
        public static int MaximizedFrame(int dpi)
        {
            try { return GetSystemMetricsForDpi(33, (uint)dpi) + GetSystemMetricsForDpi(92, (uint)dpi); }   // SM_CYFRAME + SM_CXPADDEDBORDER
            catch (Exception) { return 8 * dpi / 96; }
        }

        /// <summary>WM_NCCALCSIZE: the top of the client rectangle Windows proposes (read before the default handling)
        /// and put back after it, so that the client area begins at the window's top (the caption is the page's); a
        /// maximized window keeps clear of the frame Windows puts beyond the screen.</summary>
        public static int ReadTop(IntPtr lParam) => Marshal.PtrToStructure<Rect>(lParam).Top;

        public static void WriteTop(IntPtr lParam, int top)
        {
            var r = Marshal.PtrToStructure<Rect>(lParam);
            r.Top = top;
            Marshal.StructureToPtr(r, lParam, false);
        }

        /// <summary>The hit test of a point in the top strip: the top border (its corners too); else what it was.</summary>
        public static int TopHit(int x, int y, int width, int strip, int corner, int was)
        {
            if (was != HTCLIENT || y < 0 || y >= strip) return was;
            if (x < corner) return HTTOPLEFT;
            if (x >= width - corner) return HTTOPRIGHT;
            return HTTOP;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index, uint dpi);
    }
}
