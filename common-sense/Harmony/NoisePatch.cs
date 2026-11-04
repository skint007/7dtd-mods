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
    /// <para>
    /// Horns and shouts also raise an <see cref="Alarms"/> alarm, which reaches further. The alarm
    /// is centred on the vehicle or player, not on the sound's position, because a client picks
    /// that position when it asks the server to play a sound. For the same reason, a sound a client
    /// sent only raises an alarm when that client is the shouting player or rides the vehicle.
    /// </para>
    /// </summary>
    /// <remarks>
    /// SignalAI runs where the AI lives: on the dedicated server, or on the host for a listen
    /// server or single player. Clients don't need this patch for it to work.
    /// </remarks>
    [HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.SignalAI))]
    internal static class NoisePatch
    {
        [HarmonyPrefix]
        private static void HandleLoudNoise(ref Entity _entity, string _soundName)
        {
            if (_entity is EntityVehicle vehicle &&
                string.Equals(vehicle.GetVehicle()?.GetHornSoundName(), _soundName, StringComparison.OrdinalIgnoreCase) &&
                FirstRider(vehicle) is EntityPlayer rider)
            {
                _entity = rider;
                if (!AudioPackageSender.FromClient || IsRider(vehicle, AudioPackageSender.EntityId))
                {
                    Alarms.Raise(rider, vehicle, Alarms.HornRadius);
                }
            }
            else if (_entity is EntityPlayer player && _soundName != null &&
                     _soundName.StartsWith(Shout.SoundPrefix, StringComparison.OrdinalIgnoreCase) &&
                     (!AudioPackageSender.FromClient || player.entityId == AudioPackageSender.EntityId))
            {
                Alarms.Raise(player, player, Alarms.ShoutRadius);
            }
        }

        private static bool IsRider(EntityVehicle vehicle, int entityId)
        {
            for (int seat = 0; seat < vehicle.GetAttachMaxCount(); seat++)
            {
                if (vehicle.GetAttached(seat)?.entityId == entityId)
                {
                    return true;
                }
            }

            return false;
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

    /// <summary>
    /// Remembers which client sent the audio package the server is processing, so
    /// <see cref="NoisePatch"/> can tell a client's own sound from one it claims for someone else.
    /// Packages are processed on the main thread, one at a time.
    /// </summary>
    [HarmonyPatch(typeof(Audio.NetPackageAudio), nameof(Audio.NetPackageAudio.ProcessPackage))]
    internal static class AudioPackageSender
    {
        internal static bool FromClient;
        internal static int EntityId = -1;

        [HarmonyPrefix]
        private static void Remember(Audio.NetPackageAudio __instance)
        {
            FromClient = __instance.Sender != null;
            EntityId = __instance.Sender?.entityId ?? -1;
        }

        [HarmonyFinalizer]
        private static void Forget()
        {
            FromClient = false;
            EntityId = -1;
        }
    }
}
