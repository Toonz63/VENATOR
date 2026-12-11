// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Dec 2026. It was then tested in Unity
// by Phoenix Toon. Retro horror look: fog, dark lighting, low-res pixels, grain.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives every scene a retro, low-poly survival-horror look when the game starts, so nothing has to be
/// added by hand: thick dark fog hides the far edges of the level, the sun is almost gone, the picture is
/// rendered at a low resolution with sharp pixels, and a vignette, film grain and washed-out colors
/// are added. The Venator carries a weak flickering lantern, so Wardlights and lamps are the real light.
/// Tweak the numbers below to taste.
/// </summary>
public class RetroLook : MonoBehaviour
{
    static RetroLook instance;

    // ---- tweak these
    const float RenderScale = 0.5f;                     // 0.5 = chunky pixels, 1 = normal
    static readonly Color FogColor = new Color(0.05f, 0.06f, 0.085f);
    const float FogDensity = 0.022f;
    static readonly Color Ambient = new Color(0.14f, 0.15f, 0.21f);
    const float SunIntensity = 0.4f;
    const float LanternRange = 14f;
    const float LanternIntensity = 1.8f;

    UniversalRenderPipelineAsset urp;
    float originalScale;
    UpscalingFilterSelection originalFilter;
    bool savedUrp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("RetroLook");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RetroLook>();
        instance.Apply(SceneManager.GetActiveScene());
    }

    void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Apply(scene); }

    void OnDestroy() { RestoreUrp(); }
    void OnApplicationQuit() { RestoreUrp(); }

    void Apply(Scene scene)
    {
        ApplyUrp();
        ApplyRenderSettings();
        ApplyPostProcessing();
        ApplyCamera();
    }

    // ------------------------------------------------------------------ render pipeline
    void ApplyUrp()
    {
        urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) return;
        if (!savedUrp)
        {
            originalScale = urp.renderScale;
            originalFilter = urp.upscalingFilter;
            savedUrp = true;
        }
        urp.renderScale = RenderScale;
        urp.upscalingFilter = UpscalingFilterSelection.Point;
    }

    void RestoreUrp()
    {
        if (urp != null && savedUrp)
        {
            urp.renderScale = originalScale;
            urp.upscalingFilter = originalFilter;
            savedUrp = false;
        }
    }

    // ------------------------------------------------------------------ fog, ambient, sun
    void ApplyRenderSettings()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = FogDensity;

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Ambient;

        foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional) continue;
            light.intensity = SunIntensity;
            light.color = new Color(0.55f, 0.65f, 0.9f);
            light.shadows = LightShadows.None;
        }
    }

    // ------------------------------------------------------------------ vignette, grain, color
    void ApplyPostProcessing()
    {
        var go = new GameObject("Retro Post Volume");
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.45f);
        vignette.smoothness.Override(0.5f);

        var grain = profile.Add<FilmGrain>(true);
        grain.intensity.Override(0.35f);
        grain.response.Override(0.8f);

        var color = profile.Add<ColorAdjustments>(true);
        color.saturation.Override(-30f);
        color.contrast.Override(18f);
        color.postExposure.Override(0.25f);
        color.colorFilter.Override(new Color(0.85f, 0.95f, 1f));

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.2f);
        bloom.intensity.Override(0.3f);
        bloom.scatter.Override(0.6f);

        volume.sharedProfile = profile;
    }

    // ------------------------------------------------------------------ camera and lantern
    void ApplyCamera()
    {
        var cam = Camera.main;
        if (cam == null) cam = FindAnyObjectByType<Camera>();
        if (cam == null) return;

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = FogColor;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        if (cam.transform.Find("Venator Lantern") != null) return;
        var lanternGo = new GameObject("Venator Lantern");
        lanternGo.transform.SetParent(cam.transform, false);
        lanternGo.transform.localPosition = new Vector3(0f, 0.4f, -0.6f);
        var lantern = lanternGo.AddComponent<Light>();
        lantern.type = LightType.Point;
        lantern.color = new Color(1f, 0.82f, 0.55f);
        lantern.range = LanternRange;
        lantern.intensity = LanternIntensity;
        lantern.shadows = LightShadows.None;
        var flicker = lanternGo.AddComponent<FlickerLight>();
        flicker.amount = 0.12f;
        flicker.speed = 4f;
    }
}
