using UnityEngine;
using UnityEngine.Rendering;

// Shared defaults for newly built scenes and the existing Yard50 camera.
[System.Serializable]
public sealed class YardDaylight
{
    public bool enabled = true;
    [Range(10,80)] public float elevation = 39;
    [Range(-180,180)] public float azimuth = 148;
    public Color sunlight = new Color(1,.855f,.658f);
    [Range(0,5)] public float intensity = 2.84f;
    [Range(0,1)] public float shadowStrength = .96f;
    public Color sky = new Color(.58f,.745f,.91f);
    public Color horizon = new Color(.535f,.635f,.71f);
    public Color ground = new Color(.46f,.42f,.36f);

    public void Apply(Light sun)
    {
        if (!enabled || !sun) return;
        sun.transform.rotation = Quaternion.Euler(elevation,azimuth,0);
        sun.color = sunlight;
        sun.intensity = intensity;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = shadowStrength;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = horizon;
        RenderSettings.ambientGroundColor = ground;
        // The miniature lens can sit 48 m away even when looking at the same paving.
        RenderSettings.fog = false;
    }
}
