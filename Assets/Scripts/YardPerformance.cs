using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Owned by the single yard camera. Never write a Play preset back to the URP asset permanently.
public sealed class YardPerformance
{
    public enum Detail { Economy, Balanced, High }
    const string Prefix = "Yard50.Performance.";
    public static readonly bool Safe = Array.IndexOf(Environment.GetCommandLineArgs(),"-yardSafe") >= 0;
    public Detail Quality { get; private set; }
    public int Limit { get; private set; }
    public bool ShowFps { get; set; }
    public string Stats { get; private set; } = "… FPS";
    readonly YardCamera orbit;
    readonly UniversalAdditionalCameraData cameraData;
    readonly UniversalRenderPipelineAsset pipeline;
    readonly float originalScale, originalDistance;
    readonly int originalResolution, originalCascades;
    readonly Light sun;
    readonly LightShadows originalShadows;
    readonly float originalBlur;
    readonly Renderer[] meadow;
    readonly Renderer[] crowns;
    readonly ShadowCastingMode[] crownModes;
    Vector3 lastPosition;
    float elapsed, longest;
    int frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void Startup()
    {
        if (Application.isEditor) return;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Safe ? 30 : 60;
    }

    public YardPerformance(YardCamera camera)
    {
        orbit = camera;
        cameraData = camera.GetComponent<Camera>().GetUniversalAdditionalCameraData();
        originalBlur = orbit.blurStrength;
        sun = RenderSettings.sun;
        if (sun) originalShadows = sun.shadows;
        pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline)
        {
            originalScale = pipeline.renderScale;
            originalDistance = pipeline.shadowDistance;
            originalResolution = pipeline.mainLightShadowmapResolution;
            originalCascades = pipeline.shadowCascadeCount;
        }
        meadow = Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None),
            r => r.name.StartsWith("Meadow_",StringComparison.Ordinal));
        crowns = Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None),
            r => r.name.StartsWith("Crown",StringComparison.Ordinal));
        crownModes = Array.ConvertAll(crowns, r => r.shadowCastingMode);
        int level = Safe ? 0 : Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Quality",0),0,2);
        SetQuality((Detail)level, true);
        ShowFps = Safe || PlayerPrefs.GetInt(Prefix+"Stats",1)==1;
        SetLimit(Safe ? 30 : PlayerPrefs.GetInt(Prefix+"Limit",60));
    }

    public void SetQuality(Detail level) => SetQuality(level, false);

    void SetQuality(Detail level, bool first)
    {
        Quality = level;
        bool low = level==Detail.Economy;
        bool high = level==Detail.High;
        if (pipeline)
        {
            pipeline.renderScale = low ? .72f : high ? 1f : .85f;
            pipeline.mainLightShadowmapResolution = low ? 512 : high ? 2048 : 1024;
            pipeline.shadowCascadeCount = high ? 3 : 2;
            pipeline.shadowDistance = high ? 52 : low ? 28 : 40;
        }
        if (sun)
            sun.shadows = Safe || low ? LightShadows.None : high ? originalShadows : LightShadows.Hard;
        // Renderer 1 is Mobile_Renderer: forward, no SSAO.
        cameraData.SetRenderer(high ? 0 : 1);
        cameraData.requiresColorOption = CameraOverrideOption.Off;
        cameraData.requiresDepthOption = high ? CameraOverrideOption.On : CameraOverrideOption.Off;
        cameraData.antialiasing = low ? AntialiasingMode.None :
            high ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
        orbit.blurStrength = low || Safe ? 0 : originalBlur * (high ? 1f : .55f);
        if (first)
            orbit.puddleReflections = !Safe && high && PlayerPrefs.GetInt(Prefix+"Pools",0)==1;
        else if (!high)
            orbit.puddleReflections = false;
        for (int i=0;i<crowns.Length;i++)
            if (crowns[i]) crowns[i].shadowCastingMode = high ? crownModes[i] :
                low || Safe ? ShadowCastingMode.Off : ShadowCastingMode.On;
        CullGrass(true);
    }

    public void SetLimit(int fps)
    {
        Limit = fps is 30 or 90 ? fps : 60;
        UpdateLimit();
    }

    void UpdateLimit()
    {
        int target = !Application.isFocused && !Application.isBatchMode ? 15 : Time.timeScale==0 ? 30 : Limit;
        if (Application.targetFrameRate!=target) Application.targetFrameRate=target;
    }

    void CullGrass(bool force)
    {
        var point = orbit.target.position;
        if (!force && (Quality==Detail.High || (point-lastPosition).sqrMagnitude<2.25f)) return;
        lastPosition = point;
        float radius = Quality==Detail.Economy ? 10 : 16;
        foreach (var tile in meadow)
            if (tile) tile.forceRenderingOff = Quality!=Detail.High && tile.bounds.SqrDistance(point)>radius*radius;
    }

    public void Tick()
    {
        UpdateLimit();
        CullGrass(false);
        if (!ShowFps || Time.timeScale==0) return;
        float dt = Time.unscaledDeltaTime;
        longest = Mathf.Max(longest,dt);
        elapsed += dt;
        frames++;
        if (elapsed<.75f) return;
        Stats = $"{frames/elapsed:0} FPS   /   пик {longest*1000:0} ms";
        frames = 0;
        elapsed = longest = 0;
    }

    public void Save()
    {
        if (Safe) return;
        PlayerPrefs.SetInt(Prefix+"Quality",(int)Quality);
        PlayerPrefs.SetInt(Prefix+"Limit",Limit);
        PlayerPrefs.SetInt(Prefix+"Stats",ShowFps ? 1 : 0);
        PlayerPrefs.SetInt(Prefix+"Pools",orbit.puddleReflections ? 1 : 0);
    }

    public void Restore()
    {
        if (pipeline)
        {
            pipeline.renderScale = originalScale;
            pipeline.mainLightShadowmapResolution = originalResolution;
            pipeline.shadowCascadeCount = originalCascades;
            pipeline.shadowDistance = originalDistance;
        }
        if (sun) sun.shadows = originalShadows;
        for (int i=0;i<crowns.Length;i++)
            if (crowns[i]) crowns[i].shadowCastingMode = crownModes[i];
        foreach (var tile in meadow) if (tile) tile.forceRenderingOff=false;
        if (Application.isEditor) Application.targetFrameRate=-1;
    }
}

