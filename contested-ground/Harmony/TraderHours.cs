using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// Config/traders.xml takes the opening hours off every trader, which keeps their compounds
    /// open around the clock. They still close for the blood moon night: from ten minutes
    /// before dusk on the blood moon day until dawn, the hours vanilla's "Only Closed On Blood
    /// Moon" option uses. The compound shuts, players are sent out, and the trader won't talk.
    ///
    /// Vanilla does that itself when the world uses "Only Closed On Blood Moon", and "Always
    /// Open" keeps traders open through the blood moon too. On every other Trader Hours
    /// option a trader without hours would stay open all night, so these patches close it.
    /// Talking also needs its own patch: that check compares the clock against the hours, so
    /// with none it would refuse at the stroke of midnight.
    ///
    /// Vending machines, player-owned and rentable traders never had hours and aren't touched.
    /// </summary>
    internal static class TraderHours
    {
        // A trader whose hours this mod took away, on a Trader Hours option vanilla doesn't
        // already close on blood moons.
        private static bool Ours(TraderInfo trader) =>
            !trader.UseOpenHours && !trader.IsVendingMachine && !trader.PlayerOwned && !trader.Rentable
            && TraderInfo.TraderHoursPreset != TraderInfo.TraderHourPresets.OnlyClosedOnBM
            && TraderInfo.TraderHoursPreset != TraderInfo.TraderHourPresets.AlwaysOpen
            && GameManager.Instance.World != null;

        // Closing and opening time of day (in ticks, 0 to 23999), as vanilla works them out for
        // "Only Closed On Blood Moon".
        private static void Hours(out ulong close, out ulong open)
        {
            (int dusk, int dawn) = GameUtils.CalcDuskDawnHours(GameStats.GetInt(EnumGameStats.DayLightLength));
            close = GameUtils.DayTimeToWorldTime(1, dusk - 1, 50);
            open = GameUtils.DayTimeToWorldTime(1, dawn, 0);
        }

        /// <summary>Whether the blood moon closes traders at this world time.</summary>
        internal static bool ClosedForBloodMoon(ulong worldTime)
        {
            Hours(out ulong close, out ulong open);
            int day = GameUtils.WorldTimeToDays(worldTime);
            int bloodMoonDay = GameStats.GetInt(EnumGameStats.BloodMoonDay);
            ulong time = worldTime % 24000;
            return (day == bloodMoonDay && time >= close) || (day == bloodMoonDay + 1 && time <= open);
        }

        private static ulong Now => GameManager.Instance.World.worldTime;

        // Whether the compound stands open (closing it sends players out).
        [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.IsOpen), MethodType.Getter)]
        private static class IsOpenPatch
        {
            private static void Postfix(TraderInfo __instance, ref bool __result)
            {
                if (Ours(__instance))
                {
                    __result = !ClosedForBloodMoon(Now);
                }
            }
        }

        // Whether the trader will talk and trade.
        [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.IsTraderActivitiesOpen), MethodType.Getter)]
        private static class TalkPatch
        {
            private static void Postfix(TraderInfo __instance, ref bool __result)
            {
                // Any trader without hours (vending machines too), as before; ours not on the
                // blood moon night.
                if (!__instance.UseOpenHours && TraderInfo.TraderHoursPreset != TraderInfo.TraderHourPresets.OnlyClosedOnBM)
                {
                    __result = !(Ours(__instance) && ClosedForBloodMoon(Now));
                }
            }
        }

        // The "closing soon" warning, five minutes of game time before it closes.
        [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.IsWarningTime), MethodType.Getter)]
        private static class WarningPatch
        {
            private static void Postfix(TraderInfo __instance, ref bool __result)
            {
                if (Ours(__instance))
                {
                    Hours(out ulong close, out _);
                    ulong time = Now % 24000, warning = close - 300;
                    __result = GameUtils.WorldTimeToDays(Now) == GameStats.GetInt(EnumGameStats.BloodMoonDay)
                        && time > warning && time < warning + 100;
                }
            }
        }

        [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.ShouldPlayCloseSound), MethodType.Getter)]
        private static class CloseSoundPatch
        {
            private static void Postfix(TraderInfo __instance, ref bool __result)
            {
                if (Ours(__instance))
                {
                    Hours(out ulong close, out _);
                    ulong time = Now % 24000;
                    __result = time > close && time < close + 100;
                }
            }
        }

        [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.ShouldPlayOpenSound), MethodType.Getter)]
        private static class OpenSoundPatch
        {
            private static void Postfix(TraderInfo __instance, ref bool __result)
            {
                if (Ours(__instance))
                {
                    Hours(out _, out ulong open);
                    ulong time = Now % 24000;
                    __result = time > open && time < open + 100;
                }
            }
        }
    }
}
