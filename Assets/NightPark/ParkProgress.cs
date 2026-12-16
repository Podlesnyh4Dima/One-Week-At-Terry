using UnityEngine;

public static class ParkProgress
{
    public const string MenuScene = "Assets/NightPark/MainMenu.unity";
    public const string GameScene = "Assets/NightPark/NightPark.unity";
    public const string RecordsScene = "Assets/NightPark/RecordsPostNight.unity";
    public const string EditScene = "Assets/NightPark/ApartmentPostNight.unity";
    public const string HomeScene = "Assets/NightPark/HomePostNight.unity";
    public const string TerryScene = "Assets/NightPark/TerryPostNight.unity";
    public const string FinalScene = "Assets/NightPark/FinalPostNight.unity";
    private const string CompletedKey = "Terry.Progress.CompletedNight.v1";
    private const string ContinueKey = "Terry.Progress.ContinueNight.v1";

    private const string WalkKey = "Terry.Progress.PendingWalk.v1";
    private const string BusKey = "Terry.Progress.PendingBus.v1";
    private const string RecordsKey = "Terry.Progress.PendingRecords.v1";
    private const string FinishedPostNightKey = "Terry.Progress.FinishedPostNight.v1";
    private const string UploadKey = "Terry.Progress.ParkUpload.v1";
    private const string EveningKey = "Terry.Progress.ApartmentEvening.v1";
    public static int PendingWalk => PlayerPrefs.GetInt(WalkKey, 0);
    public static bool PendingBus => PendingWalk == 2 && PlayerPrefs.GetInt(BusKey, 0) == 1;
    public static bool PendingRecords => PendingWalk == 3 && PlayerPrefs.HasKey(RecordsKey);
    public static bool PendingEdit => PendingWalk == 4 && PlayerPrefs.GetInt(FinishedPostNightKey) != 4;
    public static bool PendingHome => PendingWalk == 5 && PlayerPrefs.GetInt(FinishedPostNightKey) != 5;
    public static bool PendingTerry => PendingWalk == 6 && PlayerPrefs.GetInt(FinishedPostNightKey) != 6;
    public static bool PendingFinale => PendingWalk == 7 && PlayerPrefs.GetInt(FinishedPostNightKey) != 7;
    public static int RecordsCollected => PlayerPrefs.GetInt(RecordsKey, 0);

    // Recognise saves created before the main menu was introduced.
    public static int CompletedNight => Mathf.Max(PlayerPrefs.GetInt(CompletedKey, 0),
        ParkPostNight.HasUnfinishedSegment || ParkPostNight.SegmentCompleted ? 1 : 0);
    public static bool CanContinue => CompletedNight >= 1;
    public static int ContinueNight => ParkPostNight.HasUnfinishedSegment ? 1 :
        Mathf.Clamp(PlayerPrefs.GetInt(ContinueKey, ParkPostNight.SegmentCompleted ? 2 : CompletedNight + 1), 1, 7);

    public static void RecordStarted(int number)
    {
        if (!CanContinue) return;
        PlayerPrefs.SetInt(ContinueKey, number);
        PlayerPrefs.Save();
    }

    public static void RecordVictory(int number)
    {
        PlayerPrefs.SetInt(CompletedKey, Mathf.Max(CompletedNight, number));
        PlayerPrefs.DeleteKey(FinishedPostNightKey);
        if (number > 1) PlayerPrefs.SetInt(WalkKey, number);
        if (number == 2) PlayerPrefs.SetInt(BusKey, 1);
        if (number == 3) PlayerPrefs.SetInt(RecordsKey, 0);
        if (number == 4) PlayerPrefs.DeleteKey(UploadKey);
        if (number == 5) PlayerPrefs.DeleteKey(EveningKey);
        PlayerPrefs.SetInt(ContinueKey, number == 1 ? 1 : Mathf.Min(7, number + 1));
        PlayerPrefs.Save();
    }

    internal const string PostArchiveKey = "Terry.Extra.PostNights.v1";

    public static bool PostNightUnlocked(int day) =>
        day >= 1 && day <= 7 && (PlayerPrefs.GetInt(PostArchiveKey, 0) & (1 << (day - 1))) != 0;

    private static void UnlockPostNight(int day)
    {
        PlayerPrefs.SetInt(PostArchiveKey, PlayerPrefs.GetInt(PostArchiveKey, 0) | (1 << (day - 1)));
    }

