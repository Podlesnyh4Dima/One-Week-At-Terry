using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

internal sealed class ParkNightEasterEggs
{
    private const float FlashlightSeconds = 1.35f;
    private const float StationSeconds = .55f;
    private const float CircusDawnSeconds = 2f, CircusSeconds = 3.25f;
    private const int CameraEffectVolumeLayer = 25;

    private readonly Transform owner;
    private readonly Material figureMaterial;
    private readonly System.Random random = new();
    private readonly System.Collections.Generic.HashSet<int> seenAttractions = new();
    private ParkAttractionEasterEgg attraction;
    private bool flashlightSeen, stationSeen, circusSeen;
    private Light ghostBeam;
    private double flashlightStarted, cameraEffectStarted;
    private Vector3 litPoint, beamRight;
    private float beamIntensity;
    private GameObject stationDay, circus, circusDay, activeCameraEffect;
    private VolumeProfile stationProfile, circusProfile;
    private Transform wavingArm;
    private Transform leftCurtain, rightCurtain;
    private GameObject fallenChair;
    private AudioSource applause;
    private AudioClip applauseClip;
    private HDAdditionalCameraData activeCameraData;
    private LayerMask previousVolumeMask;
    private HDAdditionalCameraData.ClearColorMode previousClearMode;

    internal ParkNightEasterEggs(Transform owner, Material figureMaterial)
    {
        this.owner = owner;
        this.figureMaterial = figureMaterial;
    }

    internal void TryShowFlashlight(Light source, double now)
    {
        if (flashlightSeen || random.NextDouble() >= .12 ||
            !Physics.Raycast(source.transform.position, source.transform.forward, out RaycastHit hit,
                source.range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;

        if (!ghostBeam)
        {
            var lamp = new GameObject("Чужой фонарь");
            lamp.transform.SetParent(owner, false);
            ghostBeam = lamp.AddComponent<Light>();
            ghostBeam.type = LightType.Spot;
            lamp.AddComponent<HDAdditionalLightData>();
            ghostBeam.lightUnit = source.lightUnit;
            ghostBeam.range = source.range;
            ghostBeam.spotAngle = 33f;
            ghostBeam.innerSpotAngle = 17f;
            ghostBeam.color = source.color;
            ghostBeam.shadows = source.shadows;
        }

        flashlightSeen = true;
        flashlightStarted = now;
        litPoint = hit.point;
        beamRight = source.transform.right;
        beamIntensity = source.intensity * .48f;
        ghostBeam.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        ghostBeam.intensity = beamIntensity;
        ghostBeam.enabled = true;
    }

    internal void TryShowStation(Camera camera, double now)
    {
        if (stationSeen || !camera || random.NextDouble() >= .18) return;
        if (!stationDay) BuildStation(camera);

        stationSeen = true;
        PoseWave(0f);
        ShowCameraEffect(camera, stationDay, now);
    }

    internal void TryShowCircus(Camera camera, double now)
    {
        if (circusSeen || !camera || random.NextDouble() >= .12) return;
        if (!circus) BuildCircus(camera);

        circusSeen = true;
        circusDay.SetActive(true);
        fallenChair.SetActive(false);
        ShowCameraEffect(camera, circus, now);
        applause.Play();
    }

    internal void TryShowAttraction(int channel, Camera camera, double now)
    {
        if (!ParkAttractionEasterEgg.Supports(channel) || !camera || seenAttractions.Contains(channel) ||
            random.NextDouble() >= .10) return;
        HideCameraEffect();
        attraction = new ParkAttractionEasterEgg(channel, camera, figureMaterial, now);
        seenAttractions.Add(channel);
    }

    private void ShowCameraEffect(Camera camera, GameObject effect, double now)
    {
        HideCameraEffect();
        activeCameraEffect = effect;
        cameraEffectStarted = now;
        activeCameraData = camera.GetComponent<HDAdditionalCameraData>();
        previousVolumeMask = activeCameraData.volumeLayerMask;
        previousClearMode = activeCameraData.clearColorMode;
        activeCameraData.volumeLayerMask |= 1 << CameraEffectVolumeLayer;
        activeCameraData.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
        activeCameraEffect.SetActive(true);
    }

    internal void Tick(double now, bool flashlightVisible, bool cameraEffectVisible)
    {
        if (ghostBeam && ghostBeam.enabled)
        {
            float elapsed = (float)(now - flashlightStarted);
            if (!flashlightVisible || elapsed >= FlashlightSeconds) HideFlashlight();
            else
            {
                float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.85f, FlashlightSeconds, elapsed));
                ghostBeam.transform.LookAt(litPoint + beamRight * (sweep * 3f));
                ghostBeam.intensity = beamIntensity * (1f - sweep);
            }
        }

        if (attraction != null && (!cameraEffectVisible || !attraction.Tick(now)))
            HideCameraEffect();
        if (!activeCameraEffect) return;
        float cameraElapsed = (float)(now - cameraEffectStarted);
        if (!cameraEffectVisible) HideCameraEffect();
        else if (activeCameraEffect == stationDay)
        {
            if (cameraElapsed >= StationSeconds) HideCameraEffect();
            else PoseWave(cameraElapsed);
        }
        else if (cameraElapsed >= CircusSeconds) HideCameraEffect();
        else if (cameraElapsed < CircusDawnSeconds)
        {
            float sway = Mathf.Sin(cameraElapsed * 7f);
            leftCurtain.localRotation = Quaternion.Euler(0f, -9f + 6f * sway, 4f * sway);
            rightCurtain.localRotation = Quaternion.Euler(0f, 9f - 6f * sway, 4f * sway);
        }
        else if (circusDay.activeSelf)
        {
            circusDay.SetActive(false);
            fallenChair.SetActive(true);
            RestoreCamera();
        }
    }

