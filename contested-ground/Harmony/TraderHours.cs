using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// Config/traders.xml takes the opening hours off every trader, which keeps their compounds
    /// open. Talking to a trader is a separate check that still compares the clock against the
    /// hours: with none it refuses at the stroke of midnight, and with a Trader Hours sandbox
    /// option other than Default it refuses outside that option's hours while the compound
    /// stands open. A trader without hours is always willing to talk, except on a blood moon
    /// when the world uses "Only Closed On Blood Moon" (vanilla handles that case).
    /// </summary>
    [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.IsTraderActivitiesOpen), MethodType.Getter)]
    internal static class TraderHours
    {
        private static void Postfix(TraderInfo __instance, ref bool __result)
        {
            if (!__instance.UseOpenHours && TraderInfo.TraderHoursPreset != TraderInfo.TraderHourPresets.OnlyClosedOnBM)
            {
                __result = true;
            }
        }
    }
}
