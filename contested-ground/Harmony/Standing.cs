using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Player standing with each faction and faction membership. The server keeps them in
    /// <see cref="PlayerStore"/> and only the server changes them; it copies them to player cvars,
    /// which clients read for the UI.
    /// </summary>
    internal static class Standing
    {
        internal static int Get(EntityPlayer player, Faction faction) => PlayerFacts.Standing(faction).Of(player);

        internal static Rank RankWith(EntityPlayer player, Faction faction) => Factions.RankOf(Get(player, faction));

        /// <summary>The faction the player joined, or null.</summary>
        internal static Faction MemberOf(EntityPlayer player) => PlayerFacts.Member.Of(player);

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
        internal static void Change(EntityPlayer player, Faction faction, int delta, string reason) => Change(player, faction, delta, reason, false);

        /// <summary>
        /// The player killed one of a faction's NPCs: it costs standing with it and its allies as any
        /// change does, but its rivals only give a little for each kill, up to a cap a game day
        /// (<see cref="PlayerRecord.KillGain"/>). Otherwise one raid would win a faction over. Server only.
        /// </summary>
        internal static void Killed(EntityPlayer player, Faction faction, int penalty) =>
            Change(player, faction, -penalty, $"You killed a {faction.Name} fighter.", true);

        private static void Change(EntityPlayer player, Faction faction, int delta, string reason, bool kill)
        {
            if (player == null || faction == null || delta == 0 || !PlayerStore.Active)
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
                    int gain = kill ? PlayerStore.Of(player).KillGain(other.Id, GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime)) : -Mathf.RoundToInt(delta * Factions.RivalShare);
                    Apply(player, other, gain, message);
                }
            }

            PlayerStore.Changed(player);
            Notify(player, message.ToString());
            CheckMembership(player);
        }

        /// <summary>Sets standing with one faction exactly, without spreading it. Server only.</summary>
        internal static void Set(EntityPlayer player, Faction faction, int value)
        {
            if (PlayerStore.Active)
            {
                Store(player, faction, Mathf.Clamp(value, Factions.MinStanding, Factions.MaxStanding));
                PlayerStore.Changed(player);
                CheckMembership(player);
            }
        }

        /// <summary>
        /// Sets the player's faction, or none, without any standing change. A player faction left
        /// with nobody in it disbands. Server only.
        /// </summary>
        internal static void SetMember(EntityPlayer player, Faction faction)
        {
            if (PlayerStore.Active)
            {
                PlayerRecord record = PlayerStore.Of(player);
                Faction before = record.Member;
                record.Member = faction;
                PlayerStore.Changed(player);
                if (before != faction)
                {
                    PlayerFactions.DisbandIfEmpty(before);
                }
            }
        }

        /// <summary>Joins a faction. Returns why not when the player can't. Server only.</summary>
        internal static string Join(EntityPlayer player, Faction faction)
        {
            if (!PlayerStore.Active)
            {
                return "Factions aren't ready yet.";
            }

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

            SetMember(player, faction);
            Change(player, faction, 5, $"You joined {faction.Name}.");
            return null;
        }

        /// <summary>
        /// Leaves the player's faction, which costs standing with it unless it has no bases left.
        /// Server only.
        /// </summary>
        internal static string Leave(EntityPlayer player)
        {
            Faction current = MemberOf(player);
            if (current == null)
            {
                return "You're not in a faction.";
            }

            string name = current.Name;
            SetMember(player, null);
            if (!current.Active)
            {
                return $"You were the last member of {name}, so it has disbanded.";
            }

            // A faction with no bases left has nothing to hold it against anyone.
            if (FactionServer.IsBroken(current))
            {
                return $"You left {current.Name}. They have no bases left, so it costs you no standing.";
            }

            Change(player, current, -20, $"You left {current.Name}.");
            return null;
        }

        // A member whose standing drops to Unfriendly is thrown out.
        private static void CheckMembership(EntityPlayer player)
        {
            Faction current = MemberOf(player);
            if (current != null && RankWith(player, current) <= Rank.Unfriendly)
            {
                string name = current.Name;
                SetMember(player, null);
                Notify(player, $"{name} has thrown you out.");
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

        // The caller pushes the change once it's made all of them.
        private static void Store(EntityPlayer player, Faction faction, int value)
        {
            PlayerStore.Of(player).Standing[faction.Id] = value;
        }

        /// <summary>Shows a short message on one player's screen.</summary>
        internal static void Notify(EntityPlayer player, string text)
        {
            GameManager.ShowTooltipMP(player, text);
        }

        /// <summary>Sends a chat line to one player, for news that needs more words than a tooltip.</summary>
        internal static void Tell(EntityPlayer player, string text)
        {
            GameManager.Instance.ChatMessageServer(null, EChatType.Whisper, -1, $"[ffcc66][Contested Ground][-] {text}", new List<int> { player.entityId }, EMessageSender.Server);
        }

        /// <summary>Sends a chat line to every player, for base captures and falls.</summary>
        internal static void Announce(string text)
        {
            GameManager.Instance.ChatMessageServer(null, EChatType.Global, -1, $"[ffcc66][Contested Ground][-] {text}", null, EMessageSender.Server);
        }
    }
}
