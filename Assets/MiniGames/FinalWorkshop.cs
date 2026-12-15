using System;
using UnityEngine;

public sealed class FinalWorkshop : MonoBehaviour
{
    public const string ScenePath = "Assets/MiniGames/Day07Workshop.unity";
    private const float StaticDuration = 5f;
    private const int BodyCount = 6;

    [Serializable] public sealed class Piece
    {
        public MeshRenderer cutout;
        public Transform socket;
        [NonSerialized] public bool placed;
        [NonSerialized] public Vector3 start, trayScale;
        [NonSerialized] public Quaternion trayRotation;
    }

    [SerializeField] private Camera view;
    [SerializeField] private MeshRenderer room, skeleton;
    [SerializeField] private Piece[] parts;
    [SerializeField] private AudioSource sound;
    [SerializeField] private AudioSource ambience, placementAudio;
    [SerializeField] private AudioClip[] bodyPlacement;
    [SerializeField] private AudioClip costumePlacement;
    private Texture2D grain;
    private int installed, held = -1;
    private float staticTime = -1, hintUntil;
    private float ambienceVolume;
    private bool credits, leaving;
    private string hint;
    private Vector2 grip;

    private void Awake()
    {
        Time.timeScale = 1;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        foreach (var piece in parts)
        {
            piece.start = piece.cutout.transform.position;
            piece.trayScale = piece.cutout.transform.localScale;
            piece.trayRotation = piece.cutout.transform.rotation;
        }
        grain = new Texture2D(192, 128, TextureFormat.RGB24, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color32[grain.width * grain.height];
        var random = new System.Random(71);
        for (int i = 0; i < pixels.Length; i++)
        {
            byte value = (byte)random.Next(16, 199);
            pixels[i] = new Color32(value, value, value, 255);
        }
        grain.SetPixels32(pixels);
        grain.Apply(false, true);
        // The campaign ends with the credits. The playable workshop is a secret.
        if (!ParkNightShift.ExtraReplay && ParkProgress.PendingWalk == 7 && !ParkProgress.PendingFinale)
        {
            ShowCredits();
            return;
        }

        for (int i = bodyPlacement.Length - 1; i > 0; i--)
        {
            int other = UnityEngine.Random.Range(0, i + 1);
            (bodyPlacement[i], bodyPlacement[other]) = (bodyPlacement[other], bodyPlacement[i]);
        }
        ambienceVolume = ambience.volume;
        ambience.Play();
    }

    private void Update()
    {
        if (leaving) return;
        if (credits)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) Leave();
            return;
        }
        if (staticTime >= 0)
        {
            staticTime += Time.unscaledDeltaTime;
            sound.volume = .23f * Mathf.SmoothStep(0, 1, staticTime / StaticDuration);
            if (ambience.isPlaying)
            {
                ambience.volume = ambienceVolume * (1f - Mathf.Clamp01(staticTime / .9f));
                if (ambience.volume == 0f) ambience.Stop();
            }
            if (staticTime >= StaticDuration + .5f) ShowCredits();
            return;
        }
        if (ParkSkipInput.DevelopmentPressed) { BeginStatic(); return; }
        float direction = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
        float mouse = Input.mousePosition.x / Screen.width;
        if (direction == 0 && Application.isFocused)
            direction = Mathf.InverseLerp(.91f, .99f, mouse) - Mathf.InverseLerp(.09f, .01f, mouse);
        Pan(direction * 7 * Time.unscaledDeltaTime);
        Vector2 pointer = view.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, -view.transform.position.z));
        if (Input.GetMouseButtonDown(0)) Pick(pointer);
        if (held >= 0) MoveHeld(pointer);
        if (Input.GetMouseButtonUp(0)) Drop(pointer);
    }

    private void Pan(float distance)
    {
        Bounds bounds = room.bounds;
        float half = Mathf.Min(bounds.extents.x, view.orthographicSize * view.aspect);
        Vector3 position = view.transform.position;
        position.x = Mathf.Clamp(position.x + distance, bounds.min.x + half, bounds.max.x - half);
        view.transform.position = position;
    }

    private void Pick(Vector2 pointer)
    {
        var ray = new Ray(new Vector3(pointer.x, pointer.y, view.transform.position.z), view.transform.forward);
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            var p = parts[i];
            var paper = p.cutout.transform;
            if (p.placed || !new Plane(paper.forward, paper.position).Raycast(ray, out float distance)) continue;
            Vector3 local = paper.InverseTransformPoint(ray.GetPoint(distance));
            if (Mathf.Abs(local.x) > .5f || Mathf.Abs(local.y) > .5f) continue;
            if (i >= BodyCount && installed < BodyCount)
            {
                hint = "Сначала собери тело на каркасе";
                hintUntil = Time.unscaledTime + 2;
                return;
            }
            held = i;
            // Keep the grab point close enough to fit even the partly cropped feet.
            grip = Vector2.ClampMagnitude(pointer - (Vector2)p.start, .24f);
            p.cutout.transform.localScale = p.socket.localScale;
            p.cutout.transform.rotation = p.socket.rotation;
            MoveHeld(pointer);
            return;
        }
    }

    private void MoveHeld(Vector2 pointer)
    {
        Vector2 centre = pointer - grip;
        parts[held].cutout.transform.position = new Vector3(centre.x, centre.y, -3f);
    }

    private void ReturnToTray()
    {
        if (held < 0) return;
        var p = parts[held];
        p.cutout.transform.position = p.start;
        p.cutout.transform.localScale = p.trayScale;
        p.cutout.transform.rotation = p.trayRotation;
        held = -1;
    }

    private void Drop(Vector2 pointer)
    {
        if (held < 0) return;
        var p = parts[held];
        if (Vector2.Distance(pointer - grip, p.socket.position) > .53f) { ReturnToTray(); return; }
        p.cutout.transform.position = p.socket.position;
        p.placed = true;
        bool isCostume = held >= BodyCount;
        if (isCostume) parts[held - BodyCount].cutout.enabled = false;
        AudioClip cue = isCostume ? costumePlacement : bodyPlacement[installed % bodyPlacement.Length];
        placementAudio.PlayOneShot(cue);
        held = -1;
        if (++installed == parts.Length)
        {
            skeleton.enabled = false;
            BeginStatic();
        }
    }

    private void OnApplicationFocus(bool focused) { if (!focused) ReturnToTray(); }

    private void BeginStatic()
    {
        ReturnToTray();
        staticTime = 0;
        sound.Play();
    }

    private void ShowCredits()
    {
        credits = true;
        sound.Stop();
        ambience.Stop();
        if (!ParkNightShift.ExtraReplay && ParkProgress.PendingWalk == 7) ParkProgress.CompleteWalk(7);
    }

    private void Leave()
    {
        if (leaving) return;
        leaving = true;
        ParkNightShift.ReturnToMenu();
    }

    private void OnGUI()
    {
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        if (credits)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
            float s = Mathf.Clamp(Screen.height / 800f, .65f, 1.65f);
            var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(34 * s) };
            title.normal.textColor = Color.white;
            GUI.Label(new Rect(0, Screen.height * .42f, Screen.width, 56 * s), "ONE WEEK AT TERRY", title);
            if (GUI.Button(new Rect((Screen.width - 236 * s) / 2, Screen.height * .66f, 236 * s, 38 * s), "В главное меню [Enter]")) Leave();
            return;
        }
        if (held >= 0)
        {
            var piece = parts[held];
            var centre = view.WorldToScreenPoint(piece.socket.position);
            float pixels = view.pixelHeight / (2 * view.orthographicSize);
            Vector2 size = (Vector2)piece.socket.localScale * pixels;
            Vector2 origin = new Vector2(centre.x, Screen.height - centre.y) - size / 2;
            GUI.color = new Color(1, .84f, .61f, .18f);
            GUI.DrawTexture(new Rect(origin, size), piece.cutout.sharedMaterial.GetTexture("_BaseColorMap"));
            GUI.color = Color.white;
        }
        if (hintUntil > Time.unscaledTime)
            GUI.Label(new Rect(0, Screen.height * .85f, Screen.width, 36), hint,
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 });
        if (staticTime >= 0)
        {
            float frame = Mathf.Floor(staticTime * 20);
            GUI.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, staticTime / StaticDuration));
            GUI.DrawTextureWithTexCoords(screen, grain, new Rect(frame * .37f, frame * .67f, Screen.width / 384f, Screen.height / 256f));
            GUI.color = Color.white;
        }
    }

    private void OnDestroy() { if (grain) Destroy(grain); }
}
