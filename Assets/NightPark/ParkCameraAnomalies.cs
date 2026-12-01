using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

internal sealed class ParkCameraAnomalies
{
    internal const float Duration = 3f;
    internal const float ArchiveOffset = .75f;

    private static readonly int Emission = Shader.PropertyToID("_EmissiveColor");
    private static readonly Color CabinGlow = new Color(1f, .52f, .22f);
    private readonly Camera wheelCamera, yardCamera;
    private readonly Renderer cabin;
    private readonly Transform yard;
    private readonly MaterialPropertyBlock originalCabin, litCabin, litWindows;
    private readonly Vector3 cabinRest, cabinPivot;
    private readonly Quaternion cabinRotation;
    private Camera activeCamera;
    private MeshRenderer frontWindow, sideWindow;
    private Light yardLight;
    private Transform shadow;

    internal ParkCameraAnomalies(Camera wheelCamera, Renderer cabin, Camera yardCamera, Transform yard)
    {
        this.wheelCamera = wheelCamera;
        this.cabin = cabin;
        this.yardCamera = yardCamera;
        this.yard = yard;
        if (!cabin) return;
        originalCabin = new MaterialPropertyBlock();
        litCabin = new MaterialPropertyBlock();
        litWindows = new MaterialPropertyBlock();
        cabin.GetPropertyBlock(originalCabin);
        cabin.GetPropertyBlock(litCabin);
        cabinRest = cabin.transform.localPosition;
        cabinRotation = cabin.transform.localRotation;
        cabinPivot = cabinRest + Vector3.up * .6f;
    }

    internal bool Supports(Camera camera) => camera &&
        ((camera == wheelCamera && cabin) || (camera == yardCamera && yard));

    internal void Show(Camera camera, float time)
    {
        if (activeCamera != camera || time < 0f || time >= Duration) Clear();
        if (!Supports(camera) || time < 0f || time >= Duration) return;

        activeCamera = camera;
        if (camera == wheelCamera) AnimateCabin(time);
        else AnimateYard(time);
    }

    internal void Clear()
    {
        if (activeCamera && activeCamera == wheelCamera && cabin)
        {
            cabin.transform.SetLocalPositionAndRotation(cabinRest, cabinRotation);
            cabin.SetPropertyBlock(originalCabin);
            if (frontWindow) frontWindow.enabled = false;
            if (sideWindow) sideWindow.enabled = false;
        }
        if (yardLight) yardLight.enabled = false;
        if (shadow) shadow.gameObject.SetActive(false);
        activeCamera = null;
    }

    private void AnimateCabin(float time)
    {
        float glow = Pulse(time, .25f, .85f) * 2.5f + Pulse(time, 1.15f, 2.4f) * 4f;
        litCabin.SetColor(Emission, CabinGlow * (.12f * glow));
        cabin.SetPropertyBlock(litCabin);
        if (!frontWindow && glow > 0f)
        {
            frontWindow = Window("Переднее окно", new Vector3(0f, .12f, -.503f), new Vector3(.75f, .54f, .012f));
            sideWindow = Window("Боковое окно", new Vector3(.503f, .12f, 0f), new Vector3(.012f, .54f, .75f));
        }
        if (frontWindow)
        {
            litWindows.SetColor(Emission, CabinGlow * glow);
            frontWindow.SetPropertyBlock(litWindows);
            sideWindow.SetPropertyBlock(litWindows);
            frontWindow.enabled = sideWindow.enabled = glow > 0f;
        }

        float swing = Mathf.InverseLerp(1.15f, Duration, time);
        float angle = 13f * Mathf.Sin(swing * 3f * Mathf.PI) * (1f - swing);
        Quaternion tilt = Quaternion.AngleAxis(angle, Vector3.forward);
        cabin.transform.SetLocalPositionAndRotation(cabinPivot + tilt * (cabinRest - cabinPivot),
            tilt * cabinRotation);
    }

    private MeshRenderer Window(string label, Vector3 position, Vector3 scale)
    {
        var window = new GameObject(label);
        window.transform.SetParent(cabin.transform, false);
        window.transform.localPosition = position;
        window.transform.localScale = scale;
        window.AddComponent<MeshFilter>().sharedMesh = cabin.GetComponent<MeshFilter>().sharedMesh;
        var renderer = window.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = cabin.sharedMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    private void AnimateYard(float time)
    {
        if (!yardLight) BuildYardLight();

        float sweep = Mathf.SmoothStep(0f, 1f, time / Duration);
        Vector3 position = new Vector3(Mathf.Lerp(-6.5f, 6.5f, sweep), 3.4f, -5.3f);
        Vector3 target = new Vector3(Mathf.Lerp(-3.1f, 3.1f, sweep), .85f, -.3f);
        yardLight.transform.SetLocalPositionAndRotation(position, Quaternion.LookRotation(target - position));
        yardLight.intensity = 2300f * Pulse(time, .05f, 2.95f);
        yardLight.enabled = true;
        shadow.gameObject.SetActive(true);
    }

    private void BuildYardLight()
    {
        var lamp = new GameObject("Свет вдоль ограды");
        lamp.transform.SetParent(yard, false);
        yardLight = lamp.AddComponent<Light>();
        yardLight.type = LightType.Spot;
        yardLight.spotAngle = 56f;
        yardLight.innerSpotAngle = 28f;
        yardLight.range = 12f;
        yardLight.lightUnit = LightUnit.Candela;
        yardLight.color = new Color(1f, .85f, .63f);
        var lightData = lamp.AddComponent<HDAdditionalLightData>();
        lightData.EnableShadows(true);
        lightData.SetShadowResolutionOverride(true);
        lightData.SetShadowResolution(512);

        shadow = new GameObject("Тень на контейнерах").transform;
        shadow.SetParent(yard, false);
        shadow.localPosition = new Vector3(.35f, .35f, -2.05f);
        ShadowPart(PrimitiveType.Sphere, "Голова", new Vector3(0f, 1.61f, 0f), new Vector3(.29f, .35f, .28f));
        ShadowPart(PrimitiveType.Capsule, "Корпус", new Vector3(0f, 1.13f, 0f), new Vector3(.48f, .32f, .26f));
        for (int side = -1; side <= 1; side += 2)
        {
            ShadowPart(PrimitiveType.Capsule, "Рука", new Vector3(side * .25f, 1.06f, 0f),
                new Vector3(.15f, .32f, .17f), side * 12f);
            ShadowPart(PrimitiveType.Capsule, "Нога", new Vector3(side * .12f, .43f, 0f),
                new Vector3(.2f, .43f, .22f), side * 5f);
        }
    }

    private void ShadowPart(PrimitiveType type, string label, Vector3 position, Vector3 scale, float tilt = 0f)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = label;
        part.transform.SetParent(shadow, false);
        part.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 0f, tilt));
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        part.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    private static float Pulse(float time, float start, float end) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, start + .16f, time)) *
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end, end - .23f, time));
}
