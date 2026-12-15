using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public sealed class ParkBusPostNight : MonoBehaviour
{
    private enum Beat { Waiting, Arriving, AtStop, Greeting, Leaving }
    private const float EyeHeight = 1.58f;
    private const float WalkSpeed = 3.1f;
    private const float SidewalkHeight = .20f;
    private const float RoadHeight = .15f;
    private const float CurbZ = -62f;
    private const float BusApproachDistance = 34f;
    private const float WayfindingHintDelay = 14f;

    private static readonly Color Ink = new Color32(16, 25, 30, 240);
    private static readonly Color Paper = new Color32(234, 237, 224, 255);
    private static readonly Color Steel = new Color32(55, 74, 79, 255);
    private static readonly Color Cream = new Color32(214, 208, 177, 255);
    private static readonly Color Rubber = new Color32(35, 38, 40, 255);
    private static readonly Color Glass = new Color32(62, 87, 100, 255);
    private static readonly Color Stripe = new Color32(123, 58, 45, 255);
    private static readonly Color SignBlue = new Color32(36, 90, 127, 255);
    // The full arrival lane fits between the railway and the south fence.
    private static readonly Vector3 Seated = new(-13.6f, SidewalkHeight + 1.22f, -56.75f);
    private static readonly Vector3 BusStop = new(Seated.x - 2.7f, RoadHeight - .06f, -63.86f);
    private static readonly Vector3 DoorApproach = BusStop + new Vector3(2.67f, 0, 2.45f);

    private Beat beat;
    private Transform street, bus, doorLeft, doorRight, thermos;
    private CharacterController walker;
    private PostNightFootsteps footsteps;
    private BoxCollider trafficBoundary;
    private Camera surveillance;
    private RenderTexture feed;
    private Material surface;
    private VolumeProfile dawn;
    private AudioSource engine, driver;
    private AudioClip engineLoop, greeting;
    private Vector3 thermosRest;
    private float elapsed, approachTime, fade = 1, drinkRemaining, yaw = 252, pitch, fallSpeed;
    private bool tablet, drank, waitingForBus, seated, changingSeat, pointerMode;
    private GUIStyle title, caption, button;
    private Vector3 StandingEye => walker.transform.position + Vector3.up * EyeHeight;
    private Vector3 Feet => walker.transform.position;
    private bool OnFoot => !seated && !changingSeat;
    private bool NearBench => Mathf.Abs(Feet.x - Seated.x) <= .95f &&
        Feet.z <= Seated.z - .1f && Feet.z >= Seated.z - 1.68f;
    private bool CanBoard => beat == Beat.AtStop && OnFoot &&
        Feet.z >= DoorApproach.z - .95f && Feet.z <= CurbZ + .9f &&
        Mathf.Abs(Feet.x - DoorApproach.x) <= .85f;

    public void Begin(ParkRunController player)
    {
        surface = player.PostSeat(0).parent.GetComponentInChildren<Renderer>().sharedMaterial;
        surveillance = player.PostCamera(0);
        street = new GameObject("Остановка за парком").transform;
        street.SetParent(transform.parent, false);
        BuildStreet();
        BuildBus();
        LightDawn();

        var body = new GameObject("Игрок у остановки");
        body.transform.SetParent(street, false);
        body.transform.position = new Vector3(0, .1f, -44.62f);
        walker = body.AddComponent<CharacterController>();
        walker.height = 1.75f;
        walker.radius = .29f;
        walker.center = Vector3.up * (walker.height * .5f);
        walker.skinWidth = .035f;
        walker.stepOffset = .25f;
        walker.minMoveDistance = 0;
        footsteps = new PostNightFootsteps(PostNightFootsteps.CreateSource(body, .82f));
        GetComponent<Camera>().nearClipPlane = .07f;

        thermos = new GameObject("Термос").transform;
        thermos.SetParent(transform, false);
        thermosRest = new Vector3(.35f, -.34f, .61f);
        thermos.localPosition = thermosRest;
        thermos.localRotation = Quaternion.Euler(0, 0, -14);
        Part(thermos, "Корпус", PrimitiveType.Cylinder, Vector3.zero, new Vector3(.083f, .135f, .083f), Steel, solid: false);
        Part(thermos, "Крышка", PrimitiveType.Cylinder, new Vector3(0, .145f, 0), new Vector3(.089f, .017f, .089f), Cream, solid: false);
        thermos.gameObject.SetActive(false);
        transform.SetPositionAndRotation(StandingEye, Quaternion.Euler(pitch, yaw, 0));
        Physics.SyncTransforms();
        UpdateCursor();
    }

    private void BuildStreet()
    {
        const float sidewalkStart = -45f;
        const float railApproach = -58.3f;
        const float railExit = -61.62f;
        const float farRoadEdge = -65.8f;
        float roadCenter = (CurbZ + farRoadEdge) * .5f;
        Part(street, "Обочина", PrimitiveType.Cube, new Vector3(0, -.24f, -60), new Vector3(120, .4f, 30), new Color32(85, 88, 66, 255));
        Color pavement = new Color32(125, 125, 114, 255);
        Part(street, "Тротуар", PrimitiveType.Cube, new Vector3(0, SidewalkHeight - .12f, (sidewalkStart + railApproach) * .5f),
            new Vector3(120, .24f, sidewalkStart - railApproach), pavement);
        Part(street, "Переход через пути", PrimitiveType.Cube, new Vector3(Seated.x, .17f, (railApproach + railExit) * .5f),
            new Vector3(3.2f, .23f, railApproach - railExit), new Color32(104, 92, 75, 255));
        Part(street, "Бордюр у автобуса", PrimitiveType.Cube, new Vector3(0, SidewalkHeight - .12f, (railExit + CurbZ) * .5f),
            new Vector3(120, .24f, railExit - CurbZ), pavement);
        Part(street, "Асфальт", PrimitiveType.Cube, new Vector3(0, RoadHeight - .08f, roadCenter),
            new Vector3(120, .16f, CurbZ - farRoadEdge), Rubber);
        for (int i = -9; i <= 9; i++)
            Part(street, "Разметка", PrimitiveType.Cube, new Vector3(i * 6, RoadHeight + .008f, roadCenter),
                new Vector3(2.6f, .012f, .09f), Cream, solid: false);

        Boundary("Граница у входа", new Vector3(-5, 1.5f, -42), new Vector3(38, 3, .25f));
        Boundary("Граница за дорогой", new Vector3(-5, 1.5f, farRoadEdge), new Vector3(38, 3, .25f));
        Boundary("Левая граница улицы", new Vector3(-24, 1.5f, -53.9f), new Vector3(.25f, 3, 23.8f));
        Boundary("Правая граница улицы", new Vector3(14, 1.5f, -53.9f), new Vector3(.25f, 3, 23.8f));
        trafficBoundary = Boundary("Граница проезжей части", new Vector3(-5, 1.5f, CurbZ), new Vector3(38, 3, .15f));

        var shelter = new GameObject("Навес и лавка").transform;
        shelter.SetParent(street, false);
        shelter.localPosition = new Vector3(Seated.x, SidewalkHeight, Seated.z + .32f);
        for (int side = -1; side <= 1; side += 2)
        {
            Part(shelter, "Стойка навеса", PrimitiveType.Cube, new Vector3(side * 1.65f, 1.28f, .54f), new Vector3(.09f, 2.45f, .09f), Steel);
            Part(shelter, "Ножка лавки", PrimitiveType.Cube, new Vector3(side * .91f, .32f, 0), new Vector3(.08f, .41f, .4f), Steel);
        }
        Part(shelter, "Задняя стенка", PrimitiveType.Cube, new Vector3(0, 1.55f, .55f), new Vector3(3.24f, 1.52f, .08f), Glass);
        Part(shelter, "Крыша навеса", PrimitiveType.Cube, new Vector3(0, 2.53f, -.22f), new Vector3(3.63f, .12f, 1.8f), Steel);
        Part(shelter, "Сиденье", PrimitiveType.Cube, new Vector3(0, .54f, 0), new Vector3(2.17f, .11f, .44f), new Color32(134, 101, 73, 255));
        var sign = new GameObject("Знак автобусной остановки").transform;
        sign.SetParent(street, false);
        sign.localPosition = new Vector3(Seated.x - 3.4f, SidewalkHeight, railApproach + .55f);
        Part(sign, "Столб остановки", PrimitiveType.Cube, new Vector3(0, 1.15f, 0), new Vector3(.065f, 2.3f, .065f), Steel);
        Part(sign, "Знак остановки", PrimitiveType.Cube, new Vector3(0, 2.28f, 0), new Vector3(.50f, .52f, .09f), SignBlue);
        BusSymbol(sign, new Vector3(0, 2.29f, .053f), .95f, 1f);
        BusSymbol(sign, new Vector3(0, 2.29f, -.053f), .95f, -1f);

        Vector3 gate = new(0, 0, -44.62f);
        Vector3 firstSign = new(-2.20f, SidewalkHeight, -46.20f);
        Vector3 turnSign = new(-11.45f, SidewalkHeight, -49.35f);
        DirectionSign(firstSign, gate, turnSign);
        DirectionSign(turnSign, firstSign, Seated);
    }

    private void DirectionSign(Vector3 position, Vector3 approach, Vector3 destination)
    {
        var sign = new GameObject("Указатель к остановке").transform;
        sign.SetParent(street, false);
        sign.localPosition = position;
        sign.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(position - approach, Vector3.up));
        Part(sign, "Стойка указателя", PrimitiveType.Cube, new Vector3(0, .92f, 0), new Vector3(.058f, 1.84f, .058f), Steel);
        Part(sign, "Синий щит", PrimitiveType.Cube, new Vector3(0, 1.77f, 0), new Vector3(.75f, .37f, .075f), SignBlue);
        Vector3 travel = Vector3.ProjectOnPlane(destination - position, Vector3.up).normalized;
        Vector3 onward = Vector3.ProjectOnPlane(position - approach, Vector3.up).normalized;
        float side = Vector3.Dot(travel, -sign.right);
        Vector3 arrow = Mathf.Abs(side) < .35f && Vector3.Dot(travel, onward) > 0
            ? Vector3.up : Vector3.right * -Mathf.Sign(side);
        BusSymbol(sign, new Vector3(.155f, 1.77f, -.043f), .87f, -1f);
        Vector3 middle = new(-.155f, 1.77f, -.047f);
        Vector3 tip = middle + arrow * .103f;
        Vector3 cross = new(-arrow.y, arrow.x, 0);
        SignStroke(sign, middle - arrow * .095f, tip);
        SignStroke(sign, tip, tip - arrow * .072f + cross * .053f);
        SignStroke(sign, tip, tip - arrow * .072f - cross * .053f);
    }

    private void SignStroke(Transform sign, Vector3 start, Vector3 end)
    {
        Vector3 stroke = end - start;
        Transform line = Part(sign, "Стрелка", PrimitiveType.Cube, (start + end) * .5f,
            new Vector3(stroke.magnitude + .014f, .029f, .008f), Cream, solid: false);
        line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(stroke.y, stroke.x) * Mathf.Rad2Deg);
    }

    private void BusSymbol(Transform sign, Vector3 centre, float scale, float face)
    {
        Part(sign, "Силуэт автобуса", PrimitiveType.Cube, centre,
            new Vector3(.235f, .14f, .009f) * scale, Cream, solid: false);
        for (int side = -1; side <= 1; side += 2)
        {
            Part(sign, "Окно автобуса", PrimitiveType.Cube, centre + new Vector3(side * .049f, .024f, face * .009f) * scale,
                new Vector3(.075f, .052f, .008f) * scale, SignBlue, solid: false);
            Part(sign, "Колесо автобуса", PrimitiveType.Cube, centre + new Vector3(side * .069f, -.073f, 0) * scale,
                new Vector3(.045f, .038f, .009f) * scale, Cream, solid: false);
        }
    }

    private BoxCollider Boundary(string boundaryName, Vector3 position, Vector3 size)
    {
        var boundary = new GameObject(boundaryName).AddComponent<BoxCollider>();
        boundary.transform.SetParent(street, false);
        boundary.transform.localPosition = position;
        boundary.size = size;
        return boundary;
    }

    private void BuildBus()
    {
        bus = new GameObject("Первый автобус").transform;
        bus.SetParent(street, false);
        Part(bus, "Кузов", PrimitiveType.Cube, new Vector3(-1.25f, 1, 0), new Vector3(6.2f, 1.25f, 2.45f), Cream);
        Part(bus, "Полоса", PrimitiveType.Cube, new Vector3(-1.25f, 1.16f, 0), new Vector3(6.21f, .24f, 2.47f), Stripe, solid: false);
        Part(bus, "Салон", PrimitiveType.Cube, new Vector3(-1.25f, 2.07f, 0), new Vector3(6.2f, 1.15f, 2.32f), Glass);
        Part(bus, "Кабина водителя", PrimitiveType.Cube, new Vector3(3.9f, 1, 0), new Vector3(.9f, 1.25f, 2.45f), Cream);
        Part(bus, "Окна кабины", PrimitiveType.Cube, new Vector3(3.9f, 2.07f, 0), new Vector3(.9f, 1.15f, 2.32f), Glass);
        Part(bus, "Крыша", PrimitiveType.Cube, new Vector3(0, 2.7f, 0), new Vector3(8.68f, .2f, 2.46f), Cream);
        Part(bus, "Лобовое стекло", PrimitiveType.Cube, new Vector3(4.29f, 2.07f, 0), new Vector3(.08f, .96f, 2.29f), Glass);
        Part(bus, "Бампер", PrimitiveType.Cube, new Vector3(4.38f, .57f, 0), new Vector3(.17f, .28f, 2.38f), Steel);
        for (int i = 0; i < 5; i++)
            Part(bus, "Стойка окна", PrimitiveType.Cube, new Vector3(-4.3f + i * 1.22f, 2.08f, 0), new Vector3(.1f, 1.1f, 2.39f), Cream);
        for (int side = -1; side <= 1; side += 2)
        {
            foreach (float axle in new[] { -2.63f, 3.86f })
            {
                var wheel = Part(bus, "Колесо", PrimitiveType.Cylinder, new Vector3(axle, .57f, side * 1.11f), new Vector3(1.02f, .18f, 1.02f), Rubber);
                wheel.localRotation = Quaternion.Euler(90, 0, 0);
            }
            Part(bus, "Фара", PrimitiveType.Cube, new Vector3(4.36f, .91f, side * .88f), new Vector3(.08f, .25f, .35f), new Color32(255, 221, 145, 255), solid: false);
        }
        Part(bus, "Нижняя ступенька", PrimitiveType.Cube, new Vector3(2.67f, .23f, 1.08f), new Vector3(1.54f, .15f, .52f), Steel);
        Part(bus, "Пол у входа", PrimitiveType.Cube, new Vector3(2.67f, .48f, .16f), new Vector3(1.64f, .18f, 1.4f), Steel);
        Part(bus, "Дальняя стенка у входа", PrimitiveType.Cube, new Vector3(2.67f, 1.52f, -.61f), new Vector3(1.64f, 2.2f, .14f), Cream);
        foreach (float x in new[] { 1.91f, 3.43f })
            Part(bus, "Стойка входа", PrimitiveType.Cube, new Vector3(x, 1.55f, 1.19f), new Vector3(.08f, 2f, .08f), Cream, solid: false);
        Part(bus, "Перемычка входа", PrimitiveType.Cube, new Vector3(2.67f, 2.55f, 1.19f), new Vector3(1.6f, .08f, .08f), Cream, solid: false);
        doorLeft = Part(bus, "Левая створка", PrimitiveType.Cube, new Vector3(2.31f, 1.55f, 1.26f), new Vector3(.72f, 1.93f, .06f), Steel);
        doorRight = Part(bus, "Правая створка", PrimitiveType.Cube, new Vector3(3.03f, 1.55f, 1.26f), new Vector3(.72f, 1.93f, .06f), Steel);
        foreach (Transform leaf in new[] { doorLeft, doorRight })
            Part(leaf, "Стекло двери", PrimitiveType.Cube, new Vector3(0, .18f, .52f), new Vector3(.73f, .53f, .12f), Glass, solid: false);

        engine = bus.gameObject.AddComponent<AudioSource>();
        engine.spatialBlend = 1;
        engine.minDistance = 4;
        engine.loop = true;
        engine.clip = engineLoop = CreateEngineLoop();
        driver = bus.gameObject.AddComponent<AudioSource>();
        driver.spatialBlend = 1;
        driver.minDistance = 4;
        greeting = Resources.Load<AudioClip>("FirstBusGreeting");
        bus.gameObject.SetActive(false);
    }

    private void LightDawn()
    {
        GetComponent<HDAdditionalCameraData>().clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
        surveillance.GetComponent<HDAdditionalCameraData>().clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
        var volume = street.gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1100;
        dawn = volume.profile;
        var exposure = dawn.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(9.2f);
        var environment = dawn.Add<VisualEnvironment>();
        environment.skyType.Override((int)SkyType.Gradient);
        environment.cloudType.Override(0);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        var sky = dawn.Add<GradientSky>();
        sky.top.Override(new Color(.29f, .51f, .72f));
        sky.middle.Override(new Color(.88f, .65f, .49f));
        sky.bottom.Override(new Color(.40f, .43f, .46f));
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
        sky.multiplier.Override(450f);
        var fog = dawn.Add<Fog>();
        fog.enabled.Override(true);
        fog.enableVolumetricFog.Override(false);
        fog.meanFreePath.Override(68);
        fog.colorMode.Override(FogColorMode.ConstantColor);
        fog.color.Override(new Color(.59f, .64f, .68f));
        foreach (Light existing in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (existing.type == LightType.Directional) existing.enabled = false;
        Light sun = CreateDawnLight("Утреннее солнце", LightType.Directional, LightUnit.Lux, 7600, new Color(1f, .86f, .73f));
        sun.transform.rotation = Quaternion.Euler(34, -128, 0);
        sun.shadows = LightShadows.Soft;
        sun.GetComponent<HDAdditionalLightData>().angularDiameter = 2.7f;

        Light skyFill = CreateDawnLight("Рассеянный свет неба", LightType.Directional, LightUnit.Lux, 2000, new Color(.71f, .83f, 1f));
        skyFill.transform.rotation = Quaternion.Euler(26, 52, 0);

        Light shelterFill = CreateDawnLight("Отражённый свет у навеса", LightType.Point, LightUnit.Candela, 1600, new Color(.85f, .92f, 1f));
        shelterFill.transform.localPosition = Seated + new Vector3(.4f, 1.15f, -2f);
        shelterFill.range = 10f;
    }

    private Light CreateDawnLight(string lightName, LightType type, LightUnit unit, float intensity, Color color)
    {
        var light = new GameObject(lightName).AddComponent<Light>();
        light.transform.SetParent(street, false);
        light.type = type;
        light.gameObject.AddComponent<HDAdditionalLightData>();
        light.lightUnit = unit;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.None;
        return light;
    }

    private Transform Part(Transform parent, string partName, PrimitiveType shape, Vector3 position, Vector3 size, Color color, bool solid = true)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        if (!solid) part.GetComponent<Collider>().enabled = false;
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = surface;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(properties);
        return part.transform;
    }

    private static AudioClip CreateEngineLoop()
    {
        const int rate = 22050;
        var samples = new float[rate];
        for (int i = 0; i < samples.Length; i++)
        {
            float phase = i * (2 * Mathf.PI / rate);
            samples[i] = (.22f * Mathf.Sin(37 * phase) + .09f * Mathf.Sin(74 * phase) +
                .06f * Mathf.Sin(111 * phase)) * (.79f + .21f * Mathf.Cos(7 * phase));
        }
        var clip = AudioClip.Create("Холостой ход автобуса", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void Update()
    {
        if (ParkSkipInput.DevelopmentPressed)
        {
            StopAllCoroutines();
            FinishSegment();
            return;
        }
        float delta = Time.unscaledDeltaTime;
        fade = Mathf.MoveTowards(fade, beat == Beat.Leaving ? 1 : 0, delta * 1.3f);
        if (Input.GetKeyDown(KeyCode.Tab) && !tablet) pointerMode = !pointerMode;
        UpdateCursor();
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (tablet) SetTablet(false);
            else if (pointerMode) pointerMode = false;
            else if (beat != Beat.Leaving)
            {
                StopAllCoroutines();
                enabled = false;
                ParkNightShift.ReturnToMenu();
                return;
            }
        }
        if (!tablet && !changingSeat && beat != Beat.Greeting && beat != Beat.Leaving)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                yaw += Input.GetAxisRaw("Mouse X") * 3f;
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 3f, -72f, 72f);
            }
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            if (OnFoot)
                MoveOnFoot(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), delta);
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (CanBoard) StartCoroutine(Board());
                else if (seated && drinkRemaining <= 0) StartCoroutine(ChangeSeat(false));
                else if (OnFoot && NearBench) StartCoroutine(ChangeSeat(true));
            }
            if (seated && beat == Beat.Waiting && drinkRemaining <= 0)
            {
                if (Input.GetKeyDown(KeyCode.F)) Drink();
                if (Input.GetKeyDown(KeyCode.C) && drinkRemaining <= 0) SetTablet(true);
            }
        }
        if (beat != Beat.Waiting) return;
        if (!waitingForBus && Mathf.Abs(Feet.x - Seated.x) <= 3f && Feet.z < Seated.z + 2f)
            waitingForBus = true;
        if (!waitingForBus)
        {
            approachTime += delta;
            return;
        }
        elapsed += delta;
        if (drinkRemaining > 0)
        {
            drinkRemaining = Mathf.Max(0, drinkRemaining - delta);
            float lift = Mathf.Sin(Mathf.PI * drinkRemaining / 1.5f);
            thermos.localPosition = thermosRest + new Vector3(-.24f, .27f, -.31f) * lift;
        }
        if (elapsed >= 11 && drinkRemaining <= 0) StartCoroutine(Arrival());
    }

    private void UpdateCursor()
    {
        bool look = !tablet && !pointerMode && beat != Beat.Greeting && beat != Beat.Leaving;
        Cursor.lockState = look ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !look;
    }

    private void Drink()
    {
        if (drank) return;
        drank = true;
        drinkRemaining = 1.5f;
    }

    private void MoveOnFoot(Vector2 input, float delta)
    {
        delta = Mathf.Min(.05f, delta);
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 direction = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y);
        fallSpeed = walker.isGrounded ? -2f : Mathf.Max(-18f, fallSpeed - 16f * delta);
        Vector3 before = Feet;
        walker.Move((direction * WalkSpeed + Vector3.up * fallSpeed) * delta);
        if (input.sqrMagnitude > 0f) footsteps.TrackWalk(walker, before, 1.1f);
        transform.position = StandingEye;
    }

    private IEnumerator ChangeSeat(bool sit)
    {
        changingSeat = true;
        thermos.gameObject.SetActive(false);
        if (sit)
        {
            yaw = 180f;
            pitch = 4f;
        }
        yield return MoveView(sit ? Seated : StandingEye, Quaternion.Euler(pitch, yaw, 0), .38f);
        seated = sit;
        thermos.gameObject.SetActive(seated && beat == Beat.Waiting);
        changingSeat = false;
    }

    private IEnumerator Arrival()
    {
        beat = Beat.Arriving;
        SetTablet(false);
        thermos.gameObject.SetActive(false);
        bus.gameObject.SetActive(true);
        engine.Play();
        for (float time = 0; time < 5f; time += Time.unscaledDeltaTime)
        {
            float progress = time / 5f;
            bus.position = Vector3.Lerp(BusStop + Vector3.left * BusApproachDistance, BusStop, 1 - (1 - progress) * (1 - progress));
            engine.volume = Mathf.Lerp(.65f, .32f, progress);
            engine.pitch = Mathf.Lerp(1.42f, .85f, progress);
            yield return null;
        }
        bus.position = BusStop;
        Vector3 left = doorLeft.localPosition;
        Vector3 right = doorRight.localPosition;
        for (float time = 0; time < .78f; time += Time.unscaledDeltaTime)
        {
            float opening = Mathf.SmoothStep(0, 1, time / .78f) * .63f;
            doorLeft.localPosition = left + Vector3.left * opening;
            doorRight.localPosition = right + Vector3.right * opening;
            yield return null;
        }
        doorLeft.localPosition = left + Vector3.left * .63f;
        doorRight.localPosition = right + Vector3.right * .63f;
        trafficBoundary.enabled = false;
        Physics.SyncTransforms();
        beat = Beat.AtStop;
    }

    private IEnumerator Board()
    {
        beat = Beat.Greeting;
        Vector3 doorway = bus.TransformPoint(new Vector3(2.67f, 1.65f, .7f));
        yield return MoveView(transform.position, Quaternion.LookRotation(doorway - transform.position), .4f);
        if (greeting) driver.PlayOneShot(greeting, .9f);
        yield return new WaitForSecondsRealtime(greeting ? Mathf.Max(1.65f, greeting.length) : 1.65f);
        beat = Beat.Leaving;
        yield return new WaitForSecondsRealtime(.9f);
        FinishSegment();
    }

    private void FinishSegment()
    {
        enabled = false;
        if (ParkNightShift.ExtraReplay) { ParkNightShift.ReturnToMenu(); return; }
        ParkProgress.CompleteBus();
        ParkNightShift.ResumeWalk(2);
    }

    private IEnumerator MoveView(Vector3 destination, Quaternion view, float duration)
    {
        Vector3 start = transform.position;
        Quaternion facing = transform.rotation;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float progress = time / duration;
            float blend = Mathf.SmoothStep(0, 1, progress);
            transform.SetPositionAndRotation(Vector3.Lerp(start, destination, blend), Quaternion.Slerp(facing, view, blend));
            yield return null;
        }
        transform.SetPositionAndRotation(destination, view);
    }

    private void SetTablet(bool open)
    {
        tablet = open;
        if (open && !feed) feed = new RenderTexture(960, 540, 24) { name = "Камера у входа на рассвете" };
        surveillance.targetTexture = open ? feed : null;
        surveillance.enabled = open;
        thermos.gameObject.SetActive(!open && seated && beat == Beat.Waiting);
        UpdateCursor();
    }

    private void OnGUI()
    {
        if (!street) return;
        title ??= new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold };
        caption ??= new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
        button ??= new GUIStyle(GUI.skin.button) { fontSize = 17 };
        title.normal.textColor = caption.normal.textColor = button.normal.textColor = Paper;
        float scale = Mathf.Min(Screen.width / 1150f, Screen.height / 650f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));

        if (tablet)
        {
            Fill(new Rect(0, 0, width, height), Ink);
            GUI.Label(new Rect(40, 18, width - 80, 38), "КАМ 01 · Центральный вход · 06:07", title);
            GUI.DrawTexture(new Rect(40, 62, width - 80, height - 130), feed, ScaleMode.ScaleToFit, false);
            if (GUI.Button(new Rect(width / 2 - 100, height - 55, 200, 39), "Закрыть планшет", button)) SetTablet(false);
        }
        else
        {
            bool canInteract = !changingSeat && beat != Beat.Greeting && beat != Beat.Leaving;
            if (canInteract)
            {
                Fill(new Rect(23, 24, 310, 46), Ink);
                GUI.Label(new Rect(37, 28, 282, 38), "Первый автобус", title);
                if (!waitingForBus && approachTime >= WayfindingHintDelay)
                {
                    Fill(new Rect(23, 78, 310, 32), Ink);
                    GUI.Label(new Rect(30, 78, 296, 32), "Остановка по синим указателям", caption);
                }
            }
            if (canInteract && seated)
            {
                bool previousEnabled = GUI.enabled;
                GUI.enabled &= drinkRemaining <= 0;
                if (beat == Beat.Waiting)
                {
                    if (!drank && GUI.Button(new Rect(width / 2 - 325, height - 66, 210, 42), "Выпить из термоса [F]", button))
                        Drink();
                    if (GUI.Button(new Rect(width / 2 + 115, height - 66, 210, 42), "Посмотреть камеры [C]", button))
                        SetTablet(true);
                }
                if (GUI.Button(new Rect(width / 2 - 106, height - 66, 212, 42), "Встать [E]", button))
                    StartCoroutine(ChangeSeat(false));
                GUI.enabled = previousEnabled;
            }
            else if (canInteract)
            {
                Rect action = new(width / 2 - 110, height - 66, 220, 42);
                if (CanBoard)
                {
                    if (GUI.Button(action, "Сесть в автобус [E]", button)) StartCoroutine(Board());
                }
                else if (NearBench && GUI.Button(action, "Сесть на лавку [E]", button))
                    StartCoroutine(ChangeSeat(true));
            }
            if (beat == Beat.Greeting)
            {
                Rect subtitle = new(width / 2 - 160, height - 99, 320, 38);
                Fill(subtitle, Ink);
                GUI.Label(subtitle, "Водитель: Доброе утро.", caption);
            }
        }
        if (fade > 0) Fill(new Rect(0, 0, width, height), new Color(0, 0, 0, fade));
        GUI.matrix = matrix;
    }

    private static void Fill(Rect area, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDestroy()
    {
        if (surveillance && feed)
        {
            surveillance.targetTexture = null;
            surveillance.enabled = false;
        }
        if (feed) Destroy(feed);
        if (dawn) Destroy(dawn);
        if (engineLoop) Destroy(engineLoop);
        if (street) Destroy(street.gameObject);
        if (thermos) Destroy(thermos.gameObject);
    }
}
