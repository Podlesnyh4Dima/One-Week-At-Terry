using System;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

[RequireComponent(typeof(ParkRunController))]
public sealed class ParkNightShift : MonoBehaviour
{
    [SerializeField] private Texture2D terry0511Portrait;
    private const int LastNight = 7;
    private Transform falcon, wolf, elephant;
    private AudioSource landmark;
    private AudioClip railTap, wheelCreak;
    private int landmarkPost = -1;
    private double nextLandmarkSound;
    private const float ThreatVolume = .56f;
    private AudioSource effects, background;
    private AudioClip nightHum, metalCreak, distantImpact, cableMoan;
    private readonly System.Random ambienceRandom = new System.Random();
    private double nextDistantSound;
    private int lastDistantSound = -1;
    private AudioClip leftStep, rightStep, unfold, tabletOn, channelChange, flashOn, flashOff, dawn, defeat;
    private AudioClip tabletOff, jumpscare;
    private bool nextStepRight;
    private PostNightFootsteps postNightFootsteps;
    private AudioClip trumpet;
    private AudioSource warning, encounterAudio;
    private AudioClip footsteps, scratching, chirp, clank;
    private ParkScareView scare;
    private ParkDawnView dawnView;
    private ParkDeathScreen deathScreen;
    private ParkMascot killer;
    private int routePost = -1;
    private int heardFailures;
    private double showLitFalconUntil;
    private AudioClip wingbeat, howl;
    private FirstNightRules.Visitor shownVisitor;
    private int shownRoom = -1;
    private const int MaxCharges = 15;
    private const double InstallationSeconds = 5;
    private int installationPost = -1;
    private double installationEnds;
    private readonly System.Collections.Generic.HashSet<int> installed = new();
    private double Duration => Number == 1 ? 350.0 : 420.0;
    private bool missedInstallations;
    private const double FlashDuration = 1.0;

    private Light beam;
    private int charges = MaxCharges;
    private double startTime, flashEnds;
    private ParkRunController player;
    private ParkCameraAnomalies cameraAnomalies;
    private ParkNightEasterEggs easterEggs;
    private ParkPostEasterEggs postEasterEggs;
    private ParkTerry0511 terry0511;
    private readonly System.Collections.Generic.HashSet<int> seenAnomalies = new();
    private int anomalyChannel = -1;
    private double anomalyWatchStarted;
    public int Hour { get; private set; }
    private GUIStyle victoryTime, victoryTitle;
    private bool briefing;
    private GUIStyle briefingText;
    private static readonly string[] Briefings = {
        "До шести утра установи камеры по всему парку. У входа и в шатре они уже работают.\n\nНаведи курсор на «Карта» внизу слева и выбери соседнюю локацию. По прибытии нажми «Установить камеру» и дождись конца монтажа. Камеру у хоздвора тоже установи — передатчик подключишь после смены.\n\n«Камеры» внизу справа открывают планшет. Проверь, где Терри. Если он перекрыл путь, обойди его. Слышишь тяжёлые шаги рядом — беги. Металлический лязг означает поломку: дождись ухода Ларри и почини камеру на месте.",
        "Уми можно заметить на камерах. У твоей локации она покажется со стороны аллеи и пойдёт к посту. Увидишь длинные уши или услышишь тихий шорох — закрой планшет и нажми «Спрятаться». Можно выглянуть и проследить за Уми. Выходи, когда она развернётся и пойдёт обратно.",
        "Кешу выдаёт свист. Переключай камеры и прислушивайся: на его канале свист громче. Смотри на Кешу, пока он не уйдёт. Если камера потеряла сигнал, сначала почини её.",
        null,
        "Следи за Савелием по камерам. Уходи с его пути и выбирай свободную локацию. Если он добрался до тебя, прислушайся к крыльям. Закрой планшет, выйди из укрытия и повернись на звук. Направь фонарик на птицу и нажми ПКМ.",
        null,
        "Клык. Его видно на камерах по пути к тебе. Смени локацию заранее. При нарастающем вое посвети волку в глаза. Беги дальше соседней локации, чтобы оторваться от него.\n\nГод. После трубного звука проверь камеры. Видишь слона без воя — прячься до тишины. Слышишь вой без слона на камерах — закрой планшет и посвети на него.\n\nЕсли видишь слона и слышишь вой, беги. Год пойдёт следом. На новом месте снова проверь сигналы. Если прячешься, дождись тишины, прежде чем выглянуть."
    };
    private bool completed, lost, selectingNight, loading;
    private FirstNightRules rules;
    private static ParkAnimatronicSettings.Profile pendingCustom;
    private ParkAnimatronicSettings.Profile custom;
    public bool IsCustom => custom != null;
    private static int nextNight = 1;
    internal static bool ExtraReplay { get; private set; }
    private static bool loadBus;

    private const int SecretChancePercent = 10;
    private const string SecretKey = "Terry.Extra.StoryGames.v1";

    // Capture the old archive once, before the campaign can advance or reset.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ImportExtraArchives()
    {
        if (PlayerPrefs.HasKey(SecretKey) && PlayerPrefs.HasKey(ParkProgress.PostArchiveKey)) return;
        int found = 0;
        for (int day = 1; day <= LastNight; day++)
            if (PreviouslyUnlocked(day)) found |= 1 << (day - 1);
        if (!PlayerPrefs.HasKey(SecretKey)) PlayerPrefs.SetInt(SecretKey, found);
        if (!PlayerPrefs.HasKey(ParkProgress.PostArchiveKey)) PlayerPrefs.SetInt(ParkProgress.PostArchiveKey, found);
        PlayerPrefs.Save();
    }

    internal static bool MiniGameUnlocked(int day) =>
        (PlayerPrefs.GetInt(SecretKey, 0) & (1 << (day - 1))) != 0;

    private static int RollStoryGame()
    {
        if (UnityEngine.Random.Range(0, 100) >= SecretChancePercent) return 0;
        var unseen = new System.Collections.Generic.List<int>(LastNight);
        for (int day = 1; day <= LastNight; day++)
            if (!MiniGameUnlocked(day)) unseen.Add(day);
        if (unseen.Count == 0) return 0;

        int selected = unseen[UnityEngine.Random.Range(0, unseen.Count)];
        PlayerPrefs.SetInt(SecretKey, PlayerPrefs.GetInt(SecretKey) | (1 << (selected - 1)));
        PlayerPrefs.Save();
        return selected;
    }

    private static bool PreviouslyUnlocked(int day)
    {
        if (ParkProgress.CompletedNight < day) return false;
        return day switch {
            1 => ParkPostNight.SegmentCompleted || ParkProgress.CompletedNight > 1,
            2 => !ParkProgress.PendingBus, 3 => !ParkProgress.PendingRecords,
            4 => !ParkProgress.PendingEdit, 5 => !ParkProgress.PendingHome,
            6 => !ParkProgress.PendingTerry, 7 => !ParkProgress.PendingFinale,
            _ => false
        };
    }

    internal static void PlayExtra(int day, bool mini)
    {
        if (day < 1 || day > 7 || !(mini ? MiniGameUnlocked(day) : ParkProgress.PostNightUnlocked(day))) return;
        ExtraReplay = true;
        Time.timeScale = 1;
        if (mini && day < 7)
            Terry.MiniGames.MiniGameModule.LoadAfterDay(day, ReturnToMenu);
        else if (mini) SceneManager.LoadSceneAsync(FinalWorkshop.ScenePath);
        else if (day <= 2)
        {
            loadBus = day == 2;
            StartFromMenu(1);
        }
        else SceneManager.LoadSceneAsync(day switch {
            3 => ParkProgress.RecordsScene, 4 => ParkProgress.EditScene,
            5 => ParkProgress.HomeScene, 6 => ParkProgress.TerryScene, _ => ParkProgress.FinalScene
        });
    }
    public int Number { get; private set; } = 1;
    private Transform terry, larry, umi, kesha;
    private readonly System.Collections.Generic.Dictionary<ParkMascot, Transform> waiting = new();

