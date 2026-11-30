// What Windows says about how things should look and behave (desktop-app-standard 0.1-3, 0.3-5; G6.0-11), for the page:
// the accent colour, the size of text (Settings > Accessibility > Text size), high contrast, whether animations are on,
// the light or dark theme of apps, and whether Windows is in "Do not disturb" (Focus) - then the tray plays no sound.
// The window gives them in window.PKHost.system and again as {cmd: "systemLook", ...} when Windows' settings change.
// Pure ASCII source.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SAAControl
{
    public static class SystemLook
    {
        /// <summary>{"accent": "#rrggbb" | null, "textScale": 1.0-2.25, "highContrast", "animations", "darkApps"}.</summary>
        public static Dictionary<string, object> Read() => new Dictionary<string, object>
        {
            ["accent"] = Accent(), ["textScale"] = TextScale(), ["highContrast"] = HighContrast(), ["animations"] = Animations(), ["darkApps"] = DarkApps(),
        };

        /// <summary>Windows' accent colour ("#rrggbb"); null when it is not known.</summary>
        public static string Accent()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                    if (key?.GetValue("AccentColorMenu") is int abgr) return FromAbgr(abgr);
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                    if (key?.GetValue("AccentColor") is int abgr) return FromAbgr(abgr);
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>A colour as Windows keeps it (0xAABBGGRR) as "#rrggbb".</summary>
        public static string FromAbgr(int abgr)
        {
            uint v = unchecked((uint)abgr);
            return "#" + (v & 0xff).ToString("x2", CultureInfo.InvariantCulture) + ((v >> 8) & 0xff).ToString("x2", CultureInfo.InvariantCulture) + ((v >> 16) & 0xff).ToString("x2", CultureInfo.InvariantCulture);
        }

        /// <summary>Windows' text size (Accessibility > Text size): 1.0 to 2.25.</summary>
        public static double TextScale()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility"))
                    if (key?.GetValue("TextScaleFactor") is int percent && percent >= 100 && percent <= 225) return percent / 100.0;
            }
            catch (Exception) { }
            return 1.0;
        }

        public static bool HighContrast()
        {
            try { return System.Windows.Forms.SystemInformation.HighContrast; }
            catch (Exception) { return false; }
        }

        /// <summary>Windows shows animations (Accessibility > Visual effects > Animation effects).</summary>
        public static bool Animations()
        {
            try { return SystemParametersInfo(0x1042, 0, out bool on, 0) ? on : true; }      // SPI_GETCLIENTAREAANIMATION
            catch (Exception) { return true; }
        }

        /// <summary>Apps are in the dark theme (Personalization > Colours > app mode).</summary>
        public static bool DarkApps()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Whether the tray starts at sign-in as Windows' Startup apps say (Settings > Apps > Startup, Task Manager):
        /// "on", "off" (turned off there), "none" (no entry).</summary>
        public static string TrayAtSignIn(string appName)
        {
            try
            {
                using (var run = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    if (run?.GetValue(appName) == null) return "none";
                foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                    using (var approved = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"))
                        if (approved?.GetValue(appName) is byte[] state && state.Length > 0) return (state[0] & 1) == 1 ? "off" : "on";
                return "on";
            }
            catch (Exception) { return "none"; }
        }

        /// <summary>Windows asks for quiet now: Do not disturb / Focus, a presentation, a game in full screen. Then the
        /// tray's notifications make no sound (Windows keeps them in the notification centre by itself).</summary>
        public static bool Quiet()
        {
            try
            {
                if (SHQueryUserNotificationState(out int state) != 0) return false;
                return state == 2 || state == 3 || state == 4 || state == 6;   // BUSY, RUNNING_D3D_FULL_SCREEN, PRESENTATION_MODE, QUIET_TIME
            }
            catch (Exception) { return false; }
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfo(uint action, uint param, out bool value, uint flags);

        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int state);
    }
}
