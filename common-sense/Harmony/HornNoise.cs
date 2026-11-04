using System;
using HarmonyLib;

namespace CommonSense
{
    /// <summary>
    /// Makes vehicle horns alert the AI. Horn sounds already have a vanilla noise value, but
    /// <see cref="Audio.Manager.SignalAI"/> only passes on sounds played on a player, and the horn
    /// plays on the vehicle. This credits the horn to the driver, so the noise raises the driver's
    /// stealth noise and the heat map like any other loud player sound. Other vehicle sounds stay
    /// silent to the AI, as in vanilla.
    /// </summary>
    /// <remarks>
    /// SignalAI runs where the AI lives: on the dedicated server, or on the host for a listen
    /// server or single player. Clients don't need this patch for it to work.
    /// </remarks>
    [HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.SignalAI))]
    internal static class HornNoisePatch
    {
        [HarmonyPrefix]
        private static void CreditHornToDriver(ref Entity _entity, string _soundName)
        {
            if (_entity is EntityVehicle vehicle &&
                vehicle.AttachedMainEntity is EntityPlayer driver &&
                string.Equals(vehicle.GetVehicle()?.GetHornSoundName(), _soundName, StringComparison.OrdinalIgnoreCase))
            {
                _entity = driver;
            }
        }
    }
}
