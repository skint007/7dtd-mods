using System.Linq;
using System.Xml.Linq;
using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// Gives our items the effect groups of the item they extend. Vanilla's "Extends" copies
    /// only properties, and most of a weapon's stats are effects: without this the NPC guns
    /// had no range (every shot missed), the club lost its damage stats, and the special
    /// zombies' hands lost their on-hit buffs. The item's own groups still win where both set
    /// the same stat, the same way entity classes and buffs extend.
    /// </summary>
    [HarmonyPatch(typeof(ItemClassesFromXml), nameof(ItemClassesFromXml.parseItem))]
    internal static class ItemEffects
    {
        private static void Postfix(XElement _node)
        {
            string name = _node.GetAttribute("name");
            if (!name.StartsWith("cg"))
            {
                return;
            }

            string parentName = _node.Elements("property").FirstOrDefault(p => p.GetAttribute("name") == "Extends")?.GetAttribute("value");
            XElement parent = parentName == null ? null : _node.Document?.Descendants("item").FirstOrDefault(e => e.GetAttribute("name") == parentName);
            ItemClass item = ItemClass.GetItemClass(name);
            if (parent == null || item == null)
            {
                return;
            }

            item.Effects = MinEffectController.ParseXml(_node, parent, MinEffectController.SourceParentType.ItemClass, item.Id);
        }
    }
}