    private Material windyMaterial;

    private Transform CreateNightMascot(ParkMascot kind, bool closeUp = false)
    {
        if (custom == null || !custom.windyPortraits) return player.CreateMascot(kind);
        if (!windyMaterial)
        {
            windyMaterial = new Material(player.MascotMaterial);
            windyMaterial.SetTexture("_BaseColorMap", Resources.Load<Texture2D>("CustomNight/Windy31"));
            windyMaterial.SetColor("_BaseColor", Color.white);
            windyMaterial.SetFloat("_DoubleSidedEnable", 1f);
            windyMaterial.SetFloat("_AlphaCutoff", .45f);
            UnityEngine.Rendering.HighDefinition.HDMaterial.SetAlphaClipping(windyMaterial, true);
            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(windyMaterial);
        }
        var root = new GameObject("Windy31 " + kind).transform;
        for (int i = 0; i < (closeUp ? 1 : 2); i++)
        {
            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name = i == 0 ? (kind == ParkMascot.Terry ? "Морда" : "Голова") : "Профиль";
            card.transform.SetParent(root, false);
            card.transform.localPosition = Vector3.up * .86f;
            card.transform.localScale = new Vector3(1.86f, 1.72f, 1f);
            card.transform.localRotation = Quaternion.Euler(0, i == 0 ? 180 : 90, 0);
            var col = card.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            card.GetComponent<Renderer>().sharedMaterial = windyMaterial;
            if (kind == ParkMascot.Kesha || kind == ParkMascot.Terry)
                card.layer = ParkMascots.SurveillanceLayer;
        }
        return root;
    }

    private void PlaceWaitingMascot(ParkMascot kind, float height = 0f)
    {
        Transform actor = CreateNightMascot(kind);
        player.PlaceMascot(actor, rules.StartingPost(kind), kind);
        actor.position += Vector3.up * height;
        waiting.Add(kind, actor);
    }

    private void WakeMascot(ParkMascot kind)
    {
        if (!waiting.TryGetValue(kind, out Transform actor)) return;
        waiting.Remove(kind);
        actor.gameObject.SetActive(false);
        Destroy(actor.gameObject);
    }
    private ParkPostNight postNight;
    private ParkRecordsPostNight records;
    public bool IsPostNight => records || (postNight && postNight.Active);
    private bool EasterEggsSafe => easterEggs != null && !briefing && !completed && !IsPostNight &&
        NightTime < Duration && !rules.Caught && rules.Intruder == FirstNightRules.Visitor.None &&
        rules.Approaching == FirstNightRules.Visitor.None && rules.AttackAt < 0 && rules.UmiAttackAt < 0 &&
        rules.Kesha < 0;

    internal void OnCameraSelected(int channel)
    {
        easterEggs?.HideFlashlight();
        if (channel < 0 || !EasterEggsSafe) return;
        double now = Time.unscaledTimeAsDouble;
        bool allowRandom = now - startTime >= 20d;
        if (terry0511?.TryShowForced(channel, now) == true ||
            (allowRandom && terry0511?.TryAppear(channel, now) == true))
        {
            ClearCameraEffectsForTerry0511();
            return;
        }
        if (!allowRandom) return;
        if (channel == player.CircusPost)
            easterEggs.TryShowCircus(player.PostCamera(channel), now);
        else if (channel == player.StationPost && !rules.Occupant(channel).HasValue)
            easterEggs.TryShowStation(player.PostCamera(channel), now);
        else if (!rules.Occupant(channel).HasValue)
            easterEggs.TryShowAttraction(channel + 1, player.PostCamera(channel), now);
    }

    private void ClearCameraEffectsForTerry0511()
    {
        easterEggs?.HideCameraEffect();
        cameraAnomalies?.Clear();
    }

    internal void OnCameraClosed()
    {
        easterEggs?.HideCameraEffect();
        terry0511?.Hide();
    }
    public bool IsChannelAvailable(int index) => records || (index != GetComponent<ParkRunController>().YardPost ?
        (Number != 1 || IsPostNight || installed.Contains(index)) :
        (IsPostNight ? postNight.SignalConnected : Number > 1 && ParkPostNight.CameraConnected));

    public void DrawPostNightOverlay()
    {
        if (records) records.DrawOverlay();
        else postNight.DrawOverlay();
    }
    private int keshaPost = -1;
    private int umiPost = -1;
    private double umiLeaveStarted;
    private int umiLeaveRoom = -1;
    private const float UmiLeaveSeconds = 3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSelection()
    {
        nextNight = 1;
        ExtraReplay = false;
        pendingCustom = null;
        loadBus = false;
    }

    public static void StartCustomNight(ParkAnimatronicSettings.Profile profile)
    {
        if (ParkProgress.CompletedNight < 7) return;
        pendingCustom = profile;
        StartFromMenu(LastNight);
    }

    public static void StartFromMenu(int number)
    {
        nextNight = Mathf.Clamp(number, 1, LastNight);
        Time.timeScale = 1;
        SceneManager.LoadSceneAsync(ParkProgress.GameScene);
    }

    public static void ReturnToMenu()
    {
        Time.timeScale = 1;
        ExtraReplay = false;
        SceneManager.LoadSceneAsync(ParkProgress.MenuScene);
    }
    private int terryPost = -1, larryPost = -1;
    private double NightTime => Time.unscaledTimeAsDouble - startTime;
    public bool IsBroken(int channel) => !IsPostNight && rules != null && rules.IsBroken(channel);
    public bool IsPassageBlocked(int destination) => records && records.IsPassageBlocked(destination);
    public bool IsHunterNearby(int destination) => records && records.IsHunterNearby(destination);

    public bool TryDepart(int next)
    {
        if (records) return records.TryTravel(next);
        if (IsPostNight) return postNight.TryTravel(next);
        if (briefing || completed || !rules.CanDepart(NightTime)) return false;
        if (CheckEntry(next)) return false;
        rules.Depart();
        return true;
    }

    public bool CheckEntry(int room)
    {
        if (records) return false;
        if (IsPostNight)
        {
            postNight.OnSafeArrival(room);
            return false;
        }
        if (briefing || completed) return false;
        var occupant = rules.Occupant(room);
        if (!occupant.HasValue) return false;
        FinishNight(NightTime < Duration, occupant);
        return true;
    }

