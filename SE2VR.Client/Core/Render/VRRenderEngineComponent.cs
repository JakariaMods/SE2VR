using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.VRage.Core;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Options;
using OpenVRAPI;
using SE2VR.Client.Patches;
using SE2VR.Client.Wrappers;
using SE2VR.Simulation;
using Valve.VR;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace SE2VR.Client.Core.Render;

/// <summary>
/// Manage the rendering of the HMD
/// </summary>
public partial class VRRenderEngineComponent : EngineComponent, ISessionConfigurator
{
    public CameraComponent? Camera;
    public Entity? Body;

    /// <summary>
    /// Offset transform of the camera relative to <see cref="Body"/>
    /// </summary>
    public RelativeTransform CameraOffset = RelativeTransform.Identity;

    [Service]
    private readonly IOptions _options;

    [Component]
    private readonly VRUIEngineComponent _ui;

    [Component]
    private readonly OpenVREngineComponent _vr;

    private OpenVROptions _vrOptions;
    private VRTextureBounds_t _imageBounds = new() { uMax = 1, vMax = 1 };
    private bool _originalFullScreen;
    private Vector2I _originalWindowedResolution;
    private Vector2I _originalFullscreenResolution;

    //All render thread
    private readonly TrackedDevicePose_t[] _renderPoses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
    private MatrixD _head = MatrixD.Identity;
    private readonly VREyeContext _eyeContext = new();
    private readonly VREyeUpscaler _fsr = new();
    private readonly VREyeUpscaler _dlss = new();
    private MyRenderView _centerView = null!;
    private MyRenderView _centerPreviousView = null!;
    private readonly Dictionary<EVREye, MyTexture> _eyeTextures = new();
    private readonly Dictionary<EVREye, MyRenderView> _eyeViews = new();
    private bool _eyeTexturesReady;
    private bool _compositorRendering = true;

    [Init]
    protected new void Init()
    {
        base.Init();

        if (!OpenVR.IsHmdPresent())
            return;

        Logging.Info($"Initializing {nameof(VRRenderEngineComponent)}");

        OpenVR.Compositor.SetExplicitTimingMode(EVRCompositorTimingMode.Explicit_ApplicationPerformsPostPresentHandoff);

        CommitFramePatch.PreCommit += OverrideCamera; //Main thread

        SceneDrawSystemPatch.PreDraw += PreSceneDraw; //Render thread
        SceneDrawSystemPatch.PostDraw += PostSceneDraw; //Render thread
        Render12EngineComponentPatch.PreDraw += PreDraw; //Render thread
        Render12EngineComponentPatch.PostDraw += PostDraw; //Render thread
        TemporalResourcePatch.Created += _eyeContext.Register; //Render thread
        TemporalResourcePatch.Disposed += _eyeContext.Unregister; //Render thread
        DrawContextsResetPatch.Reset += _eyeContext.ResetContexts; //Render thread
        
        VideoPlayerScreenViewModelPatch.OnVideoPlayingChanged += OnVideoPlayingChanged;

        uint width = 0, height = 0;
        OpenVR.System.GetRecommendedRenderTargetSize(ref width, ref height);

        _vrOptions = _options.GetOrCreatePart<OpenVROptions>();

        if (!_vrOptions.CameraMode)
        {
            var renderOptions = _options.GetOrCreatePart<RenderDisplayOptionsPart>();

            _originalFullScreen = renderOptions.FullScreen;
            _originalWindowedResolution = renderOptions.WindowedResolution;
            _originalFullscreenResolution = renderOptions.FullscreenResolution;

            renderOptions.FullScreen = true;

            Logging.Info($"Resizing from {renderOptions.Resolution} to {new Vector2I((int)width, (int)height)}");
            renderOptions.Resolution = new Vector2I((int)width, (int)height);

            _options.GetOrCreatePart<RenderOptionsPart2>().SetResolution(new Vector2I((int)width, (int)height));
        }
    }

