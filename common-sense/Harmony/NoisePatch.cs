using System;
using HarmonyLib;

namespace CommonSense
{
    /// <summary>
    /// Hooks the point where a played sound reaches the AI, for horns and shouts.
    /// <para>
    /// Horns already have a vanilla noise value, but <see cref="Audio.Manager.SignalAI"/> only
    /// passes on sounds played on a player, and the horn plays on the vehicle. This credits the
    /// horn to a player riding the vehicle, so the noise raises that player's stealth noise and
    /// the heat map like any other loud player sound. Other vehicle sounds stay silent to the AI,
    /// as in vanilla. The server doesn't know who pressed the horn, so the driver gets the noise,
    /// or the first passenger when the driver's seat is empty. An empty vehicle's horn stays
    /// silent to the AI.
    /// </para>
    /// <para>Horns and shouts also raise an <see cref="Alarms"/> alarm, which reaches further.</para>
    /// </summary>
    /// <remarks>
    /// SignalAI runs where the AI lives: on the dedicated server, or on the host for a listen
    /// server or single player. Clients don't need this patch for it to work.
    /// </remarks>
    [HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.SignalAI))]
    internal static class NoisePatch
    {
        [HarmonyPrefix]
        private static void HandleLoudNoise(ref Entity _entity, UnityEngine.Vector3 _position, string _soundName)
        {
            if (_entity is EntityVehicle vehicle &&
                string.Equals(vehicle.GetVehicle()?.GetHornSoundName(), _soundName, StringComparison.OrdinalIgnoreCase) &&
                FirstRider(vehicle) is EntityPlayer rider)
            {
                _entity = rider;
                Alarms.Raise(rider, _position, Alarms.HornRadius);
            }
            else if (_entity is EntityPlayer player && _soundName != null &&
                     _soundName.StartsWith(Shout.SoundPrefix, StringComparison.OrdinalIgnoreCase))
            {
                Alarms.Raise(player, _position, Alarms.ShoutRadius);
            }
        }

        // Seat 0 is the driver.
        private static EntityPlayer FirstRider(EntityVehicle vehicle)
        {
            for (int seat = 0; seat < vehicle.GetAttachMaxCount(); seat++)
            {
                if (vehicle.GetAttached(seat) is EntityPlayer player)
                {
                    return player;
                }
            }

            return null;
        }
    }
}
