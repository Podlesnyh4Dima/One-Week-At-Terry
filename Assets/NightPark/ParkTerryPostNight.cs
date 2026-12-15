using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

[RequireComponent(typeof(CharacterController))]
public sealed class ParkTerryPostNight : MonoBehaviour
{
    private const float Reach = 1.22f;
    private const float RestingAberration = .32f;
    private const float RestingGrain = .28f;
    private static readonly Color Ink = new Color32(9, 20, 23, 229);
    private static readonly Color Signal = new Color32(169, 224, 206, 255);
    private static readonly Color Frame = new Color32(150, 209, 195, 91);

    [SerializeField] private Camera view;
    [SerializeField] private Volume optics;
    [SerializeField] private Transform windowApproach;
    [SerializeField] private Transform windowGlass;
    [SerializeField] private Light deskLamp, deskWindowGlow, hallLamp;
    [SerializeField] private Renderer deskShade, hallWindow;
    [SerializeField] private Renderer[] curtains;
    [SerializeField] private AudioSource windowAudio;
    [SerializeField] private AudioClip firstKnock, secondKnock;
    [SerializeField] private AudioSource footstepAudio;
    [SerializeField] private AudioClip[] footsteps;

    private ApartmentMovement movement;
    private VolumeProfile opticalProfile;
    private ChromaticAberration aberration;
    private FilmGrain grain;
    private Texture2D scanLines;
    private float startTime, impact, stride, fade = 1f, walkBlend;
    private float captionUntil;
    private Vector3 sightOrigin;
    private bool campaign, knocking, leaving, pointerMode;
    private GUIStyle label, button, caption;

    private bool NearWindow
    {
        get
        {
            Vector3 offset = windowApproach.position - transform.position;
            offset.y = 0;
            return offset.sqrMagnitude <= Reach * Reach &&
                Vector3.Dot(view.transform.forward, (windowGlass.position - view.transform.position).normalized) > .57f;
        }
    }

    private bool NearLitEntry => hallLamp.enabled &&
        Vector3.ProjectOnPlane(hallWindow.bounds.center - transform.position, Vector3.up).sqrMagnitude <= 2.45f * 2.45f;

    private void Start()
    {
        movement = new ApartmentMovement(GetComponent<CharacterController>(), view, footstepAudio, footsteps);
        sightOrigin = view.transform.localPosition;
        campaign = !ParkNightShift.ExtraReplay && ParkProgress.PendingTerry;
        ApplyWindowLight(ParkProgress.LoadApartmentEvening().light);
        opticalProfile = optics.profile;
        opticalProfile.TryGet(out aberration);
        opticalProfile.TryGet(out grain);
        startTime = Time.unscaledTime;
        scanLines = CreateScanLines();
        UpdateCursor();
    }

    private void ApplyWindowLight(ApartmentEveningState.LightChoice choice)
    {
        bool hall = choice == ApartmentEveningState.LightChoice.Hall;
        deskLamp.enabled = !hall;
        deskWindowGlow.enabled = !hall;
        hallLamp.enabled = hall;
        var glow = new MaterialPropertyBlock();
        Color warmLight = new(1f, .52f, .18f);
        glow.SetColor("_EmissiveColor", hall ? Color.black : warmLight * 90f);
        deskShade.SetPropertyBlock(glow);

        foreach (Renderer curtain in curtains)
        {
            float distance = Vector3.Distance(curtain.bounds.center, deskLamp.transform.position);
            float brightness = 72f / (.53f + distance * distance);
            glow.SetColor("_EmissiveColor", hall ? Color.black : warmLight * brightness);
            curtain.SetPropertyBlock(glow);
        }

        glow.Clear();
        Color frosted = hall ? new Color(.68f, .72f, .37f) : new Color(.12f, .20f, .23f);
        glow.SetColor("_BaseColor", frosted);
        glow.SetColor("_EmissiveColor", frosted * (hall ? 107f : .45f));
        hallWindow.SetPropertyBlock(glow);
    }

    private static Texture2D CreateScanLines()
    {
        var lines = new Texture2D(1, 4, TextureFormat.RGBA32, false)
        {
            name = "Строки оптики Терри",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
            hideFlags = HideFlags.DontSave
        };
        lines.SetPixels32(new[]
        {
            new Color32(0, 7, 9, 0), new Color32(0, 7, 9, 0),
            new Color32(0, 7, 9, 23), new Color32(0, 7, 9, 9)
        });
        lines.Apply(false, true);
        return lines;
    }

