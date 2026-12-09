using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

public sealed class ParkRecordsPostNight : MonoBehaviour
{
    private const int CameraCount = 3;
    private const float WheelPassSeconds = 3.5f;
    private const float HuntSpeed = 4.2f;
    private const float ApproachWarning = 3f;
    private static readonly Color Panel = new Color32(16, 29, 34, 242);
    private static readonly Color Accent = new Color32(144, 211, 188, 255);
    private static readonly Color BodyColor = new Color32(46, 70, 72, 255);
    private static readonly Color Dark = new Color32(25, 30, 34, 255);
    private static readonly Color CardColor = new Color32(213, 176, 110, 255);
    [SerializeField] private Material cameraMaterial;

    private sealed class Station
    {
        public int Post;
        public Transform Camera, Card;
        public Renderer Indicator;
    }

    private readonly Station[] stations = new Station[CameraCount];
    private ParkRunController player;
    private ParkNightShift shift;
    private VolumeProfile dawn;
    private Transform lid, terry;
    private AudioSource lidAudio, pathAudio;
    private AudioClip slam, steps;
    private readonly List<Vector3> pursuitLeg = new();
    private int collected, hunterPost = -1;
    private bool campaign, busy, leaving, startled, wheelOccupied, huntStarted, hunting, caught;
    private GUIStyle title, detail, note, button;
    private bool CanTravel => !busy && !leaving && !caught;
    private int ObjectivePost => collected == CameraCount ? 0 : stations[collected].Post;
    private bool AtObjective => CanTravel && !player.IsRunning && !player.IsDirecting &&
        !player.MapOpen && !player.TabletOpen && player.CurrentPost == ObjectivePost;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadSceneAsync(ParkProgress.GameScene, LoadSceneMode.Additive);
    }

    public void Begin(ParkRunController controller, ParkNightShift night)
    {
        player = controller;
        shift = night;
        campaign = !ParkNightShift.ExtraReplay && ParkProgress.PendingRecords;
        collected = campaign ? Mathf.Clamp(ParkProgress.RecordsCollected, 0, CameraCount) : 0;
        LightDawn();

        int[] route = { player.CircusPost, player.WheelPost, player.YardPost };
        for (int i = 0; i < stations.Length; i++)
            stations[i] = CreateStation(route[i], i < collected);
        BuildUtilityBox(stations[0].Camera);
        player.PreparePostNight();
        player.ObjectivePost = ObjectivePost;
    }

    private void BuildUtilityBox(Transform camera)
    {
        var box = new GameObject("Металлический ящик у шатра").transform;
        box.SetParent(transform, false);
        Vector3 position = camera.position + camera.right * .64f + camera.forward * .18f;
        position.y = player.PostSeat(player.CircusPost).parent.position.y;
        position = GroundPosition(position);
        box.SetPositionAndRotation(position, camera.rotation);
        Material material = cameraMaterial ? cameraMaterial : camera.GetComponentInChildren<Renderer>().sharedMaterial;
        Part(box, material, "Корпус ящика", new Vector3(0, .67f, 0), new Vector3(.65f, 1.34f, .46f), Dark);
        Part(box, material, "Кромка", new Vector3(0, 1.344f, 0), new Vector3(.69f, .036f, .49f), BodyColor);
        Part(box, material, "Защёлка", new Vector3(0, 1.27f, -.238f), new Vector3(.11f, .1f, .025f), BodyColor);
        lid = new GameObject("Петля крышки").transform;
        lid.SetParent(box, false);
        lid.localPosition = new Vector3(0, 1.368f, .22f);
        Part(lid, material, "Крышка", new Vector3(0, .235f, 0), new Vector3(.67f, .47f, .038f), BodyColor);
        lid.localRotation = Quaternion.Euler(collected > 0 ? -90 : -11, 0, 0);
        lidAudio = CreateEmitter("Грохот крышки", 2f, 14f);
        lidAudio.transform.position = lid.position;
        pathAudio = CreateEmitter("Шаги у колеса", 3.5f, 21f);
        slam = ParkNightShift.CreateLidSlam();
        steps = ParkNightShift.CreateCue(ParkMascot.Terry);
    }

    private AudioSource CreateEmitter(string label, float minDistance, float maxDistance)
    {
        var audio = new GameObject(label).AddComponent<AudioSource>();
        audio.transform.SetParent(transform, false);
        audio.playOnAwake = false;
        audio.spatialBlend = 1;
        audio.dopplerLevel = 0;
        audio.rolloffMode = AudioRolloffMode.Linear;
        audio.minDistance = minDistance;
        audio.maxDistance = maxDistance;
        return audio;
    }

    public bool TryTravel(int destination)
    {
        if (!CanTravel) return false;
        if (!huntStarted && (collected >= 2 || (collected == 1 && destination == player.WheelPost)))
        {
            huntStarted = true;
            StartCoroutine(WheelPass());
        }
        return !IsPassageBlocked(destination);
    }

    public bool IsPassageBlocked(int destination) => wheelOccupied && destination == player.WheelPost;
    public bool IsHunterNearby(int destination) => hunting && destination == hunterPost;

    private IEnumerator WheelPass()
    {
        wheelOccupied = true;
        terry = player.CreateMascot(ParkMascot.Terry);
        terry.SetParent(transform, true);
        player.PlaceMascot(terry, player.WheelPost, ParkMascot.Terry);
        foreach (Renderer part in terry.GetComponentsInChildren<Renderer>())
            part.shadowCastingMode = ShadowCastingMode.On;
        Vector3 centre = terry.position;
        Camera camera = player.PostCamera(player.WheelPost);
        var ground = new Plane(Vector3.up, centre);
        Vector3 from = WheelAlleyPoint(camera, ground, new Vector2(.23f, .18f), centre - terry.right * 2.45f);
        // The second point is behind the wheel support from this camera.
        Vector3 to = WheelAlleyPoint(camera, ground, new Vector2(.46f, .30f), centre + terry.right * 3.15f);
        terry.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.position - (from + to) * .5f, Vector3.up));
        terry.position = from;
        pathAudio.transform.position = Vector3.Lerp(player.PostSeat(player.CurrentPost).position,
            player.PostSeat(player.WheelPost).position, .19f);
        pathAudio.PlayOneShot(steps, .70f);
        for (float elapsed = 0; elapsed < WheelPassSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float travel = Mathf.SmoothStep(0, 1, elapsed / WheelPassSeconds);
            terry.position = Vector3.Lerp(from, to, travel) + Vector3.up * (.055f * Mathf.Abs(Mathf.Sin(elapsed * 4.3f)));
            yield return null;
        }
        wheelOccupied = false;
        hunting = true;
        hunterPost = player.WheelPost;
        pathAudio.transform.SetParent(terry, false);
        pathAudio.transform.localPosition = Vector3.up;
        terry.position = to;
        yield return MoveTerry(player.PostAlley(hunterPost));
        yield return PursuePlayer();
    }

    private IEnumerator PursuePlayer()
    {
        while (!caught && !leaving)
        {
            if (player.PursuitTarget == hunterPost)
            {
                pathAudio.PlayOneShot(steps, .87f);
                float warning = 0;
                while (player.PursuitTarget == hunterPost && warning < ApproachWarning)
                {
                    if (!busy && !player.IsRunning) warning += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (!player.IsRunning && player.CurrentPost == hunterPost)
                    CatchPlayer();
                continue;
            }

            int next = player.BuildPursuitLeg(hunterPost, player.PursuitTarget, pursuitLeg);
            if (next == hunterPost)
            {
                yield return null;
                continue;
            }
            pathAudio.PlayOneShot(steps, .72f);
            foreach (Vector3 point in pursuitLeg)
                yield return MoveTerry(point);
            hunterPost = next;
        }
    }

    private IEnumerator MoveTerry(Vector3 point)
    {
        Vector3 target = GroundPosition(new Vector3(point.x, player.PostSeat(hunterPost).parent.position.y, point.z));
        while ((target - terry.position).sqrMagnitude > .0025f)
        {
            if (!busy)
            {
                Vector3 heading = Vector3.ProjectOnPlane(target - terry.position, Vector3.up);
                if (heading.sqrMagnitude > .001f)
                    terry.rotation = Quaternion.RotateTowards(terry.rotation, Quaternion.LookRotation(heading),
                        270f * Time.unscaledDeltaTime);
                terry.position = Vector3.MoveTowards(terry.position, target, HuntSpeed * Time.unscaledDeltaTime);
            }
            yield return null;
        }
        terry.position = target;
    }

    private static Vector3 GroundPosition(Vector3 position)
    {
        // Cast below counters and their tops, from just above the attraction floor.
        return Physics.Raycast(position + Vector3.up * .32f, Vector3.down, out RaycastHit floor, .80f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? floor.point : position;
    }

    private void CatchPlayer()
    {
        if (caught) return;
        caught = true;
        hunting = false;
        wheelOccupied = false;
        player.enabled = false;
        StopAllCoroutines();
        pathAudio.Stop();
        pathAudio.transform.SetParent(transform, true);
        if (terry) Destroy(terry.gameObject);
    }

    private void RetryFromEntrance()
    {
        if (!caught) return;
        caught = false;
        huntStarted = false;
        hunterPost = -1;
        player.PreparePostNight(0);
    }

    private static Vector3 WheelAlleyPoint(Camera camera, Plane ground, Vector2 viewport, Vector3 fallback)
    {
        Ray ray = camera.ViewportPointToRay(viewport);
        return ground.Raycast(ray, out float distance) ? ray.GetPoint(distance) : fallback;
    }

    private Station CreateStation(int post, bool complete)
    {
        Transform seat = player.PostSeat(post);
        Material material = cameraMaterial ? cameraMaterial : seat.parent.GetComponentInChildren<Renderer>().sharedMaterial;
        var camera = new GameObject("Камера с картой памяти").transform;
        camera.SetParent(transform, false);
        camera.SetPositionAndRotation(seat.position + seat.forward * 1.65f + seat.right * .24f - Vector3.up * .32f,
            seat.rotation);
        Part(camera, material, "Корпус", Vector3.zero, new Vector3(.49f, .27f, .21f), BodyColor);
        Part(camera, material, "Объектив", new Vector3(-.12f, .015f, -.135f), new Vector3(.17f, .17f, .085f), Dark);
        Part(camera, material, "Слот карты", new Vector3(.125f, -.045f, -.111f), new Vector3(.11f, .019f, .007f), Dark);
        Part(camera, material, "Стойка", new Vector3(0, -.53f, .05f), new Vector3(.068f, .96f, .08f), BodyColor);
        Part(camera, material, "Опора", new Vector3(0, -1.02f, .05f), new Vector3(.47f, .06f, .36f), BodyColor);
        var indicator = Part(camera, material, "Индикатор", new Vector3(.185f, .08f, -.113f),
            new Vector3(.032f, .027f, .009f), Accent).GetComponent<Renderer>();
        var card = Part(camera, material, "Карта памяти", new Vector3(.125f, -.045f, -.109f),
            new Vector3(.085f, .012f, .06f), CardColor);
        card.gameObject.SetActive(false);
        SetIndicator(indicator, complete);
        return new Station { Post = post, Camera = camera, Card = card, Indicator = indicator };
    }

    private static Transform Part(Transform parent, Material material, string label, Vector3 position, Vector3 size, Color shade)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = label;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Collider>().enabled = false;
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", shade);
        properties.SetColor("_EmissiveColor", Color.black);
        renderer.SetPropertyBlock(properties);
        return part.transform;
    }

    private static void SetIndicator(Renderer indicator, bool complete)
    {
        Color glow = complete ? Accent : CardColor;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", glow);
        properties.SetColor("_EmissiveColor", glow * 2.2f);
        indicator.SetPropertyBlock(properties);
    }

    private void LightDawn()
    {
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional) light.enabled = false;

        var sun = new GameObject("Рассвет").AddComponent<Light>();
        sun.transform.SetParent(transform, false);
        sun.transform.rotation = Quaternion.Euler(32f, -116f, 0);
        sun.type = LightType.Directional;
        sun.gameObject.AddComponent<HDAdditionalLightData>().angularDiameter = 3.2f;
        sun.lightUnit = LightUnit.Lux;
        sun.intensity = 6300f;
        sun.color = new Color(1f, .86f, .75f);
        sun.shadows = LightShadows.Soft;

        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1100;
        dawn = volume.profile;
        var exposure = dawn.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(8.7f);
        var skySettings = dawn.Add<VisualEnvironment>();
        skySettings.skyType.Override((int)SkyType.Gradient);
        skySettings.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        skySettings.cloudType.Override(0);
        var sky = dawn.Add<GradientSky>();
        sky.top.Override(new Color(.35f, .55f, .76f));
        sky.middle.Override(new Color(.82f, .68f, .60f));
        sky.bottom.Override(new Color(.41f, .45f, .52f));
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
        sky.multiplier.Override(400f);
        var fog = dawn.Add<Fog>();
        fog.enabled.Override(true);
        fog.enableVolumetricFog.Override(false);
        fog.meanFreePath.Override(92f);
        fog.colorMode.Override(FogColorMode.ConstantColor);
        fog.color.Override(new Color(.54f, .60f, .64f));
        player.GetComponent<HDAdditionalCameraData>().clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
        for (int i = 0; i < player.CameraCount; i++)
            player.PostCamera(i).GetComponent<HDAdditionalCameraData>().clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
    }

    private void Update()
    {
        if (leaving || !player) return;
        if (ParkSkipInput.DevelopmentPressed)
        {
            StopAllCoroutines();
            FinishSegment();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape) && (caught || (!player.TabletOpen && !player.MapOpen)))
        {
            leaving = true;
            StopAllCoroutines();
            ParkNightShift.ReturnToMenu();
            return;
        }
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (caught) RetryFromEntrance();
            else Interact();
        }
        if (hunting && player.IsRunning && !busy &&
            Vector3.ProjectOnPlane(player.transform.position - terry.position, Vector3.up).sqrMagnitude < 1.6f * 1.6f)
            CatchPlayer();
    }

    private void Interact()
    {
        if (!AtObjective) return;
        if (collected < CameraCount)
        {
            StartCoroutine(ExchangeCard(stations[collected]));
            return;
        }
        FinishSegment();
    }

    private void FinishSegment()
    {
        leaving = true;
        if (campaign)
        {
            ParkProgress.CompleteRecords();
            ParkNightShift.ResumeWalk(3);
        }
        else ParkNightShift.ReturnToMenu();
    }

    private IEnumerator ExchangeCard(Station station)
    {
        busy = true;
        Transform camera = station.Camera;
        Vector3 eye = camera.position - camera.forward * .87f + camera.up * .16f;
        StartCoroutine(AnimateCard(station));
        yield return player.DirectView(eye, camera.position, 1.45f);
        collected++;
        if (campaign) ParkProgress.SaveRecordsCollected(collected);
        player.ObjectivePost = ObjectivePost;
        if (collected == 1)
        {
            startled = true;
            StartCoroutine(DropLid());
            yield return player.DirectView(player.transform.position, lid.position + Vector3.up * .14f, .35f, .20f, .42f);
            startled = false;
        }
        busy = false;
    }

    private IEnumerator DropLid()
    {
        yield return new WaitForSecondsRealtime(.14f);
        const float duration = .19f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float fall = elapsed / duration;
            lid.localRotation = Quaternion.Euler(Mathf.Lerp(-11, -90, fall * fall), 0, 0);
            yield return null;
        }
        lid.localRotation = Quaternion.Euler(-90, 0, 0);
        lidAudio.PlayOneShot(slam, .80f);
    }

    private IEnumerator AnimateCard(Station station)
    {
        yield return new WaitForSecondsRealtime(1.15f);
        shift.PlayChannelChange();
        Transform card = station.Card;
        Vector3 slot = card.localPosition;
        Vector3 removed = slot + new Vector3(0, 0, -.15f);
        card.gameObject.SetActive(true);
        yield return SlideCard(card, slot, removed);
        yield return new WaitForSecondsRealtime(.32f);
        yield return SlideCard(card, removed, slot);
        card.gameObject.SetActive(false);
        SetIndicator(station.Indicator, true);
        shift.PlayChannelChange();
    }

    private static IEnumerator SlideCard(Transform card, Vector3 from, Vector3 to)
    {
        const float duration = .29f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            card.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, time / duration));
            yield return null;
        }
        card.localPosition = to;
    }

    public void DrawOverlay()
    {
        if (leaving || player.TabletOpen) return;
        title ??= new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold };
        detail ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
        note ??= new GUIStyle(detail) { fontSize = 14, normal = { textColor = Accent } };
        button ??= new GUIStyle(GUI.skin.button) { fontSize = 17 };

        Matrix4x4 matrix = GUI.matrix;
        int depth = GUI.depth;
        Color color = GUI.color;
        float scale = Mathf.Min(Screen.width / 1150f, Screen.height / 650f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        GUI.depth = -30;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        GUI.color = Panel;
        if (caught)
        {
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.Label(new Rect(width / 2 - 159, height / 2 - 63, 318, 35), "Терри догнал тебя", title);
            GUI.Label(new Rect(width / 2 - 159, height / 2 - 22, 318, 29), $"Карты в рюкзаке · {collected}/{CameraCount}", detail);
            if (GUI.Button(new Rect(width / 2 - 159, height / 2 + 19, 318, 45), "Вернуться ко входу [E]", button))
                RetryFromEntrance();
            GUI.matrix = matrix;
            GUI.depth = depth;
            return;
        }
        GUI.DrawTexture(new Rect(16, 16, 475, 109), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Label(new Rect(31, 24, 450, 25), $"ПОСЛЕ ТРЕТЬЕЙ НОЧИ · КАРТЫ ПАМЯТИ {collected}/{CameraCount}", note);
        string objective = startled ? "Что это было?" : busy ? "Меняю карту памяти…" :
            collected == CameraCount ? "Вернуться к центральному входу" : player.PostName(ObjectivePost);
        GUI.Label(new Rect(31, 48, 450, 35), objective, title);
        string hint = collected == CameraCount ? "Все карты в рюкзаке." : "Забери запись и вставь пустую карту.";
        if (wheelOccupied) hint = "У колеса тяжёлые шаги.";
        else if (IsHunterNearby(player.CurrentPost)) hint = "Терри рядом. Уходи через карту [M].";
        else if (hunting) hint = "Терри идёт следом. Следи за картой [M].";
        else if (!AtObjective) hint += " Карта [M]";
        if (!busy) GUI.Label(new Rect(31, 85, 450, 29), hint, detail);
        if (AtObjective && GUI.Button(new Rect(width / 2 - 154, height - 90, 308, 44),
            collected == CameraCount ? "Уйти из парка [E]" : "Заменить карту памяти [E]", button)) Interact();
        GUI.matrix = matrix;
        GUI.depth = depth;
    }

    private void OnDestroy()
    {
        if (dawn) Destroy(dawn);
        if (slam) Destroy(slam);
        if (steps) Destroy(steps);
    }
}
