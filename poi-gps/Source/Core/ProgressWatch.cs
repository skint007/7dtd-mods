namespace PoiGps
{
    /// <summary>
    /// How long to keep an eye on where the player is along a route: from a press of the key until they leave the
    /// building or haven't pressed it for some minutes.
    /// </summary>
    internal sealed class ProgressWatch
    {
        private const float Minutes = 5f, Left = 12f;

        private float until = float.MinValue;

        internal bool On { get; private set; }

        internal void Pressed(float time)
        {
            On = true;
            until = time + (Minutes * 60f);
        }

        internal void Stop() => On = false;

        /// <param name="outside">How far the player is outside the building, in blocks.</param>
        internal bool StillOn(float time, float outside)
        {
            On &= time < until && outside <= Left;
            return On;
        }
    }
}