    private void Start()
    {
        player = GetComponent<ParkRunController>();
        var editor = FindFirstObjectByType<ParkEditPostNight>();
        var finale = FindFirstObjectByType<ParkFinalPostNight>();
        if (editor || finale)
        {
            player.enabled = false;
            GetComponent<Camera>().enabled = false;
            GetComponent<AudioListener>().enabled = false;
            enabled = false;
            if (editor) editor.BindArchive(player);
            else finale.BindArchive(player);
            return;
        }
        records = FindFirstObjectByType<ParkRecordsPostNight>();
        if (records)
        {
            Number = 3;
            Hour = 6;
            PreparePlayerSounds();
            records.Begin(player, this);
            return;
        }
        if (loadBus)
        {
            loadBus = false;
            player.enabled = false;
            enabled = false;
            gameObject.AddComponent<ParkBusPostNight>().Begin(player);
            return;
        }
        Number = nextNight;
        nextNight = 1;
        custom = pendingCustom;
        pendingCustom = null;
        if (Number == 2 && !IsCustom) cameraAnomalies = player.CameraAnomalies;
        if (!ExtraReplay && !IsCustom) ParkProgress.RecordStarted(Number);
        Hour = Number == 1 ? 1 : 0;
        rules = player.CreateNight(Number, custom);
        installed.Add(player.CurrentPost);
        installed.Add(player.CircusPost);
        if (rules.Settings.terry) terry = CreateNightMascot(ParkMascot.Terry);
        if (rules.Settings.larry) larry = CreateNightMascot(ParkMascot.Larry);
        if (rules.Settings.umi)
        {
            umi = CreateNightMascot(ParkMascot.Umi);
            umi.gameObject.SetActive(false);
        }
        if (rules.Settings.kesha)
        {
            kesha = CreateNightMascot(ParkMascot.Kesha);
            kesha.gameObject.SetActive(false);
        }
        PreparePlayerSounds();
        background = gameObject.AddComponent<AudioSource>();
        background.playOnAwake = false;
        var landmarkObject = new GameObject("Звук локации");
        landmarkObject.transform.SetParent(transform, false);
        landmark = landmarkObject.AddComponent<AudioSource>();
        landmark.playOnAwake = false;
        landmark.spatialBlend = 1f;
        landmark.dopplerLevel = 0f;
        landmark.rolloffMode = AudioRolloffMode.Linear;
        landmark.minDistance = 2f;
        landmark.maxDistance = 18f;
        railTap = CreateEffect(Effect.RailTap, 1.3);
        wheelCreak = CreateEffect(Effect.WheelCreak, 1.8);
        background.loop = true;
        background.priority = 200;
        nightHum = CreateNightHum();
        background.clip = nightHum;
        metalCreak = CreateEffect(Effect.MetalCreak, 2.6);
        distantImpact = CreateEffect(Effect.DistantImpact, 2.1);
        cableMoan = CreateEffect(Effect.CableMoan, 3.2);
        flashOn = CreateEffect(Effect.FlashOn, .08);
        flashOff = CreateEffect(Effect.FlashOff, .07);
        dawn = CreateEffect(Effect.Dawn, 1.8);
        jumpscare = Resources.Load<AudioClip>("ParkJumpscare");
        deathScreen = new ParkDeathScreen(gameObject);
        defeat = CreateEffect(Effect.Defeat, 1.1);
        encounterAudio = gameObject.AddComponent<AudioSource>();
        encounterAudio.loop = true;
        footsteps = CreateCue(ParkMascot.Terry);
        scratching = CreateCue(ParkMascot.Umi);
        chirp = CreateCue(ParkMascot.Kesha);
        clank = CreateCue(ParkMascot.Larry);
        if (rules.Settings.HasVisitors)
        {
            falcon = CreateNightMascot(ParkMascot.Falcon);
            wolf = CreateNightMascot(ParkMascot.Wolf);
            falcon.gameObject.SetActive(false);
            wolf.gameObject.SetActive(false);
            if (rules.Settings.elephant)
            {
                elephant = CreateNightMascot(ParkMascot.Elephant);
                elephant.gameObject.SetActive(false);
                trumpet = CreateCue(ParkMascot.Elephant);
            }
            var emitter = new GameObject("Звук крыльев");
            emitter.transform.SetParent(transform, false);
            warning = emitter.AddComponent<AudioSource>();
            warning.spatialBlend = 1;
            warning.minDistance = 6;
            warning.dopplerLevel = 0;
            warning.loop = true;
            wingbeat = CreateWarning(false);
            howl = CreateWarning(true);
        }
        if (terry) player.PlaceMascot(terry, terryPost = rules.Terry, ParkMascot.Terry);
        if (larry) player.PlaceMascot(larry, larryPost = rules.Larry, ParkMascot.Larry);
        if (umi) PlaceWaitingMascot(ParkMascot.Umi);
        if (rules.Settings.falcon) PlaceWaitingMascot(ParkMascot.Falcon, 2.2f);
        if (rules.Settings.wolf) PlaceWaitingMascot(ParkMascot.Wolf, ParkMascots.WolfHeight);
        if (rules.Settings.elephant) PlaceWaitingMascot(ParkMascot.Elephant, ParkMascots.ElephantHeight);
        var lamp = new GameObject("Фонарик");
        lamp.transform.SetParent(transform, false);
        lamp.transform.localPosition = new Vector3(.08f, -.08f, .12f);
        beam = lamp.AddComponent<Light>();
        beam.type = LightType.Spot;
        lamp.AddComponent<HDAdditionalLightData>();
        beam.lightUnit = UnityEngine.Rendering.LightUnit.Candela;
        beam.intensity = 2800f;
        beam.color = new Color(1f, .94f, .81f);
        beam.range = 42f;
        beam.spotAngle = 56f;
        beam.innerSpotAngle = 28f;
        beam.shadows = LightShadows.Soft;
        beam.enabled = false;
        if (Number > 1)
        {
            easterEggs = new ParkNightEasterEggs(transform, player.MascotMaterial);
            postEasterEggs = new ParkPostEasterEggs(player);
            if (terry0511Portrait) terry0511 = new ParkTerry0511(player, terry0511Portrait);
        }
        if (Number == 1 && (ExtraReplay || ParkPostNight.HasUnfinishedSegment)) BeginPostNight();
        else if (!IsCustom && Briefings[Number - 1] != null)
        {
            briefing = true;
            player.enabled = false;
        }
        else StartNightClock();
    }

    private void PreparePlayerSounds()
    {
        effects = gameObject.AddComponent<AudioSource>();
        effects.playOnAwake = false;
        leftStep = CreateEffect(Effect.LeftStep, .21);
        rightStep = CreateEffect(Effect.RightStep, .23);
        channelChange = CreateEffect(Effect.ChannelChange, .12);
        unfold = CreateEffect(Effect.Map, .29);
        tabletOn = CreateEffect(Effect.Tablet, .22);
        tabletOff = CreateEffect(Effect.TabletOff, .18);
    }

    private enum Effect { LeftStep, RightStep, Map, Tablet, TabletOff, ChannelChange, FlashOn, FlashOff, Dawn, Applause, Defeat, MetalCreak, DistantImpact, CableMoan, RailTap, WheelCreak, LidSlam }

    internal static AudioClip CreateLidSlam() => CreateEffect(Effect.LidSlam, .7);
    internal static AudioClip CreateApplause() => CreateEffect(Effect.Applause, 1.8);

    public void PlayRunStep()
    {
        if (IsPostNight && (postNightFootsteps ??= new PostNightFootsteps(effects)).Play(.68f)) return;
        effects.PlayOneShot(nextStepRight ? rightStep : leftStep, .21f);
        nextStepRight = !nextStepRight;
    }

    public void PlayChannelChange() => effects.PlayOneShot(channelChange, .33f);

    private void SetFlashlight(bool lit)
    {
        if (beam.enabled == lit) return;
        beam.enabled = lit;
        effects.PlayOneShot(lit ? flashOn : flashOff, .43f);
    }
    public void PlayMapOpen() => effects.PlayOneShot(unfold, .34f);
    public void PlayTabletClose() => effects.PlayOneShot(tabletOff, .30f);
    public void PlayTabletOpen() => effects.PlayOneShot(tabletOn, .32f);

    private void StartNightClock()
    {
        startTime = Time.unscaledTimeAsDouble;
        nextDistantSound = ambienceRandom.Next(80, 131);
        background.volume = 0f;
        background.Play();
    }

