using GorillaLocomotion;
using HarmonyLib;

namespace iiMenu.Patches.Menu
{
    public class HoverboardPatch
    {
        public static bool enabled;

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.AddHoverDisabler))]
        public class AddHoverDisablerPatch
        {
            public static bool Prefix() => !enabled;
        }

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.ForceHoverDisallowed))]
        public class ForceHoverDisallowedPatch
        {
            public static bool Prefix() => !enabled;
        }

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.UpdateHoverboardAllowedZone))]
        public class UpdateHoverboardAllowedZonePatch
        {
            public static bool Prefix(GTPlayer __instance)
            {
                if (!enabled)
                    return true;

                __instance.isHoverAllowed = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.RefreshHoverAllowed))]
        public class RefreshHoverAllowedPatch
        {
            public static bool Prefix(GTPlayer __instance)
            {
                if (!enabled)
                    return true;

                __instance.isHoverAllowed = true;
                return false;
            }
        }
    }
}