    [Destructor]
    protected void Destroy()
    {
        CommitFramePatch.PreCommit -= OverrideCamera;
        SceneDrawSystemPatch.PreDraw -= PreSceneDraw;
        SceneDrawSystemPatch.PostDraw -= PostSceneDraw;
        Render12EngineComponentPatch.PreDraw -= PreDraw;
        Render12EngineComponentPatch.PostDraw -= PostDraw;
        TemporalResourcePatch.Created -= _eyeContext.Register;
        TemporalResourcePatch.Disposed -= _eyeContext.Unregister;
        DrawContextsResetPatch.Reset -= _eyeContext.ResetContexts;
        VideoPlayerScreenViewModelPatch.OnVideoPlayingChanged -= OnVideoPlayingChanged;

        if (_vrOptions != null && !_vrOptions.CameraMode)
        {
            var renderOptions = _options.GetOrCreatePart<RenderDisplayOptionsPart>();
            renderOptions.FullScreen = _originalFullScreen;
            renderOptions.WindowedResolution = _originalWindowedResolution;
            renderOptions.FullscreenResolution = _originalFullscreenResolution;

            EngineOptionsStorageEngineComponent.NeedsUpdate?.Invoke();
        }
    }

    private void OnVideoPlayingChanged(bool playing)
    {
        OpenVR.Compositor?.FadeToColor(0, 0, 0, 0, playing ? 1 : 0, false);
    }

    private void OverrideCamera()
    {
        if (Camera == null || Body == null)
            return;

        var wt = Body.Data.GetWorldTransform() * CameraOffset;
        CameraPatch.Transform = wt.IsValid() ? wt : null;

        Camera.UpdateRenderSettings();
    }

    private void PreDraw()
    {
        if (OpenVR.Compositor == null)
            return;

        OpenVR.Compositor.WaitGetPoses(_renderPoses, []);

        var pose = _renderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd];
        if (!pose.bPoseIsValid)
            return;