    public static void CompleteFirstPostNight()
    {
        UnlockPostNight(1);
        PlayerPrefs.SetInt(WalkKey, 1);
        PlayerPrefs.SetInt(ContinueKey, 2);
        PlayerPrefs.Save();
    }

    public static void CompletePostNight(int day)
    {
        UnlockPostNight(day);
        PlayerPrefs.SetInt(FinishedPostNightKey, day);
        PlayerPrefs.Save();
    }

    public static void CompleteWalk(int day)
    {
        PlayerPrefs.DeleteKey(WalkKey);
        PlayerPrefs.DeleteKey(FinishedPostNightKey);
        PlayerPrefs.SetInt(ContinueKey, Mathf.Min(7, day + 1));
        PlayerPrefs.Save();
    }

    public static void CompleteBus()
    {
        UnlockPostNight(2);
        PlayerPrefs.DeleteKey(BusKey);
        PlayerPrefs.Save();
    }

    public static void SaveRecordsCollected(int count)
    {
        PlayerPrefs.SetInt(RecordsKey, count);
        PlayerPrefs.Save();
    }

    public static void CompleteRecords()
    {
        UnlockPostNight(3);
        PlayerPrefs.DeleteKey(RecordsKey);
        PlayerPrefs.Save();
    }

    public static ParkUploadDraft LoadUploadDraft()
    {
        string json = PlayerPrefs.GetString(UploadKey, "");
        return string.IsNullOrEmpty(json) ? new ParkUploadDraft() : JsonUtility.FromJson<ParkUploadDraft>(json) ?? new ParkUploadDraft();
    }

    public static void SaveUploadDraft(ParkUploadDraft draft)
    {
        PlayerPrefs.SetString(UploadKey, JsonUtility.ToJson(draft));
        PlayerPrefs.Save();
    }

    public static ApartmentEveningState LoadApartmentEvening()
    {
        string json = PlayerPrefs.GetString(EveningKey, "");
        return string.IsNullOrEmpty(json) ? new ApartmentEveningState() :
            JsonUtility.FromJson<ApartmentEveningState>(json) ?? new ApartmentEveningState();
    }

    public static void SaveApartmentEvening(ApartmentEveningState evening)
    {
        PlayerPrefs.SetString(EveningKey, JsonUtility.ToJson(evening));
        PlayerPrefs.Save();
    }

    public static void NewGame()
    {
        PlayerPrefs.DeleteKey(WalkKey);
        PlayerPrefs.DeleteKey(FinishedPostNightKey);
        PlayerPrefs.DeleteKey(BusKey);
        PlayerPrefs.DeleteKey(RecordsKey);
        PlayerPrefs.DeleteKey(UploadKey);
        PlayerPrefs.DeleteKey(EveningKey);
        PlayerPrefs.DeleteKey(CompletedKey);
        PlayerPrefs.DeleteKey(ContinueKey);
        ParkPostNight.ResetProgress();
        PlayerPrefs.Save();
    }
}

public static class ParkOptions
{
    private const string Prefix = "Terry.Options.";
    public static float Volume => Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Volume", .8f));
    public static bool Atmosphere => PlayerPrefs.GetInt(Prefix + "Atmosphere", 1) != 0;
    public static bool Fullscreen => PlayerPrefs.HasKey(Prefix + "Fullscreen") ?
        PlayerPrefs.GetInt(Prefix + "Fullscreen") != 0 : Screen.fullScreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Apply()
    {
        AudioListener.volume = Volume;
        if (PlayerPrefs.HasKey(Prefix + "Quality"))
            QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Quality"), 0, QualitySettings.names.Length - 1));
        if (PlayerPrefs.HasKey(Prefix + "Fullscreen"))
            Screen.fullScreen = PlayerPrefs.GetInt(Prefix + "Fullscreen") != 0;
    }

    public static void SetVolume(float value)
    {
        AudioListener.volume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(Prefix + "Volume", AudioListener.volume);
    }

    public static void SetQuality(int index)
    {
        index = Mathf.Clamp(index, 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(index);
        PlayerPrefs.SetInt(Prefix + "Quality", index);
    }

    public static void SetFullscreen(bool enabled)
    {
        Screen.fullScreen = enabled;
        PlayerPrefs.SetInt(Prefix + "Fullscreen", enabled ? 1 : 0);
    }

    public static void SetAtmosphere(bool enabled)
    {
        PlayerPrefs.SetInt(Prefix + "Atmosphere", enabled ? 1 : 0);
    }
}
