using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AlleyAtmosphere : MonoBehaviour
{
    [Serializable]
    public struct NightLook
    {
        [Range(0, 100)] public int occupiedWindowsPercent;
        [Range(0, 1)] public float streetLights, passageEntrance, passageDepth, fillLights;
        [Range(0, 1)] public float cloudCover, starVisibility, horizonHaze;
        [Range(0, .025f)] public float streetHaze;
    }

    [Serializable]
    public struct Window
    {
        public Renderer pane;
        public Color litGlass;
        [ColorUsage(false, true)] public Color emission;
        public Light spill;
        public float spillIntensity;
    }

    [Serializable]
    public struct Fixture
    {
        public Light light;
        public float intensity;
    }

    [Tooltip("One look per chapter. Unauthored later nights use the last authored look.")]
    public NightLook[] nights =
    {
        new() { occupiedWindowsPercent=40, streetLights=1, passageEntrance=1, passageDepth=1,
            fillLights=1, cloudCover=.70f, starVisibility=.20f, horizonHaze=.27f, streetHaze=.0048f },
        new() { occupiedWindowsPercent=29, streetLights=.91f, passageEntrance=.92f, passageDepth=.57f,
            fillLights=.78f, cloudCover=.82f, starVisibility=.13f, horizonHaze=.32f, streetHaze=.0056f },
        new() { occupiedWindowsPercent=19, streetLights=.84f, passageEntrance=.84f, passageDepth=.22f,
            fillLights=.56f, cloudCover=.93f, starVisibility=.07f, horizonHaze=.39f, streetHaze=.0065f },
    };

    [Tooltip("Earlier entries stay lit longer as occupancy decreases.")]
    public Window[] windows;
    public Color unlitGlass = new Color(.066f, .077f, .081f);
    public Fixture[] streetLights, passageEntranceLights, passageDepthLights, fillLights;
    public Material tokyoSky;
    public Color hazeColor = new Color(.030f, .038f, .047f);

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int CloudCover = Shader.PropertyToID("_CloudCover");
    static readonly int StarVisibility = Shader.PropertyToID("_StarVisibility");
    static readonly int HorizonHaze = Shader.PropertyToID("_HorizonHaze");
    Material skyInstance;
    MaterialPropertyBlock glass;

    void OnEnable() => ApplyNight(StoryDirector.Active?.state?.night ?? 1);

    public void ApplyNight(int night)
    {
        if (nights == null || nights.Length == 0 || gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            return;

        var look = nights[Mathf.Clamp(night - 1, 0, nights.Length - 1)];
        SetWindows(look.occupiedWindowsPercent);
        SetFixtures(streetLights, look.streetLights);
        SetFixtures(passageEntranceLights, look.passageEntrance);
        SetFixtures(passageDepthLights, look.passageDepth);
        SetFixtures(fillLights, look.fillLights);

        if (tokyoSky != null)
        {
            if (skyInstance == null)
                skyInstance = new Material(tokyoSky) { name="Tokyo Night (Alley)", hideFlags=HideFlags.HideAndDontSave };
            skyInstance.SetFloat(CloudCover, look.cloudCover);
            skyInstance.SetFloat(StarVisibility, look.starVisibility);
            skyInstance.SetFloat(HorizonHaze, look.horizonHaze);
            RenderSettings.skybox = skyInstance;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = hazeColor;
        RenderSettings.fogDensity = look.streetHaze;
    }

    void SetWindows(int percent)
    {
        if (windows == null) return;
        glass ??= new MaterialPropertyBlock();
        int occupied = Mathf.RoundToInt(windows.Length * percent / 100f);
        for (int i = 0; i < windows.Length; i++)
        {
            var window = windows[i];
            bool on = i < occupied;
            if (window.pane != null)
            {
                window.pane.GetPropertyBlock(glass);
                glass.SetColor(BaseColor, on ? window.litGlass : unlitGlass);
                glass.SetColor(EmissionColor, on ? window.emission : Color.black);
                window.pane.SetPropertyBlock(glass);
            }
            if (window.spill != null)
            {
                window.spill.intensity = window.spillIntensity;
                window.spill.enabled = on;
            }
        }
    }

    static void SetFixtures(Fixture[] fixtures, float scale)
    {
        if (fixtures == null) return;
        foreach (var fixture in fixtures)
            if (fixture.light != null) fixture.light.intensity = fixture.intensity * scale;
    }

    void OnDestroy()
    {
        if (skyInstance == null) return;
        if (RenderSettings.skybox == skyInstance) RenderSettings.skybox = tokyoSky;
        if (Application.isPlaying) Destroy(skyInstance);
        else DestroyImmediate(skyInstance);
    }
}