    internal void HideFlashlight()
    {
        if (ghostBeam) ghostBeam.enabled = false;
    }

    internal void HideCameraEffect()
    {
        attraction?.Dispose();
        attraction = null;
        if (activeCameraEffect) activeCameraEffect.SetActive(false);
        activeCameraEffect = null;
        RestoreCamera();
    }

    private void RestoreCamera()
    {
        if (activeCameraData)
        {
            activeCameraData.volumeLayerMask = previousVolumeMask;
            activeCameraData.clearColorMode = previousClearMode;
        }
        activeCameraData = null;
    }

    internal void Clear()
    {
        HideFlashlight();
        HideCameraEffect();
    }

    internal void Dispose()
    {
        Clear();
        if (ghostBeam) Object.Destroy(ghostBeam.gameObject);
        if (stationDay) Object.Destroy(stationDay);
        if (applauseClip) Object.Destroy(applauseClip);
        if (circus) Object.Destroy(circus);
        DestroyProfile(stationProfile);
        DestroyProfile(circusProfile);
    }

    private static void DestroyProfile(VolumeProfile profile)
    {
        if (!profile) return;
        foreach (VolumeComponent component in profile.components) Object.Destroy(component);
        Object.Destroy(profile);
    }

    private static VolumeProfile BuildDaylight(GameObject root, float ev, Color horizon, float skyBrightness)
    {
        root.layer = CameraEffectVolumeLayer;
        var volume = root.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1100;
        var dayProfile = volume.profile;
        var exposure = dayProfile.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(ev);
        var environment = dayProfile.Add<VisualEnvironment>();
        environment.skyType.Override((int)SkyType.Gradient);
        environment.cloudType.Override(0);
        var sky = dayProfile.Add<GradientSky>();
        sky.top.Override(new Color(.29f, .52f, .83f));
        sky.middle.Override(horizon);
        sky.bottom.Override(new Color(.56f, .6f, .61f));
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
        sky.multiplier.Override(skyBrightness);
        return dayProfile;
    }

