using HarmonyLib;
using Keen.Game2.Client.UI.VideoPlayer;
using Keen.VRage.Library.Extensions;

namespace SE2VR.Client.Patches;

/// <summary>
/// Patch that exposes events when the video player is playing something
/// </summary>
[HarmonyPatch(typeof(VideoPlayerScreenViewModel))]
public static class VideoPlayerScreenViewModelPatch
{
    public static bool VideoPlaying;
    public static event Action<bool>? OnVideoPlayingChanged;

    [HarmonyPostfix]
    [HarmonyPatch("DisableRendering")]
    public static void DisableRenderingPostfix() => SetVideoPlaying(true);

    [HarmonyPostfix]
    [HarmonyPatch("EnableRendering")]
    public static void EnableRenderingPostfix() => SetVideoPlaying(false);

    private static void SetVideoPlaying(bool value)
    {
        if (value == VideoPlaying)
            return;

        VideoPlaying = value;
        OnVideoPlayingChanged.InvokeIfNotNull(value);
    }
}
