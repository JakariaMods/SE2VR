using System.Reflection;
using HarmonyLib;

namespace SE2VR.Client.Wrappers;

/// <summary>
/// MY device context
/// Used to acccess internal type
/// </summary>
public class MyDeviceContext(object? obj)
{
    private static readonly FieldInfo _directQueueField;

    static MyDeviceContext()
    {
        var type = AccessTools.TypeByName("Keen.VRage.Render12.Core.Device.DeviceContext");
        _directQueueField = AccessTools.Field(type, "<DirectQueue>k__BackingField");
    }

    public MyCommandQueue GetDirectQueue() => new(_directQueueField.GetValue(obj));
}
