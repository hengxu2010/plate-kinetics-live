// GET /api/diagnostics (and the desktop analysis program's {cmd: "api", path: "/api/diagnostics"}): the start-up self-check
// in one answer - the checks of the PC as GET /api/health has them (the data folder can be written, the free space, the
// service, the instrument software's version: Health.Checks), whether the settings file had to be repaired at the start,
// the newest crash report (Watchdog: System\log\crash-*.txt, with the last lines of the log) and the instruments that
// measure now. The settings view shows it as "Checks of this PC". Pure ASCII source.
using System;
using System.Collections.Generic;
using System.Linq;

namespace SAAControl
{
    public static class Diagnostics
    {
        public static Dictionary<string, object> Build(Experiments experiments, List<string> measuring)
        {
            Dictionary<string, object> health = null;
            try { if (experiments != null) health = Health.Build(experiments); }
            catch (Exception error) { Log.Warning("the checks of the PC could not be made (" + error.Message + ")"); }
            return new Dictionary<string, object>
            {
                ["health"] = health,
                ["settingsProblem"] = experiments?.Settings?.LoadProblem,
                ["lastStart"] = Watchdog.LastStart(),
                ["lastCrash"] = Watchdog.LastCrash(),
                ["measuring"] = (measuring ?? new List<string>()).Select(k => (object)k).ToList(),
                ["logVerbose"] = Log.Verbose,
            };
        }
    }
}
