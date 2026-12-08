using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

internal sealed class ParkDawnView : IDisposable
{
    private const float ClockChange = .95f;
    private const float RevealSeconds = 2.85f;
    private const int DawnVolumeLayer = 26;
    private const float NightExposure = 3.5f;
    private static readonly int Emission = Shader.PropertyToID("_EmissiveColor");
    private readonly double started = Time.unscaledTimeAsDouble;
    private readonly Camera camera;
    private readonly Camera playerCamera;
    private readonly int playerCullingMask;
    private readonly HDAdditionalCameraData cameraData;
    private readonly RenderTexture feed;
    private readonly LayerMask oldVolumeMask;
    private readonly HDAdditionalCameraData.ClearColorMode oldClearMode;
    private readonly Volume volume;
    private readonly VolumeProfile profile;
    private readonly Exposure exposure;
    private readonly GradientSky sky;
    private readonly Light sun, fill;
    private readonly ParkPerimeter perimeter;
    private readonly string channel;
    private readonly List<GameObject> hiddenActors = new();
    private readonly List<(Light light, float intensity, LightShadows shadows)> moonlights = new();
    private readonly List<(Renderer renderer, MaterialPropertyBlock original, MaterialPropertyBlock dimmed, Color color)> lamps = new();
    private GUIStyle clockStyle, channelStyle;
    private bool cuePlayed, lightingSettled;

    private float Elapsed => (float)(Time.unscaledTimeAsDouble - started);
    public bool Revealed => Elapsed >= RevealSeconds;

    public ParkDawnView(ParkRunController park, int post, IEnumerable<Transform> actors)
    {
        playerCamera = park.GetComponent<Camera>();
        playerCullingMask = playerCamera.cullingMask;
        camera = park.PostCamera(post);
        cameraData = camera.GetComponent<HDAdditionalCameraData>();
        oldVolumeMask = cameraData.volumeLayerMask;
        oldClearMode = cameraData.clearColorMode;
        cameraData.volumeLayerMask |= 1 << DawnVolumeLayer;
        cameraData.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
        channel = $"КАМ {post + 1:00}  ·  {park.PostName(post)}";
        feed = new RenderTexture(1280, 720, 24) { name = "Камера на рассвете", filterMode = FilterMode.Bilinear };
        camera.targetTexture = feed;
        camera.enabled = true;

        foreach (Transform actor in actors)
        {
            if (!actor || !actor.gameObject.activeSelf) continue;
            actor.gameObject.SetActive(false);
            hiddenActors.Add(actor.gameObject);
        }

        foreach (GameObject root in park.gameObject.scene.GetRootGameObjects())
        {
            if (!perimeter) perimeter = root.GetComponentInChildren<ParkPerimeter>();
            foreach (Light light in root.GetComponentsInChildren<Light>())
            {
                if (light.type != LightType.Directional || !light.enabled) continue;
                moonlights.Add((light, light.intensity, light.shadows));
                light.shadows = LightShadows.None;
            }
        }
        foreach (GameObject root in park.gameObject.scene.GetRootGameObjects())
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (perimeter && renderer.transform.IsChildOf(perimeter.transform)) continue;
            Material material = renderer.sharedMaterial;
            if (!material || !material.HasProperty(Emission)) continue;
            Color color = material.GetColor(Emission);
            if (color.maxColorComponent <= 0) continue;
            var original = new MaterialPropertyBlock();
            var dimmed = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            renderer.GetPropertyBlock(dimmed);
            lamps.Add((renderer, original, dimmed, color));
        }

