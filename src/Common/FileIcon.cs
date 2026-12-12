// The icon of the program's files (.pkd experiments and projects, .pkproj) in Explorer: a page with a plate's wells and a
// rising curve, drawn here (no image file in the sources) at 16, 24, 32, 48 and 256 pixels into one .ico (PNG images in
// it, as Windows Vista and later read them). The installer writes it beside the program (PlateKinetics-file.ico) when it
// registers the file types (InstallShared.RegisterPk); the uninstaller removes it.
// Pure ASCII source.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace SAAControl
{
    public static class FileIcon
    {
        public const string FileName = "PlateKinetics-file.ico";
        static readonly int[] Sizes = { 16, 24, 32, 48, 256 };

        /// <summary>Where the icon goes for a program (beside its exe).</summary>
        public static string PathFor(string exe) => Path.Combine(Path.GetDirectoryName(exe) ?? "", FileName);

        /// <summary>Writes the icon beside the program; returns its path, or null when it could not be written (the file
        /// types then show the program's own icon).</summary>
        public static string Write(string exe)
        {
            try
            {
                string path = PathFor(exe);
                byte[] bytes = Build();
                if (File.Exists(path) && File.ReadAllBytes(path).Length == bytes.Length) return path;
                File.WriteAllBytes(path, bytes);
                return path;
            }
            catch (Exception) { return null; }
        }

        /// <summary>The .ico file: a header, a directory entry per size, the PNG images.</summary>
        public static byte[] Build()
        {
            var images = new byte[Sizes.Length][];
            for (int i = 0; i < Sizes.Length; i++) images[i] = Png(Sizes[i]);
            using (var memory = new MemoryStream())
            using (var w = new BinaryWriter(memory))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)Sizes.Length);
                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    int size = Sizes[i];
                    w.Write((byte)(size >= 256 ? 0 : size)); w.Write((byte)(size >= 256 ? 0 : size));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) w.Write(image);
                w.Flush();
                return memory.ToArray();
            }
        }

        static byte[] Png(int size)
        {
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    float s = size / 32f;
                    // the page, its corner folded
                    var page = new PointF[] { P(6, 2, s), P(21, 2, s), P(27, 8, s), P(27, 30, s), P(6, 30, s) };
                    using (var fill = new SolidBrush(Color.FromArgb(0xff, 0xfb, 0xfc, 0xfe))) g.FillPolygon(fill, page);
                    using (var edge = new Pen(Color.FromArgb(0xff, 0x5f, 0x6b, 0x7a), Math.Max(1f, 1.2f * s))) g.DrawPolygon(edge, page);
                    using (var fold = new SolidBrush(Color.FromArgb(0xff, 0xd6, 0xdd, 0xe6))) g.FillPolygon(fold, new[] { P(21, 2, s), P(21, 8, s), P(27, 8, s) });
                    // the plate's wells (fewer on a small icon)
                    int cols = size < 24 ? 3 : 4, rows = size < 24 ? 2 : 3;
                    float left = 9.5f, top = size < 24 ? 18f : 15f, step = size < 24 ? 5.5f : 4.4f, d = size < 24 ? 3.6f : 3f;
                    using (var well = new SolidBrush(Color.FromArgb(0xff, 0x2b, 0x6c, 0xb0)))
                        for (int r = 0; r < rows; r++)
                            for (int c = 0; c < cols; c++)
                                g.FillEllipse(well, (left + c * step) * s, (top + r * step) * s, d * s, d * s);
                    // the rising curve of a positive well
                    if (size >= 24)
                        using (var curve = new Pen(Color.FromArgb(0xff, 0xe0, 0x6c, 0x1a), Math.Max(1.2f, 1.6f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawBezier(curve, P(9, 13, s), P(15, 13, s), P(17, 5, s), P(24, 5, s));
                }
                using (var png = new MemoryStream())
                {
                    bitmap.Save(png, ImageFormat.Png);
                    return png.ToArray();
                }
            }
        }

        static PointF P(float x, float y, float s) => new PointF(x * s, y * s);

        // ---- the program's own icon as a PNG beside it: the picture of its Windows notifications (Toast.Register's
        //      IconUri; an .ico is not reliably shown there). The installer writes it, the tray of a portable program too.

        public const string AppPngName = "PlateKinetics-app.png";

        /// <summary>Where the program's icon as a PNG goes (beside its exe).</summary>
        public static string AppPngFor(string exe) => Path.Combine(Path.GetDirectoryName(exe) ?? "", AppPngName);

        /// <summary>Writes the program's icon (the exe's own, 64 pixels) as a PNG beside it, unless the same is there;
        /// returns its path, or null when there is none (it could not be read or written: an installed program's folder
        /// a user may not write keeps the installer's).</summary>
        public static string WriteAppPng(string exe)
        {
            string path = AppPngFor(exe);
            try
            {
                byte[] bytes = AppPng(exe);
                if (bytes != null && !(File.Exists(path) && File.ReadAllBytes(path).Length == bytes.Length)) File.WriteAllBytes(path, bytes);
            }
            catch (Exception) { }
            return File.Exists(path) ? path : null;
        }

        /// <summary>The exe's first icon at 64 pixels as a PNG; null when it has none.</summary>
        static byte[] AppPng(string exe)
        {
            var handles = new IntPtr[1];
            var ids = new int[1];
            if (!File.Exists(exe) || PrivateExtractIcons(exe, 0, 64, 64, handles, ids, 1, 0) != 1 || handles[0] == IntPtr.Zero) return null;
            try
            {
                using (Icon icon = Icon.FromHandle(handles[0]))
                using (Bitmap bitmap = icon.ToBitmap())
                using (var png = new MemoryStream())
                {
                    bitmap.Save(png, ImageFormat.Png);
                    return png.ToArray();
                }
            }
            finally { DestroyIcon(handles[0]); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, int[] ids, uint count, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);
    }
}
