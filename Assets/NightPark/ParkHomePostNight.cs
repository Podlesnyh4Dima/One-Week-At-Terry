using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class ParkHomePostNight : MonoBehaviour
{
    public const float KnockInterval = .46f;
    private const float Reach = 1.12f;
    private const int KnockCount = 2;
    private static readonly Color Ink = new Color32(16, 23, 28, 240);
    private static readonly Color Paper = new Color32(239, 238, 221, 255);
    private static readonly Color Muted = new Color32(160, 186, 178, 255);
    private enum Action { None, Charge, Curtains, DeskLight, HallLight, CheckWindow }

    [SerializeField] private Camera view;
    [SerializeField] private Transform phone, phoneRest, chargerApproach;
    [SerializeField] private GameObject chargeIndicator;
    [SerializeField] private Transform leftCurtain, rightCurtain, curtainApproach, windowApproach;
    [SerializeField] private Renderer pane, deskShade;
    [SerializeField] private Transform deskSwitch, hallSwitch;
    [SerializeField] private Light deskLamp, hallLamp, livingFill, kitchenFill;
    [SerializeField] private AudioSource windowAudio;
    [SerializeField] private AudioClip firstKnock, secondKnock;

    private ApartmentMovement movement;
    private ApartmentToilet toilet;
    private ApartmentEveningState state;
    private Coroutine knockSequence;
    private bool campaign, busy, leaving, pointerMode;
    private float captionUntil, fade = 1;
    private Vector3 leftOpen, rightOpen, leftScale, rightScale;
    private GUIStyle title, detail, note, button, subtitle;

    private void Start()
    {
        movement = new ApartmentMovement(GetComponent<CharacterController>(), view);
        toilet = FindFirstObjectByType<ApartmentToilet>();
        campaign = !ParkNightShift.ExtraReplay && ParkProgress.PendingHome;
        state = campaign ? ParkProgress.LoadApartmentEvening() : new ApartmentEveningState();
        leftOpen = leftCurtain.localPosition;
        rightOpen = rightCurtain.localPosition;
        leftScale = leftCurtain.localScale;
        rightScale = rightCurtain.localScale;
        phone.SetPositionAndRotation(phoneRest.position, phoneRest.rotation);
        phone.gameObject.SetActive(state.phoneCharging);
        chargeIndicator.SetActive(state.phoneCharging);
        SetCurtains(state.curtainsClosed ? 1f : 0f);
        ApplyLighting();
        UpdateCursor();
    }

    private void Update()
    {
        float delta = Time.unscaledDeltaTime;
        fade = Mathf.MoveTowards(fade, leaving ? 1 : 0, delta * 1.8f);
        if (leaving) return;
        if (ParkSkipInput.DevelopmentPressed)
        {
            StopAllCoroutines();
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
                StopAllCoroutines();
                ParkNightShift.ReturnToMenu();
                return;
            }
        }
        UpdateCursor();
        movement.ReadInput(delta);
        if (Input.GetKeyDown(KeyCode.E) && (!toilet || !toilet.TryInteract(transform))) Interact(NearbyAction());

        if (!busy && state.ReadyForKnock && state.knocksPlayed < KnockCount && knockSequence == null)
            knockSequence = StartCoroutine(KnockAtWindow());
        if (ReadyToLook && Near(windowApproach, .79f) &&
            Vector3.Dot(view.transform.forward, (pane.bounds.center - view.transform.position).normalized) > .72f)
            Interact(Action.CheckWindow);
    }

    private bool ReadyToLook => state.knocksPlayed >= KnockCount && knockSequence == null;

    private bool Near(Transform target, float reach = Reach)
    {
        Vector3 distance = transform.position - target.position;
        distance.y = 0;
        return distance.sqrMagnitude <= reach * reach;
    }

    private Action NearbyAction()
    {
        if (busy || leaving) return Action.None;
        if (ReadyToLook) return Near(windowApproach) ? Action.CheckWindow : Action.None;
        if (!state.phoneCharging && Near(chargerApproach)) return Action.Charge;
        if (!state.curtainsClosed && Near(curtainApproach)) return Action.Curtains;
        if (state.light == ApartmentEveningState.LightChoice.None)
        {
            if (Near(deskSwitch)) return Action.DeskLight;
            if (Near(hallSwitch)) return Action.HallLight;
        }
        return Action.None;
    }

    private void Interact(Action action)
    {
        if (action == Action.None || action != NearbyAction()) return;
        switch (action)
        {
            case Action.Charge:
                StartCoroutine(ChargePhone());
                break;
            case Action.Curtains:
                StartCoroutine(CloseCurtains());
                break;
            case Action.DeskLight:
                ChooseLight(ApartmentEveningState.LightChoice.Desk);
                break;
            case Action.HallLight:
                ChooseLight(ApartmentEveningState.LightChoice.Hall);
                break;
            case Action.CheckWindow:
                StartCoroutine(EndAtWindow());
                break;
        }
    }

    private IEnumerator ChargePhone()
    {
        busy = true;
        Vector3 start = view.transform.position + view.transform.forward * .48f - view.transform.up * .32f;
        Quaternion rotation = view.transform.rotation;
        phone.SetPositionAndRotation(start, rotation);
        phone.gameObject.SetActive(true);
        const float duration = .62f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, time / duration);
            phone.SetPositionAndRotation(Vector3.Lerp(start, phoneRest.position, t), Quaternion.Slerp(rotation, phoneRest.rotation, t));
            yield return null;
        }
        phone.SetPositionAndRotation(phoneRest.position, phoneRest.rotation);
        chargeIndicator.SetActive(true);
        state.phoneCharging = true;
        Save();
        busy = false;
    }

    private IEnumerator CloseCurtains()
    {
        busy = true;
        const float duration = .68f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            SetCurtains(Mathf.SmoothStep(0, 1, time / duration));
            yield return null;
        }
        SetCurtains(1f);
        state.curtainsClosed = true;
        Save();
        busy = false;
    }

    private void SetCurtains(float position)
    {
        leftCurtain.localPosition = Vector3.Lerp(leftOpen, new Vector3(-.60f, leftOpen.y, leftOpen.z), position);
        rightCurtain.localPosition = Vector3.Lerp(rightOpen, new Vector3(.60f, rightOpen.y, rightOpen.z), position);
        leftCurtain.localScale = Vector3.Lerp(leftScale, Vector3.Scale(leftScale, new Vector3(3.21f, 1, 1)), position);
        rightCurtain.localScale = Vector3.Lerp(rightScale, Vector3.Scale(rightScale, new Vector3(3.21f, 1, 1)), position);
    }

    private void ChooseLight(ApartmentEveningState.LightChoice choice)
    {
        state.light = choice;
        ApplyLighting();
        Save();
    }

    private void ApplyLighting()
    {
        bool choosing = state.light == ApartmentEveningState.LightChoice.None;
        deskLamp.enabled = choosing || state.light == ApartmentEveningState.LightChoice.Desk;
        hallLamp.enabled = choosing || state.light == ApartmentEveningState.LightChoice.Hall;
        livingFill.enabled = kitchenFill.enabled = choosing;

        var properties = new MaterialPropertyBlock();
        properties.SetColor("_EmissiveColor", deskLamp.enabled ? new Color(1f, .68f, .34f) * 2f : Color.black);
        deskShade.SetPropertyBlock(properties);
        Color glow = state.light == ApartmentEveningState.LightChoice.Desk ?
            new Color(.56f, .34f, .16f) : new Color(.17f, .27f, .36f);
        properties.Clear();
        properties.SetColor("_BaseColor", glow);
        properties.SetColor("_EmissiveColor", glow * .65f);
        pane.SetPropertyBlock(properties);
    }

    private IEnumerator KnockAtWindow()
    {
        yield return new WaitForSecondsRealtime(state.knocksPlayed == 0 ? 1.15f : .65f);
        while (state.knocksPlayed < KnockCount)
        {
            AudioClip knock = state.knocksPlayed == 0 ? firstKnock : secondKnock;
            windowAudio.PlayOneShot(knock);
            captionUntil = Time.unscaledTime + .32f;
            state.knocksPlayed++;
            Save();
            yield return new WaitForSecondsRealtime(state.knocksPlayed < KnockCount ? KnockInterval : .72f);
        }
        knockSequence = null;
    }

    private IEnumerator EndAtWindow()
    {
        leaving = true;
        UpdateCursor();
        yield return new WaitForSecondsRealtime(.72f);
        FinishSegment();
    }

    private void FinishSegment()
    {
        leaving = true;
        if (campaign)
        {
            ParkProgress.CompletePostNight(5);
            ParkNightShift.ResumeWalk(5);
        }
        else ParkNightShift.ReturnToMenu();
    }

    private void Save()
    {
        if (campaign) ParkProgress.SaveApartmentEvening(state);
    }

    private void UpdateCursor()
    {
        bool look = !pointerMode && !leaving;
        Cursor.lockState = look ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !look;
    }

    private void OnGUI()
    {
        if (state == null) return;
        title ??= new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold, normal = { textColor = Paper } };
        detail ??= new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Paper } };
        note ??= new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Muted } };
        button ??= new GUIStyle(GUI.skin.button) { fontSize = 17 };
        subtitle ??= new GUIStyle(detail) { alignment = TextAnchor.MiddleCenter };
        float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 650f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        if (!leaving)
        {
            if (!state.ReadyForKnock)
            {
                Fill(new Rect(22, 22, 345, 144), Ink);
                GUI.Label(new Rect(37, 25, 315, 34), "Дома", title);
                GUI.Label(new Rect(37, 62, 315, 24), state.phoneCharging ? "✓ Телефон на зарядке" : "Поставить телефон на зарядку у входа", detail);
                GUI.Label(new Rect(37, 86, 315, 24), state.curtainsClosed ? "✓ Шторы закрыты" : "Закрыть шторы в гостиной", detail);
                GUI.Label(new Rect(37, 110, 315, 24), state.light == ApartmentEveningState.LightChoice.None ?
                    "Оставить свет у стола или в коридоре" : "✓ Свет выбран", detail);
                GUI.Label(new Rect(37, 138, 315, 22), "WASD — идти · мышь — обзор · Tab — курсор", note);
            }
            else if (ReadyToLook)
            {
                Fill(new Rect(22, 22, 255, 53), Ink);
                GUI.Label(new Rect(37, 31, 228, 32), "Подойти к окну", title);
            }

            if (Time.unscaledTime < captionUntil)
            {
                Rect sound = new(width / 2 - 88, height - 122, 176, 34);
                Fill(sound, Ink);
                GUI.Label(sound, "[Тук.]", subtitle);
            }
            Action nearby = NearbyAction();
            string label = nearby switch
            {
                Action.Charge => "Поставить телефон на зарядку [E]",
                Action.Curtains => "Закрыть шторы [E]",
                Action.DeskLight => "Оставить настольную лампу [E]",
                Action.HallLight => "Оставить свет в коридоре [E]",
                Action.CheckWindow => "Подойти к окну [E]",
                _ => null
            };
            if (label != null)
            {
                if (GUI.Button(new Rect(width / 2 - 166, height - 70, 332, 42), label, button)) Interact(nearby);
            }
            else if (toilet) toilet.DrawPrompt(transform, width, height);
            if (toilet) toilet.DrawFeedback(width, height);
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
}