    private static AudioClip CreateNightHum()
    {
        const int rate = 11025, seconds = 16;
        var samples = new float[rate * seconds];
        var noise = new System.Random(73);
        double wind = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i / rate;
            double cycle = 2 * Math.PI * t / seconds;
            double swell = .65 + .2 * Math.Cos(cycle) + .15 * Math.Cos(3 * cycle);
            wind = .974 * wind + .026 * (2 * noise.NextDouble() - 1);
            // Periodic tones meet exactly at the seam; taper only the wind there.
            double windWindow = Math.Min(1, Math.Min(t, seconds - t) * 2);
            samples[i] = (float)(swell * (.19 * Math.Sin(2 * Math.PI * 63 * t) +
                .12 * Math.Sin(2 * Math.PI * 66 * t) + .06 * Math.Sin(2 * Math.PI * 127 * t))
                + .55 * wind * windWindow);
        }
        var clip = AudioClip.Create("Ночной парк", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void UpdateBackground(double elapsed)
    {
        bool threat = rules.Intruder != FirstNightRules.Visitor.None || rules.AttackAt >= 0 ||
            rules.Umi >= 0 || rules.Kesha >= 0;
        background.volume = Mathf.MoveTowards(background.volume, threat ? .055f : .14f,
            Time.unscaledDeltaTime * .15f);
        UpdateLandmarkSound(elapsed, threat || rules.Approaching != FirstNightRules.Visitor.None);
        if (elapsed < nextDistantSound) return;
        int next = lastDistantSound < 0 ? ambienceRandom.Next(3) :
            (lastDistantSound + 1 + ambienceRandom.Next(2)) % 3;
        AudioClip clip = next == 0 ? metalCreak : next == 1 ? distantImpact : cableMoan;
        background.PlayOneShot(clip, .85f);
        lastDistantSound = next;
        nextDistantSound = elapsed + ambienceRandom.Next(80, 131);
    }

    private void UpdateLandmarkSound(double elapsed, bool threat)
    {
        int post = player.IsRunning ? -1 : player.CurrentPost;
        if (post != landmarkPost)
        {
            landmark.Stop();
            landmark.clip = null;
            landmarkPost = post;
            if (post >= 0)
            {
                Transform location = player.PostSeat(post).parent;
                bool station = location.name == "Станция для паровоза";
                if (station || location.name == "Колесо обозрения")
                {
                    landmark.clip = station ? railTap : wheelCreak;
                    landmark.transform.position = location.TransformPoint(
                        station ? new Vector3(-1.5f, .8f, -6f) : new Vector3(0f, 4f, 0f));
                    nextLandmarkSound = elapsed + 1.2;
                }
            }
        }
        if (!landmark.clip) return;
        landmark.volume = threat ? .014f : .07f;
        if (threat || elapsed < nextLandmarkSound) return;
        landmark.pitch = .95f + .1f * (float)ambienceRandom.NextDouble();
        landmark.Play();
        nextLandmarkSound = elapsed + ambienceRandom.Next(16, 29);
    }

    private static double Bell(double t, double hz)
    {
        if (t <= 0) return 0;
        double wave = 2 * Math.PI * hz * t;
        return Math.Min(1, t * 100) * Math.Exp(-3.4 * t) *
            (Math.Sin(wave) + .21 * Math.Sin(wave * 2.76));
    }

    private static AudioClip CreateEffect(Effect effect, double duration)
    {
        const int rate = 22050;
        var samples = new float[(int)(rate * duration)];
        var random = new System.Random(19);
        double grain = 0;
        double claps = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i / rate;
            double noise = 2 * random.NextDouble() - 1;
            grain = .76 * grain + .24 * noise;
            double sound;
            switch (effect)
            {
                case Effect.LeftStep:
                case Effect.RightStep:
                    bool right = effect == Effect.RightStep;
                    double toeTime = t - (right ? .069 : .056);
                    double heel = Math.Exp(-38*t) * (.34*Math.Sin(2*Math.PI*(right ? 78 : 90)*t) + 1.2*grain);
                    double scuff = toeTime < 0 ? 0 : Math.Min(1, toeTime*180) *
                        Math.Exp(-24*toeTime) * (.75*grain + .19*noise);
                    sound = heel + scuff;
                    break;
                case Effect.FlashOn:
                case Effect.FlashOff:
                    bool on = effect == Effect.FlashOn;
                    double latch = t - (on ? .019 : .012);
                    sound = Math.Exp(-135*t) * (.5*noise + .38*Math.Sin(2*Math.PI*(on ? 1600 : 950)*t));
                    if (latch > 0) sound += .4*Math.Exp(-170*latch)*Math.Sin(2*Math.PI*(on ? 1050 : 670)*latch);
                    break;
                case Effect.ChannelChange:
                    sound = .52*(noise-grain)*Math.Exp(-33*t) +
                        .21*Math.Sin(2*Math.PI*(980*t - 2100*t*t))*Math.Exp(-35*t);
                    break;
                case Effect.Map:
                    double folds = .25 + .75 * Math.Pow(Math.Sin(27*t), 2);
                    sound = 1.3 * grain * folds * Math.Sin(Math.PI*t/duration);
                    break;
                case Effect.Tablet:
                    sound = .48 * grain * Math.Exp(-65*t) + .33 * Bell(t-.045, 850) + .21 * Bell(t-.10, 1190);
                    break;
                case Effect.TabletOff:
                    double latchTime = Math.Max(0, t - .085);
                    sound = .32 * Math.Sin(2*Math.PI*(740*t - 1500*t*t))*Math.Exp(-29*t) +
                        (t >= .085 ? .54*grain*Math.Exp(-78*latchTime) : 0);
                    break;
                case Effect.MetalCreak:
                    double bend = 2*Math.PI*(218*t + 18*t*t) + 3*Math.Sin(19*t);
                    sound = Math.Pow(Math.Sin(Math.PI*t/duration), 2) *
                        (.28*Math.Sin(bend) + .14*Math.Sin(2.43*bend) + .23*grain);
                    break;
                case Effect.RailTap:
                    sound = .52 * Bell(t, 645) + .25 * Bell(t - .17, 910) + .19 * Bell(t - .51, 645);
                    break;
                case Effect.LidSlam:
                    sound = (.71 * grain + .32 * noise) * Math.Exp(-52 * t) +
                        .48 * Bell(t, 137) + .35 * Bell(t, 422) + .19 * Bell(t - .064, 675);
                    break;
                case Effect.WheelCreak:
                    double friction = 2 * Math.PI * (310*t - 34*t*t) + .65*Math.Sin(23*t);
                    sound = Math.Pow(Math.Sin(Math.PI*t/duration), 2) *
                        (.26*Math.Sin(friction) + .12*Math.Sin(2.07*friction) + .17*grain);
                    break;
                case Effect.DistantImpact:
                    sound = .68*Bell(t, 83) + .35*Bell(t-.34, 111) +
                        .2*Bell(t-.73, 83) + .5*grain*Math.Exp(-9*t);
                    break;
                case Effect.CableMoan:
                    double tension = 2*Math.PI*(154*t - 5*t*t) + .65*Math.Sin(7*t);
                    sound = Math.Pow(Math.Sin(Math.PI*t/duration), 2) *
                        (.37*Math.Sin(tension) + .15*Math.Sin(1.49*tension));
                    break;
                case Effect.Dawn:
                    sound = .45 * Bell(t, 523.25) + .4 * Bell(t-.28, 659.25) + .42 * Bell(t-.56, 783.99);
                    break;
                case Effect.Applause:
                    claps *= .994;
                    if (random.NextDouble() < 42.0 / rate)
                        claps += .12 + .28 * random.NextDouble();
                    sound = (.58 * noise + .62 * grain) * claps * Math.Sin(Math.PI * t / duration);
                    break;
                default:
                    sound = Math.Exp(-4*t) * (.64*Math.Sin(2*Math.PI*(136*t - 40*t*t)) + .48*grain);
                    break;
            }
            samples[i] = (float)(sound * Math.Min(1, t*180) * Math.Min(1, (duration-t)*65));
        }
        var clip = AudioClip.Create(effect.ToString(), samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    internal static AudioClip CreateCue(ParkMascot kind)
    {
        const int rate = 22050;
        float[] samples = new float[rate * 2];
        var random = new System.Random(31);
        double grain = 0, phase = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i / rate;
            double noise = 2 * random.NextDouble() - 1;
            grain = .8 * grain + .2 * noise;
            double pulse, sound;
            switch (kind)
            {
                case ParkMascot.Elephant:
                    phase += 2 * Math.PI * (190 + 140 * Math.Sin(Math.PI * Math.Min(t, .75) / .75)) / rate;
                    sound = t < .75 ? Math.Sin(Math.PI * t / .75) *
                        (.45 * Math.Sin(phase) + .27 * Math.Sin(3*phase) + .13 * Math.Sin(5*phase)) : 0;
                    break;
                case ParkMascot.Terry:
                    pulse = t % .94;
                    sound = Math.Exp(-12 * pulse) * (.72 * Math.Sin(2 * Math.PI * (96 * pulse - 10 * pulse * pulse)) + .55 * grain);
                    break;
                case ParkMascot.Kesha:
                    pulse = t < .28 ? t : t - .28;
                    phase += 2 * Math.PI * (1250 + 510 * Math.Sin(14 * pulse)) / rate;
                    sound = pulse < .21 ? .53 * Math.Pow(Math.Sin(Math.PI * pulse / .21), 2) * Math.Sin(phase) : 0;
                    break;
                case ParkMascot.Umi:
                    pulse = t % .18;
                    sound = t < .54 ? 1.8 * grain * Math.Pow(Math.Sin(Math.PI * pulse / .18), 4) : 0;
                    break;
                default:
                    sound = Math.Exp(-9 * t) * (.46 * Math.Sin(2 * Math.PI * 620 * t) + .32 * Math.Sin(2 * Math.PI * 917 * t) + .5 * grain);
                    break;
            }
            samples[i] = Mathf.Clamp((float)(sound * Math.Min(1, t * 180) * Math.Min(1, (2 - t) * 100)), -1f, 1f);
        }
        var clip = AudioClip.Create(kind.ToString(), samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void UpdateEncounterAudio()
    {
        AudioClip cue = rules.AttackAt >= 0 ? footsteps : rules.Kesha >= 0 ? chirp :
            rules.Umi >= 0 ? scratching :
            rules.Intruder == FirstNightRules.Visitor.Elephant && rules.Response != FirstNightRules.ElephantResponse.Hide ? howl : null;
        if (encounterAudio.clip != cue)
        {
            encounterAudio.Stop();
            encounterAudio.clip = cue;
            if (cue) encounterAudio.Play();
        }
        encounterAudio.volume = ThreatVolume * (cue == scratching ? (rules.UmiAttackAt < 0 ? .16f : .38f) :
            cue == chirp && player.SelectedChannel != rules.Kesha ? .46f : .9f);
        if (rules.Failures != heardFailures)
        {
            encounterAudio.PlayOneShot(clank, .8f);
        }
        heardFailures = rules.Failures;
    }

    internal static AudioClip CreateWarning(bool wolfCall)
    {
        const int rate = 22050;
        var samples = new float[rate * 2];
        var noise = new System.Random(53);
        double phase = 0, rustle = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i / rate;
            double envelope = Math.Pow(Math.Sin(Math.PI * t / 2), 2);
            phase += 2 * Math.PI * (255 + 75 * Math.Sin(Math.PI * t / 2)) / rate;
            rustle = .75 * rustle + .25 * (2 * noise.NextDouble() - 1);
            double sound = wolfCall ? .65 * Math.Sin(phase) + .2 * Math.Sin(2 * phase) :
                rustle * Math.Pow(Math.Sin(4 * Math.PI * t), 6);
            samples[i] = (float)(sound * envelope);
        }
        var clip = AudioClip.Create(wolfCall ? "Вой" : "Взмахи крыльев", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void ShowVisitor(double elapsed)
    {
        if (!warning) return;
        if (rules.ApproachRoom >= 0)
        {
            if (routePost != rules.ApproachRoom)
            {
                bool approachingWolf = rules.Approaching == FirstNightRules.Visitor.Wolf;
                bool approachingElephant = rules.Approaching == FirstNightRules.Visitor.Elephant;
                WakeMascot(approachingElephant ? ParkMascot.Elephant : approachingWolf ? ParkMascot.Wolf : ParkMascot.Falcon);
                var actor = approachingElephant ? elephant : approachingWolf ? wolf : falcon;
                if (elephant) elephant.gameObject.SetActive(approachingElephant);
                if (approachingElephant)
                    foreach (Transform part in elephant) part.gameObject.layer = ParkMascots.SurveillanceLayer;
                falcon.gameObject.SetActive(!approachingWolf && !approachingElephant);
                wolf.gameObject.SetActive(approachingWolf);
                routePost = rules.ApproachRoom;
                player.PlaceMascot(actor, routePost, approachingElephant ? ParkMascot.Elephant : approachingWolf ? ParkMascot.Wolf : ParkMascot.Falcon);
                actor.position += Vector3.up * (approachingElephant ? ParkMascots.ElephantHeight : approachingWolf ? ParkMascots.WolfHeight : 2.2f);
            }
            return;
        }
        if (routePost >= 0)
        {
            routePost = -1;
            if (elephant) elephant.gameObject.SetActive(false);
            falcon.gameObject.SetActive(false);
            wolf.gameObject.SetActive(false);
        }
        if (shownVisitor != rules.Intruder || (rules.Intruder == FirstNightRules.Visitor.Elephant && shownRoom != rules.IntruderRoom))
        {
            shownVisitor = rules.Intruder;
            shownRoom = rules.IntruderRoom;
            bool showWolf = shownVisitor == FirstNightRules.Visitor.Wolf;
            falcon.gameObject.SetActive(shownVisitor == FirstNightRules.Visitor.Falcon);
            wolf.gameObject.SetActive(showWolf);
            bool showElephant = shownVisitor == FirstNightRules.Visitor.Elephant;
            if (elephant) elephant.gameObject.SetActive(showElephant);
            warning.Stop();
            if (shownVisitor != FirstNightRules.Visitor.None)
            {
                if (showElephant)
                {
                    bool onCamera = rules.ElephantChannel >= 0;
                    foreach (Transform part in elephant)
                        part.gameObject.layer = onCamera ? ParkMascots.SurveillanceLayer : 0;
                    if (onCamera)
                    {
                        player.PlaceMascot(elephant, rules.ElephantChannel, ParkMascot.Elephant);
                        elephant.position += Vector3.up * ParkMascots.ElephantHeight;
                    }

                }
                Transform actor = showElephant ? elephant : showWolf ? wolf : falcon;
                if ((!showElephant || rules.ElephantChannel < 0) &&
                    !player.TryPlaceVisitor(actor, rules.IntruderRoom, showElephant ? ParkMascots.ElephantHeight : showWolf ? ParkMascots.WolfHeight : 0f))
                {
                    rules.SkipBlockedVisit(elapsed);
                    actor.gameObject.SetActive(false);
                    return;
                }
                warning.transform.position = showElephant && rules.ElephantChannel >= 0 ? transform.position : actor.position;
                warning.clip = showElephant ? trumpet : showWolf ? howl : wingbeat;
                warning.Play();
            }
        }
        if (shownVisitor == FirstNightRules.Visitor.Falcon) warning.transform.position = falcon.position;
        if (shownVisitor == FirstNightRules.Visitor.None)
            falcon.gameObject.SetActive(elapsed < showLitFalconUntil);
        if (shownVisitor == FirstNightRules.Visitor.Elephant && rules.ElephantChannel < 0)
            elephant.gameObject.SetActive(player.SelectedChannel < 0);
        if (rules.WolfStunned) warning.Stop();
        warning.volume = ThreatVolume * (shownVisitor == FirstNightRules.Visitor.Wolf ?
            Mathf.Lerp(.15f,.8f,1f - (float)(rules.IntruderDeadline - elapsed) / 9f) : .95f);
    }

    private void OnDestroy()
    {
        if (windyMaterial) Destroy(windyMaterial);
        easterEggs?.Dispose();
        postEasterEggs?.Clear();
        terry0511?.Dispose();
        foreach (var clip in new[] { railTap, wheelCreak, leftStep, rightStep, unfold, tabletOn, tabletOff, channelChange, flashOn, flashOff, dawn, defeat, nightHum, metalCreak, distantImpact, cableMoan })
            if (clip) Destroy(clip);
        if (footsteps) Destroy(footsteps);
        if (scratching) Destroy(scratching);
        if (chirp) Destroy(chirp);
        if (clank) Destroy(clank);
        if (wingbeat) Destroy(wingbeat);
        if (howl) Destroy(howl);
        if (trumpet) Destroy(trumpet);
    }

    private void Update()
    {
        if (records) return;
        if (terry0511?.Revealing == true)
        {
            terry0511.TickReveal(Time.unscaledTimeAsDouble);
            return;
        }
        if (dawnView != null && dawnView.Tick() && dawn) effects.PlayOneShot(dawn, .52f);
        if (scare != null)
        {
            if (scare.Active) scare.Animate();
            else
            {
                ClearScare();
                effects.Stop();
                int secret = RollStoryGame();
                if (secret != 0)
                {
                    loading = true;
                    PlayExtra(secret, true);
                    return;
                }
                deathScreen.BeginSignalLost();
            }
        }
        if (lost) deathScreen?.Tick();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if ((IsPostNight || (!briefing && !completed)) && ParkSkipInput.Pressed)
        {
            if (IsPostNight) postNight.Skip();
            else FinishNight(false, debugSkip: true);
            return;
        }
#endif
        if (briefing || completed) return;
        double now = Time.unscaledTimeAsDouble;
        double elapsed = now - startTime;
        Hour = (Number == 1 ? 1 : 0) + (int)(Math.Min(elapsed, Duration) / 70);
        if (installationPost >= 0)
        {
            if (!player.CanRepairHere || player.CurrentPost != installationPost)
                installationPost = -1;
            else if (Math.Min(elapsed, Duration) >= installationEnds)
            {
                installed.Add(installationPost);
                installationPost = -1;
            }
        }
        rules.Tick(Math.Min(elapsed, Duration), player.CurrentPost, player.IsRunning, player.CanRepairHere, player.IsHidden, player.ViewedChannel, player.IsPeeking);
        if (terryPost != rules.Terry) player.PlaceMascot(terry, terryPost = rules.Terry, ParkMascot.Terry);
        if (larryPost != rules.Larry) player.PlaceMascot(larry, larryPost = rules.Larry, ParkMascot.Larry);
        if (umi && umiPost != rules.Umi)
        {
            if (rules.Umi >= 0) WakeMascot(ParkMascot.Umi);
            if (rules.Umi < 0 && umiPost >= 0)
            {
                umiLeaveRoom = umiPost;
                umiLeaveStarted = elapsed;
            }
            else umiLeaveRoom = -1;
            umiPost = rules.Umi;
            umi.gameObject.SetActive(umiPost >= 0 || umiLeaveRoom >= 0);
            if (umiPost >= 0 && rules.UmiAttackAt < 0) player.PlaceMascot(umi, umiPost, ParkMascot.Umi);
        }
        if (umi && rules.UmiAttackAt >= 0)
        {
            float approach = 1f - (float)(rules.UmiAttackAt - elapsed) / Mathf.Max(.1f, rules.Settings.umiReaction);
            player.ShowUmiApproach(umi, rules.Umi, approach);
        }
        if (umiLeaveRoom >= 0)
        {
            float remaining = 1f - (float)(elapsed - umiLeaveStarted) / UmiLeaveSeconds;
            player.ShowUmiApproach(umi, umiLeaveRoom, remaining, leaving: true);
            if (remaining <= 0f)
            {
                umiLeaveRoom = -1;
                umi.gameObject.SetActive(false);
            }
        }
        if (kesha && keshaPost != rules.Kesha)
        {
            keshaPost = rules.Kesha;
            kesha.gameObject.SetActive(keshaPost >= 0);
            if (keshaPost >= 0) player.PlaceMascot(kesha, keshaPost, ParkMascot.Kesha);
        }
        ShowVisitor(elapsed);
        UpdateEncounterAudio();
        double deadline = rules.Intruder != FirstNightRules.Visitor.None ? rules.IntruderDeadline : rules.CaughtByKesha ? rules.KeshaDeadline : rules.CaughtByUmi ? rules.UmiAttackAt : rules.AttackAt;
        bool caughtBeforeDawn = rules.Caught && deadline < Duration;
        if (elapsed >= Duration || caughtBeforeDawn)
        {
            FinishNight(caughtBeforeDawn);
            return;
        }

        bool easterEggsSafe = EasterEggsSafe;
        if (terry0511?.Observe(easterEggsSafe ? player.ViewedChannel : -1, now) == true)
        {
            player.enabled = false;
            beam.enabled = false;
            background.Stop();
            landmark.Stop();
            if (warning) warning.Stop();
            encounterAudio.Stop();
            effects.Stop();
            var terryScare = Resources.Load<AudioClip>("Terry0511Scare");
            if (terryScare) effects.PlayOneShot(terryScare, .65f);
            return;
        }
        if (cameraAnomalies != null && terry0511?.Visible != true) UpdateCameraAnomaly(elapsed);
        bool easterEggsAvailable = easterEggsSafe && elapsed >= 20;
        bool postView = !player.TabletOpen && !player.MapOpen && !player.UsingCover && !player.IsRunning;
        bool postSafe = easterEggsSafe && postView && !rules.Occupant(player.CurrentPost).HasValue;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        HandleEasterEggShortcut(now, easterEggsSafe, postSafe, Input.GetKeyDown(KeyCode.Semicolon),
            Input.GetKey(KeyCode.Semicolon), Input.GetKeyUp(KeyCode.Semicolon));
#endif
        postEasterEggs?.Tick(now, postSafe, player.TabletOpen, easterEggsAvailable);
        if (easterEggs != null)
            easterEggs.Tick(now, easterEggsAvailable && postView && !beam.enabled,
                easterEggsAvailable && player.ViewedChannel >= 0 &&
                (player.ViewedChannel == player.CircusPost || !rules.Occupant(player.ViewedChannel).HasValue));
        UpdateBackground(elapsed);
        if (player.TabletOpen || player.UsingCover)
        {
            flashEnds = 0;
            SetFlashlight(false);
            return;
        }
        if (now >= flashEnds && charges > 0 && Input.GetMouseButtonDown(1))
        {
            easterEggs?.HideFlashlight();
            charges--;
            flashEnds = now + FlashDuration;
        }
        if (easterEggsAvailable && postView && beam.enabled && now >= flashEnds)
            easterEggs.TryShowFlashlight(beam, now);
        SetFlashlight(now < flashEnds);
        if (beam.enabled && rules.Intruder != FirstNightRules.Visitor.None && player.CanRepairHere)
        {
            Transform target = shownVisitor == FirstNightRules.Visitor.Elephant ? elephant : shownVisitor == FirstNightRules.Visitor.Wolf ? wolf : falcon;
            Vector3 offset = target.position - beam.transform.position;
            if (offset.sqrMagnitude <= beam.range * beam.range &&
                Vector3.Angle(beam.transform.forward, offset) <= beam.spotAngle / 2f &&
                !Physics.Linecast(beam.transform.position, target.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (shownVisitor == FirstNightRules.Visitor.Falcon)
                    showLitFalconUntil = flashEnds - startTime;
                rules.Flash(elapsed);
            }
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const double Terry0511HoldSeconds = .65;
    private double semicolonPressedAt = -1d;

    private void HandleEasterEggShortcut(double now, bool easterEggsSafe, bool postSafe,
        bool pressed, bool held, bool released)
    {
        if (pressed) semicolonPressedAt = now;
        if (semicolonPressedAt < 0d) return;
        if ((held || released) && now - semicolonPressedAt >= Terry0511HoldSeconds)
        {
            semicolonPressedAt = -1d;
            if (!easterEggsSafe || terry0511 == null) return;
            terry0511.ForceRandomCamera(this);
            if (terry0511.TryShowForced(player.ViewedChannel, now)) ClearCameraEffectsForTerry0511();
            return;
        }
        if (held) return;
        semicolonPressedAt = -1d;
        if (released && postSafe) postEasterEggs?.PreviewCurrentPost(now);
    }
#endif

    private void UpdateCameraAnomaly(double elapsed)
    {
        const double watchDelay = .9;
        int channel = player.ViewedChannel;
        Camera camera = channel >= 0 ? player.PostCamera(channel) : null;
        bool threat = rules.AttackAt >= 0 || rules.UmiAttackAt >= 0 || rules.Kesha >= 0 ||
            rules.Occupant(channel).HasValue;
        if (elapsed < 8 || threat || !cameraAnomalies.Supports(camera) || seenAnomalies.Contains(channel))
            channel = -1;

        if (channel != anomalyChannel)
        {
            cameraAnomalies.Clear();
            anomalyChannel = channel;
            anomalyWatchStarted = elapsed;
        }
        if (channel < 0) return;

        float time = (float)(elapsed - anomalyWatchStarted - watchDelay);
        cameraAnomalies.Show(camera, time);
        if (time >= ParkCameraAnomalies.Duration) seenAnomalies.Add(channel);
    }

    private void ClearScare()
    {
        scare?.Dispose();
        scare = null;
    }

    private ParkMascot Attacker()
    {
        switch (rules.Intruder)
        {
            case FirstNightRules.Visitor.Wolf: return ParkMascot.Wolf;
            case FirstNightRules.Visitor.Elephant: return ParkMascot.Elephant;
            case FirstNightRules.Visitor.Falcon: return ParkMascot.Falcon;
        }
        if (rules.CaughtByKesha) return ParkMascot.Kesha;
        return rules.CaughtByUmi ? ParkMascot.Umi : ParkMascot.Terry;
    }

    private void FinishNight(bool caught, ParkMascot? collision = null, bool debugSkip = false)
    {
        cameraAnomalies?.Clear();
        easterEggs?.Clear();
        postEasterEggs?.Clear();
        terry0511?.Hide();
        background.Stop();
        landmark.Stop();
        if (warning) warning.Stop();
        encounterAudio.Stop();
        effects.Stop();
        ClearScare();
        if (caught)
        {
            killer = collision ?? Attacker();
            foreach (Transform actor in new[] { terry, larry, umi, kesha, falcon, wolf, elephant })
                if (actor) actor.gameObject.SetActive(false);
            scare = new ParkScareView(GetComponent<Camera>(), CreateNightMascot(killer, true), killer);
        }
        completed = true;
        missedInstallations = !caught && !debugSkip && Number == 1 && installed.Count < player.CameraCount;
        lost = caught || missedInstallations;
        if (!caught) Hour = 6;
        beam.enabled = false;
        player.enabled = false;
        if (lost)
        {
            if (caught && jumpscare) effects.PlayOneShot(jumpscare, .60f);
            else effects.PlayOneShot(defeat, .52f);
            return;
        }
        if (!IsCustom) ParkProgress.RecordVictory(Number);
        if (Number == 1) ParkPostNight.MarkPending();
        var actors = new System.Collections.Generic.List<Transform> { terry, larry, umi, kesha, falcon, wolf, elephant };
        actors.AddRange(waiting.Values);
        dawnView = new ParkDawnView(player, DawnPost(), actors);
    }

    private int DawnPost()
    {
        int[] views = { player.CircusPost, player.WheelPost, player.YardPost };
        for (int i = 0; i < views.Length; i++)
        {
            int post = views[(Number - 1 + i) % views.Length];
            if (post >= 0 && IsChannelAvailable(post) && !IsBroken(post)) return post;
        }
        return player.CircusPost >= 0 ? player.CircusPost : 0;
    }

    private void CloseDawnView()
    {
        dawnView?.Dispose();
        dawnView = null;
    }

    public void BeginPostNight()
    {
        if (IsPostNight || Number != 1 || (!ExtraReplay && !ParkPostNight.HasUnfinishedSegment)) return;
        CloseDawnView();
        completed = true;
        lost = selectingNight = false;
        Hour = 6;
        beam.enabled = false;
        if (warning) warning.Stop();
        if (encounterAudio) encounterAudio.Stop();
        foreach (Transform mascot in new[] { terry, larry, umi, kesha })
            if (mascot) mascot.gameObject.SetActive(false);
        foreach (Transform actor in waiting.Values) Destroy(actor.gameObject);
        waiting.Clear();
        player.PreparePostNight();
        postNight = gameObject.AddComponent<ParkPostNight>();
        postNight.Begin(player, this, ExtraReplay);
    }

    public void StartPendingWalk()
    {
        if (loading) return;
        loading = true;
        CloseDawnView();
        ResumeWalk(ParkProgress.PendingWalk);
    }

    public static void ResumeWalk(int day)
    {
        Time.timeScale = 1;
        if (day == 2 && ParkProgress.PendingBus)
        {
            loadBus = true;
            SceneManager.LoadSceneAsync(ParkProgress.GameScene);
            return;
        }
        if (day == 3 && ParkProgress.PendingRecords)
        {
            SceneManager.LoadSceneAsync(ParkProgress.RecordsScene);
            return;
        }
        if (day == 4 && ParkProgress.PendingEdit)
        {
            SceneManager.LoadSceneAsync(ParkProgress.EditScene);
            return;
        }
        if (day == 5 && ParkProgress.PendingHome)
        {
            SceneManager.LoadSceneAsync(ParkProgress.HomeScene);
            return;
        }
        if (day == 6 && ParkProgress.PendingTerry)
        {
            SceneManager.LoadSceneAsync(ParkProgress.TerryScene);
            return;
        }
        if (day == 7)
        {
            SceneManager.LoadSceneAsync(ParkProgress.PendingFinale ? ParkProgress.FinalScene : FinalWorkshop.ScenePath);
            return;
        }
        ParkProgress.CompleteWalk(day);
        StartFromMenu(day + 1);
    }

    private void LoadNight(int number)
    {
        if (loading) return;
        loading = true;
        CloseDawnView();
        nextNight = number;
        SceneManager.LoadSceneAsync(gameObject.scene.path);
    }

    private void OnDisable()
    {
        cameraAnomalies?.Clear();
        easterEggs?.Clear();
        postEasterEggs?.Clear();
        terry0511?.Hide();
        ClearScare();
        CloseDawnView();
        deathScreen?.Dispose();
        deathScreen = null;
        if (background) background.Stop();
        if (landmark) landmark.Stop();
        if (effects) effects.Stop();
        if (warning) warning.Stop();
        if (encounterAudio) encounterAudio.Stop();
        if (beam) beam.enabled = false;
    }

    private void DrawBriefing(float width, float height)
    {
        Color tint = GUI.color;
        GUI.color = new Color32(9, 16, 21, 255);
        GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
        GUI.color = tint;
        if (briefingText == null)
            briefingText = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, richText = false };
        if (victoryTitle == null)
        {
            victoryTime = new GUIStyle(GUI.skin.label) { fontSize = 72, alignment = TextAnchor.MiddleCenter };
            victoryTitle = new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
        }
        const float lineWidth = 770;
        var message = new GUIContent(Briefings[Number - 1]);
        float textHeight = briefingText.CalcHeight(message, lineWidth);
        float top = (height - textHeight - 150) / 2;
        GUI.Label(new Rect(0, top, width, 52), $"Ночь {Number}", victoryTitle);
        GUI.Label(new Rect((width - lineWidth) / 2, top + 72, lineWidth, textHeight), message, briefingText);
        if (GUI.Button(new Rect(width / 2 - 115, top + 100 + textHeight, 230, 50), "Начать ночь"))
        {
            StartNightClock();
            briefing = false;
            player.enabled = true;
        }
    }

    private void OnGUI()
    {
        if (terry0511?.Revealing == true)
        {
            terry0511.DrawReveal();
            return;
        }
        if (IsPostNight)
        {
            if (!player.enabled) DrawPostNightOverlay();
            return;
        }
        if (lost && !missedInstallations && !selectingNight)
        {
            if (!loading && deathScreen != null && deathScreen.ShowingCarousel &&
                Event.current.type == EventType.MouseDown)
            {
                Event.current.Use();
                loading = true;
                ReturnToMenu();
                return;
            }
            int depth = GUI.depth;
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            GUI.depth = -100;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
            if (scare == null) deathScreen?.Draw();
            GUI.color = color;
            GUI.matrix = matrix;
            GUI.depth = depth;
            return;
        }
        int previousDepth = GUI.depth;
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.depth = -20;
        float scale = Mathf.Min(Screen.width / 1150f, Screen.height / 650f);
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        if (briefing)
            DrawBriefing(Screen.width / scale, Screen.height / scale);
        else if (completed)
        {
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            bool cameraVictory = dawnView != null && !selectingNight;
            if (cameraVictory)
            {
                dawnView.Draw(width, height);
                if (!dawnView.Revealed)
                {
                    GUI.matrix = previousMatrix;
                    GUI.depth = previousDepth;
                    return;
                }
            }
            else
            {
                Color previousColor = GUI.color;
                GUI.color = lost && !selectingNight ? new Color32(37, 13, 18, 255) : new Color32(12, 22, 30, 255);
                GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
                GUI.color = previousColor;
            }
            if (GUI.Button(new Rect(width / 2 - 110, height - 58, 220, 38), "Главное меню")) ReturnToMenu();
            if (victoryTitle == null)
            {
                victoryTime = new GUIStyle(GUI.skin.label) { fontSize = 72, alignment = TextAnchor.MiddleCenter };
                victoryTitle = new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            }
            if (selectingNight)
            {
                GUI.Label(new Rect(0, height / 2 - 235, width, 60), "Выбор ночи", victoryTitle);
                bool previousEnabled = GUI.enabled;
                for (int i = 1; i <= LastNight; i++)
                {
                    GUI.enabled = previousEnabled && (i == 1 || ParkPostNight.SegmentCompleted);
                    if (GUI.Button(new Rect(width / 2 - 110, height / 2 - 173 + (i - 1) * 52, 220, 44), $"Ночь {i}")) LoadNight(i);
                }
                GUI.enabled = previousEnabled;
            }
            else
            {
                if (!cameraVictory)
                    GUI.Label(new Rect(0, height / 2 - 85, width, 95), missedInstallations ? "Камеры не установлены" : lost ? (killer switch { ParkMascot.Elephant => "Год нашёл тебя", ParkMascot.Wolf => "Клык догнал тебя", ParkMascot.Falcon => "Савелий настиг тебя", ParkMascot.Kesha => "Кеша поймал тебя", ParkMascot.Umi => "Уми нашла тебя", _ => "Терри поймал тебя" }) : "6 утра", victoryTime);
                float titleTop = cameraVictory ? height - 206 : height / 2 + 10;
                float actionTop = cameraVictory ? height - 131 : height / 2 + 88;
                GUI.Label(new Rect(0, titleTop, width, 60), lost ? $"Ночь {Number} не пройдена" :
                    IsCustom ? "Custom Night пройдена!" : Number == LastNight ? "Ты пережил все семь ночей!" : "Смена окончена", victoryTitle);
                if (IsCustom)
                {
                    if (!loading && GUI.Button(new Rect(width / 2 - 110, actionTop, 220, 48), "Сыграть ещё раз"))
                    {
                        loading = true;
                        StartCustomNight(custom);
                    }
                }
                else if (lost)
                {
                    if (GUI.Button(new Rect(width / 2 - 230, height / 2 + 88, 220, 48), "Дальше"))
                        selectingNight = true;
                    if (GUI.Button(new Rect(width / 2 + 10, height / 2 + 88, 220, 48), "Начать сначала"))
                        LoadNight(Number);
                }
                else if (GUI.Button(new Rect(width / 2 - 110, actionTop, 220, 48),
                    Number == 1 ? "К камере у хоздвора" : Number == 2 && ParkProgress.PendingBus ? "К остановке" :
                    Number == 3 && ParkProgress.PendingRecords ? "Собрать записи" :
                    Number == 4 && ParkProgress.PendingEdit ? "Монтаж и публикация" :
                    Number == 5 && ParkProgress.PendingHome ? "Домой" :
                    Number == 7 && ParkProgress.PendingFinale ? "Вернуться домой" :
                    Number == 6 && ParkProgress.PendingTerry ? "Выйти на улицу" :
                    ParkProgress.PendingWalk == Number ? "Продолжить" : Number < LastNight ? $"Начать ночь {Number + 1}" : "Выбор ночи"))
                {
                    if (Number == 1) BeginPostNight();
                    else if (ParkProgress.PendingWalk == Number) StartPendingWalk();
                    else if (Number < LastNight) LoadNight(Number + 1);
                    else
                    {
                        CloseDawnView();
                        selectingNight = true;
                    }
                }
            }
        }
        else
        {
            float centre = Screen.width / scale / 2;
            if (Number == 1)
                GUI.Box(new Rect(10, 44, 200, 32), $"Установлено камер: {installed.Count}/{player.CameraCount}");
            if (Number == 1 && player.CanRepairHere && !installed.Contains(player.CurrentPost))
            {
                Rect action = new Rect(centre - 110, Screen.height / scale - 100, 220, 36);
                if (installationPost >= 0)
                    GUI.Box(action, $"Монтаж · {Math.Max(0, installationEnds - NightTime):0.0} с");
                else if (GUI.Button(action, "Установить камеру · 5 с"))
                {
                    installationPost = player.CurrentPost;
                    installationEnds = NightTime + InstallationSeconds;
                }
            }
            else if (rules != null && player.CanRepairHere && rules.CanRepair(player.CurrentPost))
            {
                Rect repair = new Rect(centre - 110, Screen.height / scale - 100, 220, 36);
                if (rules.Repairing) GUI.Box(repair, $"Ремонт · {rules.RepairRemaining(NightTime):0.0} с");
                else if (GUI.Button(repair, "Починить камеру · 2 с"))
                    rules.BeginRepair(NightTime, player.CurrentPost);
            }
            GUI.Box(new Rect(10, 8, 145, 32), $"Фонарик  {charges}/{MaxCharges}");
        }
        GUI.matrix = previousMatrix;
        GUI.depth = previousDepth;
    }
}
