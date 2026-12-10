using Keen.VRage.Library.Serialization;

namespace SE2VR.Simulation.WorldObjects.Characters;

/// <summary>
/// How curled each finger of a hand is, from 0 (straight) to 1 (fully curled)
/// </summary>
[Serialize]
public partial struct VRFingerCurls
{
    public bool Tracked;

    public float Thumb;
    public float Index;
    public float Middle;
    public float Ring;
    public float Pinky;
}
