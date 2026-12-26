namespace PoiGps
{
    /// <summary>
    /// Where a placed POI stands: turns cells of the prefab file into world cells and back.
    /// The game's own PrefabInstance.GetWorldPositionOfPoiOffset takes the wrong side's length at a quarter
    /// turn, which only shows on POIs that aren't square, so this follows the code that places the blocks.
    /// </summary>
    internal readonly struct PoiFrame
    {
        internal readonly int X, Y, Z, SizeX, SizeY, SizeZ, Rotation;

        /// <param name="sizeX">The size as it stands in the world, after rotation.</param>
        internal PoiFrame(int x, int y, int z, int sizeX, int sizeY, int sizeZ, int rotation)
        {
            X = x;
            Y = y;
            Z = z;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Rotation = rotation & 3;
        }

        internal void ToWorld(int x, int y, int z, out int wx, out int wy, out int wz)
        {
            wy = Y + y;
            switch (Rotation)
            {
                case 1:
                    wx = X + SizeX - 1 - z;
                    wz = Z + x;
                    break;
                case 2:
                    wx = X + SizeX - 1 - x;
                    wz = Z + SizeZ - 1 - z;
                    break;
                case 3:
                    wx = X + z;
                    wz = Z + SizeZ - 1 - x;
                    break;
                default:
                    wx = X + x;
                    wz = Z + z;
                    break;
            }
        }

        internal void ToLocal(int wx, int wy, int wz, out int x, out int y, out int z)
        {
            y = wy - Y;
            wx -= X;
            wz -= Z;
            switch (Rotation)
            {
                case 1:
                    x = wz;
                    z = SizeX - 1 - wx;
                    break;
                case 2:
                    x = SizeX - 1 - wx;
                    z = SizeZ - 1 - wz;
                    break;
                case 3:
                    x = SizeZ - 1 - wz;
                    z = wx;
                    break;
                default:
                    x = wx;
                    z = wz;
                    break;
            }
        }
    }
}
