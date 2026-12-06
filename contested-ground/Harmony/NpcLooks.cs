using System.Collections.Generic;

namespace ContestedGround
{
    /// <summary>What an NPC looks like: a body and the armor set it wears.</summary>
    internal struct NpcLook
    {
        // Name of a vanilla archetype (Config/archetypes.xml), used for face, skin and hair.
        internal string Body;
        internal bool IsMale;
        // Armor set name, as in the items armor[Set]Helmet/Outfit/Gloves/Boots.
        internal string Set;
        internal bool Helmet;
        internal int Quality;
    }

    /// <summary>
    /// Faction looks for NPCs. Each faction wears its own armor sets, so you can tell sides apart
    /// at a glance, and each NPC gets one of the vanilla character presets for a face. The pick
    /// comes from the entity id, so the server and every client dress an NPC the same way.
    /// </summary>
    internal static class NpcLooks
    {
        private static readonly string[] Men =
        {
            "Clark", "Ricky Bobby", "Hank", "Jesse", "Ray", "Curtis", "Manny", "Yuma",
            "Lenny", "James", "Denzel", "Reggie", "Daniel", "Ren", "Chong", "Hiro",
        };

        private static readonly string[] Women =
        {
            "Anne", "Megan", "Jane", "Betty", "Lexi", "Allie", "Christa", "Gayle",
            "Rachonne", "Nia", "Tracy", "Olivia", "Dora", "Jade", "Evelyn", "Kiri",
        };

        // Armor sets per faction id. Prisoners wear rags whatever their faction.
        private static readonly Dictionary<string, string[]> Sets = new Dictionary<string, string[]>
        {
            ["whiteriver"] = new[] { "Commando", "Ranger", "Assassin" },
            ["duke"] = new[] { "Enforcer", "Biker" },
            ["traders"] = new[] { "Farmer", "Lumberjack", "Nerd" },
            ["bandits"] = new[] { "Raider", "Scavenger", "Nomad", "Rogue" },
            [Npcs.NeutralId] = new[] { "Preacher", "Miner", "Athletic" },
        };

        private const string CaptiveSet = "Primitive";
        private static readonly string[] Pieces = { "Helmet", "Outfit", "Gloves", "Boots" };

        internal static NpcLook For(int entityId, Faction faction, NpcRole role)
        {
            System.Random rng = new System.Random(entityId);
            bool male = rng.NextDouble() < 0.6;
            string[] bodies = male ? Men : Women;
            string[] sets = Sets[faction?.Id ?? Npcs.NeutralId];
            return new NpcLook
            {
                Body = bodies[rng.Next(bodies.Length)],
                IsMale = male,
                Set = role == NpcRole.Captive ? CaptiveSet : sets[rng.Next(sets.Length)],
                Helmet = role == NpcRole.Officer || (role != NpcRole.Captive && rng.NextDouble() < 0.5),
                Quality = role == NpcRole.Officer ? 4 : 1 + rng.Next(3),
            };
        }

        /// <summary>The archetype the body is built from. Falls back to the plain base body.</summary>
        internal static Archetype Body(NpcLook look)
        {
            Archetype preset = look.Body != null ? Archetype.GetArchetype(look.Body) : null;
            if (preset != null)
            {
                return preset.Clone();
            }

            return new Archetype(look.IsMale ? "BaseMale" : "BaseFemale", look.IsMale, true) { Race = "White", Variant = 1 };
        }

        /// <summary>Puts the look's armor on the NPC. Runs before the model is built.</summary>
        internal static void Dress(EntityAlive npc, NpcLook look)
        {
            foreach (string piece in Pieces)
            {
                if (piece == "Helmet" && !look.Helmet)
                {
                    continue;
                }

                ItemClass item = ItemClass.GetItemClass("armor" + look.Set + piece, true);
                if (item is ItemClassArmor armor)
                {
                    npc.equipment.SetSlotItem((int)armor.EquipSlot, new ItemValue(item.Id, look.Quality, look.Quality));
                }
            }
        }
    }
}
