using UnityEngine;
using Camera = UnityEngine.Camera;
#if NETFRAMEWORK
using EFT.CameraControl;
using GPUInstancer;
using HarmonyLib;
using UnityEngine.Rendering;
#else
using RenderStackStructure.Core;
using RenderStackStructure.HiZGpuCullingStructure;
using RenderStackStructure.SnowStructure;
#endif

namespace FieldTerminal.Compat;

/// <summary>
/// The game draws the sky, the light from all sides, grass, bushes and distant shadows for two cameras only: the player's own and that of a scope. While the PDA's camera
/// is open the PDA is in both hands, so no scope can be looked through, and the PDA's camera takes the scope's place. Closing it puts everything back as it was.
/// </summary>
internal sealed class SecondView(Camera camera)
{
    private bool _in;

#if NETFRAMEWORK
    private static readonly AccessTools.FieldRef<DistantShadow, Camera?> ShadowCamera = AccessTools.FieldRefAccess<DistantShadow, Camera?>("_opticCamera");
    private static readonly AccessTools.FieldRef<DistantShadow, CommandBuffer?> ShadowsOn = AccessTools.FieldRefAccess<DistantShadow, CommandBuffer?>("_enableOpticKeywordsCmdBuf"),
        ShadowsOff = AccessTools.FieldRefAccess<DistantShadow, CommandBuffer?>("_disableOpticKeywordsCmdBuf"), ShadowMask = AccessTools.FieldRefAccess<DistantShadow, CommandBuffer?>("_computeMaskOpticCmdBuf");
    private static readonly AccessTools.FieldRef<AmbientLight, Dictionary<Camera, AmbientLight.CamSettings>> LitCameras = AccessTools.FieldRefAccess<AmbientLight, Dictionary<Camera, AmbientLight.CamSettings>>("_cameras");

    private readonly record struct Plants(GPUInstancerManager Manager, Camera Before, GPUInstancerHiZOcclusionGenerator? Hidden, bool Hides);
    private readonly List<Plants> _plants = [];
    private DistantShadow[] _shadows = [];
    private OpticCameraManager? _manager;
    private Camera? _scope;
    private bool _lent;

    /// <returns>What has been joined, for the log.</returns>
    public string Enter()
    {
        if (_in) return "still there";
        CameraManager game = CameraManager.Instance;
        (_manager, _scope, _in) = (game.OpticCameraManager, game.OpticCameraManager.Camera, true);
        bool sky = Sky(game.Camera);
        // Grass, bushes and trees of the scope: nobody else draws them now.
        foreach (GPUInstancerManager manager in GPUInstancerManager.activeManagerList ?? [])
        {
            if (manager == null || !manager.IsOptic || manager.cameraData == null) continue;
            _plants.Add(new(manager, manager.cameraData.mainCamera, manager.cameraData.hiZOcclusionGenerator, manager.isOcclusionCulling));
            manager.cameraData.hiZOcclusionGenerator = null;
            // What is hidden is found out from the picture before, and here the pictures lie too far apart.
            manager.isOcclusionCulling = false;
            manager.cameraData.SetCamera(camera);
        }
        _shadows = UnityEngine.Object.FindObjectsOfType<DistantShadow>();
        foreach (DistantShadow shadow in _shadows) Cast(shadow, camera);
        Camera.onPostRender += Drawn;
        return $"sky {(sky ? "yes" : "no")}, {_plants.Count} kinds of plants, {_shadows.Length} distant shadows";
    }

    /// <summary>The sky and the mist are painted over the picture at the end. The game has two ways to do it, and the newer one only works for a camera it has made itself.</summary>
    private bool Sky(Camera eye)
    {
        if (camera.GetComponent<TOD_Scattering>() is not { } mist || mist == null) return false;
        if (camera.GetComponent<MBOIT_Scattering>() is { } other && other != null) other.enabled = false;
        if (eye.GetComponent<TOD_Scattering>() is { } own && own != null)
            (mist.DitheringTexture, mist.GlobalDensity, mist.HeightFalloff, mist.SunrizeGlow, mist.ZeroLevel, mist.Lighten) = (own.DitheringTexture, own.GlobalDensity, own.HeightFalloff, own.SunrizeGlow, own.ZeroLevel, own.Lighten);
        return mist.enabled = true;
    }

