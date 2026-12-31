namespace FirstPersonBody
{
    /// <summary>Values tuned by eye. The fpbody console command changes them while the game runs.</summary>
    internal static class BodyTuning
    {
        // How far the neck sits behind the camera, in meters. Less than this and chest armor hides
        // the legs; more and the body looks detached from the view.
        internal static float Back = 0.3f;

        // How much of vanilla's spine bend toward the look direction to keep. All of it pushes the
        // chest into the camera when looking down.
        internal static float LookBend = 0f;

        // How fast the body catches up with the camera when a pose moves the neck, per second.
        internal static float Follow = 10f;

        // A vertex is hidden when the arm and neck bones hold more than this share of it.
        internal static float CutWeight = 0.5f;
    }
}
