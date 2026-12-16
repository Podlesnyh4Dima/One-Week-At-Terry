using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

[RequireComponent(typeof(Camera))]
public sealed class ParkMainMenu : MonoBehaviour
{
    public enum Page { Home, Settings, Extra, CustomNight, ConfirmNewGame, Replays }
    [SerializeField] private Material mascotMaterial;
    [SerializeField] private Vector3 mascotPosition = new Vector3(6, 0, -54);
    public Page CurrentPage { get; private set; }
    public bool Loading { get; private set; }
    public bool TerryVisible => mascot && mascot.gameObject.activeSelf;
    public bool ContinueAvailable => ParkProgress.CanContinue;

    private const string DefaultCaption = "НЕ ВСЁ В ПАРКЕ ОСТАЁТСЯ НА СВОИХ МЕСТАХ";
    private static readonly string[] SecretCaptions = {
        "тише-тише", "ай ай ааааай", "быстрее, чернь", "67", "Вывести главную гипотезу игрового проекта"
    };
    private string homeCaption = DefaultCaption;
    private bool missingTerry, silentPortrait;
    private GUIStyle errorSubtitle, secretCaption;
    private Transform mascot;
    private Transform terryHead;
    private float nextHeadTwitch, headTwitchStarted = -1f;
    private float headTwitchDirection;
    private ParkScareView scarePreview;
    private AudioSource previewAudio;
    private AudioClip previewScream, secretStatic, secretSteps;
    private const float SecretAttackAt = 1.15f;
    private const float SecretCaptionAt = 2.45f;
    private const float SecretEndAt = 4.7f;
    private int heldLevelButton = -1;
    private double nextLevelRepeat;
    private const string WindyCode = "windy31";
    private int windyLetters;
    private Texture2D windyPortrait;
    private bool customSecret;
    private double customSecretStarted;
    private float SecretElapsed => (float)(Time.unscaledTimeAsDouble - customSecretStarted);
    private Light overhead, rim;
    private GameObject fixture;
    private AudioSource ambience, effects;
    private AudioClip hum, crackle;
    private Volume grading;
    private Texture2D scrim, scanlines, white;
    private Vector3 cameraOrigin;
    private Quaternion cameraRotation;
    private float fade = 1, nextFlicker, flickerStarted = -10;
    private bool disappear;
    private int selected, extraIndex;
    private GUIStyle title, subtitle, item, small, body, panelTitle, slider, sliderThumb;
    private static readonly Color Ink = new Color32(9, 16, 21, 255);
    private static readonly Color Paper = new Color32(231, 225, 210, 255);
    private static readonly Color Muted = new Color32(149, 163, 164, 255);
    private static readonly Color Amber = new Color32(238, 170, 99, 255);
    private static readonly string[] Names = { "ТЕРРИ", "ЛАРРИ", "УМИ", "КЕША", "САВЕЛИЙ", "КЛЫК", "ГОД" };
    private static readonly ParkMascot[] Kinds = { ParkMascot.Terry, ParkMascot.Larry, ParkMascot.Umi, ParkMascot.Kesha, ParkMascot.Falcon, ParkMascot.Wolf, ParkMascot.Elephant };
    private static readonly int[] UnlockNight = { 1, 1, 2, 3, 5, 7, 7 };
    private static readonly string[] Notes = {
        "Символ парка. Его положение можно определить по камерам.\nКогда он рядом — меняй локацию.",
        "После его визита камеры теряют сигнал.\nДождись ухода Ларри, прежде чем начинать ремонт.",
        "Маленькую фигуру легко пропустить.\nСпрячься. За Уми можно наблюдать из укрытия, пока она не уйдёт.",
        "Требует внимания к своему каналу.\nНе прерывай наблюдение слишком рано.",
        "Прислушивайся к крыльям.\nФонарик должен быть направлен на угрозу.",
        "Вой становится ближе.\nСначала ослепи его, затем уходи подальше.",
        "Одного способа защиты недостаточно.\nСопоставляй изображение и звуковые сигналы."
    };

    private void Awake()
    {
        cameraOrigin = transform.position;
        cameraRotation = transform.rotation;
        Time.timeScale = 1;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        ParkOptions.Apply();
        // One roll per menu scene, including returns from a night.
        int roll = Random.Range(0, 100);
        if (roll < 9) homeCaption = SecretCaptions[Random.Range(0, SecretCaptions.Length)];
        else if (roll == 9)
        {
            missingTerry = true;
            homeCaption = "ОШИБКА 404: ОБЪЕКТ «ТЕРРИ» НЕ НАЙДЕН";
        }
        CreateTextures();
        ShowMascot(0);
        CreateLighting();
        ambience = gameObject.AddComponent<AudioSource>();
        ambience.loop = true;
        ambience.volume = .24f;
        hum = MakeSound(false);
        ambience.clip = hum;
        ambience.Play();
        effects = gameObject.AddComponent<AudioSource>();
        effects.volume = .18f;
        crackle = MakeSound(true);
        previewAudio = gameObject.AddComponent<AudioSource>();
        previewAudio.playOnAwake = false;
        nextFlicker = Time.unscaledTime + Random.Range(4, 7);
    }