    private void Update()
    {
        float delta = Time.unscaledDeltaTime;
        fade = Mathf.MoveTowards(fade, leaving ? 1f : 0f, delta * 1.9f);
        impact = Mathf.MoveTowards(impact, 0, delta * 3.8f);
        if (aberration) aberration.intensity.value = Mathf.Lerp(RestingAberration, .76f, impact);
        if (grain) grain.intensity.value = Mathf.Lerp(RestingGrain, .54f, impact);
        if (leaving || knocking) return;
        if (ParkSkipInput.DevelopmentPressed)
        {
            FinishSegment();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Tab)) pointerMode = !pointerMode;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (pointerMode) pointerMode = false;
            else
            {
                leaving = true;
                ParkNightShift.ReturnToMenu();
                return;
            }
        }
        UpdateCursor();
        Move();
        if (Input.GetKeyDown(KeyCode.E)) TryKnock();
    }

    private void Move()
    {
        Vector3 before = transform.position;
        movement.ReadInput(Time.unscaledDeltaTime);
        float distance = Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude;
        stride += distance * 9.0f;
        walkBlend = Mathf.MoveTowards(walkBlend, distance > .001f ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        float lift = (.023f * Mathf.Cos(stride * 2f) - .009f * Mathf.Cos(stride * 4f)) * walkBlend;
        view.transform.localPosition = sightOrigin + new Vector3(.018f * Mathf.Sin(stride) * walkBlend, lift, 0);
        view.transform.localRotation *= Quaternion.Euler(0, 0, .34f * Mathf.Sin(stride) * walkBlend);
    }

    private void TryKnock()
    {
        if (knocking || leaving || !NearWindow) return;
        StartCoroutine(KnockAtWindow());
    }

    private IEnumerator KnockAtWindow()
    {
        knocking = true;
        UpdateCursor();
        Quaternion begin = view.transform.rotation;
        Quaternion facingWindow = Quaternion.LookRotation(windowGlass.position - view.transform.position);
        for (float time = 0; time < .32f; time += Time.unscaledDeltaTime)
        {
            view.transform.rotation = Quaternion.Slerp(begin, facingWindow, Mathf.SmoothStep(0, 1, time / .32f));
            yield return null;
        }
        view.transform.rotation = facingWindow;
        PlayKnock(firstKnock);
        yield return new WaitForSecondsRealtime(ParkHomePostNight.KnockInterval);
        PlayKnock(secondKnock);
        yield return new WaitForSecondsRealtime(.72f);
        leaving = true;
        yield return new WaitForSecondsRealtime(.59f);
        FinishSegment();
    }

    private void PlayKnock(AudioClip knock)
    {
        windowAudio.PlayOneShot(knock, .92f);
        captionUntil = Time.unscaledTime + .31f;
        impact = 1f;
    }

    private void FinishSegment()
    {
        leaving = true;
        if (campaign)
        {
            ParkProgress.CompletePostNight(6);
            ParkNightShift.ResumeWalk(6);
        }
        else ParkNightShift.ReturnToMenu();
    }

    private void UpdateCursor()
    {
        bool look = !pointerMode && !knocking && !leaving;
        Cursor.lockState = look ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !look && !knocking && !leaving;
    }

    private void OnGUI()
    {
        if (!scanLines) return;
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), scanLines,
                new Rect(0, 0, 1, Screen.height / 4f));
        float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 650f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        DrawFrame(width, height);
        if (!leaving)
        {
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Signal } };
            caption ??= new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            if (!knocking)
            {
                if (Time.unscaledTime - startTime < 7f)
                {
                    Fill(new Rect(31, 31, 314, 37), Ink);
                    GUI.Label(new Rect(43, 36, 290, 27), "Найди дом, где оставили свет.", label);
                }
                if (NearWindow)
                {
                    button ??= new GUIStyle(GUI.skin.button) { fontSize = 17, normal = { textColor = Signal } };
                    if (GUI.Button(new Rect(width / 2 - 136, height - 79, 272, 42), "Постучать в окно [E]", button))
                        TryKnock();
                }
                else if (NearLitEntry)
                {
                    Rect hint = new(width / 2 - 151, height - 79, 302, 34);
                    Fill(hint, Ink);
                    GUI.Label(hint, "Окно гостиной справа от входа.", caption);
                }
            }
            if (Time.unscaledTime < captionUntil)
            {
                Rect sound = new(width / 2 - 62, height - 111, 124, 34);
                Fill(sound, Ink);
                GUI.Label(sound, "[Тук.]", caption);
            }
        }
        if (fade > 0) Fill(new Rect(0, 0, width, height), new Color(0, 0, 0, fade));
        GUI.matrix = previous;
    }

    private void DrawFrame(float width, float height)
    {
        Fill(new Rect(20, 20, 46, 1), Frame);
        Fill(new Rect(20, 20, 1, 27), Frame);
        Fill(new Rect(width - 66, 20, 46, 1), Frame);
        Fill(new Rect(width - 21, 20, 1, 27), Frame);
        Fill(new Rect(20, height - 21, 46, 1), Frame);
        Fill(new Rect(20, height - 47, 1, 27), Frame);
        Fill(new Rect(width - 66, height - 21, 46, 1), Frame);
        Fill(new Rect(width - 21, height - 47, 1, 27), Frame);
        if (impact <= 0) return;
        Fill(new Rect(width * .06f, height * .37f, width * .88f, 1f + impact * 2f), new Color(.62f, .87f, .79f, impact * .20f));
        Fill(new Rect(width * .11f, height * .60f, width * .76f, 3f), new Color(.02f, .07f, .08f, impact * .62f));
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
        if (opticalProfile) Destroy(opticalProfile);
        if (scanLines) Destroy(scanLines);
    }
}
