using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

public sealed class ParkRecordsPostNight : MonoBehaviour
{
    private const int CameraCount = 3;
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
    private int collected;
    private bool campaign, busy, leaving;
    private GUIStyle title, detail, note, button;
    public bool CanTravel => !busy && !leaving;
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
        campaign = ParkProgress.PendingRecords;
        collected = campaign ? Mathf.Clamp(ParkProgress.RecordsCollected, 0, CameraCount) : 0;
        LightDawn();

        int[] route = { player.CircusPost, player.WheelPost, player.YardPost };
        for (int i = 0; i < stations.Length; i++)
            stations[i] = CreateStation(route[i], i < collected);
        player.PreparePostNight();
        player.ObjectivePost = ObjectivePost;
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
        if (Input.GetKeyDown(KeyCode.Escape) && !player.TabletOpen && !player.MapOpen)
        {
            leaving = true;
            StopAllCoroutines();
            ParkNightShift.ReturnToMenu();
            return;
        }
        if (Input.GetKeyDown(KeyCode.E)) Interact();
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
        busy = false;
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
        GUI.DrawTexture(new Rect(16, 16, 475, 109), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Label(new Rect(31, 24, 450, 25), $"ПОСЛЕ ТРЕТЬЕЙ НОЧИ · КАРТЫ ПАМЯТИ {collected}/{CameraCount}", note);
        string objective = busy ? "Меняю карту памяти…" : collected == CameraCount ? "Вернуться к центральному входу" : player.PostName(ObjectivePost);
        GUI.Label(new Rect(31, 48, 450, 35), objective, title);
        string hint = collected == CameraCount ? "Все карты в рюкзаке." : "Забери запись и вставь пустую карту.";
        if (!busy) GUI.Label(new Rect(31, 85, 450, 29), AtObjective ? hint : $"{hint} Карта [M]", detail);
        if (AtObjective && GUI.Button(new Rect(width / 2 - 154, height - 90, 308, 44),
            collected == CameraCount ? "Уйти из парка [E]" : "Заменить карту памяти [E]", button)) Interact();
        GUI.matrix = matrix;
        GUI.depth = depth;
    }

    private void OnDestroy()
    {
        if (dawn) Destroy(dawn);
    }
}