    private static void Cast(DistantShadow shadow, Camera? on)
    {
        (CameraEvent When, CommandBuffer? What)[] work = [(CameraEvent.BeforeGBuffer, ShadowsOn(shadow)), (CameraEvent.AfterEverything, ShadowsOff(shadow)), (CameraEvent.BeforeLighting, ShadowMask(shadow))];
        Camera? before = ShadowCamera(shadow);
        foreach ((CameraEvent when, CommandBuffer? what) in work)
        {
            if (what == null) continue;
            if (before != null) before.RemoveCommandBuffer(when, what);
            if (on != null) on.AddCommandBuffer(when, what);
        }
        ShadowCamera(shadow) = on; // null: the game takes its scope camera again by itself
    }

    /// <summary>Right before it draws, with the camera in its place.</summary>
    public void Drawing()
    {
        if (!_in || _manager == null) return;
        // Many parts of the game ask which camera is the scope's while one draws. Only until it has drawn, so that nobody else finds it there.
        if (!_lent) (_manager.Camera, _lent) = (camera, true);
        foreach (Plants plants in _plants)
        {
            GPUInstancerManager manager = plants.Manager;
            if (manager == null || !manager.isActiveAndEnabled || manager.isCulled) continue;
            manager.cameraData.CalculateHalfAngle();
            manager.UpdateTreeMPB();
            manager.UpdateBuffers();
            GPUInstancerUtility.GPUIDrawMeshInstancedIndirect(manager.runtimeDataList, manager.instancingBounds, manager.cameraData);
        }
    }

    private void Drawn(Camera which)
    {
        if (which != camera) return;
        Return();
        // Switched on it would have its plants drawn a second time in the next frame.
        camera.enabled = false;
    }

    private void Return()
    {
        if (!_lent) return;
        _lent = false;
        if (_manager != null && _manager.Camera == camera) _manager.Camera = _scope;
    }

    /// <summary>At the beginning of a frame, in case it has not drawn at all.</summary>
    public void Before() => Return();

    public void Leave()
    {
        if (!_in) return;
        _in = false;
        Camera.onPostRender -= Drawn;
        Return();
        foreach (Plants plants in _plants)
        {
            if (plants.Manager == null || plants.Manager.cameraData == null) continue;
            plants.Manager.cameraData.hiZOcclusionGenerator = plants.Hidden;
            plants.Manager.isOcclusionCulling = plants.Hides;
            plants.Manager.cameraData.SetCamera(plants.Before);
        }
        _plants.Clear();
        foreach (DistantShadow shadow in _shadows) if (shadow != null && ShadowCamera(shadow) == camera) Cast(shadow, null);
        _shadows = [];
        if (camera != null)
            foreach (AmbientLight light in UnityEngine.Object.FindObjectsOfType<AmbientLight>())
            {
                if (!LitCameras(light).TryGetValue(camera, out AmbientLight.CamSettings lit)) continue;
                camera.RemoveCommandBuffer(CameraEvent.BeforeLighting, lit.CbStencil);
                camera.RemoveCommandBuffer(CameraEvent.AfterLighting, lit.CbAmbient);
                lit.Dispose();
                LitCameras(light).Remove(camera);
            }
        _manager = null;
        _scope = null;
    }

    public void Destroy() => Leave();
#else
    private RenderStack? _stack;
    private CameraRenderer? _own, _scopes;
    // Two parts of the game keep one entry for each kind of camera, and a second of that kind would throw out the first.
    private RenderStackStructure.SnowStructure.SnowRenderer? _ownSnow, _scopeSnow;
    private HiZGpuCullingRenderer? _ownHidden, _scopeHidden;
    private Snow? _snow;
    private HiZGpuCulling? _hidden;

