namespace ContestedGround
{
    /// <summary>
    /// Loads POI prefabs through the world's own prefab cache. Every <see cref="Prefab.Load(string, bool, bool, bool, bool)"/>
    /// reads into the same static buffers, and the thread that makes chunks loads prefabs too, so a load of our own
    /// alongside one of its can fail or come out with the wrong blocks. The cache holds a lock around each load.
    /// </summary>
    internal static class SharedPrefab
    {
        /// <summary>
        /// The prefab turned the way world generation turns it, or null if there's none by that name or it can't be
        /// read. The world shares it: read it, don't change it. Needs a world.
        /// </summary>
        internal static Prefab Get(string name, int rotation, bool allowMissingBlocks = false)
        {
            // Looked up first because the game logs an error for a name it can't find.
            return PathAbstractions.PrefabsSearchPaths.GetLocation(name).Type == PathAbstractions.EAbstractedLocationType.None
                ? null
                : GameManager.Instance.World.m_PrefabCache.GetPrefabRotated(name, rotation, _allowMissingBlocks: allowMissingBlocks);
        }
    }
}
