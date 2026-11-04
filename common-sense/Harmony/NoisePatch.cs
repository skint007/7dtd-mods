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
    /// Horns and shouts also raise an <see cref="Alarms"/> alarm, which reaches further. Clients
    /// can make the server play sounds in several ways, with any entity and position they like,
    /// so an alarm only goes off while <see cref="TrustedSound"/> vouches for the sound. The
    /// alarm is centred on the vehicle or player, never on a position from the network.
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
                if (TrustedSound.EntityId == vehicle.entityId)
                {
                    Alarms.Raise(rider, vehicle, Alarms.HornRadius);
                }
            }
            else if (_entity is EntityPlayer player && _soundName != null &&
                     _soundName.StartsWith(Shout.SoundPrefix, StringComparison.OrdinalIgnoreCase) &&
                     TrustedSound.EntityId == player.entityId)
            {
                Alarms.Raise(player, player, Alarms.ShoutRadius);
            }
        }

        internal static bool IsRider(EntityVehicle vehicle, int entityId)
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
    /// The entity whose horn or shout is being played by a path the mod trusts, or -1. Only these
    /// set it, each for the length of the call that plays the sound, all on the main thread:
    /// <list type="bullet">
    /// <item>The shout key, for the local player (<see cref="Shout"/>).</item>
    /// <item>Vanilla's <see cref="EntityVehicle.UseHorn"/>, for the honked vehicle.</item>
    /// <item>A client's audio package, for that client's own player or a vehicle it rides.</item>
    /// </list>
    /// Anything else that plays these sounds, such as a particle effect a client asked for, raises
    /// no alarm.
    /// </summary>
    internal static class TrustedSound
    {
        internal static int EntityId = -1;
    }

    [HarmonyPatch(typeof(EntityVehicle), nameof(EntityVehicle.UseHorn))]
    internal static class TrustHornPatch
    {
        [HarmonyPrefix]
        private static void Trust(EntityVehicle __instance)
        {
            TrustedSound.EntityId = __instance.entityId;
        }

        [HarmonyFinalizer]
        private static void Forget()
        {
            TrustedSound.EntityId = -1;
        }
    }

    [HarmonyPatch(typeof(Audio.NetPackageAudio), nameof(Audio.NetPackageAudio.ProcessPackage))]
    internal static class TrustAudioPackagePatch
    {
        [HarmonyPrefix]
        private static void Trust(Audio.NetPackageAudio __instance, World _world)
        {
            int senderId = __instance.Sender?.entityId ?? -1;
            if (senderId < 0 || _world == null || !_world.Entities.dict.TryGetValue(__instance.entityId, out Entity entity))
            {
                return;
            }

            if (entity.entityId == senderId || (entity is EntityVehicle vehicle && NoisePatch.IsRider(vehicle, senderId)))
            {
                TrustedSound.EntityId = entity.entityId;
            }
        }

        [HarmonyFinalizer]
        private static void Forget()
        {
            TrustedSound.EntityId = -1;
        }
    }
}
