using GorillaNetworking;
using HarmonyLib;

namespace iiMenu.Patches.Menu
{
    [HarmonyPatch(typeof(CalibrationCube), "OnCollisionExit")]
    public class CalibrationCubePatch
    {
        private static bool Prefix()
        {
            if (GorillaComputer.instance != null)
                GorillaComputer.instance.includeUpdatedServerSynchTest = 0;

            return false;
        }
    }
}
