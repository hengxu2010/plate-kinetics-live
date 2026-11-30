// What the window does for its page, within limits. The page shows data from files of other people: a script that got
// to run in it must not be able to have the window write or read files of its choosing, or start programs.
//   HostGrants   the project files this window itself handed to the page, or the user chose in one of its "Save as"
//                dialogs: only those are written without asking, only those (and the recent files) are shown in
//                Explorer; the experiment files it opened: only into those is an analysis saved back; each file as the
//                window last read or wrote it (a save asks first when someone else changed it since); the largest
//                project the page can open again (a save is refused before it writes one larger); and which links of
//                the page are handed to Windows at all
//   LatestFile   the page's autosave copy: always the latest text, written by one background worker
// Pure ASCII source.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace SAAControl
{
    /// <summary>The project files a window handed out in this session. The page names a file by its path; a path is
    /// taken only when the window itself gave it out before (full paths compared, in any case of the letters).</summary>
    public sealed class HostGrants
    {
        /// <summary>A script the program's window may run: the page's own (the local server, the program's own host) or one
        /// the page makes itself (data:, blob:); never one from the internet.</summary>
        public static bool LocalScript(Uri script, string pageUrl)
        {
            if (script == null) return false;
            if (script.Scheme == "data" || script.Scheme == "blob" || script.Scheme == "about") return true;
            if (!Uri.TryCreate(pageUrl ?? "", UriKind.Absolute, out Uri page)) return false;
            return string.Equals(script.Scheme, page.Scheme, StringComparison.OrdinalIgnoreCase) && string.Equals(script.Authority, page.Authority, StringComparison.OrdinalIgnoreCase);
        }

        // what "Save" writes: a project file
        static readonly string[] ProjectExtensions = { ".pkproj", ".pka", ".json" };

        readonly object gate = new object();
        readonly HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // project .pkd files among them: a .pkd is a project or an experiment, which its name does not tell (GrantProject)
        readonly HashSet<string> projects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // experiment .pkd files among them: their analysis may be saved back into them (GrantExperiment)
        readonly HashSet<string> experiments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // each file as the window last read or wrote it: its length and last write time (Stamp, ChangedSince)
        readonly Dictionary<string, (long Length, long Written)> stamps = new Dictionary<string, (long, long)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The largest part of a project the page opens (its limit for one entry of a .pkd, and for a project
        /// file): a project larger than that would be saved, and then could not be opened.</summary>
        public const long MaxProjectPart = 256L << 20;

        /// <summary>The full path as it is compared; "" for what is no path (empty, characters a path cannot have).</summary>
        public static string Full(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try { return Path.GetFullPath(path); }
            catch (Exception) { return ""; }
        }

        /// <summary>A project file by its name: .pkproj, .pka or .json.</summary>
        public static bool IsProjectFile(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return false;
            string extension = Path.GetExtension(full);
            foreach (string known in ProjectExtensions)
                if (extension.Equals(known, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The window handed this file to the page (it opened it: a dialog, the command line, a file dropped on
        /// it, another start of the program), or the user chose it in a "Save as" dialog of the window.</summary>
        public void Grant(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return;
            lock (gate) paths.Add(full);
            Stamp(full);
        }

        /// <summary>An experiment .pkd the window opened for the page: its analysis may be saved back into it
        /// (MayWriteAnalysis). Never written as a project.</summary>
        public void GrantExperiment(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return;
            lock (gate) { paths.Add(full); experiments.Add(full); }
            Stamp(full);
        }

        /// <summary>The analysis may be saved into this .pkd: an experiment file this window opened (or wrote).</summary>
        public bool MayWriteAnalysis(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return false;
            lock (gate) return experiments.Contains(full);
        }

        /// <summary>Notes the file as it is now (read or written by this window).</summary>
        public void Stamp(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return;
            var now = StampOf(full);
            lock (gate)
            {
                if (now.HasValue) stamps[full] = now.Value;
                else stamps.Remove(full);
            }
        }

        /// <summary>Someone else changed the file since this window last read or wrote it (another program, another PC on
        /// a share): its length or its last write time is not what was noted. False for a file not noted, or gone.</summary>
        public bool ChangedSince(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return false;
            var now = StampOf(full);
            lock (gate) return now.HasValue && stamps.TryGetValue(full, out var noted) && !noted.Equals(now.Value);
        }

        static (long, long)? StampOf(string full)
        {
            try
            {
                var info = new FileInfo(full);
                return info.Exists ? (info.Length, info.LastWriteTimeUtc.Ticks) : ((long, long)?)null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Why a project's bytes are too large for the page to open again ((English, Chinese)); nulls when they
        /// are not. A .pkd project (a zip): each entry as the zip says it unpacks; a project file of text: its length.</summary>
        public static (string En, string Zh) TooLarge(byte[] bytes)
        {
            if (bytes == null) return (null, null);
            long largest = bytes.LongLength;
            if (bytes.Length >= 4 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K')
            {
                try
                {
                    using (var zip = new System.IO.Compression.ZipArchive(new MemoryStream(bytes, false), System.IO.Compression.ZipArchiveMode.Read))
                    {
                        largest = 0;
                        foreach (var entry in zip.Entries) largest = Math.Max(largest, entry.Length);
                    }
                }
                catch (InvalidDataException) { }
            }
            if (largest <= MaxProjectPart) return (null, null);
            string mb = (largest >> 20).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return ("the project is too large (" + mb + " MB; at most " + (MaxProjectPart >> 20) + " MB): saved, it could not be opened again. Save its datasets in several files.",
                    "\u9879\u76ee\u592a\u5927\uff08" + mb + " MB\uff0c\u6700\u591a " + (MaxProjectPart >> 20) + " MB\uff09\uff1a\u5b58\u4e0b\u6765\u4ee5\u540e\u5c31\u6253\u4e0d\u5f00\u4e86\u3002\u8bf7\u628a\u6570\u636e\u96c6\u5206\u5f00\u5b58\u6210\u51e0\u4e2a\u6587\u4ef6\u3002");
        }

        /// <summary>A project .pkd the window handed out (it opened it as a project, or the user chose it in a "Save as"
        /// dialog of the window for a project): Save may write it. An experiment .pkd is handed out with Grant only.</summary>
        public void GrantProject(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return;
            lock (gate) { paths.Add(full); projects.Add(full); experiments.Remove(full); }
            Stamp(full);
        }

        public bool Granted(string path)
        {
            string full = Full(path);
            if (full.Length == 0) return false;
            lock (gate) return paths.Contains(full);
        }

        /// <summary>"Save" may write there without a dialog: a project file this window handed out.</summary>
        public bool MayWrite(string path)
        {
            if (!Granted(path)) return false;
            if (IsProjectFile(path)) return true;
            string full = Full(path);
            lock (gate) return projects.Contains(full);
        }

        /// <summary>One of the paths of a list the window keeps itself (its recent files).</summary>
        public static bool InList(string path, IEnumerable<string> list)
        {
            string full = Full(path);
            if (full.Length == 0 || list == null) return false;
            foreach (string item in list)
                if (string.Equals(Full(item), full, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The file may be shown in Explorer: one the window handed out, or one of its recent files.</summary>
        public bool MayReveal(string path, IEnumerable<string> recent) => Granted(path) || InList(path, recent);

        /// <summary>A link of the page that leaves the program (a web address, "write an e-mail") as it is handed to
        /// Windows: an absolute http, https or mailto address. null for everything else - a file, a program, a folder
        /// on a share, any other scheme - which Windows would open or run just the same.</summary>
        public static string ExternalLink(string uri)
        {
            if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri.Trim(), UriKind.Absolute, out Uri address)) return null;
            bool web = address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps;
            if (!web && address.Scheme != Uri.UriSchemeMailto) return null;
            if (web && address.Host.Length == 0) return null;
            return address.AbsoluteUri;
        }
    }

    /// <summary>A file that gets the latest text given to it, written in the background by one worker: never two writes
    /// at once, and a text that a newer one overtook while the worker was busy is not written at all. Each write is whole
    /// (a temporary file takes the place of the file).</summary>
    public sealed class LatestFile
    {
        readonly string file;
        readonly Action<string> write;
        readonly object gate = new object();
        string waiting;                        // the latest text, not written yet
        bool working;                          // the worker runs
        bool failed;                           // the last write failed (said in the log once, not at every try)

        /// <param name="write">tests: how a text is written (null: into the file)</param>
        public LatestFile(string file, Action<string> write = null)
        {
            this.file = file;
            this.write = write ?? Replace;
        }

        /// <summary>The text to be in the file; returns at once.</summary>
        public void Write(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (gate)
            {
                waiting = text;
                if (working) return;
                working = true;
            }
            ThreadPool.QueueUserWorkItem(state => Work());
        }

        void Work()
        {
            while (true)
            {
                string text;
                lock (gate)
                {
                    text = waiting;
                    waiting = null;
                    if (text == null)
                    {
                        working = false;
                        Monitor.PulseAll(gate);
                        return;
                    }
                }
                try
                {
                    write(text);
                    failed = false;
                }
                catch (Exception error)
                {
                    if (!failed) Log.Warning("the autosave copy " + file + " could not be written (" + error.Message + ")");
                    failed = true;
                }
            }
        }

        /// <summary>Waits until what was given is written, atMost that long; false when it is not written by then.</summary>
        public bool Complete(TimeSpan atMost)
        {
            var waited = Stopwatch.StartNew();
            lock (gate)
            {
                while (working)
                {
                    TimeSpan left = atMost - waited.Elapsed;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(gate, left)) return !working;
                }
                return true;
            }
        }

        void Replace(string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temp, file, null);
            else File.Move(temp, file);
        }
    }
}