        _head = (MatrixD)(VRUtils.ToMatrix(pose.mDeviceToAbsoluteTracking) * Matrix.CreateRotationY(_vrOptions.PlaySpaceRotation));
        _head.Translation *= _vrOptions.GetScale();
    }

    private void PreSceneDraw(MySceneDrawSystem sceneDraw, object target)
    {
        //Draw left eye
        if (_vrOptions.CameraMode || RightEyeSkipWorkPatch.IsRightEye)
            return;

        var settings = MyCoreSystems.Settings;
        _centerView = settings.RenderView;
        _centerPreviousView = settings.PreviousRenderView;

        if (!_centerView.LastUpdateWasSmooth)
            _eyeViews.Clear();

        MyCoreSystems.EndDraw();
        ApplyEyeViewToRender(EVREye.Eye_Left);
        MyCoreSystems.BeginDraw();
    }

    private void PostSceneDraw(MySceneDrawSystem sceneDraw, object target)
    {
        if (RightEyeSkipWorkPatch.IsRightEye)
            return;

        if (_vrOptions.CameraMode)
        {
            CopyEyeToTexture(EVREye.Eye_Left, new MyTexture(target));
            _eyeTexturesReady = true;
            _ui.DrawMenuToScreen(new MyTexture(target));
            return;
        }

        //Draw right eye
        var settings = MyCoreSystems.Settings;
        bool animationWasPaused = MyCoreSystems.AnimationIsPaused;
        try
        {
            _eyeViews[EVREye.Eye_Left] = settings.RenderView;
            CopyEyeToTexture(EVREye.Eye_Left, new MyTexture(target));

            MyCoreSystems.FlushQueues();
            MyCoreSystems.EndDraw();
            ApplyEyeViewToRender(EVREye.Eye_Right);
            RightEyeSkipWorkPatch.IsRightEye = true;
            _eyeContext.BeginRightEye();
            _fsr.BeginRightEye(sceneDraw.Fsr);
            _dlss.BeginRightEye(sceneDraw.Dlss);

            MyCoreSystems.AnimationIsPaused = true;
            MyCoreSystems.BeginDraw();

            sceneDraw.Draw(target);

            _eyeViews[EVREye.Eye_Right] = settings.RenderView;
            CopyEyeToTexture(EVREye.Eye_Right, new MyTexture(target));
            _eyeTexturesReady = true;
        }
        finally
        {
            if (RightEyeSkipWorkPatch.IsRightEye)
            {
                _dlss.EndRightEye(sceneDraw.Dlss);
                _fsr.EndRightEye(sceneDraw.Fsr);
                _eyeContext.EndRightEye();
            }

            RightEyeSkipWorkPatch.IsRightEye = false;
            MyCoreSystems.AnimationIsPaused = animationWasPaused;
            settings.RenderView = _centerView;
            settings.PreviousRenderView = _centerPreviousView;
        }

        foreach (var view in _eyeViews.Values)
            view.OnFrameEnd();

        _eyeViews[EVREye.Eye_Left].LastCameraPosition = _eyeViews[EVREye.Eye_Right].InvViewD.Translation;

        _ui.DrawMenuToScreen(new MyTexture(target));
    }

    private void ApplyEyeViewToRender(EVREye eye)
    {
        var history = _eyeViews.GetValueOrDefault(eye);
        
        MatrixD eyeLocal = VRUtils.ToMatrix(OpenVR.System.GetEyeToHeadTransform(eye));
        eyeLocal.Translation *= _vrOptions.GetScale();
        MatrixD eyeWorld = eyeLocal * _head * _centerView.InvViewD;

        var view = _centerView.CreateCopy();
        view.CopyTemporalState(history);

        if (eye == EVREye.Eye_Right)
            view.LastCameraPosition = _eyeViews[EVREye.Eye_Left].InvViewD.Translation;

        var projection = (Matrix)VRUtils.GetPerspectiveFovRhInfiniteComplementary(eye, _centerView.NearClipping);
        view.SetCameraParameters(eyeWorld, projection, _centerView.NearClipping, _centerView.FarClipping, _centerView.VeryFarClipping, smooth: history != null);

        MyCoreSystems.Settings.RenderView = view;
        MyCoreSystems.Settings.PreviousRenderView = history ?? view;
        MyIRCacheResources.InvalidateView();
    }

    private void CopyEyeToTexture(EVREye eye, MyTexture source)
    {
        var desc = source.D3DResource.Description;
        var res = new Vector2I((int)desc.Width, (int)desc.Height);

        if (!_eyeTextures.TryGetValue(eye, out var texture) || texture.Resolution != res)
        {
            texture?.Dispose();

            //Final texture
            DXGIFormatExtPatch.ForceFormat = true;
            texture = MyTexture.CreateRWResizableRenderTargetTexture(EnumInfo<EVREye>.GetName(eye), Format.R8G8B8A8_UNorm_SRgb, res, Format.R8G8B8A8_UNorm, 1, null, null);
            DXGIFormatExtPatch.ForceFormat = false;
            _eyeTextures[eye] = texture;
        }

        using var commandList = MyCoreSystems.CreateDirectCommandList(EnumInfo<EVREye>.GetName(eye));
        commandList.CopyResource(texture.Instance, source.Instance);
        commandList.TransitionTo(texture, ResourceStates.PixelShaderResource);
    }

    private void PostDraw()
    {
        if (OpenVR.Compositor == null)
            return;

        bool sceneDrawn = _eyeTexturesReady;
        _eyeTexturesReady = false;

        if (sceneDrawn != _compositorRendering)
        {
            OpenVR.Compositor.SuspendRendering(!sceneDrawn);
            _compositorRendering = sceneDrawn;
        }

        if (!sceneDrawn)
            return;

        var queue = MyCoreSystems.DeviceContext.GetDirectQueue().GetQueue();
        SubmitToCompositor(EVREye.Eye_Left, _eyeTextures[EVREye.Eye_Left].D3DResource, queue);
        SubmitToCompositor(EVREye.Eye_Right, _eyeTextures[_vrOptions.CameraMode ? EVREye.Eye_Left : EVREye.Eye_Right].D3DResource, queue);

        OpenVR.Compositor.PostPresentHandoff();
    }

    private unsafe void SubmitToCompositor(EVREye eye, ID3D12Resource resource, ID3D12CommandQueue queue)
    {
        var data = new D3D12TextureData_t
        {
            m_pResource = resource.NativePointer,
            m_pCommandQueue = queue.NativePointer
        };

        var input = new Texture_t
        {
            eColorSpace = EColorSpace.Auto,
            eType = ETextureType.DirectX12,
            handle = (IntPtr)(&data)
        };

        var error = OpenVR.Compositor.Submit(eye, ref input, ref _imageBounds, EVRSubmitFlags.Submit_Default);
        if (error != EVRCompositorError.None)
            Logging.Debug($"Submitting {eye} failed: {error}");
    }

    void ISessionConfigurator.ConfigureSession(SessionBuilder sessionBuilder)
    {
        if (sessionBuilder.IsServer)
            return;

        sessionBuilder.ExternalServices.Add(this);
        sessionBuilder.SessionComponents.WithComponent<VRCameraSessionComponent>();
    }
}