    private void CreateLighting()
    {
        Light Lamp(string name, Vector3 position, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform.parent);
            go.transform.position = position;
            go.transform.LookAt(mascotPosition + Vector3.up * 1.6f);
            var light = go.AddComponent<Light>();
            go.AddComponent<HDAdditionalLightData>();
            light.type = LightType.Spot;
            light.lightUnit = LightUnit.Candela;
            light.intensity = intensity;
            light.spotAngle = 78;
            light.range = 14;
            light.color = color;
            light.shadows = LightShadows.Soft;
            return light;
        }
        overhead = Lamp("Мерцающий фонарь над Терри", mascotPosition + new Vector3(0, 4.8f, -1.4f), new Color(1, .69f, .4f), 1900);
        rim = Lamp("Холодный контур Терри", mascotPosition + new Vector3(-3, 2.7f, 2), new Color(.3f, .56f, .85f), 900);
        fixture = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        fixture.name = "Старый парковый светильник";
        fixture.transform.position = overhead.transform.position + Vector3.up * .1f;
        fixture.transform.localScale = new Vector3(.7f, .06f, .7f);
        fixture.GetComponent<Collider>().enabled = false;
        fixture.GetComponent<Renderer>().sharedMaterial = mascotMaterial;
        var lightProfile = new GameObject("Экспозиция главного меню");
        grading = lightProfile.AddComponent<Volume>();
        grading.isGlobal = true;
        grading.priority = 1100;
        var exposure = grading.profile.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(3.5f);
    }

    private void ShowMascot(int index)
    {
        if (mascot) Destroy(mascot.gameObject);
        mascot = ParkMascots.Create(Kinds[index], mascotMaterial);
        mascot.position = mascotPosition;
        mascot.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.position - mascotPosition, Vector3.up));
        terryHead = null;
        if (CurrentPage == Page.Home && Kinds[index] == ParkMascot.Terry)
        {
            var mane = mascot.Find("Грива");
            terryHead = new GameObject("Поворот головы Терри").transform;
            terryHead.SetParent(mascot, false);
            terryHead.localPosition = mane.localPosition + Vector3.down * .42f;
            for (int i = mascot.childCount - 1; i >= 0; i--)
            {
                var part = mascot.GetChild(i);
                if (part != terryHead && ParkMascots.IsLionHead(part)) part.SetParent(terryHead, true);
            }
            headTwitchStarted = -1f;
            nextHeadTwitch = Time.unscaledTime + Random.Range(2f, 3f);
        }
        var parts = mascot.GetComponentsInChildren<Renderer>();
        float bottom = float.PositiveInfinity;
        foreach (var part in parts) bottom = Mathf.Min(bottom, part.bounds.min.y);
        float hover = Kinds[index] == ParkMascot.Falcon ? .85f : 0f;
        float floor = mascotPosition.y;
        if (Physics.Raycast(mascotPosition + Vector3.up * .65f, Vector3.down, out RaycastHit hit, 2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) floor = hit.point.y;
        mascot.position += Vector3.up * (floor + hover - bottom);
        foreach (var renderer in parts)
        {
            renderer.gameObject.layer = 0;
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }
        if (missingTerry && CurrentPage != Page.Extra) mascot.gameObject.SetActive(false);
        flickerStarted = -10;
    }

    public void OpenPage(Page page)
    {
        if (Loading) return;
        PlayerPrefs.Save();
        StopPreview();
        heldLevelButton = -1;
        windyLetters = 0;
        windyPortrait = null;
        ReleasePortraits();
        CurrentPage = page;
        if (page == Page.Home) { selected = 0; ShowMascot(0); }
        else if (page == Page.CustomNight)
        {
            UpdatePortraits();
        }
        else if (page == Page.Extra) { extraIndex = 0; ShowMascot(0); }
    }

    public void RequestNewGame()
    {
        if (Loading) return;
        if (ParkProgress.CanContinue) OpenPage(Page.ConfirmNewGame);
        else StartNewGame();
    }

    public void StartNewGame()
    {
        if (Loading) return;
        ParkProgress.NewGame();
        StartCoroutine(Launch(1));
    }

    public void ContinueGame()
    {
        if (Loading || !ContinueAvailable) return;
        if (ParkProgress.CompletedNight >= 7 && ParkProgress.PendingWalk == 0)
        {
            OpenPage(Page.CustomNight);
            return;
        }
        StartCoroutine(Launch(ParkProgress.ContinueNight));
    }

    private IEnumerator Launch(int number)
    {
        Loading = true;
        if (missingTerry)
        {
            silentPortrait = true;
            ambience.Stop();
            effects.Stop();
            previewAudio.Stop();
            mascot.gameObject.SetActive(true);
            const int portraitLayer = 29;
            foreach (var part in mascot.GetComponentsInChildren<Renderer>())
                part.gameObject.layer = portraitLayer;
            var camera = GetComponent<Camera>();
            camera.cullingMask = 1 << portraitLayer;
            var hd = GetComponent<HDAdditionalCameraData>();
            hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR = Color.black;
            transform.LookAt(mascot.position + Vector3.up * 1.7f);
            overhead.intensity = 1900;
            rim.enabled = true;
            yield return new WaitForSecondsRealtime(2f);
            ParkNightShift.StartFromMenu(number);
            yield break;
        }
        for (float t = 0; t < .45f; t += Time.unscaledDeltaTime)
        {
            fade = Mathf.Clamp01(t / .45f);
            yield return null;
        }
        fade = 1;
        if (ParkProgress.PendingWalk != 0) ParkNightShift.ResumeWalk(ParkProgress.PendingWalk);
        else ParkNightShift.StartFromMenu(number);
    }

    public void QuitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Update()
    {
        if (silentPortrait) return;
        if (customSecret)
        {
            UpdateCustomSecret();
            return;
        }
        if (scarePreview != null)
        {
            if (!scarePreview.Active || Input.GetKeyDown(KeyCode.Escape)) StopPreview();
            else scarePreview.Animate();
            return;
        }
        float now = Time.unscaledTime;
        if (!Loading) fade = Mathf.MoveTowards(fade, 0, Time.unscaledDeltaTime * 1.8f);
        if (Input.GetKeyDown(KeyCode.Escape) && CurrentPage != Page.Home) OpenPage(Page.Home);
        if (!Loading && CurrentPage == Page.CustomNight && !windyPortrait)
        {
            foreach (char typed in Input.inputString)
            {
                char c = char.ToLowerInvariant(typed);
                windyLetters = c == WindyCode[windyLetters] ? windyLetters + 1 : (c == WindyCode[0] ? 1 : 0);
                if (windyLetters == WindyCode.Length)
                {
                    windyPortrait = Resources.Load<Texture2D>("CustomNight/Windy31");
                    windyLetters = 0;
                    break;
                }
            }
        }
        if (!Loading && CurrentPage == Page.Home)
        {
            if (Input.GetKeyDown(KeyCode.DownArrow)) selected = (selected + 1) % 5;
            if (Input.GetKeyDown(KeyCode.UpArrow)) selected = (selected + 4) % 5;
            if (Input.GetKeyDown(KeyCode.Return)) ActivateItem(selected);
        }
        if (!Loading && CurrentPage == Page.Extra)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) PlayPreview();
            if (Input.GetKeyDown(KeyCode.LeftArrow)) SelectExtra(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow)) SelectExtra(1);
        }
        if (silentPortrait) return;
        if (CurrentPage == Page.CustomNight) UpdatePortraits();
        bool atmosphere = ParkOptions.Atmosphere && CurrentPage == Page.Home;
        transform.position = cameraOrigin + new Vector3(Mathf.Sin(now * .19f) * .035f, Mathf.Sin(now * .27f) * .018f, 0);
        transform.rotation = cameraRotation * Quaternion.Euler(Mathf.Sin(now * .17f) * .12f, Mathf.Sin(now * .21f) * .2f, 0);
        if (atmosphere && now >= nextFlicker)
        {
            flickerStarted = now;
            nextFlicker = now + Random.Range(6, 11);
            disappear = Random.value < .7f;
            effects.PlayOneShot(crackle);
        }
        float elapsed = now - flickerStarted;
        bool blackout = atmosphere && elapsed < .65f && (elapsed < .2f || elapsed > .4f);
        overhead.intensity = blackout ? 5 : 1900 * (.96f + .04f * Mathf.PerlinNoise(now * 1.8f, 0));
        bool visible = (!missingTerry || CurrentPage == Page.Extra) && !(atmosphere && disappear && elapsed < 1.35f);
        if (CurrentPage == Page.Extra && ParkProgress.CompletedNight < UnlockNight[extraIndex]) visible = false;
        mascot.gameObject.SetActive(visible);
        rim.enabled = !blackout && visible;
        if (terryHead) UpdateHeadTwitch(now, CurrentPage == Page.Home && !Loading && visible && !blackout);
    }

    private void UpdateHeadTwitch(float now, bool canTwitch)
    {
        if (headTwitchStarted < 0f)
        {
            if (!canTwitch || now < nextHeadTwitch) return;
            headTwitchStarted = now;
            headTwitchDirection = Random.value < .5f ? -1f : 1f;
        }

        float elapsed = now - headTwitchStarted;
        if (!canTwitch || elapsed >= .58f)
        {
            terryHead.localRotation = Quaternion.identity;
            headTwitchStarted = -1f;
            nextHeadTwitch = now + Random.Range(5f, 9f);
            return;
        }

        // Hold each pose for a few frames to give the motion a mechanical snap.
        Vector3 angles = elapsed switch
        {
            < .08f => new Vector3(-7f, 19f, 12f),
            < .14f => Vector3.zero,
            < .30f => new Vector3(-10f, 25f, 15f),
            < .38f => new Vector3(5f, -12f, -8f),
            < .51f => new Vector3(-6f, 17f, 10f),
            _ => new Vector3(3f, -7f, -5f)
        };
        terryHead.localRotation = Quaternion.Euler(angles.x, angles.y * headTwitchDirection, angles.z * headTwitchDirection);
    }

    private void ActivateItem(int index)
    {
        switch (index)
        {
            case 0: RequestNewGame(); break;
            case 1: ContinueGame(); break;
            case 2: OpenPage(Page.Settings); break;
            case 3: OpenPage(Page.Extra); break;
            case 4: QuitGame(); break;
        }
    }

    private void CreateTextures()
    {
        white = Texture2D.whiteTexture;
        scrim = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int i = 0; i < 128; i++)
        {
            float alpha = Mathf.Lerp(.96f, .07f, Mathf.SmoothStep(0, 1, i / 127f));
            scrim.SetPixel(i, 0, new Color(Ink.r, Ink.g, Ink.b, alpha));
        }
        scrim.Apply();
        scanlines = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        for (int i = 0; i < 4; i++) scanlines.SetPixel(0, i, new Color(0, 0, 0, i == 0 ? .15f : 0));
        scanlines.Apply();
    }

    private static AudioClip MakeSound(bool broken)
    {
        const int rate = 22050;
        float[] data = new float[broken ? rate / 3 : rate * 4];
        var random = new System.Random(187);
        float previous = 0;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate;
            previous = .96f * previous + .04f * ((float)random.NextDouble() * 2 - 1);
            data[i] = broken ? previous * Mathf.Pow(1 - (float)i / data.Length, 3) * 1.5f :
                .075f * Mathf.Sin(2 * Mathf.PI * 55 * t) + previous * .16f;
        }
        var clip = AudioClip.Create(broken ? "Треск светильника" : "Гул закрытого парка", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void Styles()
    {
        if (title != null) return;
        GUIStyle Text(int size, Color color, FontStyle weight = FontStyle.Normal) => new GUIStyle(GUI.skin.label)
        { fontSize = size, fontStyle = weight, wordWrap = true, normal = { textColor = color } };
        title = Text(66, Paper, FontStyle.Bold);
        subtitle = Text(14, Amber);
        errorSubtitle = Text(14, new Color32(239, 83, 74, 255));
        item = Text(23, Paper);
        small = Text(14, Muted);
        body = Text(18, Paper);
        panelTitle = Text(34, Paper, FontStyle.Bold);
        slider = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 3 };
        slider.normal.background = white;
        sliderThumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = 12, fixedHeight = 16 };
        sliderThumb.normal.background = sliderThumb.hover.background = sliderThumb.active.background = white;
    }

    private bool Row(Rect rect, string label, bool enabled = true, bool chosen = false)
    {
        bool hover = enabled && rect.Contains(Event.current.mousePosition);
        bool highlight = hover || chosen;
        if (highlight) Fill(rect, new Color(.6f, .37f, .2f, .12f));
        if (highlight) Fill(new Rect(rect.x, rect.y + 8, 3, rect.height - 16), Amber);
        Color old = GUI.color;
        GUI.color = enabled ? Color.white : new Color(1, 1, 1, .3f);
        GUI.Label(new Rect(rect.x + 19, rect.y + 6, rect.width - 24, rect.height - 8), label, item);
        GUI.color = old;
        bool previous = GUI.enabled;
        GUI.enabled = enabled && !Loading;
        bool pressed = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = previous;
        if (pressed) effects.PlayOneShot(crackle, .25f);
        return pressed;
    }

    private void OnGUI()
    {
        if (silentPortrait) return;
        if (customSecret)
        {
            DrawCustomSecret();
            return;
        }
        if (scarePreview != null) return;
        Styles();
        Matrix4x4 previous = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 1150f, Screen.height / 650f);
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        float width = Screen.width / scale, height = Screen.height / scale;
        GUI.DrawTexture(new Rect(0, 0, width, height), scrim);
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, width, height), scanlines, new Rect(0, 0, 1, Screen.height / 4f));
        Fill(new Rect(34, 32, 7, 7), new Color(.85f, .18f, .12f, .5f + .5f * Mathf.Sin(Time.unscaledTime * 2)));
        GUI.Label(new Rect(50, 24, 420, 26), "REC  /  АРХИВ ПАРАНОРМАЛЬНЫХ ЯВЛЕНИЙ", small);
        GUI.Label(new Rect(width - 292, 24, 270, 26), "CAM 01  //  ПАРК ЗАКРЫТ", small);
        if (CurrentPage == Page.Home) DrawHome(height);
        else if (CurrentPage == Page.Settings) DrawSettings();
        else if (CurrentPage == Page.Replays) DrawReplays();
        else if (CurrentPage == Page.Extra) DrawExtra();
        else if (CurrentPage == Page.CustomNight) DrawCustomNight();
        else DrawNewGameConfirmation();
        GUI.Label(new Rect(72, height - 42, 620, 26), CurrentPage == Page.Home ?
            "↑ ↓  выбор     ENTER  подтвердить" : CurrentPage == Page.Extra ?
            (Kinds[extraIndex] == ParkMascot.Larry ? "← →  записи     ESC  главное меню" : "← →  записи     ENTER  скример     ESC  главное меню") : CurrentPage == Page.CustomNight ? "ESC  главное меню" : "ESC  главное меню · настройки сохраняются", small);
        GUI.Label(new Rect(width - 225, height - 42, 210, 26), TerryVisible ? "СИГНАЛ УСТОЙЧИВ" : "ОБЪЕКТ НЕ ОБНАРУЖЕН", small);
        if (fade > 0) Fill(new Rect(0, 0, width, height), new Color(Ink.r, Ink.g, Ink.b, fade));
        GUI.matrix = previous;
    }

    private void DrawHome(float height)
    {
        GUI.Label(new Rect(72, 86, 500, 160), "ONE WEEK\nAT TERRY", title);
        GUI.Label(new Rect(76, 250, 470, 30), homeCaption, missingTerry ? errorSubtitle : subtitle);
        string[] labels = { "Новая игра", "Продолжить", "Настройки", "Экстра", "Выход" };
        for (int i = 0; i < labels.Length; i++)
        {
            Rect row = new Rect(72, 300 + i * 48, 355, 44);
            bool enabled = i != 1 || ContinueAvailable;
            if (row.Contains(Event.current.mousePosition) && enabled && Event.current.type == EventType.MouseMove) selected = i;
            if (Row(row, labels[i], enabled, selected == i && enabled)) ActivateItem(i);
        }
        string progress = !ContinueAvailable ? "Продолжение откроется после первой ночи" :
            ParkProgress.PendingBus ? "Сохранено: первый автобус" :
            ParkProgress.PendingRecords ? "Сохранено: сбор записей" :
            ParkProgress.PendingEdit ? "Сохранено: монтаж и публикация" :
            ParkProgress.PendingHome ? "Сохранено: дома после пятой ночи" :
            ParkProgress.PendingFinale ? "Сохранено: дом после седьмой ночи" :
            ParkProgress.PendingWalk == 7 ? "Сохранено: финальные титры" :
            ParkProgress.PendingTerry ? "Сохранено: улица после шестой ночи" :
            ParkProgress.PendingWalk != 0 ? $"Сохранено: ночь {ParkProgress.ContinueNight}" :
            ParkProgress.CompletedNight >= 7 ? "Доступно: Custom Night" :
            ParkPostNight.HasUnfinishedSegment ? "Сохранено: после первой ночи" : $"Сохранено: ночь {ParkProgress.ContinueNight}";
        GUI.Label(new Rect(91, 548, 450, 40), progress, small);
    }

    private void DrawSettings()
    {
        GUI.Label(new Rect(72, 105, 500, 50), "НАСТРОЙКИ", panelTitle);
        GUI.Label(new Rect(76, 174, 380, 35), $"Общая громкость   {ParkOptions.Volume * 100:0}%", body);
        Color previous = GUI.color;
        GUI.color = Amber;
        float volume = GUI.HorizontalSlider(new Rect(80, 222, 330, 24), ParkOptions.Volume, 0, 1, slider, sliderThumb);
        GUI.color = previous;
        if (!Mathf.Approximately(volume, ParkOptions.Volume)) ParkOptions.SetVolume(volume);
        GUI.Label(new Rect(76, 270, 400, 34), "Качество изображения", body);
        int quality = QualitySettings.GetQualityLevel();
        if (Row(new Rect(72, 308, 355, 44), QualitySettings.names[quality] + "   ›"))
            ParkOptions.SetQuality((quality + 1) % QualitySettings.names.Length);
        if (Row(new Rect(72, 366, 410, 44), "Полный экран: " + (ParkOptions.Fullscreen ? "вкл." : "выкл."))) ParkOptions.SetFullscreen(!ParkOptions.Fullscreen);
        if (Row(new Rect(72, 424, 470, 44), "Мерцание и исчезновения: " + (ParkOptions.Atmosphere ? "вкл." : "выкл."))) ParkOptions.SetAtmosphere(!ParkOptions.Atmosphere);
        if (Row(new Rect(72, 512, 355, 44), "‹  Назад")) OpenPage(Page.Home);
    }

    private ParkPortraits modelPortraits;
    private readonly int[] levels = { 1, 1, 0, 0, 0, 0, 0 };
    private static readonly int[] SecretLevels = { 8, 5, 4, 9, 4, 9, 20 };

    private void ReleasePortraits()
    {
        modelPortraits?.Dispose();
        modelPortraits = null;
    }

    private void UpdatePortraits()
    {
        if (windyPortrait || customSecret)
        {
            ReleasePortraits();
            return;
        }
        modelPortraits ??= new ParkPortraits(Kinds, mascotMaterial);
        modelPortraits.Update(levels);
    }

    private void DrawMascotPortrait(Rect frame, int index)
    {
        if (!windyPortrait)
        {
            modelPortraits?.Draw(frame, index, levels[index] == 0);
            return;
        }
        Texture2D portrait = windyPortrait;
        float anger = levels[index] / 20f;
        float phase = Time.unscaledTime * (1.4f + 4f * anger) + index * 1.7f;
        float breath = Mathf.Sin(phase);
        float lunge = Mathf.Pow(Mathf.Max(0f, breath), 8f) * anger * anger;
        float size = frame.width * (.88f + .19f * anger + .19f * lunge);
        float shift = Mathf.Sin(phase * 2f) * anger * 2.5f;
        GUI.BeginGroup(frame);
        Color previous = GUI.color;
        Color tint = levels[index] == 0 ? new Color(.55f, .55f, .55f) :
            Color.Lerp(Color.white, new Color(1f, .52f, .45f), anger);
        GUI.color = previous * tint;
        GUI.DrawTexture(new Rect((frame.width - size) * .5f + shift,
            (frame.height - size) * .5f + anger * breath * 2f, size, size), portrait, ScaleMode.ScaleToFit);
        GUI.color = previous;
        GUI.EndGroup();
    }

    private void DrawCustomNight()
    {
        GUI.Label(new Rect(72, 85, 540, 55), "CUSTOM NIGHT", panelTitle);
        GUI.Label(new Rect(76, 150, 570, 36), "Выбери активность каждого противника. 0 — выключен.", body);
        for (int i = 0; i < Names.Length; i++)
        {
            float x = 76 + i % 4 * 246;
            float y = 194 + i / 4 * 147;
            Fill(new Rect(x, y, 232, 133), new Color(.035f, .065f, .08f, .95f));
            DrawMascotPortrait(new Rect(x + 5, y + 11, 104, 104), i);
            GUI.Label(new Rect(x + 114, y + 14, 116, 35), Names[i], body);
            GUI.Label(new Rect(x + 118, y + 53, 105, 34), levels[i] + " / 20", small);
            DrawLevelButton(new Rect(x + 111, y + 85, 51, 36), i, -1);
            DrawLevelButton(new Rect(x + 171, y + 85, 51, 36), i, 1);
        }
        if (Row(new Rect(72, 524, 340, 44), "Начать ночь")) BeginCustomNight();
        if (Row(new Rect(435, 524, 355, 44), "‹  Главное меню")) OpenPage(Page.Home);
    }

    private void DrawLevelButton(Rect rect, int index, int step)
    {
        int id = index * 2 + (step > 0 ? 1 : 0);
        Event ev = Event.current;
        bool inside = rect.Contains(ev.mousePosition);
        bool available = !Loading && levels[index] + step >= 0 && levels[index] + step <= 20;
        double now = Time.unscaledTimeAsDouble;
        if (heldLevelButton == id && (!inside || !available || ev.rawType == EventType.MouseUp))
            heldLevelButton = -1;

        if (available && inside && ev.type == EventType.MouseDown && ev.button == 0)
        {
            heldLevelButton = id;
            levels[index] += step;
            nextLevelRepeat = now + .35;
            ev.Use();
        }
        else if (heldLevelButton == id && ev.type == EventType.Repaint && now >= nextLevelRepeat)
        {
            levels[index] += step;
            nextLevelRepeat = now + .1;
        }
        Row(rect, step > 0 ? "+" : "−", available);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) heldLevelButton = -1;
    }

    private void BeginCustomNight()
    {
        if (Loading || customSecret || CurrentPage != Page.CustomNight || ParkProgress.CompletedNight < 7) return;
        if (levels.SequenceEqual(SecretLevels))
        {
            customSecret = true;
            ReleasePortraits();
            customSecretStarted = Time.unscaledTimeAsDouble;
            ambience.Pause();
            effects.Stop();
            if (!secretStatic) secretStatic = Resources.Load<AudioClip>("DeathScreen/Static");
            if (!secretSteps) secretSteps = ParkNightShift.CreateCue(ParkMascot.Terry);
            if (secretStatic) previewAudio.PlayOneShot(secretStatic, .19f);
            previewAudio.PlayOneShot(secretSteps, .56f);
            return;
        }

        Loading = true;
        var profile = ParkAnimatronicSettings.Profile.FromLevels(levels);
        profile.windyPortraits = windyPortrait != null;
        ParkNightShift.StartCustomNight(profile);
    }

    private void UpdateCustomSecret()
    {
        float elapsed = SecretElapsed;
        if (elapsed >= SecretEndAt || Input.GetKeyDown(KeyCode.Escape))
        {
            StopPreview();
            return;
        }
        if (elapsed < SecretAttackAt) return;
        if (elapsed >= SecretCaptionAt)
        {
            if (scarePreview != null)
            {
                scarePreview.Dispose();
                scarePreview = null;
                previewAudio.Stop();
                if (secretStatic) previewAudio.PlayOneShot(secretStatic, .12f);
            }
            return;
        }
        if (scarePreview == null)
        {
            previewAudio.Stop();
            StartScare(ParkMascot.Terry, .65f);
        }
        scarePreview.Animate();
    }

    private void DrawCustomSecret()
    {
        Styles();
        float elapsed = SecretElapsed;
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        if (scarePreview == null) Fill(screen, Color.black);
        if (elapsed < SecretCaptionAt)
        {
            GUI.DrawTextureWithTexCoords(screen, scanlines, new Rect(0, 0, 1, Screen.height / 4f));
            float band = Mathf.Repeat(elapsed * .82f, 1f) * screen.height;
            Fill(new Rect(0, band, screen.width, 3f), new Color(.8f, .15f, .12f, .28f));
            GUI.Label(new Rect(28, 22, 400, 40), "REC  /  CAM 08", errorSubtitle);
            return;
        }
        secretCaption ??= new GUIStyle(title) { alignment = TextAnchor.MiddleCenter };
        secretCaption.fontSize = Mathf.Clamp(Mathf.RoundToInt(screen.height * .1f), 30, 108);
        GUI.Label(screen, "HE DID IT", secretCaption);
    }

    private static readonly string[] PostTitles = { "Путь через парк", "Автобус", "Записи камер", "Монтаж", "Вечер дома", "Терри", "Финал" };

    private void DrawReplays()
    {
        GUI.Label(new Rect(72, 85, 460, 60), "ПОСТНАЙТЫ", panelTitle);
        GUI.Label(new Rect(590, 85, 460, 60), "МИНИ-ИГРЫ", panelTitle);
        int visiblePosts = 0;
        int visibleGames = 0;
        for (int day = 1; day <= 7; day++)
        {
            if (ParkProgress.PostNightUnlocked(day))
            {
                float y = 150 + visiblePosts++ * 50;
                if (Row(new Rect(72, y, 440, 44), $"{day}. {PostTitles[day - 1]}"))
                {
                    Loading = true;
                    ParkNightShift.PlayExtra(day, false);
                }
            }
            if (!ParkNightShift.MiniGameUnlocked(day)) continue;
            float gameY = 150 + visibleGames * 50;
            visibleGames++;
            if (Row(new Rect(590, gameY, 440, 44),
                day == 7 ? "Финальная мастерская" : $"Прогулка · день {day}"))
            {
                Loading = true;
                ParkNightShift.PlayExtra(day, true);
            }
        }
        if (visiblePosts == 0)
            GUI.Label(new Rect(92, 157, 450, 56), "Пока нет пройденных постнайтов", body);
        if (visibleGames == 0)
            GUI.Label(new Rect(610, 157, 450, 56), "Пока нет открытых мини-игр", body);
        if (Row(new Rect(72, 524, 355, 44), "‹  Экстра")) OpenPage(Page.Extra);
    }

    private void DrawExtra()
    {
        GUI.Label(new Rect(72, 105, 500, 50), "ЭКСТРА / МАСКОТЫ", panelTitle);
        if (Row(new Rect(485, 524, 510, 44), "Постнайты и мини-игры  ›")) OpenPage(Page.Replays);
        bool unlocked = ParkProgress.CompletedNight >= UnlockNight[extraIndex];
        GUI.Label(new Rect(76, 181, 380, 45), unlocked ? Names[extraIndex] : "НЕИЗВЕСТНЫЙ ОБЪЕКТ", item);
        GUI.Label(new Rect(76, 245, 410, 160), unlocked ? Notes[extraIndex] :
            "Материалы ещё не найдены.\n\nЗаверши соответствующую ночь, чтобы открыть запись расследования.", body);
        if (Kinds[extraIndex] != ParkMascot.Larry && Row(new Rect(72, 354, 355, 44), "Посмотреть скример", unlocked)) PlayPreview();
        if (Row(new Rect(72, 414, 175, 44), "‹  Назад")) SelectExtra(-1);
        if (Row(new Rect(258, 414, 175, 44), "Вперёд  ›")) SelectExtra(1);
        GUI.Label(new Rect(91, 472, 355, 28), $"ЗАПИСЬ {extraIndex + 1:00} / 07", small);
        if (Row(new Rect(72, 524, 355, 44), "‹  Главное меню")) OpenPage(Page.Home);
    }

    private void PlayPreview()
    {
        if (Loading || CurrentPage != Page.Extra || scarePreview != null ||
            ParkProgress.CompletedNight < UnlockNight[extraIndex]) return;
        ParkMascot kind = Kinds[extraIndex];
        if (kind == ParkMascot.Larry) return;
        StartScare(kind, .48f);
    }

    private void StartScare(ParkMascot kind, float volume)
    {
        if (mascot) mascot.gameObject.SetActive(false);
        scarePreview = new ParkScareView(GetComponent<Camera>(), ParkMascots.Create(kind, mascotMaterial), kind);
        if (!previewScream) previewScream = Resources.Load<AudioClip>("ParkJumpscare");
        if (previewScream) previewAudio.PlayOneShot(previewScream, volume);
    }

    private void StopPreview()
    {
        scarePreview?.Dispose();
        scarePreview = null;
        if (previewAudio) previewAudio.Stop();
        if (customSecret && ambience) ambience.UnPause();
        customSecret = false;
    }

    public void SelectExtra(int direction)
    {
        extraIndex = (extraIndex + direction + Names.Length) % Names.Length;
        ShowMascot(extraIndex);
    }

    private void DrawNewGameConfirmation()
    {
        GUI.Label(new Rect(72, 135, 480, 90), "НОВОЕ\nРАССЛЕДОВАНИЕ", panelTitle);
        GUI.Label(new Rect(76, 265, 410, 120), "Начать с первой ночи?\nСохранённое прохождение будет заменено. Настройки останутся.", body);
        if (Row(new Rect(72, 420, 355, 44), "Начать заново")) StartNewGame();
        if (Row(new Rect(72, 478, 355, 44), "Вернуться")) OpenPage(Page.Home);
    }

    private void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, white);
        GUI.color = previous;
    }

    private void OnDisable()
    {
        ReleasePortraits();
        heldLevelButton = -1;
        StopPreview();
        PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (mascot) Destroy(mascot.gameObject);
        if (overhead) Destroy(overhead.gameObject);
        if (rim) Destroy(rim.gameObject);
        if (fixture) Destroy(fixture);
        if (grading) { Destroy(grading.profile); Destroy(grading.gameObject); }
        if (scrim) Destroy(scrim);
        if (scanlines) Destroy(scanlines);
        if (hum) Destroy(hum);
        if (crackle) Destroy(crackle);
        if (secretSteps) Destroy(secretSteps);
    }
}

