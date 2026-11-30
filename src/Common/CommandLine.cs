// "<exe> --version" and "<exe> --help" (also -h, /?) of every program: the version, or what its command line takes,
// written to the console the program was started from (a program of the Windows subsystem has none of its own: it
// attaches to its parent's), else - started from Explorer - shown in a message box. Nothing else is done then.
// Pure ASCII source.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SAAControl
{
    public static class CommandLine
    {
        /// <summary>The version as it is shown: three parts ("3.22.0"; Windows' fourth part left out when it is 0).</summary>
        public static string ShortVersion(string version)
        {
            string v = (version ?? "").Trim();
            var parts = v.Split('.');
            return parts.Length == 4 && parts[3] == "0" ? string.Join(".", parts.Take(3)) : v;
        }

        public static bool AsksVersion(string[] argv) => argv != null && argv.Any(a => a == "--version" || a == "-V");

        public static bool AsksHelp(string[] argv) => argv != null && argv.Any(a => a == "--help" || a == "-h" || a == "/?" || a == "-?");

        /// <summary>The help of a recording program (Plate Kinetics Live, its Archimed and CFX editions).</summary>
        public static string LiveUsage(string exe, string shown, string version, int port) =>
            shown + " " + ShortVersion(version) + "\r\n\r\n" +
            "  " + exe + "                          the window (the installed program's background service records)\r\n" +
            "  " + exe + " <file.pkd>               an experiment file in the window (also --open <file.pkd>)\r\n" +
            "  " + exe + " --view <part>            the window at settings, about, update (About and a check) or help\r\n" +
            "  " + exe + " --no-window              records without a window (the portable program)\r\n" +
            "  " + exe + " --port <n>               another local port (default " + port + ")\r\n" +
            "  " + exe + " --data-dir <folder>      another data folder (default: PlateKineticsLive-data beside the program)\r\n" +
            "  " + exe + " --tray                   the tray icon (started at every sign-in)\r\n" +
            "  " + exe + " --export <f.pkd>... --to xlsx [--out <folder>] [--overwrite]\r\n" +
            "                                 experiment files as Excel workbooks, no window\r\n" +
            "  " + exe + " --uninstall [/S]         removes the program; the data folder stays\r\n" +
            "  " + exe + " --version                the version\r\n" +
            "  " + exe + " --help                   this text\r\n";

        /// <summary>The help of the desktop analysis program.</summary>
        public static string AnalysisUsage(string exe, string shown, string version) =>
            shown + " " + ShortVersion(version) + "\r\n\r\n" +
            "  " + exe + " [<file> ...]   opens files: .pkd, .pkproj, .json, .xlsx, .csv, .txt, .qps, .ruc\r\n" +
            "  " + exe + " --export <f.pkd>... --to xlsx [--out <folder>] [--overwrite]\r\n" +
            "                 experiment files as Excel workbooks, no window (* and ? may stand in a name)\r\n" +
            "  " + exe + " --uninstall    removes the program\r\n" +
            "  " + exe + " --version      the version\r\n" +
            "  " + exe + " --help         this text\r\n";

        /// <summary>Answers --version or --help when the command line asks (true: the program ends then).</summary>
        public static bool Answer(string[] argv, string shown, string version, Func<string> usage)
        {
            string text = AsksVersion(argv) ? shown + " " + ShortVersion(version) + "\r\n" : AsksHelp(argv) ? usage() : null;
            if (text == null) return false;
            Tell(text, shown);
            return true;
        }

        /// <summary>--export: the export without a window; what it did on the console it was started from (else in a message
        /// box). Returns the exit code (CliExport).</summary>
        public static int Export(string[] argv, string shown)
        {
            var output = new System.IO.StringWriter();
            int code = CliExport.Run(argv, shown, output);
            Tell(output.ToString(), shown);
            return code;
        }

        /// <summary>A text on the console the program was started from (or the file its output goes to), else in a message box.</summary>
        static void Tell(string text, string title)
        {
            try
            {
                bool redirected = Console.IsOutputRedirected;
                if (redirected || AttachConsole(AttachParentProcess))
                {
                    using (var output = new System.IO.StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true })
                        output.Write(redirected ? text : "\r\n" + text);
                    return;
                }
            }
            catch (Exception) { }
            try { MessageBox.Show(text, title, MessageBoxButtons.OK, MessageBoxIcon.Information); } catch (Exception) { }
        }

        const int AttachParentProcess = -1;

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AttachConsole(int processId);
    }
}
