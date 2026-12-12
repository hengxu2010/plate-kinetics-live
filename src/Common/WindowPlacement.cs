// Where the window opens (desktop-app-standard 2.3): the size, place, maximized and full-screen state and the zoom of
// the last time, kept per Windows user (window.json in the user's window folder). A place that is not on any screen any
// more (a screen unplugged, another resolution) is moved to the middle of the main screen with its size kept (as far as
// the screen allows); the window is never smaller than 900 x 600 (at the screen's scale), nor larger than the screen.
// A window that was maximized before it was minimized counts as maximized.
// Pure ASCII source.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace SAAControl
{
    public sealed class WindowPlacement
    {
        public Rectangle Bounds;
        public bool Maximized, Fullscreen;
        public double Zoom = 1.0;

        public const int MinWidth = 900, MinHeight = 600;
        public const double MinZoom = 0.5, MaxZoom = 3.0;

        /// <summary>The smallest size at a scale (dpi / 96), never beyond the screen's working area.</summary>
        public static Size Minimum(int dpi, Rectangle workArea) =>
            new Size(Math.Min(MinWidth * dpi / 96, workArea.Width), Math.Min(MinHeight * dpi / 96, workArea.Height));

        /// <summary>The place to open at: saved as it was when enough of it (200 x 120) is on a screen; else its size in
        /// the middle of the primary screen. The size is at least minimum, at most the screen it lands on.</summary>
        public static Rectangle Fit(Rectangle saved, IList<Rectangle> workAreas, Rectangle primary, Size minimum)
        {
            int width = Math.Max(saved.Width, minimum.Width), height = Math.Max(saved.Height, minimum.Height);
            var wanted = new Rectangle(saved.X, saved.Y, width, height);
            Rectangle? on = null;
            foreach (Rectangle area in workAreas ?? new List<Rectangle>())
            {
                Rectangle seen = Rectangle.Intersect(area, wanted);
                if (seen.Width >= 200 && seen.Height >= 120) { on = area; break; }
            }
            Rectangle screen = on ?? primary;
            width = Math.Min(width, screen.Width);
            height = Math.Min(height, screen.Height);
            if (on == null)
                return new Rectangle(screen.X + (screen.Width - width) / 2, screen.Y + (screen.Height - height) / 2, width, height);
            // (on a screen: kept where it was, only its title bar brought back onto the screen when it was above it)
            int y = Math.Max(saved.Y, screen.Y - 0);
            return new Rectangle(saved.X, Math.Min(y, screen.Bottom - 40), width, height);
        }

        /// <summary>Whether the window opens maximized the next time: it is maximized now, or it is minimized and comes
        /// back maximized (Windows remembers that of a minimized window: WPF_RESTORETOMAXIMIZED). A window closed while
        /// it is down in the taskbar - or Windows shut down then - is no reason to open small.</summary>
        public static bool OpensMaximized(bool maximizedNow, bool minimizedNow, bool restoresMaximized) =>
            maximizedNow || (minimizedNow && restoresMaximized);

        /// <summary>window.json's content.</summary>
        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["x"] = (long)Bounds.X, ["y"] = (long)Bounds.Y, ["width"] = (long)Bounds.Width, ["height"] = (long)Bounds.Height,
            ["maximized"] = Maximized, ["fullscreen"] = Fullscreen, ["zoom"] = Math.Round(Zoom, 2),
        };

        /// <summary>window.json read back; null when it is not one.</summary>
        public static WindowPlacement From(Dictionary<string, object> p)
        {
            try
            {
                if (p == null) return null;
                long Whole(string key) => p.TryGetValue(key, out object v) && v != null ? Convert.ToInt64(v) : 0;
                var placement = new WindowPlacement
                {
                    Bounds = new Rectangle((int)Whole("x"), (int)Whole("y"), (int)Whole("width"), (int)Whole("height")),
                    Maximized = p.TryGetValue("maximized", out object m) && m is bool max && max,
                    Fullscreen = p.TryGetValue("fullscreen", out object f) && f is bool full && full,
                };
                if (placement.Bounds.Width <= 0 || placement.Bounds.Height <= 0) return null;
                if (p.TryGetValue("zoom", out object z) && z != null)
                {
                    double zoom = Convert.ToDouble(z, System.Globalization.CultureInfo.InvariantCulture);
                    if (zoom >= MinZoom && zoom <= MaxZoom) placement.Zoom = zoom;
                }
                return placement;
            }
            catch (Exception) { return null; }
        }
    }
}
