// Small rules of the program's window that need no window to be checked (MainWindow.cs and Host.cs follow them; the
// tests call them directly):
//   - PageFailures: what the window does when a process of Windows' web control fails - only a page whose own process
//     ended is loaded again, only a web control whose browser process ended is made again; a page that is slow (a long
//     import or fit) is waited for, and what the web control repairs by itself is only logged. After 5 repairs in 10
//     minutes the window stops and says so.
//   - ContextMenus: which items of the web control's right-click menu stay - the editing ones; the browser's own (Back,
//     Refresh, Save as, Print, Inspect ...) go.
//   - FileTypes: the type lists of the Open and Save dialogs, in the language of the program's dialogs.
//   - SingleWindow: the named event by which a second start of the program finds the first one's window.
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.Threading;

namespace SAAControl
{
    public sealed class PageFailures
    {
        /// <summary>Reload: the page is loaded again; Recreate: the web control is made again; Wait: the page does not
        /// answer - it is waited for, and "Reload" is offered after a while; Nothing: the web control repairs it by
        /// itself; GiveUp: too many repairs in a short time - the window says so instead of trying again.</summary>
        public const string Reload = "reload", Recreate = "recreate", Wait = "wait", Nothing = "nothing", GiveUp = "giveUp";

        /// <summary>Repairs (Reload, Recreate) allowed within Minutes; the next one gives up.</summary>
        public const int Most = 5, Minutes = 10;

        /// <summary>The seconds a page may stay without an answer before "Reload" is offered.</summary>
        public const int PatienceSeconds = 30;

        readonly List<DateTime> repairs = new List<DateTime>();

        /// <summary>What to do about a failure of this kind (the name of a CoreWebView2ProcessFailedKind).</summary>
        public static string ActionFor(string kind)
        {
            switch (kind)
            {
                case "BrowserProcessExited": return Recreate;
                case "RenderProcessExited": return Reload;
                case "RenderProcessUnresponsive": return Wait;
                // a frame's, the GPU's, a utility's or a helper's process: the web control starts it again by itself
                default: return Nothing;
            }
        }

        /// <summary>The action for a failure at this time. Only repairs count: the sixth within 10 minutes gives up (and
        /// every one after it, until Clear or until the earlier ones are 10 minutes old).</summary>
        public string Next(string kind, DateTime now)
        {
            string action = ActionFor(kind);
            if (action != Reload && action != Recreate) return action;
            repairs.RemoveAll(t => now - t > TimeSpan.FromMinutes(Minutes));
            repairs.Add(now);
            return repairs.Count > Most ? GiveUp : action;
        }

        /// <summary>The repairs counted now.</summary>
        public int Count => repairs.Count;

        /// <summary>The user said "Try again": the count starts anew.</summary>
        public void Clear() => repairs.Clear();
    }

    public static class ContextMenus
    {
        // (the names the web control gives its items: CoreWebView2ContextMenuItem.Name)
        static readonly HashSet<string> Editing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "undo", "redo", "cut", "copy", "paste", "pasteAndMatchStyle", "selectAll", "copyImage", "saveImageAs",
        };

        /// <summary>Whether an item of this name stays in the menu: the editing ones do. Everything else is the browser's
        /// (back, forward, reload, saveAs, print, share, inspectElement ...) - also an item a later version of the web
        /// control adds.</summary>
        public static bool Keeps(string name) => name != null && Editing.Contains(name);

        /// <summary>The places of the items that stay, in their order: the kept commands, and a separator only between
        /// two of them (none first, none last, never two in a row). Empty: no menu is shown.</summary>
        public static List<int> Kept(IList<KeyValuePair<string, bool>> items)
        {
            var kept = new List<int>();
            int separator = -1;                    // a separator seen since the last kept command
            for (int i = 0; i < (items?.Count ?? 0); i++)
            {
                if (items[i].Value) { if (kept.Count > 0) separator = i; continue; }
                if (!Keeps(items[i].Key)) continue;
                if (separator >= 0) kept.Add(separator);
                separator = -1;
                kept.Add(i);
            }
            return kept;
        }
    }

    public static class FileTypes
    {
        /// <summary>"All files (*.*)|*.*"</summary>
        public static string All => Runtime.Say("\u6240\u6709\u6587\u4ef6", "All files") + " (*.*)|*.*";

        /// <summary>The program's own file (an experiment or a project), for the Save dialogs.</summary>
        public static string Pkd => Runtime.Say("Plate Kinetics \u6587\u4ef6", "Plate Kinetics file") + " (*.pkd)|*.pkd";

        /// <summary>"Open project file...": the project files of now and of before.</summary>
        public static string Projects => "Plate Kinetics (*.pkproj;*.pka;*.json;*.pkd)|*.pkproj;*.pka;*.json;*.pkd|" + All;

        const string DataPatterns = "*.xlsx;*.xls;*.csv;*.tsv;*.txt;*.pkd;*.qps;*.qpsx;*.pcrd;*.ruc";

        /// <summary>"Import data files...": what the page reads.</summary>
        public static string Data => Runtime.Say("\u52a8\u529b\u5b66\u6570\u636e", "Kinetic data") + " (" + DataPatterns + ")|" + DataPatterns + "|" + All;

        public static string Pdf => "PDF (*.pdf)|*.pdf|" + All;

        /// <summary>A download of the page (an export, a figure): its own type first, by its extension (".csv"; "" for none).</summary>
        public static string Download(string extension) =>
            (extension != null && extension.Length > 1 ? extension.Substring(1).ToUpperInvariant() + " (*" + extension + ")|*" + extension + "|" : "") + All;
    }

    public static class SingleWindow
    {
        /// <summary>The event by which later starts of the program call this user's window to the front. True: this start
        /// is the first - it keeps the event until its window closes (a signal that comes before the window waits for it
        /// stays set, so nothing a later start asks for is lost). False: another start made it - this one leaves what it
        /// was asked to open, sets the event and ends. Throws UnauthorizedAccessException when the event is that of a
        /// window with other rights (started as administrator).</summary>
        public static bool First(string name, out EventWaitHandle show)
        {
            show = new EventWaitHandle(false, EventResetMode.AutoReset, name, out bool made);
            return made;
        }
    }
}
