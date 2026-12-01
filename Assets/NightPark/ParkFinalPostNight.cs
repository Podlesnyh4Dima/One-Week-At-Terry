using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public sealed class ParkFinalPostNight : MonoBehaviour
{
    private enum Beat { Bath, Peephole, Computer, Door, Finale, Credits }

    private const int ArchiveVolumeLayer = 27;
    private const string OpeningLine = "Какой-то странный звук. Наверное показалось";

    [SerializeField] private Camera view;
    [SerializeField] private Volume lighting;
    [SerializeField] private Transform apartment, bath, approach, peephole, computer, computerView;
    [SerializeField] private Transform doorHinge, doorPanel, doorHandle;
    [SerializeField] private Transform terryOutside;
    [SerializeField] private AudioSource doorAudio, playerAudio;
    [SerializeField] private AudioClip firstKnock, secondKnock, crack, fall;
    [SerializeField] private Material terryMaterial;

    private ApartmentMovement movement;
    private ParkUploadDraft upload;
    private Beat beat;
    private Camera archiveCamera;
    private Transform archiveTerry;
    private Vector3 archiveStart;
    private ParkCameraAnomalies archiveAnomalies;
    private int archiveSource;
    private float archiveFieldOfView, videoDuration;
    private RenderTexture footage;
    private VolumeProfile sceneProfile, archiveProfile;
    private DepthOfField focus;
    private LensDistortion lens;
    private Texture2D iris, blood;
    private Transform terry, head, upperArm, lowerArm, glove;
    private Transform leftFoot, rightFoot;
    private string subtitle;
    private float subtitleUntil, elapsedDying, fade, videoStarted;
    private bool campaign, busy, throughPeephole, watching, dying, leaving;

    private void Start()
    {
        movement = new ApartmentMovement(GetComponent<CharacterController>(), view);
        campaign = ParkProgress.PendingFinale;
        upload = ParkProgress.LoadUploadDraft();
        doorPanel.SetParent(doorHinge, true);
        doorHandle.SetParent(doorHinge, true);
        sceneProfile = lighting.profile;
        focus = sceneProfile.TryGet<DepthOfField>(out var existingFocus) ? existingFocus : sceneProfile.Add<DepthOfField>();
        focus.focusMode.Override(DepthOfFieldMode.Off);
        lens = sceneProfile.TryGet<LensDistortion>(out var existingLens) ? existingLens : sceneProfile.Add<LensDistortion>();
        lens.intensity.Override(0);
        iris = MakeOverlay(false);
        blood = MakeOverlay(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Say(OpeningLine, 4.3f);
        SceneManager.LoadSceneAsync(ParkProgress.GameScene, LoadSceneMode.Additive);
    }

    public void BindArchive(ParkRunController park)
    {
        if (leaving || beat >= Beat.Door) return;
        archiveSource = upload.sequence is { Count: > 0 } ? Mathf.Clamp(upload.sequence[0], 0, 2) : 0;
        int[] posts = { park.CircusPost, park.WheelPost, park.YardPost };
        archiveAnomalies = park.CameraAnomalies;
        archiveCamera = park.PostCamera(posts[archiveSource]);
        archiveCamera.enabled = false;
        archiveFieldOfView = archiveCamera.fieldOfView;
        if (archiveSource == 1)
        {
            archiveTerry = park.CreateMascot(ParkMascot.Terry);
            park.PlaceMascot(archiveTerry, park.WheelPost, ParkMascot.Terry);
            archiveStart = archiveTerry.position;
            archiveTerry.gameObject.SetActive(false);
        }
        archiveCamera.GetComponent<HDAdditionalCameraData>().volumeLayerMask |= 1 << ArchiveVolumeLayer;
        footage = new RenderTexture(736, 414, 24) { name = "Опубликованное видео" };
        archiveCamera.targetTexture = footage;
        var archiveVolume = new GameObject("Экспозиция опубликованной записи") { layer = ArchiveVolumeLayer };
        archiveVolume.transform.SetParent(transform, false);
        var volume = archiveVolume.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1000;
        archiveProfile = volume.profile;
        var exposure = archiveProfile.Add<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(3.2f);
        archiveCamera.enabled = watching;
    }

    private void Update()
    {
        if (leaving) return;
        if (ParkSkipInput.DevelopmentPressed && beat != Beat.Credits)
        {
            StopAllCoroutines();
            Finish();
            return;
        }
        if (beat == Beat.Credits)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) Leave();
            return;
        }
        if (busy)
        {
            if (watching && archiveCamera)
                ParkEditPostNight.FrameArchiveShot(archiveCamera, archiveFieldOfView, archiveTerry, archiveStart,
                    archiveSource, Time.unscaledTime - videoStarted, archiveAnomalies);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Leave();
            return;
        }
        if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
            Cursor.lockState = CursorLockMode.Locked;
        movement.ReadInput(Time.deltaTime);
        if (Input.GetKeyDown(KeyCode.E)) Interact();
    }

    private bool Near(Transform target)
    {
        Vector3 offset = target.position - transform.position;
        offset.y = 0;
        if (offset.sqrMagnitude > 1.08f * 1.08f) return false;
        // Approach markers sit on the reachable side of furniture and walls.
        Vector3 eyeLevel = target.position + Vector3.up * (view.transform.position.y - target.position.y);
        return !Physics.Linecast(view.transform.position, eyeLevel, out _, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void Interact()
    {
        if (busy) return;
        switch (beat)
        {
            case Beat.Bath when Near(bath): StartCoroutine(BathKnock()); break;
            case Beat.Peephole when Near(approach): StartCoroutine(CheckPeephole()); break;
            case Beat.Computer when Near(computer): StartCoroutine(CheckVideo()); break;
            case Beat.Door when Near(approach): StartCoroutine(OpenDoor()); break;
        }
    }

    private IEnumerator BathKnock()
    {
        busy = true;
        subtitle = null;
        doorAudio.PlayOneShot(firstKnock);
        yield return new WaitForSeconds(.85f);
        Say("Это во входную дверь?", 3.2f);
        Next(Beat.Peephole);
    }

    private IEnumerator CheckPeephole()
    {
        busy = true;
        subtitle = null;
        throughPeephole = true;
        float standingFov = view.fieldOfView;
        view.transform.SetPositionAndRotation(peephole.position, peephole.rotation);
        view.fieldOfView = 81;
        lens.intensity.Override(-.27f);
        yield return new WaitForSeconds(2.15f);
        throughPeephole = false;
        view.fieldOfView = standingFov;
        lens.intensity.Override(0);
        movement.RestoreView();
        Say("Никого. Проверю видео.", 3.2f);
        Next(Beat.Computer);
    }

    private IEnumerator CheckVideo()
    {
        busy = true;
        subtitle = null;
        view.transform.SetPositionAndRotation(computerView.position, computerView.rotation);
        watching = true;
        videoStarted = Time.unscaledTime;
        videoDuration = Mathf.Max(7, ParkEditPostNight.ArchiveDuration(upload.sequence));
        if (archiveCamera) archiveCamera.enabled = true;
        yield return new WaitForSeconds(3.5f);
        doorAudio.PlayOneShot(secondKnock);
        yield return new WaitForSeconds(.22f);
        CloseVideo();
        movement.RestoreView();
        Next(Beat.Door);
    }

    private IEnumerator OpenDoor()
    {
        busy = true;
        beat = Beat.Finale;
        subtitle = null;
        Transform eye = view.transform;
        Vector3 initial = eye.position;
        Quaternion initialLook = eye.rotation;
        Vector3 standing = apartment.TransformPoint(new Vector3(3.28f, 1.57f, -1.62f));
        Vector3 fallen = apartment.TransformPoint(new Vector3(3.36f, .22f, -1.29f));
        Vector3 outside = terryOutside.position;
        Vector3 inside = apartment.TransformPoint(new Vector3(3.28f, 0, -2.63f));
        Vector3 doorLook = apartment.TransformPoint(new Vector3(3.28f, 1.43f, -3.27f));
        Quaternion closed = doorHinge.localRotation;

        yield return Animate(.54f, t =>
        {
            eye.SetPositionAndRotation(Vector3.Lerp(initial, standing, t),
                Quaternion.Slerp(initialLook, Quaternion.LookRotation(doorLook - standing), t));
            doorHinge.localRotation = closed * Quaternion.Euler(0, 87f * t, 0);
        });

        CreateTerry(outside);
        Vector3 leftRest = leftFoot.localPosition;
        Vector3 rightRest = rightFoot.localPosition;
        yield return Animate(1.75f, t =>
        {
            Vector3 position = Vector3.Lerp(outside, inside, t);
            position.y = Mathf.SmoothStep(outside.y, inside.y, Mathf.InverseLerp(.37f, .64f, t));
            terry.position = position;
            float duck = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.43f, .70f, t))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.88f, 1, t)));
            terry.localScale = new Vector3(Mathf.Lerp(.68f, .51f, duck), Mathf.Lerp(.72f, .57f, duck), .68f);
            float stride = Mathf.Sin(t * 4 * Mathf.PI);
            leftFoot.localPosition = leftRest + new Vector3(0, Mathf.Max(0, stride) * .14f, stride * .21f);
            rightFoot.localPosition = rightRest + new Vector3(0, Mathf.Max(0, -stride) * .14f, -stride * .21f);
            LookAtTerry(Mathf.Lerp(0, 4, t), 0);
            PoseArm(0);
        });
        yield return Animate(.33f, t => PoseArm(t));
        yield return Animate(.72f, t =>
        {
            eye.position = standing + new Vector3(.025f * Mathf.Sin(t * 11), .58f * t, -.06f * t);
            LookAtTerry(2 - 10 * t, 0);
            PoseArm(1);
        });
        yield return new WaitForSeconds(.21f);

        playerAudio.PlayOneShot(crack);
        dying = true;
        focus.focusMode.Override(DepthOfFieldMode.Manual);
        focus.nearFocusStart.Override(.05f);
        focus.farFocusEnd.Override(4f);
        Vector3 lifted = eye.position;
        yield return Animate(.5f, t =>
        {
            elapsedDying = t * .5f;
            eye.position = Vector3.Lerp(lifted, fallen, t * t) + Vector3.right * (.065f * Mathf.Sin(t * Mathf.PI));
            LookAtTerry(Mathf.Lerp(-20, -14, t), -7f * Mathf.Sin(t * Mathf.PI));
            PoseArm(1 - t);
            PulseFocus();
        });

        playerAudio.PlayOneShot(fall);
        yield return Animate(5.5f, t =>
        {
            elapsedDying = .5f + t * 5.5f;
            eye.position = fallen + Vector3.up * (.018f * Mathf.Sin(t * 37) * (1 - t));
            head.localRotation = Quaternion.Euler(Mathf.Lerp(0, 27, Mathf.Clamp01(t * 5)), 0, -4f * t);
            LookAtTerry(-14 + 2 * Mathf.Sin(t * 14), 0);
            PulseFocus();
            fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.44f, 1, t));
        });
        Finish();
    }

    private void CreateTerry(Vector3 position)
    {
        terry = ParkMascots.Create(ParkMascot.Terry, terryMaterial);
        terry.SetParent(apartment, true);
        terry.position = position;
        terry.rotation = apartment.rotation;
        terry.localScale = new Vector3(.68f, .72f, .68f);
        head = new GameObject("Голова Терри").transform;
        head.SetParent(terry, false);
        head.localPosition = new Vector3(0, 2.45f, .03f);
        foreach (var renderer in terry.GetComponentsInChildren<Renderer>())
        {
            renderer.gameObject.layer = 0;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            if (renderer.transform.name == "Лапа")
            {
                if (renderer.transform.localPosition.x < 0) leftFoot = renderer.transform;
                else rightFoot = renderer.transform;
            }
            if (renderer.transform.localPosition.y > 2.4f) renderer.transform.SetParent(head, true);
        }
        upperArm = MakeArmPart("Плечо Терри", PrimitiveType.Cylinder, new Color(.67f, .34f, .08f));
        lowerArm = MakeArmPart("Предплечье Терри", PrimitiveType.Cylinder, new Color(.81f, .46f, .11f));
        glove = MakeArmPart("Лапа Терри", PrimitiveType.Sphere, new Color(.87f, .51f, .12f));
        glove.localScale = new Vector3(.22f, .20f, .28f);
    }

    private Transform MakeArmPart(string label, PrimitiveType shape, Color color)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = label;
        part.transform.SetParent(apartment, false);
        Destroy(part.GetComponent<Collider>());
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = terryMaterial;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(tint);
        return part.transform;
    }

    private void PoseArm(float grab)
    {
        Transform eye = view.transform;
        Vector3 shoulder = terry.TransformPoint(new Vector3(-.72f, 1.95f, .04f));
        Vector3 relaxed = terry.TransformPoint(new Vector3(-.76f, .86f, .30f));
        Vector3 hand = Vector3.Lerp(relaxed, eye.position + eye.right * .13f - eye.up * .26f + eye.forward * .19f, grab);
        Vector3 elbow = Vector3.Lerp(shoulder, hand, .48f) + terry.TransformDirection(new Vector3(-.13f, -.14f, -.055f));
        PoseLink(upperArm, shoulder, elbow, .23f);
        PoseLink(lowerArm, elbow, hand, .19f);
        glove.SetPositionAndRotation(hand, terry.rotation);
    }

    private static void PoseLink(Transform link, Vector3 start, Vector3 end, float diameter)
    {
        Vector3 direction = end - start;
        link.SetPositionAndRotation((start + end) / 2, Quaternion.FromToRotation(Vector3.up, direction));
        link.localScale = new Vector3(diameter, direction.magnitude * .5f, diameter);
    }

    private void LookAtTerry(float roll, float loweredAim)
    {
        Vector3 target = head.TransformPoint(new Vector3(0, .19f, .19f)) + Vector3.down * (loweredAim * .11f);
        view.transform.rotation = Quaternion.LookRotation(target - view.transform.position) * Quaternion.Euler(0, 0, roll);
    }

    private void PulseFocus()
    {
        float pulse = Mathf.Pow(.5f + .5f * Mathf.Sin(elapsedDying * 5.7f + 1), 2f);
        focus.nearFocusEnd.Override(Mathf.Lerp(.14f, 3.2f, pulse));
        focus.farFocusStart.Override(Mathf.Lerp(2.45f, .20f, pulse));
    }

    private static IEnumerator Animate(float duration, System.Action<float> apply)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            apply(Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
    }

    private void Next(Beat next)
    {
        beat = next;
        busy = false;
    }

    private void Say(string line, float seconds)
    {
        subtitle = line;
        subtitleUntil = Time.unscaledTime + seconds;
    }

    private void CloseVideo()
    {
        watching = false;
        archiveAnomalies?.Clear();
        if (archiveCamera) archiveCamera.enabled = false;
        if (archiveTerry) archiveTerry.gameObject.SetActive(false);
    }

    private void Finish()
    {
        CloseVideo();
        if (campaign && ParkProgress.PendingFinale) ParkProgress.CompleteWalk(7);
        beat = Beat.Credits;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Leave()
    {
        leaving = true;
        CloseVideo();
        ParkNightShift.ReturnToMenu();
    }

    private void OnDestroy()
    {
        archiveAnomalies?.Clear();
        if (archiveCamera)
        {
            archiveCamera.enabled = false;
            archiveCamera.targetTexture = null;
        }
        if (footage) Destroy(footage);
        if (archiveTerry) Destroy(archiveTerry.gameObject);
        if (archiveProfile) Destroy(archiveProfile);
        if (sceneProfile) Destroy(sceneProfile);
        if (iris) Destroy(iris);
        if (blood) Destroy(blood);
    }

    private void OnGUI()
    {
        if (leaving) return;
        Rect full = new Rect(0, 0, Screen.width, Screen.height);
        float scale = Mathf.Clamp(Screen.height / 800f, .65f, 1.65f);
        if (beat == Beat.Credits)
        {
            Fill(full, Color.black);
            Label(new Rect(0, Screen.height * .42f, Screen.width, 56 * scale), "ONE WEEK AT TERRY", 34 * scale, Color.white);
            if (GUI.Button(new Rect((Screen.width - 236 * scale) / 2, Screen.height * .66f, 236 * scale, 38 * scale),
                "В главное меню [Enter]")) Leave();
            return;
        }
        if (throughPeephole)
        {
            GUI.DrawTexture(full, iris, ScaleMode.StretchToFill);
            return;
        }
        if (watching)
        {
            DrawVideo(full, scale);
            return;
        }
        if (dying)
        {
            Color previous = GUI.color;
            GUI.color = new Color(1, 1, 1, Mathf.Lerp(.77f, 1, .5f + .5f * Mathf.Sin(elapsedDying * 5.7f)));
            GUI.DrawTexture(full, blood, ScaleMode.StretchToFill);
            GUI.color = previous;
            Fill(full, new Color(0, 0, 0, fade));
            return;
        }
        if (beat == Beat.Finale) return;

        if (!string.IsNullOrEmpty(subtitle) && Time.unscaledTime < subtitleUntil)
            Prompt(subtitle, Screen.height - 103 * scale, scale);
        if (busy) return;
        string action = beat switch
        {
            Beat.Bath when Near(bath) => "Принять ванну [E]",
            Beat.Peephole when Near(approach) => "Посмотреть в глазок [E]",
            Beat.Computer when Near(computer) => "Проверить видео [E]",
            Beat.Door when Near(approach) => "Открыть дверь [E]",
            _ => null
        };
        if (action != null) Prompt(action, Screen.height - 54 * scale, scale);
        string objective = beat switch
        {
            Beat.Bath => "Принять ванну",
            Beat.Peephole => "Посмотреть в глазок",
            Beat.Computer => "Проверить опубликованное видео",
            _ => "Подойти к входной двери"
        };
        Rect hint = new Rect(20 * scale, 19 * scale, 312 * scale, 38 * scale);
        Fill(hint, new Color(.04f, .06f, .08f, .75f));
        Label(hint, objective, 16 * scale, Color.white);
    }

    private void DrawVideo(Rect full, float scale)
    {
        Fill(full, new Color(.035f, .055f, .067f, .93f));
        float width = Mathf.Min(Screen.width * .78f, Screen.height * 1.2f);
        float height = width * 9f / 16f;
        Rect frame = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2 - 22 * scale, width, height);
        Fill(frame, Color.black);
        if (archiveCamera && footage) GUI.DrawTexture(frame, footage, ScaleMode.ScaleToFit);
        float progress = Mathf.Clamp01((Time.unscaledTime - videoStarted) / videoDuration);
        Fill(new Rect(frame.x, frame.yMax - 3 * scale, frame.width * progress, 3 * scale), new Color(.84f, .19f, .22f));
        string title = string.IsNullOrWhiteSpace(upload.title) ? new ParkUploadDraft().title : upload.title;
        Label(new Rect(frame.x, frame.yMax + 8 * scale, frame.width, 32 * scale), title, 22 * scale, Color.white);
        string views = upload.views == 1 ? "1 просмотр" : upload.views == 0 ? "0 просмотров" : $"{upload.views} просм.";
        Label(new Rect(frame.x, frame.yMax + 42 * scale, frame.width, 27 * scale), views, 15 * scale, new Color(.69f, .75f, .76f));
    }

    private static void Prompt(string text, float y, float scale)
    {
        float width = Mathf.Min(Screen.width - 24 * scale, (text.Length * 10 + 36) * scale);
        Rect rect = new Rect((Screen.width - width) / 2, y, width, 36 * scale);
        Fill(rect, new Color(.025f, .035f, .04f, .85f));
        Label(rect, text, 17 * scale, Color.white);
    }

    private static void Label(Rect rect, string text, float size, Color color)
    {
        GUI.Label(rect, text, new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.RoundToInt(size),
            normal = { textColor = color }
        });
    }

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static Texture2D MakeOverlay(bool injury)
    {
        const int size = 160;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = 2f * x / (size - 1) - 1;
            float v = 2f * y / (size - 1) - 1;
            if (injury)
            {
                float noise = Mathf.PerlinNoise(x * .065f + 17, y * .067f);
                float streak = Mathf.PerlinNoise(x * .105f + 9, y * .026f);
                float edge = Mathf.Abs(u) + .13f * Mathf.Abs(v) + .22f * noise + .12f * streak;
                float alpha = Mathf.SmoothStep(0, .98f, Mathf.InverseLerp(.73f, 1.15f, edge));
                pixels[y * size + x] = new Color(.22f + .30f * noise, .015f + .015f * streak, .024f, alpha);
            }
            else
            {
                float radius = Mathf.Sqrt(u * u * 1.98f + v * v);
                pixels[y * size + x] = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.56f, .75f, radius)));
            }
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
