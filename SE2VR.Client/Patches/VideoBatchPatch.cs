using System.Reflection;
using HarmonyLib;

namespace SE2VR.Client.Patches;

/// <summary>
/// Patch to draw videos into the render target instead of the main screen
/// TODO remove when this works out of the box
/// </summary>
[HarmonyPatch]
public static class VideoBatchPatch
{
    private static readonly FieldInfo _screenBuffers = AccessTools.Field("Keen.VRage.Render12.Core.CoreSystems:ScreenBuffers");
    private static readonly PropertyInfo _finalLDRTexture = AccessTools.Property(_screenBuffers.FieldType, "FinalLDRTexture");
    private static readonly FieldInfo _renderTarget = AccessTools.Field("Keen.VRage.Render12.UIStage.UITargetSetup:RenderTarget");

    public static MethodBase? TargetMethod() => AccessTools.Method("Keen.VRage.Render12.UIStage.Sprites.VideoBatch:Draw");

    [HarmonyPrefix]
    public static void Prefix(object[] __args, out object? __state)
    {
        object? screenBuffers = _screenBuffers.GetValue(null);
        __state = _finalLDRTexture.GetValue(screenBuffers);
        _finalLDRTexture.SetValue(screenBuffers, _renderTarget.GetValue(__args[1]));
    }

    [HarmonyPostfix]
    public static void Postfix(object? __state) => _finalLDRTexture.SetValue(_screenBuffers.GetValue(null), __state);
}
