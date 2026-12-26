using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PoiGps
{
    /// <summary>
    /// Finds the main stash of a POI from its prefab file, as cells of the prefab.
    /// Vanilla tier 1 to 3 POIs have one hero chest. Tier 4 and 5 ones have piles of loot all over, but
    /// also the spot where an infested quest puts its cache, which is in the loot room. Without either, the
    /// biggest pile of stash containers counts, if there is one that stands out.
    /// </summary>
    internal static class GoalFinder
    {
        private static readonly Regex Hero = new Regex("^cntLootChestHero");
        private static readonly Regex Cache = new Regex("^cntQuestInfested");
        private static readonly Regex Stash = new Regex(
            "^cnt(HardenedChest|LootChest|WeaponsBag|AmmoPile|Munitions|MedicLootPile|MedicalPile|FoodPile|WoodenChestMilitary|FootLocker|GunSafe)", RegexOptions.IgnoreCase);

        internal static List<int[]> Find(PrefabFile prefab)
        {
            var kinds = new Dictionary<int, int>();
            foreach (KeyValuePair<int, string> name in prefab.Names)
            {
                int kind = Hero.IsMatch(name.Value) ? 3 : Cache.IsMatch(name.Value) ? 2 : Stash.IsMatch(name.Value) ? 1 : 0;
                if (kind > 0)
                {
                    kinds[name.Key] = kind;
                }
            }

            var heroes = new List<int[]>();
            var caches = new List<int[]>();
            var piles = new List<int[]>();
            for (int i = 0; i < prefab.Blocks.Length && kinds.Count > 0; i++)
            {
                uint raw = prefab.Blocks[i];
                if (raw != 0 && !PrefabFile.IsChild(raw) && kinds.TryGetValue((int)(raw & 0xFFFF), out int kind))
                {
                    int[] cell = { i % prefab.SizeX, i / prefab.SizeX % prefab.SizeY, i / (prefab.SizeX * prefab.SizeY) };
                    (kind == 3 ? heroes : kind == 2 ? caches : piles).Add(cell);
                }
            }

            if (heroes.Count > 0)
            {
                return heroes;
            }

            if (caches.Count > 0)
            {
                // The cache's own spot may be on a table or behind a counter: the piles beside it do too.
                var near = new List<int[]>(caches);
                foreach (int[] pile in piles)
                {
                    if (caches.Exists(c => Apart(c, pile) <= 4))
                    {
                        near.Add(pile);
                    }
                }

                return near;
            }

            return Biggest(prefab, piles);
        }

        private static int Apart(int[] a, int[] b) => Math.Max(Math.Max(Math.Abs(a[0] - b[0]), Math.Abs(a[2] - b[2])), 2 * Math.Abs(a[1] - b[1]));

        private static List<int[]> Biggest(PrefabFile prefab, List<int[]> piles)
        {
            var left = new List<int[]>(piles);
            List<int[]> best = null;
            int bestCount = 0, second = 0;
            while (left.Count > 0)
            {
                var group = new List<int[]> { left[left.Count - 1] };
                left.RemoveAt(left.Count - 1);
                for (int i = 0; i < group.Count; i++)
                {
                    for (int j = left.Count - 1; j >= 0; j--)
                    {
                        if (Apart(group[i], left[j]) <= 4)
                        {
                            group.Add(left[j]);
                            left.RemoveAt(j);
                        }
                    }
                }

                // The game marks the volumes round a stash, but others too, so that only tips the scale.
                int count = (2 * group.Count) + (prefab.Volumes.Exists(v => v.Loot && group.Exists(c => v.Contains(c[0], c[1], c[2]))) ? 1 : 0);
                if (count > bestCount)
                {
                    second = bestCount;
                    bestCount = count;
                    best = group;
                }
                else if (count > second)
                {
                    second = count;
                }
            }

            return bestCount >= 4 && bestCount > second ? best : new List<int[]>();
        }
    }
}