    private void BuildStation(Camera camera)
    {
        stationDay = new GameObject("Лишний кадр");
        stationDay.SetActive(false);
        stationDay.transform.SetParent(camera.transform.parent, false);
        stationProfile = BuildDaylight(stationDay, 7.5f, new Color(.69f, .8f, .91f), 65f);
        AddDaylight(stationDay.transform, "Солнце", new Vector3(44f, -115f, 0f), new Color(1f, .87f, .69f), 2500f);
        AddDaylight(stationDay.transform, "Свет неба", new Vector3(62f, 42f, 0f), new Color(.62f, .76f, 1f), 850f);

        var child = new GameObject("Ребёнок на платформе").transform;
        child.SetParent(stationDay.transform, false);
        // The camera looks diagonally across this open part of the platform.
        child.localPosition = new Vector3(2.8f, .025f, -5.3f);
        Vector3 facing = camera.transform.position - child.position;
        child.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, Vector3.up));
        Color skin = new Color(.86f, .62f, .43f);
        Color coat = new Color(.69f, .21f, .095f);
        Color trousers = new Color(.12f, .18f, .26f);
        FigurePart(child, "Голова", new Vector3(0f, 1.23f, 0f), new Vector3(.29f, .33f, .27f), skin);
        FigurePart(child, "Волосы", new Vector3(0f, 1.34f, -.025f), new Vector3(.3f, .17f, .27f), new Color(.19f, .1f, .065f));
        FigurePart(child, "Куртка", new Vector3(0f, .84f, 0f), new Vector3(.4f, .53f, .26f), coat);
        FigurePart(child, "Левая рука", new Vector3(-.235f, .81f, 0f), new Vector3(.14f, .43f, .14f), coat);
        foreach (float x in new[] { -.095f, .095f })
        {
            FigurePart(child, "Штанина", new Vector3(x, .32f, 0f), new Vector3(.16f, .59f, .18f), trousers);
            FigurePart(child, "Ботинок", new Vector3(x, .07f, .045f), new Vector3(.17f, .14f, .27f), trousers);
        }
        wavingArm = new GameObject("Поднятая рука").transform;
        wavingArm.SetParent(child, false);
        wavingArm.localPosition = new Vector3(.21f, 1.01f, 0f);
        FigurePart(wavingArm, "Рукав", new Vector3(0f, .16f, 0f), new Vector3(.14f, .36f, .14f), coat);
        FigurePart(wavingArm, "Ладонь", new Vector3(0f, .36f, 0f), new Vector3(.115f, .15f, .09f), skin);
    }

    private void BuildCircus(Camera camera)
    {
        circus = new GameObject("Репетиция рассвета");
        circus.SetActive(false);
        circus.transform.SetParent(camera.transform.parent, false);
        circusDay = new GameObject("Рассвет у шатра");
        circusDay.transform.SetParent(circus.transform, false);
        circusProfile = BuildDaylight(circusDay, 6.5f, new Color(1f, .59f, .33f), 34f);
        AddDaylight(circusDay.transform, "Рассвет", new Vector3(18f, -38f, 0f), new Color(1f, .63f, .36f), 1150f);
        AddDaylight(circusDay.transform, "Свет неба", new Vector3(56f, 32f, 0f), new Color(.58f, .71f, 1f), 410f);

        var stageLight = new GameObject("Свет из шатра");
        stageLight.transform.SetParent(circusDay.transform, false);
        stageLight.transform.localPosition = new Vector3(0f, 3.55f, -6.5f);
        stageLight.transform.localRotation = Quaternion.Euler(60f, 180f, 0f);
        var spot = stageLight.AddComponent<Light>();
        spot.type = LightType.Spot;
        stageLight.AddComponent<HDAdditionalLightData>();
        spot.lightUnit = LightUnit.Candela;
        spot.intensity = 4700f;
        spot.color = new Color(1f, .66f, .39f);
        spot.range = 10f;
        spot.spotAngle = 76f;
        leftCurtain = BuildCurtain(-1f);
        rightCurtain = BuildCurtain(1f);

        fallenChair = new GameObject("Опрокинутый стул");
        fallenChair.transform.SetParent(circus.transform, false);
        fallenChair.transform.localPosition = new Vector3(.35f, .27f, -7.9f);
        fallenChair.transform.localRotation = Quaternion.Euler(-78f, -18f, 0f);
        Color wood = new Color(.57f, .29f, .12f);
        Transform chair = fallenChair.transform;
        PropPart(chair, "Сиденье", new Vector3(0f, .5f, 0f), new Vector3(.68f, .09f, .62f), wood);
        PropPart(chair, "Спинка", new Vector3(0f, .95f, -.26f), new Vector3(.64f, .28f, .09f), wood);
        foreach (float x in new[] { -.27f, .27f })
        {
            PropPart(chair, "Передняя ножка", new Vector3(x, .25f, .24f), new Vector3(.095f, .5f, .095f), wood);
            PropPart(chair, "Задняя ножка", new Vector3(x, .52f, -.26f), new Vector3(.095f, 1.04f, .095f), wood);
        }

        applause = circusDay.AddComponent<AudioSource>();
        applause.playOnAwake = false;
        applauseClip = ParkNightShift.CreateApplause();
        applause.clip = applauseClip;
        applause.volume = .65f;
    }

    private Transform BuildCurtain(float side)
    {
        var curtain = new GameObject("Полотнище у входа").transform;
        curtain.SetParent(circusDay.transform, false);
        curtain.localPosition = new Vector3(side * 1.34f, 3.42f, -6.68f);
        for (int i = 0; i < 4; i++)
        {
            Color red = i % 2 == 0 ? new Color(.47f, .045f, .055f) : new Color(.28f, .02f, .03f);
            PropPart(curtain, "Складка", new Vector3(-side * (.08f + .16f * i), -1.5f, 0f),
                new Vector3(.17f, 3f, .13f), red);
        }
        return curtain;
    }

    private static void AddDaylight(Transform root, string label, Vector3 rotation, Color color, float lux)
    {
        var source = new GameObject(label);
        source.transform.SetParent(root, false);
        source.transform.rotation = Quaternion.Euler(rotation);
        var light = source.AddComponent<Light>();
        light.type = LightType.Directional;
        source.AddComponent<HDAdditionalLightData>();
        light.lightUnit = LightUnit.Lux;
        light.color = color;
        light.intensity = lux;
    }

    private void FigurePart(Transform parent, string label, Vector3 position, Vector3 size, Color color)
        => AddPart(parent, label, position, size, color, PrimitiveType.Sphere, parent.gameObject.layer);

    private void PropPart(Transform parent, string label, Vector3 position, Vector3 size, Color color)
        => AddPart(parent, label, position, size, color, PrimitiveType.Cube, ParkMascots.SurveillanceLayer);

    private void AddPart(Transform parent, string label, Vector3 position, Vector3 size, Color color,
        PrimitiveType shape, int layer)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = label;
        part.layer = layer;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = figureMaterial;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(tint);
    }

    private void PoseWave(float elapsed)
    {
        wavingArm.localRotation = Quaternion.Euler(0f, 0f, -31f + 24f * Mathf.Sin(elapsed * 17f));
    }
}
