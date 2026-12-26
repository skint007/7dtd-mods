using System;

namespace PoiGps
{
    /// <summary>
    /// Decides, while a way shows, when to work out a new one and when the player is there. A new way only
    /// makes sense from a new place, so standing still never asks again.
    /// </summary>
    internal sealed class Follower
    {
        internal enum Next
        {
            Keep,
            Replan,
            Arrived,
        }

        // Further from the line than this for this long means the player went another way.
        private const float Strayed = 3.5f, StrayedSeconds = 0.7f;
        // How far to walk before more of a long way, or a way from off the line, is worked out again.
        private const float WalkedOn = 6f, WalkedOff = 2f;
        // This close to the end of the line is there.
        private const float AtEnd = 1.5f;

        private float x, y, z, strayedSince = -1f;
        private bool whole, told;

        /// <summary>A way was asked for from here.</summary>
        internal void Asked(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            strayedSince = -1f;
        }

        /// <summary>A way came back. Whole when it goes all the way to the loot room.</summary>
        internal void Shown(bool whole)
        {
            this.whole = whole;
            told = false;
            strayedSince = -1f;
        }

        /// <param name="left">How much of the line is ahead.</param>
        /// <param name="apart">How far the player is from the line.</param>
        /// <param name="wanted">How much should be ahead for the way to show in full.</param>
        /// <param name="blocked">Whether something ahead still has to be broken or used.</param>
        internal Next Step(float time, float x, float y, float z, float left, float apart, float wanted, bool blocked)
        {
            if (whole && !told && !blocked && left <= AtEnd && apart <= AtEnd)
            {
                told = true;
                return Next.Arrived;
            }

            float dx = x - this.x, dy = y - this.y, dz = z - this.z;
            float walked = (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            if (apart <= Strayed)
            {
                strayedSince = -1f;
                return !whole && left < wanted && walked >= WalkedOn ? Next.Replan : Next.Keep;
            }

            if (strayedSince < 0f)
            {
                strayedSince = time;
            }

            return time - strayedSince > StrayedSeconds && walked >= WalkedOff ? Next.Replan : Next.Keep;
        }
    }
}