// Seven square crops from one orthographic camera. Padding keeps the wings
// and shoulders outside neighbouring portraits.
internal sealed class ParkPortraits
{
    private const int Spacing = 3;
    private const int Resolution = 192;
    private const int PortraitLayer = 29;
    private readonly GameObject stage;
    private readonly RenderTexture strip;
    private readonly Portrait[] portraits;

    internal ParkPortraits(ParkMascot[] kinds, Material material)
    {
        stage = new GameObject("Портреты Custom Night");
        stage.transform.position = Vector3.down * 1500;
        var camera = stage.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = .5f;
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 10;
        camera.cullingMask = 1 << PortraitLayer;
        camera.useOcclusionCulling = false;
        camera.depth = -5;
        var hd = stage.AddComponent<HDAdditionalCameraData>();
        hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
        hd.backgroundColorHDR = new Color(.015f, .024f, .032f);
        strip = new RenderTexture(Resolution * Spacing * kinds.Length, Resolution, 24)
            { name = "Custom Night", wrapMode = TextureWrapMode.Clamp };
        camera.targetTexture = strip;
        camera.aspect = Spacing * kinds.Length;
        portraits = new Portrait[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            float x = (i - (kinds.Length - 1) * .5f) * Spacing;
            portraits[i] = new Portrait(stage.transform, x, kinds[i], material);
        }
    }

