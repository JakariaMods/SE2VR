using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Units;

namespace SE2VR.Simulation.WorldObjects.Characters;

/// <summary>
/// Configuration for characters of VR players
/// </summary>
public partial class VRCharacterConfiguration : Configuration
{
    /// <summary>
    /// Physics definition to use when a character is possessed by a VR player
    /// </summary>
    public CharacterPhysicsEntityComponentDefinition Physics { get; private set; } = null!;

    /// <summary>
    /// Position of the body relative to the head to allow the player to reach over obstacles
    /// </summary>
    public Vector3 BodyOffset { get; private set; } = new(0, 0, 0.25f);

    /// <summary>
    /// Maximum yaw the head can turn before the body turns with it
    /// </summary>
    [Angle]
    public float MaxBodyDeviation { get; private set; } = MathHelper.ToRadians(30);
}
