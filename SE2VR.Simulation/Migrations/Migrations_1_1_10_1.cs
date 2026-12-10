using Keen.VRage.Library.Serialization.Migrations;

namespace SE2VR.Simulation.WorldObjects.Characters
{
    [NameMigration("1.1.10.1", "SE2VR.Simulation.Configurations.PhysicsHandsConfiguration", "SE2VR.Simulation.WorldObjects.Characters.PhysicsHandsConfiguration")]
    public partial class PhysicsHandsConfiguration { }

    [NameMigration("1.1.10.1", "SE2VR.Simulation.Configurations.PhysicsHandsConfigurationObjectBuilder", "SE2VR.Simulation.WorldObjects.Characters.PhysicsHandsConfigurationObjectBuilder")]
    public partial class PhysicsHandsConfigurationObjectBuilder { }
}

namespace SE2VR.Simulation.WorldObjects.Shared
{
    [NameMigration("1.1.10.1", "SE2VR.Simulation.Components.InventorySlotsInsertServerDefinition", "SE2VR.Simulation.WorldObjects.Shared.InventorySlotsInsertServerDefinition")]
    public partial class InventorySlotsInsertServerDefinition { }

    [NameMigration("1.1.10.1", "SE2VR.Simulation.Components.InventorySlotsInsertServerDefinitionObjectBuilder", "SE2VR.Simulation.WorldObjects.Shared.InventorySlotsInsertServerDefinitionObjectBuilder")]
    public partial class InventorySlotsInsertServerDefinitionObjectBuilder { }

    [NameMigration("1.1.10.1", "SE2VR.Simulation.Components.InventorySlotsInsertServerComponent", "SE2VR.Simulation.WorldObjects.Shared.InventorySlotsInsertServerComponent")]
    public partial class InventorySlotsInsertServerComponent { }
}
