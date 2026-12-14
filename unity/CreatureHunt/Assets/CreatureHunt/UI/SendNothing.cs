using UnityEngine;
using UnityEngine.Analytics;

namespace CreatureHunt.UI
{
    /// <summary>
    /// This is a children's game, so it reports nothing to Unity. The project setting is off as well;
    /// this runs before Unity's own reporting could start, in case a Unity update turns the setting back on.
    /// </summary>
    static class SendNothing
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void TurnReportingOff()
        {
            Analytics.initializeOnStartup = false;
            Analytics.limitUserTracking = true;
            Analytics.deviceStatsEnabled = false;
            Analytics.enabled = false;
        }
    }
}