    internal void Update(int[] levels)
    {
        for (int i = 0; i < portraits.Length; i++)
            portraits[i].Pose(levels[i] / 20f, Time.unscaledTime + i * 1.37f);
    }

    internal void Draw(Rect frame, int index, bool off)
    {
        float width = 1f / (Spacing * portraits.Length);
        float centre = (index + .5f) / portraits.Length;
        Color previous = GUI.color;
        if (off) GUI.color *= new Color(.42f, .47f, .52f);
        GUI.DrawTextureWithTexCoords(frame, strip, new Rect(centre - width * .5f, 0, width, 1), false);
        GUI.color = previous;
    }

    internal void Dispose()
    {
        stage.SetActive(false);
        stage.GetComponent<Camera>().targetTexture = null;
        Object.Destroy(stage);
        strip.Release();
        Object.Destroy(strip);
    }

    private sealed class Portrait
    {
        private readonly ParkMascot kind;
        private readonly Transform pivot;
        private readonly ParkMascotFace face;
        private readonly Transform smile;
        private readonly Light lamp;
        private readonly float x;

        internal Portrait(Transform parent, float x, ParkMascot kind, Material material)
        {
            this.kind = kind;
            this.x = x;
            pivot = new GameObject(kind.ToString()).transform;
            pivot.SetParent(parent, false);
            var actor = ParkMascots.Create(kind, material);
            face = new ParkMascotFace(pivot, actor, kind);
            smile = actor.Find("Улыбка");
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer = PortraitLayer;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var key = new GameObject("Подсветка " + kind);
            key.transform.SetParent(parent, false);
            key.transform.localPosition = new Vector3(x - .56f, .64f, 2.45f);
            lamp = key.AddComponent<Light>();
            key.AddComponent<HDAdditionalLightData>();
            lamp.type = LightType.Point;
            lamp.lightUnit = LightUnit.Candela;
            lamp.range = 2.85f;
            lamp.intensity = 115;
        }

        internal void Pose(float anger, float time)
        {
            float pulse = Mathf.Sin(time * (1.6f + 2.4f * anger));
            float twitch = Mathf.Pow(Mathf.Max(0, pulse), 14) * anger * anger;
            bool bird = kind == ParkMascot.Falcon || kind == ParkMascot.Kesha;
            float yaw = bird ? 44 : kind == ParkMascot.Elephant ? -28 : 15;
            float size = kind == ParkMascot.Terry ? .41f : kind == ParkMascot.Elephant ? .46f : .52f;
            pivot.localScale = Vector3.one * (size + .21f * anger + .035f * twitch);
            pivot.localPosition = new Vector3(x, .012f + .045f * anger + .009f * anger * pulse, 4);
            pivot.localRotation = Quaternion.Euler(anger * 6, yaw * (1 - .38f * anger),
                anger * (kind == ParkMascot.Umi ? -9 : 6) - 5 * twitch);
            face.SetOpening(anger);
            if (smile) smile.localScale = new Vector3(.435f + .15f * anger, .075f + .21f * anger, .062f);
            lamp.color = Color.Lerp(new Color(.96f,.91f,.86f), new Color(1,.38f,.26f), anger * anger);
        }
    }
}