        var lighting = new GameObject("Рассвет на камере") { layer = DawnVolumeLayer };
        lighting.transform.SetParent(park.transform, false);
        volume = lighting.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1100;
        profile = volume.profile;
        exposure = profile.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        var environment = profile.Add<VisualEnvironment>();
        environment.skyType.Override((int)SkyType.Gradient);
        environment.cloudType.Override(0);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        sky = profile.Add<GradientSky>();
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
        sun = Directional("Утреннее солнце", new Vector3(19, -112, 0), new Color(1f, .74f, .56f), true);
        fill = Directional("Утренний свет неба", new Vector3(50, 42, 0), new Color(.53f, .71f, 1f), false);
        // The dawn lights affect the whole scene. Only the surveillance feed shows the park during this shot.
        playerCamera.cullingMask = 0;
        SetLighting(0);
    }

    private Light Directional(string label, Vector3 rotation, Color color, bool castsShadows)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(volume.transform, false);
        obj.transform.rotation = Quaternion.Euler(rotation);
        var light = obj.AddComponent<Light>();
        light.type = LightType.Directional;
        obj.AddComponent<HDAdditionalLightData>().angularDiameter = 3;
        light.lightUnit = LightUnit.Lux;
        light.color = color;
        light.shadows = castsShadows ? LightShadows.Soft : LightShadows.None;
        return light;
    }

    public bool Tick()
    {
        if (lightingSettled) return false;
        float elapsed = Elapsed;
        SetLighting(elapsed);
        lightingSettled = elapsed >= RevealSeconds;
        if (cuePlayed || elapsed < ClockChange) return false;
        cuePlayed = true;
        return true;
    }

    private void SetLighting(float elapsed)
    {
        float morning = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.30f, 2.65f, elapsed));
        float practical = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ClockChange, 1.24f, elapsed));
        float ev = Mathf.Lerp(NightExposure, 8.5f, morning);
        float gain = Mathf.Pow(2, ev - NightExposure);
        exposure.fixedExposure.Override(ev);
        sky.top.Override(Color.Lerp(new Color(.07f, .11f, .23f), new Color(.33f, .49f, .71f), morning));
        sky.middle.Override(Color.Lerp(new Color(.09f, .13f, .24f), new Color(.92f, .63f, .47f), morning));
        sky.bottom.Override(Color.Lerp(new Color(.07f, .095f, .16f), new Color(.45f, .47f, .55f), morning));
        sky.multiplier.Override(Mathf.Lerp(1.7f, 10.5f, morning) * gain);
        sun.intensity = 164f * morning * gain;
        fill.intensity = 52f * morning * gain;
        foreach (var moon in moonlights) moon.light.intensity = moon.intensity * (1 - morning);
        if (perimeter) perimeter.SetGarlandPower(practical);
        foreach (var lamp in lamps)
        {
            lamp.dimmed.SetColor(Emission, lamp.color * practical);
            lamp.renderer.SetPropertyBlock(lamp.dimmed);
        }
    }

    public void Draw(float width, float height)
    {
        var screen = new Rect(0, 0, width, height);
        Fill(screen, Color.black);
        GUI.DrawTexture(screen, feed, ScaleMode.ScaleAndCrop, false);
        Fill(new Rect(0, 0, width, 107), new Color(.02f, .035f, .055f, .69f));
        clockStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft, fontSize = 51, fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(.92f, .95f, .96f) }
        };
        channelStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft, fontSize = 16,
            normal = { textColor = new Color(.80f, .87f, .88f) }
        };
        bool afterSix = Elapsed >= ClockChange;
        GUI.Label(new Rect(28, 12, 340, 58), afterSix ? "06:00" : "05:59", clockStyle);
        GUI.Label(new Rect(30, 71, 450, 28), channel, channelStyle);
        if (Revealed) Fill(new Rect(0, height - 220, width, 220), new Color(.025f, .045f, .06f, .86f));
    }

    private static void Fill(Rect area, Color tint)
    {
        Color old = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = old;
    }

    public void Dispose()
    {
        if (camera)
        {
            camera.enabled = false;
            camera.targetTexture = null;
            cameraData.volumeLayerMask = oldVolumeMask;
            cameraData.clearColorMode = oldClearMode;
        }
        if (volume)
        {
            volume.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(volume.gameObject);
        }
        foreach (var moon in moonlights)
        {
            if (!moon.light) continue;
            moon.light.intensity = moon.intensity;
            moon.light.shadows = moon.shadows;
        }
        if (perimeter) perimeter.SetGarlandPower(1);
        foreach (var lamp in lamps)
            if (lamp.renderer) lamp.renderer.SetPropertyBlock(lamp.original);
        foreach (var actor in hiddenActors)
            if (actor) actor.SetActive(true);
        if (playerCamera) playerCamera.cullingMask = playerCullingMask;
        foreach (VolumeComponent component in profile.components) UnityEngine.Object.Destroy(component);
        UnityEngine.Object.Destroy(profile);
        feed.Release();
        UnityEngine.Object.Destroy(feed);
    }
}
