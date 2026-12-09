using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public sealed class ParkEditPostNight : MonoBehaviour
{
    private const int SourceCount = 3;
    private const int ArchiveVolumeLayer = 27;
    private const float UploadSeconds = 2.4f;
    private static readonly string[] Locations = { "Цирковой шатёр", "Колесо обозрения", "Хозяйственный двор" };
    private static readonly string[] Times = { "01:42", "03:18", "05:36" };
    private static readonly float[] Durations = { 7, 9, 6 };
    private static readonly Color Ink = new Color32(15, 21, 27, 255);
    private static readonly Color Panel = new Color32(25, 34, 41, 255);
    private static readonly Color Line = new Color32(59, 76, 80, 255);
    private static readonly Color Accent = new Color32(130, 218, 192, 255);
    private static readonly Color Paper = new Color32(237, 241, 238, 255);
    private static readonly Color Muted = new Color32(163, 183, 184, 255);

    [SerializeField] private Camera view;
    [SerializeField] private Transform deskApproach;
    [SerializeField] private Transform deskView;

    private readonly Camera[] cameras = new Camera[SourceCount];
    private readonly RenderTexture[] feeds = new RenderTexture[SourceCount];
    private readonly float[] focalLengths = new float[SourceCount];
    private readonly int[] channels = new int[SourceCount];
    private ApartmentMovement movement;
    private ApartmentToilet toilet;
    private ParkUploadDraft draft;
    private VolumeProfile archiveProfile;
    private RenderTexture thumbnailFrame;
    private Coroutine thumbnailCapture;
    private Transform archiveTerry;
    private Vector3 archiveStart;
    private ParkCameraAnomalies archiveAnomalies;
    private bool campaign, atDesk, leaving, pointerMode, playing, montage, archiveReady;
    private int source, sequenceIndex;
    private float clipTime, uploadRemaining;
    private GUIStyle headline, publishedTitle, section, body, quiet, action, field;

    private bool NearDesk => (transform.position - deskApproach.position).sqrMagnitude <= 1.1f * 1.1f;
    private bool CanPublish => archiveReady && draft.sequence.Count > 0 && !string.IsNullOrWhiteSpace(draft.title);
    private int Thumbnail => draft.thumbnail >= 0 ? draft.thumbnail : draft.sequence[0];
    private float TotalDuration => ArchiveDuration(draft.sequence);

    internal static float ArchiveDuration(System.Collections.Generic.IReadOnlyList<int> sequence)
    {
        if (sequence == null) return 0;
        float duration = 0;
        foreach (int index in sequence) duration += Durations[Mathf.Clamp(index, 0, SourceCount - 1)];
        return duration;
    }

    private void Start()
    {
        movement = new ApartmentMovement(GetComponent<CharacterController>(), view);
        toilet = FindFirstObjectByType<ApartmentToilet>();
        campaign = !ParkNightShift.ExtraReplay && ParkProgress.PendingEdit;
        draft = campaign ? ParkProgress.LoadUploadDraft() : new ParkUploadDraft();
        SceneManager.LoadSceneAsync(ParkProgress.GameScene, LoadSceneMode.Additive);
        UpdateCursor();
    }

    public void BindArchive(ParkRunController park)
    {
        archiveAnomalies = park.CameraAnomalies;
        int[] posts = { park.CircusPost, park.WheelPost, park.YardPost };
        var archiveVolume = new GameObject("Экспозиция архива");
        archiveVolume.transform.SetParent(transform, false);
        archiveVolume.layer = ArchiveVolumeLayer;
        var volume = archiveVolume.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1000;
        archiveProfile = volume.profile;
        var exposure = archiveProfile.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(3.2f);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera camera = cameras[i] = park.PostCamera(posts[i]);
            channels[i] = posts[i] + 1;
            camera.enabled = false;
            camera.GetComponent<HDAdditionalCameraData>().volumeLayerMask |= 1 << ArchiveVolumeLayer;
            feeds[i] = new RenderTexture(736, 414, 24) { name = $"Архив камеры {i + 1}" };
            camera.targetTexture = feeds[i];
            focalLengths[i] = camera.fieldOfView;
        }
        archiveTerry = park.CreateMascot(ParkMascot.Terry);
        park.PlaceMascot(archiveTerry, park.WheelPost, ParkMascot.Terry);
        archiveStart = archiveTerry.position;
        archiveTerry.gameObject.SetActive(false);
        archiveReady = true;
        if (atDesk) OpenArchive();
    }

    private void Update()
    {
        if (leaving) return;
        if (ParkSkipInput.DevelopmentPressed)
        {
            FinishSegment();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (atDesk)
            {
                if (uploadRemaining <= 0) StandUp();
            }
            else if (pointerMode) pointerMode = false;
            else
            {
                leaving = true;
                ParkNightShift.ReturnToMenu();
            }
        }
        if (leaving) return;
        if (!atDesk)
        {
            if (Input.GetKeyDown(KeyCode.Tab)) pointerMode = !pointerMode;
            UpdateCursor();
            movement.ReadInput(Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.E) && (!toilet || !toilet.TryInteract(transform)) && NearDesk) OpenDesk();
            return;
        }

        if (uploadRemaining > 0)
        {
            uploadRemaining = Mathf.Max(0, uploadRemaining - Time.unscaledDeltaTime);
            if (uploadRemaining == 0) FinishUpload();
        }
        if (!playing) return;
        clipTime += Time.unscaledDeltaTime;
        if (draft.published && draft.views == 0 && clipTime >= .5f)
        {
            draft.views = 1;
            SaveDraft();
        }
        if (clipTime >= Durations[source])
        {
            if (montage && ++sequenceIndex < draft.sequence.Count) ShowSource(draft.sequence[sequenceIndex]);
            else
            {
                playing = false;
                clipTime = Durations[source];
            }
        }
        UpdateArchiveShot();
    }

    private void OpenDesk()
    {
        if (atDesk || !NearDesk) return;
        atDesk = true;
        view.transform.SetPositionAndRotation(deskView.position, deskView.rotation);
        OpenArchive();
        UpdateCursor();
    }

    private void OpenArchive()
    {
        if (draft.sequence.Count > 0) RestoreThumbnail();
        else SelectSource(source);
    }

    private void StandUp()
    {
        StopPlayback();
        archiveAnomalies?.Clear();
        if (archiveReady) cameras[source].enabled = false;
        atDesk = false;
        movement.RestoreView();
        UpdateCursor();
    }

    private void UpdateCursor()
    {
        bool look = !atDesk && !pointerMode && !leaving;
        Cursor.lockState = look ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !look;
    }

    private void SelectSource(int index)
    {
        StopPlayback();
        ShowSource(index);
    }

    private void ShowSource(int index)
    {
        if (archiveReady) cameras[source].enabled = false;
        source = index;
        clipTime = 0;
        if (!archiveReady) return;
        cameras[source].enabled = atDesk;
        UpdateArchiveShot();
    }

    private void UpdateArchiveShot()
    {
        FrameArchiveShot(cameras[source], focalLengths[source], archiveTerry, archiveStart, source, clipTime, archiveAnomalies);
    }

    internal static void FrameArchiveShot(Camera camera, float fieldOfView, Transform terry, Vector3 start,
        int source, float time, ParkCameraAnomalies anomalies)
    {
        float progress = time / Durations[source];
        camera.fieldOfView = fieldOfView - .65f * progress;
        anomalies?.Show(camera, time - ParkCameraAnomalies.ArchiveOffset);
        if (!terry) return;
        terry.gameObject.SetActive(source == 1);
        terry.position = start + terry.right * Mathf.Lerp(-2.2f, 1.9f, progress);
    }

    private void Play(bool sequence)
    {
        if (!archiveReady || (sequence && draft.sequence.Count == 0)) return;
        montage = sequence;
        sequenceIndex = 0;
        ShowSource(sequence ? draft.sequence[0] : source);
        playing = true;
    }

    private void StopPlayback()
    {
        playing = false;
        montage = false;
    }

    private void ToggleClip(int index)
    {
        StopPlayback();
        bool removedCover = draft.sequence.Count > 0 && Thumbnail == index;
        if (draft.sequence.Remove(index))
        {
            if (removedCover)
            {
                draft.thumbnail = draft.sequence.Count > 0 ? draft.sequence[0] : -1;
                draft.thumbnailTime = 0;
                if (draft.sequence.Count > 0) RestoreThumbnail();
            }
        }
        else
        {
            draft.sequence.Add(index);
            if (draft.sequence.Count == 1)
            {
                draft.thumbnail = index;
                RestoreThumbnail();
            }
        }
        SaveDraft();
    }

    private void MoveClip(int index, int direction)
    {
        int destination = index + direction;
        if (destination < 0 || destination >= draft.sequence.Count) return;
        StopPlayback();
        (draft.sequence[index], draft.sequence[destination]) = (draft.sequence[destination], draft.sequence[index]);
        SaveDraft();
    }

    private void PickThumbnail(int index)
    {
        if (!draft.sequence.Contains(index)) return;
        StopPlayback();
        draft.thumbnail = index;
        draft.thumbnailTime = clipTime;
        CopyThumbnail(index);
        SaveDraft();
    }

    private void RestoreThumbnail()
    {
        SelectSource(Thumbnail);
        clipTime = Mathf.Clamp(draft.thumbnailTime, 0, Durations[source]);
        if (!archiveReady) return;
        UpdateArchiveShot();
        if (thumbnailCapture != null) StopCoroutine(thumbnailCapture);
        thumbnailCapture = StartCoroutine(CaptureThumbnail(source));
    }

    private IEnumerator CaptureThumbnail(int index)
    {
        yield return null;
        if (source == index && atDesk && !playing) CopyThumbnail(index);
        thumbnailCapture = null;
    }

    private void CopyThumbnail(int index)
    {
        if (!feeds[index] || !feeds[index].IsCreated()) return;
        if (!thumbnailFrame) thumbnailFrame = new RenderTexture(384, 216, 0) { name = "Выбранный кадр превью" };
        Graphics.Blit(feeds[index], thumbnailFrame);
    }

    private void BeginUpload()
    {
        if (!CanPublish || draft.published || uploadRemaining > 0) return;
        StopPlayback();
        draft.title = draft.title.Trim();
        draft.thumbnail = Thumbnail;
        SaveDraft();
        uploadRemaining = UploadSeconds;
    }

    private void FinishUpload()
    {
        draft.published = true;
        SaveDraft();
        RestoreThumbnail();
    }

    private void SaveDraft()
    {
        if (campaign) ParkProgress.SaveUploadDraft(draft);
    }

    private void FinishSegment()
    {
        if (leaving) return;
        leaving = true;
        if (campaign)
        {
            ParkProgress.CompletePostNight(4);
            ParkNightShift.ResumeWalk(4);
        }
        else ParkNightShift.ReturnToMenu();
    }

    private void OnGUI()
    {
        if (leaving || draft == null) return;
        SetStyles();
        float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 650f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        if (atDesk)
        {
            Fill(new Rect(0, 0, width, height), Ink);
            GUI.BeginGroup(new Rect((width - 1120) / 2, (height - 650) / 2, 1120, 650));
            if (draft.published) DrawPublished();
            else DrawEditor();
            GUI.EndGroup();
        }
        else
        {
            Fill(new Rect(22, 22, 321, 66), Ink);
            GUI.Label(new Rect(37, 27, 291, 28), "Дома · после четвёртой ночи", section);
            GUI.Label(new Rect(37, 54, 250, 26), "WASD — идти · мышь — обзор", quiet);
            if (NearDesk && GUI.Button(new Rect(width / 2 - 105, height - 71, 210, 43), "Сесть за компьютер [E]", action))
                OpenDesk();
            if (toilet) toilet.DrawPrompt(transform, width, height);
        }
        if (toilet) toilet.DrawFeedback(width, height);
        GUI.matrix = oldMatrix;
    }

    private void DrawEditor()
    {
        GUI.Label(new Rect(26, 17, 740, 45), "Монтаж и публикация", headline);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && uploadRemaining <= 0;
        if (GUI.Button(new Rect(947, 22, 148, 32), "Встать [Esc]", action)) StandUp();
        Fill(new Rect(26, 76, 271, 310), Panel);
        GUI.Label(new Rect(39, 84, 235, 27), "Записи с камер", section);
        for (int i = 0; i < SourceCount; i++)
        {
            float y = 120 + 78 * i;
            Fill(new Rect(38, y, 246, 64), source == i ? Line : Ink);
            if (GUI.Button(new Rect(42, y + 3, 235, 28), Locations[i], action)) SelectSource(i);
            GUI.Label(new Rect(48, y + 34, 105, 23), $"{Durations[i]:0} сек", quiet);
            if (GUI.Button(new Rect(143, y + 34, 133, 24),
                draft.sequence.Contains(i) ? "Убрать" : "В монтаж", action)) ToggleClip(i);
        }
        DrawFeed(new Rect(315, 76, 516, 290));
        if (GUI.Button(new Rect(315, 374, 148, 33), playing ? "Остановить" : "Смотреть запись", action))
        {
            if (playing) StopPlayback();
            else Play(false);
        }
        GUI.enabled &= draft.sequence.Count > 0;
        if (GUI.Button(new Rect(470, 374, 168, 33), "Смотреть монтаж", action)) Play(true);
        GUI.enabled &= draft.sequence.Contains(source);
        if (GUI.Button(new Rect(645, 374, 186, 33), "Использовать в превью", action)) PickThumbnail(source);
        GUI.enabled = enabled && uploadRemaining <= 0;

        Fill(new Rect(849, 76, 246, 331), Panel);
        GUI.Label(new Rect(864, 86, 216, 27), "Публикация", section);
        GUI.Label(new Rect(864, 122, 216, 24), "Название ролика", quiet);
        string title = GUI.TextField(new Rect(864, 149, 216, 33), draft.title, 64, field);
        if (title != draft.title)
        {
            draft.title = title;
            SaveDraft();
        }
        GUI.Label(new Rect(864, 192, 216, 25), "Превью", quiet);
        if (draft.sequence.Count > 0)
        {
            Fill(new Rect(864, 221, 216, 99), Ink);
            if (thumbnailFrame) GUI.DrawTexture(new Rect(864, 221, 216, 99), thumbnailFrame, ScaleMode.ScaleToFit, false);
            GUI.Label(new Rect(864, 324, 218, 25), Locations[Thumbnail], quiet);
        }
        else GUI.Label(new Rect(864, 223, 218, 27), "Добавь запись в монтаж", quiet);
        GUI.enabled &= CanPublish;
        if (GUI.Button(new Rect(864, 357, 216, 36), "Опубликовать", action)) BeginUpload();
        GUI.enabled = enabled && uploadRemaining <= 0;

        Fill(new Rect(26, 424, 1069, 171), Panel);
        GUI.Label(new Rect(41, 436, 700, 27), $"Монтаж · {TotalDuration:0} сек", section);
        if (draft.sequence.Count == 0)
            GUI.Label(new Rect(41, 481, 700, 27), "Добавь фрагменты слева. Стрелки меняют порядок воспроизведения.", quiet);
        for (int i = 0; i < draft.sequence.Count; i++)
        {
            int clip = draft.sequence[i];
            float x = 42 + i * 344;
            Fill(new Rect(x, 476, 325, 80), clip == source ? Line : Ink);
            GUI.Label(new Rect(x + 10, 481, 305, 27), $"{i + 1}. {Locations[clip]} · {Durations[clip]:0} сек", body);
            if (GUI.Button(new Rect(x + 10, 515, 38, 27), "←", action)) MoveClip(i, -1);
            if (GUI.Button(new Rect(x + 53, 515, 38, 27), "→", action)) MoveClip(i, 1);
            if (GUI.Button(new Rect(x + 114, 515, 185, 27), "Открыть фрагмент", action)) SelectSource(clip);
        }
        GUI.enabled = enabled;
        if (uploadRemaining > 0)
        {
            Fill(new Rect(315, 266, 516, 105), Ink);
            GUI.Label(new Rect(336, 280, 475, 27), "Публикую ролик…", section);
            Fill(new Rect(336, 322, 474, 6), Line);
            Fill(new Rect(336, 322, 474 * (1 - uploadRemaining / UploadSeconds), 6), Accent);
        }
    }

    private void DrawPublished()
    {
        GUI.Label(new Rect(33, 25, 930, 45), "Ролик опубликован", headline);
        if (GUI.Button(new Rect(944, 28, 143, 32), "Встать [Esc]", action)) StandUp();
        DrawFeed(new Rect(33, 82, 660, 372));
        Fill(new Rect(712, 82, 375, 372), Panel);
        GUI.Label(new Rect(733, 101, 333, 90), draft.title, publishedTitle);
        GUI.Label(new Rect(733, 200, 320, 29), $"{TotalDuration:0} сек · {draft.views} {(draft.views == 1 ? "просмотр" : "просмотров")}", section);
        GUI.Label(new Rect(733, 238, 320, 24), "Комментариев пока нет", quiet);
        GUI.Label(new Rect(733, 289, 320, 51), draft.views == 0 ? "Открой ролик и проверь публикацию." : "Ролик открывается и воспроизводится.", body);
        if (GUI.Button(new Rect(734, 350, 332, 42), playing ? "Остановить" : "Воспроизвести ролик", action))
        {
            if (playing) RestoreThumbnail();
            else Play(true);
        }
        if (draft.published && draft.views > 0 && GUI.Button(new Rect(734, 484, 332, 45), "Закрыть страницу и закончить", action))
            FinishSegment();
    }

    private void DrawFeed(Rect rect)
    {
        Fill(rect, Color.black);
        if (!archiveReady)
        {
            GUI.Label(new Rect(rect.x + 17, rect.y + 13, rect.width - 34, 27), "Открываю архив камер…", quiet);
            return;
        }
        GUI.DrawTexture(rect, feeds[source], ScaleMode.ScaleToFit, false);
        Fill(new Rect(rect.x, rect.y, rect.width, 28), new Color(0, 0, 0, .74f));
        GUI.Label(new Rect(rect.x + 12, rect.y + 2, rect.width - 24, 25),
            $"КАМ {channels[source]:00} · {Locations[source]} · {Times[source]}:{Mathf.FloorToInt(clipTime):00}", quiet);
        if (playing) Fill(new Rect(rect.x, rect.yMax - 3, rect.width * Mathf.Clamp01(clipTime / Durations[source]), 3), Accent);
    }

    private void SetStyles()
    {
        if (headline != null) return;
        headline = new GUIStyle(GUI.skin.label) { fontSize = 29, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = Paper } };
        publishedTitle = new GUIStyle(headline) { fontSize = 24 };
        section = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, normal = { textColor = Paper } };
        body = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = Paper } };
        quiet = new GUIStyle(body) { fontSize = 14, normal = { textColor = Muted } };
        action = new GUIStyle(GUI.skin.button) { fontSize = 15, normal = { textColor = Paper } };
        field = new GUIStyle(GUI.skin.textField) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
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
        archiveAnomalies?.Clear();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i]) { cameras[i].enabled = false; cameras[i].targetTexture = null; }
            if (feeds[i]) { feeds[i].Release(); Destroy(feeds[i]); }
        }
        if (archiveTerry) Destroy(archiveTerry.gameObject);
        if (archiveProfile) Destroy(archiveProfile);
        if (thumbnailFrame) { thumbnailFrame.Release(); Destroy(thumbnailFrame); }
    }
}
