// Small rules of the program's window that need no window to be checked (MainWindow.cs and Host.cs follow them; the
// tests call them directly):
//   - PageFailures: what the window does when a process of Windows' web control fails - only a page whose own process
//     ended is loaded again, only a web control whose browser process ended is made again; a page that is slow (a long
//     import or fit) is waited for, and what the web control repairs by itself is only logged. After 5 repairs in 10
//     minutes the window stops and says so.
//   - ContextMenus: which items of the web control's right-click menu stay - the editing ones; the browser's own (Back,
//     Refresh, Save as, Print, Inspect ...) go.
//   - FileTypes: the type lists of the Open and Save dialogs, in the language of the program's dialogs.
//   - Exports: where the Save dialog of an export (a download, the PDF) starts - the folder chosen last while the same
//     experiment is shown, else the experiment's folder, else Experiments - and what "Show in folder" of the last export
//     shows (only the file this window saved: the page names none).
//   - PdfProblem: why a PDF was not written, in English and in Chinese apart.
//   - SingleWindow: the named event by which a second start of the program finds the first one's window.
// Pure ASCII source (Chinese texts as \u escapes).
using System;
using System.Collections.Generic;
using System.IO;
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

    public sealed class Exports
    {
        string chosen, chosenWhile;

        /// <summary>The file the last export (a download, a PDF) was saved to in this window; null: none yet.</summary>
        public string LastSaved { get; private set; }

        /// <summary>Where the Save dialog of an export starts: the folder chosen last while the same experiment is shown
        /// (shown: its file; null or "" for none, as in the analysis program), else the shown experiment's folder, else
        /// Experiments; null: none of them is there.</summary>
        public string StartFolder(string shown, string shownFolder, string experiments, Func<string, bool> exists = null)
        {
            exists = exists ?? Directory.Exists;
            if (chosen != null && string.Equals(chosenWhile, shown ?? "", StringComparison.OrdinalIgnoreCase) && exists(chosen)) return chosen;
            if (!string.IsNullOrEmpty(shownFolder) && exists(shownFolder)) return shownFolder;
            if (!string.IsNullOrEmpty(experiments) && exists(experiments)) return experiments;
            return null;
        }

        /// <summary>An export was saved to this file while that experiment was shown.</summary>
        public void Saved(string path, string shown)
        {
            if (string.IsNullOrEmpty(path)) return;
            LastSaved = path;
            chosen = Path.GetDirectoryName(path);
            chosenWhile = shown ?? "";
        }

        /// <summary>What "Show in folder" of the last export shows: the file, selected, once it is written; its folder while
        /// it is not (a large download is still being written); null: nothing was exported, or the folder is gone.</summary>
        public (string Path, bool Select)? Reveal(Func<string, bool> fileExists = null, Func<string, bool> folderExists = null)
        {
            if (string.IsNullOrEmpty(LastSaved)) return null;
            if ((fileExists ?? File.Exists)(LastSaved)) return (LastSaved, true);
            string folder = Path.GetDirectoryName(LastSaved);
            if (!string.IsNullOrEmpty(folder) && (folderExists ?? Directory.Exists)(folder)) return (folder, false);
            return null;
        }
    }

    /// <summary>Why a PDF was not written, in English and in Chinese apart (the page shows the one of its language).</summary>
    public sealed class PdfProblem : Exception
    {
        public readonly string Zh;

        public PdfProblem(string en, string zh) : base(en) { Zh = zh; }

        // "PDF \u5f15\u64ce\u5728 60 \u79d2\u5185\u6ca1\u6709\u542f\u52a8\uff0c\u6ca1\u6709\u751f\u6210 PDF\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002"
        public static PdfProblem EngineLate() => new PdfProblem("The PDF engine did not start within 60 seconds; no PDF was written. Export it again.",
            "PDF \u5f15\u64ce\u5728 60 \u79d2\u5185\u6ca1\u6709\u542f\u52a8\uff0c\u6ca1\u6709\u751f\u6210 PDF\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002");
        // "\u62a5\u544a\u5728 60 \u79d2\u5185\u6ca1\u6709\u6392\u597d\u7248\uff0c\u6ca1\u6709\u751f\u6210 PDF\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002"
        public static PdfProblem LayoutLate() => new PdfProblem("The report could not be laid out within 60 seconds; no PDF was written. Export it again.",
            "\u62a5\u544a\u5728 60 \u79d2\u5185\u6ca1\u6709\u6392\u597d\u7248\uff0c\u6ca1\u6709\u751f\u6210 PDF\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002");
        // "\u62a5\u544a\u65e0\u6cd5\u8f7d\u5165\u6253\u5370\uff0c\u6ca1\u6709\u751f\u6210 PDF\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002"
        public static PdfProblem NotLoaded() => new PdfProblem("The report could not be loaded for printing; no PDF was written. Export it again.",
            "\u62a5\u544a\u65e0\u6cd5\u8f7d\u5165\u6253\u5370\uff0c\u6ca1\u6709\u751f\u6210 PDF\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002");
        // "PDF \u5728 120 \u79d2\u5185\u6ca1\u6709\u5b8c\u6210\uff0c\u6587\u4ef6\u53ef\u80fd\u4e0d\u5b8c\u6574\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002"
        public static PdfProblem PrintLate() => new PdfProblem("The PDF was not finished within 120 seconds; the file may be incomplete. Export it again.",
            "PDF \u5728 120 \u79d2\u5185\u6ca1\u6709\u5b8c\u6210\uff0c\u6587\u4ef6\u53ef\u80fd\u4e0d\u5b8c\u6574\u3002\u8bf7\u518d\u5bfc\u51fa\u4e00\u6b21\u3002");
        // "PDF \u6ca1\u80fd\u5199\u5165\u3002\u5982\u679c\u8fd9\u4e2a\u6587\u4ef6\u6b63\u5728\u522b\u7684\u7a0b\u5e8f\u91cc\u6253\u5f00\uff0c\u8bf7\u5148\u5728\u90a3\u91cc\u5173\u6389\uff0c\u6216\u8005\u6362\u4e00\u4e2a\u540d\u5b57\u3002"
        public static PdfProblem NotWritten() => new PdfProblem("The PDF could not be written. If the file is open in another program, close it there, or choose another name.",
            "PDF \u6ca1\u80fd\u5199\u5165\u3002\u5982\u679c\u8fd9\u4e2a\u6587\u4ef6\u6b63\u5728\u522b\u7684\u7a0b\u5e8f\u91cc\u6253\u5f00\uff0c\u8bf7\u5148\u5728\u90a3\u91cc\u5173\u6389\uff0c\u6216\u8005\u6362\u4e00\u4e2a\u540d\u5b57\u3002");
        // "\u8fd9\u4e2a\u7a97\u53e3\u73b0\u5728\u4e0d\u80fd\u751f\u6210 PDF\u3002\u8bf7\u5173\u6389\u7a0b\u5e8f\u518d\u6253\u5f00\uff0c\u7136\u540e\u518d\u5bfc\u51fa\u4e00\u6b21\u3002"
        public static PdfProblem Unavailable() => new PdfProblem("This window cannot make a PDF now. Close the program and start it again, then export again.",
            "\u8fd9\u4e2a\u7a97\u53e3\u73b0\u5728\u4e0d\u80fd\u751f\u6210 PDF\u3002\u8bf7\u5173\u6389\u7a0b\u5e8f\u518d\u6253\u5f00\uff0c\u7136\u540e\u518d\u5bfc\u51fa\u4e00\u6b21\u3002");

        /// <summary>(English, Chinese) for what stopped a PDF: its own words, else those of a file that could not be
        /// written (FileProblem.Words).</summary>
        public static (string En, string Zh) Words(Exception error)
        {
            if (error is AggregateException many && many.InnerException != null) error = many.InnerException;
            return error is PdfProblem own ? (own.Message, own.Zh) : FileProblem.Words(error);
        }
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
