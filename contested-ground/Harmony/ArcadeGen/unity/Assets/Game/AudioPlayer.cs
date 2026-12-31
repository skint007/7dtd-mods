using UnityEngine;

// Stand-in for the game's class of this name (see UpdateLight.cs). In the game it plays a sound from
// sounds.xml at the block for as long as the block's model is loaded, and stops it when the model goes.
public class AudioPlayer : MonoBehaviour
{
    public string soundName;
    public float duration = -1f;
    public bool playOnDemand;
    public float startDelay;
}
