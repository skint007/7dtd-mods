using HarmonyLib;

namespace CommonSense
{
    /// <summary>
    /// Limits which animals zombies hunt. Config/entityclasses.xml adds deer, pigs, and predators
    /// as zombie targets, but the XML can only pick targets by C# class, and zombie dogs, dire
    /// wolves, and zombie bears share <see cref="EntityEnemyAnimal"/> with living predators. These
    /// rules apply only to <see cref="EAISetNearestEntityAsTarget"/>, the task that picks a new
    /// target, so a zombie an animal attacks can still fight back:
    /// <list type="bullet">
    /// <item>Zombies don't hunt anything tagged <c>zombie</c>.</item>
    /// <item>Blood moon zombies ignore all animals, including vanilla's rabbits and chickens, and
    /// stay on the players.</item>
    /// </list>
    /// </summary>
    [HarmonyPatch(typeof(EAITarget), nameof(EAITarget.check))]
    internal static class HuntingRulesPatch
    {
        private static readonly FastTags<TagGroup.Global> ZombieTag = FastTags<TagGroup.Global>.Parse("zombie");

        [HarmonyPostfix]
        private static void SkipUnwantedPrey(EAITarget __instance, EntityAlive _e, ref bool __result)
        {
            if (!__result || !(__instance is EAISetNearestEntityAsTarget) || !(__instance.theEntity is EntityZombie zombie))
            {
                return;
            }

            if (_e.HasAnyTags(ZombieTag) || (zombie.IsBloodMoon && (_e is EntityAnimal || _e is EntityEnemyAnimal)))
            {
                __result = false;
            }
        }
    }
}
