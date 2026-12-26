namespace ContestedGround
{
    /// <summary>
    /// Loads POI prefabs without getting in the way of the game's own loads. Every Prefab.Load reads into the same
    /// static buffers, and the thread that makes chunks loads prefabs too, so two at once can fail or come out with
    /// the wrong blocks. The game does all its loading under its prefab cache's lock, so this takes that lock as well.
    /// </summary>
    internal static class PrefabLoader
    {
        /// <summary>
        /// A copy of the prefab of its own, turned the way world generation turns it, or null if there's none by that
        /// name or it can't be read. Needs a world.
        /// </summary>
        internal static Prefab Load(string name, int rotation, bool allowMissingBlocks = false)
        {
            PathAbstractions.AbstractedLocation location = PathAbstractions.PrefabsSearchPaths.GetLocation(name);
            if (location.Type == PathAbstractions.EAbstractedLocationType.None)
            {
                return null;
            }

            lock (GameManager.Instance.World.m_PrefabCache.prefabCache)
            {
                Prefab prefab = new Prefab();
                if (!prefab.Load(location, _allowMissingBlocks: allowMissingBlocks))
                {
                    return null;
                }

                prefab.RotateY(true, rotation & 3);
                return prefab;
            }
        }
    }
}
