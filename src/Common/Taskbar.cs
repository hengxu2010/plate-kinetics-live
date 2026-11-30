// The window's button on the taskbar (Windows' ITaskbarList3) and its jump list (ICustomDestinationList):
//   - a progress bar while something long runs (an export, an update's download): Progress(window, percent | null, state)
//   - a small badge when something needs a look (a warning: amber, an error: red, with the number of problems): Badge
//   - the jump list (right-click on the button): the recent files (Windows' own list, which SHAddToRecentDocs fills when
//     a file is opened) and the common commands - each starts the program with "--view <part>" (or, for the desktop
//     analysis program, opens its dialog), so the running window shows it.
// Everything is tried and logged: a taskbar that does not take it never stops the window.
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace SAAControl
{
    public static class Taskbar
    {
        public const string Normal = "normal", Error = "error", Paused = "paused";
        static ITaskbarList3 list;
        static bool failed;

        static ITaskbarList3 List()
        {
            if (list != null || failed) return list;
            try
            {
                var made = (ITaskbarList3)new TaskbarInstance();
                made.HrInit();
                list = made;
            }
            catch (Exception error)
            {
                failed = true;
                Log.Warning("the taskbar's progress and badge cannot be used (" + error.Message + ")");
            }
            return list;
        }

        /// <summary>The button's progress bar: percent 0-100 (null: none), state normal / error / paused.</summary>
        public static void Progress(IntPtr window, int? percent, string state = Normal)
        {
            var taskbar = List();
            if (taskbar == null || window == IntPtr.Zero) return;
            try
            {
                if (percent == null) { taskbar.SetProgressState(window, 0); return; }        // TBPF_NOPROGRESS
                int value = Math.Max(0, Math.Min(100, percent.Value));
                taskbar.SetProgressState(window, state == Error ? 4 : state == Paused ? 8 : 2);  // ERROR, PAUSED, NORMAL
                taskbar.SetProgressValue(window, (ulong)value, 100UL);
            }
            catch (Exception error) { Log.Detail("the taskbar's progress could not be set (" + error.Message + ")"); }
        }

        static Icon shownBadge;

        /// <summary>The button's badge: level "warning" or "error" with the number of problems (more than 9: "9+"); "none"
        /// takes it away.</summary>
        public static void Badge(IntPtr window, string level, int count)
        {
            var taskbar = List();
            if (taskbar == null || window == IntPtr.Zero) return;
            try
            {
                Icon badge = level == "warning" || level == "error" ? MakeBadge(level == "error" ? Color.FromArgb(0xd0, 0x35, 0x2b) : Color.FromArgb(0xe0, 0x9b, 0x12), count) : null;
                string words = badge == null ? "" : level == "error" ? Runtime.Say("\u6709\u95ee\u9898", "Problems") : Runtime.Say("\u6709\u63d0\u9192", "Warnings");
                taskbar.SetOverlayIcon(window, badge?.Handle ?? IntPtr.Zero, words);
                shownBadge?.Dispose();
                shownBadge = badge;
            }
            catch (Exception error) { Log.Detail("the taskbar's badge could not be set (" + error.Message + ")"); }
        }

        /// <summary>A 16-pixel round badge of a colour with the count in it (none for 0 or less).</summary>
        public static Icon MakeBadge(Color color, int count)
        {
            using (var bitmap = new Bitmap(16, 16, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var fill = new SolidBrush(color)) g.FillEllipse(fill, 0, 0, 15, 15);
                    string text = count <= 0 ? "!" : count > 9 ? "9+" : count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    using (var font = new Font("Segoe UI", text.Length > 1 ? 6.5f : 8f, FontStyle.Bold, GraphicsUnit.Point))
                    using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(text, font, Brushes.White, new RectangleF(0, 0, 16, 16), format);
                }
                IntPtr handle = bitmap.GetHicon();
                try { return (Icon)Icon.FromHandle(handle).Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        // ---- the jump list

        /// <summary>One task of the jump list: its words and the arguments the program is started with.</summary>
        public struct Task
        {
            public string Title, Arguments;
            public Task(string title, string arguments) { Title = title; Arguments = arguments; }
        }

        /// <summary>The tasks of a recording program's jump list.</summary>
        public static List<Task> LiveTasks() => new List<Task>
        {
            new Task(Runtime.Say("\u8bbe\u7f6e", "Settings"), "--view settings"),
            new Task(Runtime.Say("\u68c0\u67e5\u66f4\u65b0", "Check for updates"), "--view update"),
            new Task(Runtime.Say("\u5e2e\u52a9", "Help"), "--view help"),
            new Task(Runtime.Say("\u5173\u4e8e", "About"), "--view about"),
        };

        /// <summary>The tasks of the desktop analysis program's jump list.</summary>
        public static List<Task> AnalysisTasks() => new List<Task>
        {
            new Task(Runtime.Say("\u6253\u5f00\u6587\u4ef6\u2026", "Open files\u2026"), "--pick"),
        };

        /// <summary>Puts the jump list in place: the recent files (Windows' own list) and the tasks. commit false: only
        /// made and dropped again (the tests). False when Windows would not.</summary>
        public static bool JumpList(string exe, IList<Task> tasks, bool commit = true)
        {
            ICustomDestinationList destinations = null;
            try
            {
                destinations = (ICustomDestinationList)new DestinationListInstance();
                Guid arrayId = typeof(IObjectArray).GUID;
                destinations.BeginList(out uint slots, ref arrayId, out object removed);
                destinations.AppendKnownCategory(2);                       // KDC_RECENT
                var collection = (IObjectCollection)new CollectionInstance();
                foreach (Task task in tasks) collection.AddObject(Link(exe, task));
                destinations.AddUserTasks((IObjectArray)collection);
                if (commit) destinations.CommitList();
                else destinations.AbortList();
                return true;
            }
            catch (Exception error)
            {
                try { destinations?.AbortList(); } catch (Exception) { }
                Log.Warning("the jump list could not be made (" + error.Message + ")");
                return false;
            }
        }

        static IShellLinkW Link(string exe, Task task)
        {
            var link = (IShellLinkW)new ShellLinkInstance();
            link.SetPath(exe);
            link.SetArguments(task.Arguments);
            link.SetIconLocation(exe, 0);
            link.SetDescription(task.Title);
            var store = (IPropertyStore)link;
            var key = new PropertyKey { FormatId = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), PropertyId = 2 };   // PKEY_Title
            var value = new PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(task.Title) };                   // VT_LPWSTR
            try
            {
                store.SetValue(ref key, ref value);
                store.Commit();
            }
            finally { PropVariantClear(ref value); }
            return link;
        }

        /// <summary>A file that was opened goes into Windows' recent files (the jump list's "Recent" shows it).</summary>
        public static void AddRecent(string path)
        {
            try { if (!string.IsNullOrEmpty(path)) SHAddToRecentDocs(3, path); }       // SHARD_PATHW
            catch (Exception) { }
        }

        // ---- Windows' interfaces

        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)] class TaskbarInstance { }
        [ComImport, Guid("77F10CF0-3DB5-4966-B520-B7C54FD35ED6"), ClassInterface(ClassInterfaceType.None)] class DestinationListInstance { }
        [ComImport, Guid("2D3468C1-36A7-43B6-AC24-D3F02FD9607A"), ClassInterface(ClassInterfaceType.None)] class CollectionInstance { }
        [ComImport, Guid("00021401-0000-0000-C000-000000000046"), ClassInterface(ClassInterfaceType.None)] class ShellLinkInstance { }

        [ComImport, Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList3
        {
            void HrInit();
            void AddTab(IntPtr window);
            void DeleteTab(IntPtr window);
            void ActivateTab(IntPtr window);
            void SetActiveAlt(IntPtr window);
            void MarkFullscreenWindow(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
            void SetProgressValue(IntPtr window, ulong completed, ulong total);
            void SetProgressState(IntPtr window, int flags);
            void RegisterTab(IntPtr tab, IntPtr window);
            void UnregisterTab(IntPtr tab);
            void SetTabOrder(IntPtr tab, IntPtr before);
            void SetTabActive(IntPtr tab, IntPtr window, uint reserved);
            void ThumbBarAddButtons(IntPtr window, uint count, IntPtr buttons);
            void ThumbBarUpdateButtons(IntPtr window, uint count, IntPtr buttons);
            void ThumbBarSetImageList(IntPtr window, IntPtr images);
            void SetOverlayIcon(IntPtr window, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string description);
        }

        [ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IObjectArray
        {
            void GetCount(out uint count);
            void GetAt(uint index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object item);
        }

        [ComImport, Guid("5632B1A4-E38A-400A-928A-D4CD63230295"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IObjectCollection
        {
            void GetCount(out uint count);
            void GetAt(uint index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object item);
            void AddObject([MarshalAs(UnmanagedType.Interface)] object item);
            void AddFromArray(IObjectArray items);
            void RemoveObjectAt(uint index);
            void Clear();
        }

        [ComImport, Guid("6332DEBF-87B5-4670-90C0-5E57B408A49E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICustomDestinationList
        {
            void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id);
            void BeginList(out uint slots, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object removed);
            void AppendCategory([MarshalAs(UnmanagedType.LPWStr)] string category, IObjectArray items);
            void AppendKnownCategory(int category);
            void AddUserTasks(IObjectArray tasks);
            void CommitList();
            void GetRemovedDestinations(ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object removed);
            void DeleteList([MarshalAs(UnmanagedType.LPWStr)] string id);
            void AbortList();
        }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct PropertyKey
        {
            public Guid FormatId;
            public uint PropertyId;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropVariant
        {
            public ushort Type, Reserved1, Reserved2, Reserved3;
            public IntPtr Pointer;
            public IntPtr Pointer2;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant value);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHAddToRecentDocs(uint flags, string path);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }
}
