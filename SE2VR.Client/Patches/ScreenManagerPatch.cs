using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using HarmonyLib;
using Keen.VRage.UI.Screens;

namespace SE2VR.Client.Patches;

/// <summary>
/// Patch to rescale the UI when in gameplay (so that it is somewhat visible ingame)
/// </summary>
[HarmonyPatch(typeof(ScreenManager), "OnMainWindowCreated")]
public static class ScreenManagerPatch
{
    private const string ROOT_PANEL = "RootPanel";
    private const float UI_SCALE = 0.45f;

    private static Window _window = null!;

    [HarmonyPrefix]
    public static void Prefix(Window mainWindow)
    {
        _window = mainWindow;

        GameWindowPatch.OnCursorVisibleChanged += OnCursorVisibleChanged;
        VideoPlayerScreenViewModelPatch.OnVideoPlayingChanged += OnVideoPlayingChanged;
        UpdateResolution();
    }

    public static void UpdateResolution()
    {
        var rootPanel = _window.FindControl<Grid>(ROOT_PANEL)!;
        if (GameWindowPatch.CursorVisible || VideoPlayerScreenViewModelPatch.VideoPlaying)
        {
            rootPanel.RenderTransform = null;
        }
        else
        {
            //TODO #55 remove UI rescaling
            rootPanel.RenderTransform = new ScaleTransform(UI_SCALE, UI_SCALE);
        }
    }

    private static void OnVideoPlayingChanged(bool obj) => RequestUpdateResolution();

    private static void OnCursorVisibleChanged(bool obj) => RequestUpdateResolution();

    private static void RequestUpdateResolution()
    {
        if (Dispatcher.UIThread.CheckAccess())
            UpdateResolution();
        else
            Dispatcher.UIThread.Post(UpdateResolution);
    }
}