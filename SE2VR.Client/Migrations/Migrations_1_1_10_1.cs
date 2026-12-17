using System.Diagnostics;
using Keen.VRage.Library.Serialization.Migrations;

namespace SE2VR.Client.WorldObjects.Shared.Render
{
    [NameMigration("1.1.10.1", "SE2VR.Client.Components.InventorySlotEffectsComponent", "SE2VR.Client.WorldObjects.Shared.Render.InventorySlotEffectsComponent")]
    public partial class InventorySlotEffectsComponent { }
}

namespace SE2VR.Client
{
    public partial class OpenVROptions
    {
        [RemoveMigration("1.1.10.1")]
        private static bool ShowBoots => throw new UnreachableException();
    }
}
