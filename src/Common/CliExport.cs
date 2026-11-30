// "<exe> --export <file>... --to xlsx [--out <folder>] [--overwrite]" (desktop-app-standard 19): experiment files (.pkd)
// as Excel workbooks, without a window - the same workbook the recording program writes beside every experiment (its
// readings, the samples and groups of its saved analysis, its information). A file name may hold * and ? ("D:\Runs\*.pkd").
// Each workbook goes beside its file (or into --out); one that is there already is kept and the new one gets " (2)" in
// its name, unless --overwrite. A project file (.pkd of the analysis page, .pkproj) is not exported here: it is analysed
// by the page, so it is opened in the window and exported there.
//   exit code 0: every file exported; 1: some could not be (each is named, with why); 2: the command line is not right.
// Pure ASCII source.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SAAControl
{
    public static class CliExport
    {
        public const string Option = "--export";
        public const int Ok = 0, SomeFailed = 1, Usage = 2;

        public static bool Asks(string[] argv) => argv != null && argv.Any(a => string.Equals(a, Option, StringComparison.OrdinalIgnoreCase));

        /// <summary>Runs the export; what it did goes to output (one line per file, then a summary). Returns the exit code.</summary>
        public static int Run(string[] argv, string program, TextWriter output)
        {
            var inputs = new List<string>();
            string to = null, outFolder = null;
            bool overwrite = false;
            for (int i = 0; i < argv.Length; i++)
            {
                string a = argv[i];
                if (string.Equals(a, Option, StringComparison.OrdinalIgnoreCase))
                {
                    while (i + 1 < argv.Length && !argv[i + 1].StartsWith("--", StringComparison.Ordinal)) inputs.Add(argv[++i]);
                }
                else if (string.Equals(a, "--to", StringComparison.OrdinalIgnoreCase) && i + 1 < argv.Length) to = argv[++i];
                else if (string.Equals(a, "--out", StringComparison.OrdinalIgnoreCase) && i + 1 < argv.Length) outFolder = argv[++i];
                else if (string.Equals(a, "--overwrite", StringComparison.OrdinalIgnoreCase)) overwrite = true;
            }
            if (!string.Equals((to ?? "").Trim().TrimStart('.'), "xlsx", StringComparison.OrdinalIgnoreCase))
            {
                output.WriteLine("Only --to xlsx is known: " + program + " --export <file.pkd>... --to xlsx [--out <folder>] [--overwrite]");
                return Usage;
            }
            var files = Expand(inputs, output, out int missing);
            if (files.Count == 0)
            {
                output.WriteLine("No experiment file to export (give one or more .pkd files; * and ? may stand in a name).");
                return Usage;
            }
            if (outFolder != null)
            {
                try { outFolder = Path.GetFullPath(outFolder.Trim().Trim('"')); Directory.CreateDirectory(outFolder); }
                catch (Exception error)
                {
                    output.WriteLine("The folder for the workbooks cannot be used: " + error.Message);
                    return Usage;
                }
            }
            int done = 0, failed = missing;
            foreach (string file in files)
            {
                try
                {
                    string written = ExportOne(file, outFolder, overwrite, program);
                    output.WriteLine("ok      " + file + " -> " + written);
                    done++;
                }
                catch (Exception error)
                {
                    output.WriteLine("failed  " + file + ": " + error.Message);
                    failed++;
                }
            }
            output.WriteLine(done + " exported, " + failed + " not.");
            Log.Info("command line export: " + done + " exported, " + failed + " not");
            return failed == 0 ? Ok : SomeFailed;
        }

        /// <summary>The files named (with * and ? expanded, each once); missing: how many names found nothing.</summary>
        static List<string> Expand(IEnumerable<string> inputs, TextWriter output, out int missing)
        {
            missing = 0;
            var files = new List<string>();
            foreach (string raw in inputs)
            {
                string name = raw.Trim().Trim('"');
                if (name.Length == 0) continue;
                var found = new List<string>();
                try
                {
                    if (name.IndexOfAny(new[] { '*', '?' }) >= 0)
                    {
                        // (the folder and the pattern apart: a path with * or ? is not one Windows takes whole)
                        int cut = name.LastIndexOfAny(new[] { '\\', '/' });
                        string dir = Path.GetFullPath(cut >= 0 ? name.Substring(0, cut + 1) : "."), pattern = cut >= 0 ? name.Substring(cut + 1) : name;
                        if (pattern.IndexOfAny(new[] { '\\', '/' }) < 0 && Directory.Exists(dir))
                            found.AddRange(Directory.GetFiles(dir, pattern).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
                    }
                    else
                    {
                        string full = name.Length >= LongPath.From ? name : Path.GetFullPath(name);
                        if (File.Exists(LongPath.Extended(full))) found.Add(full);
                    }
                }
                catch (Exception) { }
                if (found.Count == 0)
                {
                    output.WriteLine("failed  " + name + ": no such file");
                    missing++;
                }
                foreach (string f in found) if (!files.Contains(f, StringComparer.OrdinalIgnoreCase)) files.Add(f);
            }
            return files;
        }

        /// <summary>One experiment file as a workbook; returns the workbook's path. Throws with the reason.</summary>
        public static string ExportOne(string file, string outFolder, bool overwrite, string program)
        {
            if (!file.EndsWith(PkFile.Extension, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("not an experiment file (.pkd)");
            if (PkFile.IsProject(LongPath.Extended(file)))
                throw new InvalidOperationException("a project file is analysed by the page: open it in the window and export it there");
            PkFile.Contents read;
            try { read = PkFile.ReadFile(file, true, true); }
            catch (Exception error) { throw new InvalidOperationException("it cannot be read as an experiment file (" + error.Message + ")"); }
            ExperimentInfo info = ExperimentInfo.FromPk(read);
            if (info == null || info.Run == null) throw new InvalidOperationException("it holds no readings");
            byte[] bytes = XlsxFile.Build(info, program, read.Analysis);
            string folder = outFolder ?? Path.GetDirectoryName(file);
            string stem = Path.GetFileNameWithoutExtension(file);
            string target = Path.Combine(folder, stem + XlsxFile.Extension);
            if (!overwrite)
                for (int n = 2; File.Exists(LongPath.Extended(target)) && n < 1000; n++) target = Path.Combine(folder, stem + " (" + n + ")" + XlsxFile.Extension);
            SafeFile.Write(target, bytes, XlsxFile.Validate, keepBackup: false);
            return target;
        }
    }
}
