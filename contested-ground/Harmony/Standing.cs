using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Player standing with each faction and faction membership, kept in player cvars. Only the
    /// server changes them. A cvar set on the server goes to every client and saves with the
    /// player, so clients can read standing straight from the player entity.
    /// </summary>
    internal static class Standing
    {
        internal static int Get(EntityPlayer player, Faction faction)
        {
            return player.Buffs.HasCustomVar(faction.StandingCVar)
                ? Mathf.RoundToInt(player.Buffs.GetCustomVar(faction.StandingCVar))
                : faction.StartingStanding;
        }

        internal static Rank RankWith(EntityPlayer player, Faction faction) => Factions.RankOf(Get(player, faction));

        /// <summary>The faction the player joined, or null.</summary>
        internal static Faction MemberOf(EntityPlayer player) => Factions.ByIndex(Mathf.RoundToInt(player.Buffs.GetCustomVar(Factions.MemberCVar)));

        /// <summary>
        /// Whether the faction's NPCs shoot the player on sight: when Hostile, or when a member of
        /// one of its rivals and below Friendly. Friendly or better wins over rival membership.
        /// </summary>
        internal static bool ShotOnSight(EntityPlayer player, Faction faction)
        {
            Rank rank = RankWith(player, faction);
            return rank == Rank.Hostile || (rank < Rank.Friendly && faction.IsRivalOf(MemberOf(player)));
        }

        /// <summary>
        /// Changes standing with a faction, and by a share of the same amount with its allies
        /// (same direction) and rivals (opposite direction). Tells the player what changed.
        /// Server only.
        /// </summary>
        internal static void Change(EntityPlayer player, Faction faction, int delta, string reason)
        {
            if (player == null || faction == null || delta == 0 || !IsServer)
            {
                return;
            }

            StringBuilder message = new StringBuilder(reason);
            Apply(player, faction, delta, message);
            foreach (Faction other in Factions.All)
            {
                if (faction.IsAllyOf(other))
                {
                    Apply(player, other, Mathf.RoundToInt(delta * Factions.AllyShare), message);
                }
                else if (faction.IsRivalOf(other))
                {
                    Apply(player, other, -Mathf.RoundToInt(delta * Factions.RivalShare), message);
                }
            }

            Notify(player, message.ToString());
            CheckMembership(player);
        }

        /// <summary>Sets standing with one faction exactly, without spreading it. Server only.</summary>
        internal static void Set(EntityPlayer player, Faction faction, int value)
        {
            Store(player, faction, Mathf.Clamp(value, Factions.MinStanding, Factions.MaxStanding));
            CheckMembership(player);
        }

        /// <summary>Joins a faction. Returns why not when the player can't. Server only.</summary>
        internal static string Join(EntityPlayer player, Faction faction)
        {
            Faction current = MemberOf(player);
            if (current == faction)
            {
                return $"You're already with {faction.Name}.";
            }

            if (current != null)
            {
                return $"Leave {current.Name} first.";
            }

            int standing = Get(player, faction);
            if (standing < Factions.JoinStanding)
            {
                return $"{faction.Name} needs standing {Factions.JoinStanding} to let you join. You have {standing}.";
            }

            player.Buffs.SetCustomVar(Factions.MemberCVar, faction.Index);
            Change(player, faction, 5, $"You joined {faction.Name}.");
            return null;
        }

        /// <summary>Leaves the player's faction, which costs standing with it. Server only.</summary>
        internal static string Leave(EntityPlayer player)
        {
            Faction current = MemberOf(player);
            if (current == null)
            {
                return "You're not in a faction.";
            }

            player.Buffs.SetCustomVar(Factions.MemberCVar, 0);
            Change(player, current, -20, $"You left {current.Name}.");
            return null;
        }

        // A member whose standing drops to Unfriendly is thrown out.
        private static void CheckMembership(EntityPlayer player)
        {
            Faction current = MemberOf(player);
            if (current != null && RankWith(player, current) <= Rank.Unfriendly)
            {
                player.Buffs.SetCustomVar(Factions.MemberCVar, 0);
                Notify(player, $"{current.Name} has thrown you out.");
            }
        }

        private static void Apply(EntityPlayer player, Faction faction, int delta, StringBuilder message)
        {
            if (delta == 0)
            {
                return;
            }

            int before = Get(player, faction);
            int after = Mathf.Clamp(before + delta, Factions.MinStanding, Factions.MaxStanding);
            if (after == before)
            {
                return;
            }

            Store(player, faction, after);
            Rank rank = Factions.RankOf(after);
            string rankNote = rank != Factions.RankOf(before) ? $", now {rank}" : "";
            message.Append($" [{faction.Color}]{faction.Name} {(after > before ? "+" : "")}{after - before}{rankNote}[-]");
        }

        // Vanilla leaves cvars that are exactly 0 out of the player save, which would bring a
        // standing of 0 back as the faction's starting standing. A hair above 0 still reads as 0.
        private static void Store(EntityPlayer player, Faction faction, int value)
        {
            player.Buffs.SetCustomVar(faction.StandingCVar, value == 0 ? 0.01f : value);
        }

        /// <summary>Shows a short message on one player's screen.</summary>
        internal static void Notify(EntityPlayer player, string text)
        {
            GameManager.ShowTooltipMP(player, text);
        }

        /// <summary>Sends a chat line to every player, for base captures and falls.</summary>
        internal static void Announce(string text)
        {
            GameManager.Instance.ChatMessageServer(null, EChatType.Global, -1, $"[ffcc66][Contested Ground][-] {text}", null, EMessageSender.Server);
        }

        internal static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer;
    }
}