    /// <returns>What has been joined, for the log.</returns>
    public string Enter()
    {
        if (_in) return "still there";
        if (!RenderStackInstance.IsInitialized || RenderStackInstance.Instance is not { } stack) return "the game's renderer is not there";
        RenderStackStructure.Data.CameraType kind = RenderStackDataContainer.Instance.OpticCamera;
        if (stack.FindRenderer(kind) is not { } scopes) return "the game has no camera for scopes";
        if (_own != null && (_stack == null || _stack.Pointer != stack.Pointer)) _own = null; // of a raid before, gone with it
        (_stack, _scopes) = (stack, scopes);
        (_snow, _hidden) = (null, null);
        foreach (IFeature feature in stack._features._features)
        {
            _snow ??= feature.TryCast<Snow>();
            _hidden ??= feature.TryCast<HiZGpuCulling>();
        }
        (_scopeSnow, _scopeHidden) = Take(kind);
        stack._renderers.Remove(scopes);
        try
        {
            if (_own == null)
            {
                stack.RegisterCamera(new RenderStackStructure.Data.CameraInfo(camera, kind, new RenderToTexturePresenter(camera, camera.targetTexture).Cast<IPresenter>()));
                _own = stack.FindRenderer(kind);
                if (_own != null) _own._imageEffects._imageEffects.Clear(); // the bent picture, dark edge and colour fringes of a scope
            }
            else
            {
                stack._renderers.Add(_own);
                Put(kind, _ownSnow, _ownHidden);
            }
            _in = _own != null;
        }
        finally
        {
            if (!_in)
            {
                Take(kind);
                stack._renderers.Add(scopes);
                Put(kind, _scopeSnow, _scopeHidden);
            }
            stack.CamerasChangedField?.Invoke();
        }
        return _in ? $"{_own!._renderers.Count} parts of the game's renderer" : "the game did not take it";
    }

    private (RenderStackStructure.SnowStructure.SnowRenderer?, HiZGpuCullingRenderer?) Take(RenderStackStructure.Data.CameraType kind)
    {
        RenderStackStructure.SnowStructure.SnowRenderer? snow = null;
        HiZGpuCullingRenderer? hidden = null;
        if (_snow != null && _snow._renderers.ContainsKey(kind)) { snow = _snow._renderers[kind]; _snow._renderers.Remove(kind); }
        if (_hidden != null && _hidden._renderers.ContainsKey(kind)) { hidden = _hidden._renderers[kind]; _hidden._renderers.Remove(kind); }
        return (snow, hidden);
    }

    private void Put(RenderStackStructure.Data.CameraType kind, RenderStackStructure.SnowStructure.SnowRenderer? snow, HiZGpuCullingRenderer? hidden)
    {
        if (snow != null) _snow!._renderers[kind] = snow;
        if (hidden != null) _hidden!._renderers[kind] = hidden;
    }

    /// <summary>Right before it draws, with the camera in its place.</summary>
    public void Drawing() { }

    /// <summary>At the beginning of a frame, in case it has not drawn at all.</summary>
    public void Before() { }

    private bool IsLive => _stack != null && RenderStackInstance.IsInitialized && RenderStackInstance.Instance is { } now && now.Pointer == _stack.Pointer;

    public void Leave()
    {
        if (!_in) return;
        _in = false;
        // With the raid the game has thrown away all of it, the PDA's part too.
        if (!IsLive || !_stack!._renderers.Remove(_own!)) { (_own, _stack, _scopes) = (null, null, null); return; }
        RenderStackStructure.Data.CameraType kind = RenderStackDataContainer.Instance.OpticCamera;
        (_ownSnow, _ownHidden) = Take(kind);
        _stack._renderers.Add(_scopes!);
        Put(kind, _scopeSnow, _scopeHidden);
        _stack.CamerasChangedField?.Invoke();
        _scopes = null;
    }

    public void Destroy()
    {
        Leave();
        if (_own == null) return;
        CameraRenderer own = _own;
        _own = null;
        if (!IsLive) return;
        // Going, its parts take themselves off the lists by the kind of camera, and that is the scope's entry by now.
        RenderStackStructure.Data.CameraType kind = RenderStackDataContainer.Instance.OpticCamera;
        (RenderStackStructure.SnowStructure.SnowRenderer? snow, HiZGpuCullingRenderer? hidden) = Take(kind);
        try { own.Dispose(); }
        finally { Take(kind); Put(kind, snow, hidden); }
    }
#endif
}
