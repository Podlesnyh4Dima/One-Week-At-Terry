using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

internal sealed class ParkScareView
{
    private readonly Transform stage;
    private readonly Transform pivot;
    private readonly ParkMascot kind;
    private readonly double started;
    private readonly ParkMascotFace face;
    private const float Duration = 1.35f;
    internal bool Active => Time.unscaledTimeAsDouble - started < Duration;

    internal ParkScareView(Camera view, Transform actor, ParkMascot kind)
    {
        this.kind = kind;
        started = Time.unscaledTimeAsDouble;

        // Render in the existing view. Compress depth to keep beaks and snouts
        // clear of the near plane while matching the framing of both cameras.
        stage = new GameObject("Скример " + kind).transform;
        stage.SetParent(view.transform, false);
        float size = .22f * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
        stage.localScale = new Vector3(size, size, .048f);
        pivot = new GameObject("Поворот головы").transform;
        pivot.SetParent(stage, false);
        face = new ParkMascotFace(pivot, actor, kind);
        foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
        {
            renderer.gameObject.layer = 0;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        var lamp = new GameObject("Свет скримера");
        lamp.transform.SetParent(stage, false);
        lamp.transform.localPosition = new Vector3(-.72f, .65f, -2.45f);
        var light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        lamp.AddComponent<HDAdditionalLightData>();
        light.lightUnit = LightUnit.Candela;
        light.intensity = view.GetComponent<ParkMainMenu>() ? .9f : 5f;
        light.range = .48f;
        light.color = new Color(1, .83f, .71f);
        Animate();
    }

    internal void Animate()
    {
        float t = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - started) / Duration);
        float seconds = t * Duration;
        // A short dip, a 140 ms leap, then recoil from the impact.
        float dip = Mathf.SmoothStep(0, 1, seconds / .065f);
        float leap = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.065f, .205f, seconds));
        float recoil = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.205f, .33f, seconds));
        float remaining = 1 - leap;
        float arc = 4 * leap * remaining;
        float impactTime = Mathf.Max(0, seconds - .205f);
        float shake = Mathf.Exp(-8 * impactTime) * Mathf.Sin(impactTime * 74);
        float rattle = Mathf.Sin(53 * t) * Mathf.Sin(17 * t);
        float depth = Mathf.Lerp(.415f + .035f * dip, .132f, leap) + .038f * recoil;
        depth -= .022f * recoil * Mathf.Sin(impactTime * 17) * Mathf.Exp(-2 * impactTime);
        float x = 0, y = 0, roll = 0, yaw = 0;
        switch (kind)
        {
            case ParkMascot.Terry: y = -.83f; break;
            case ParkMascot.Umi: y = -1.76f; x = .35f; break;
            case ParkMascot.Kesha: x = 1.94f; y = -.52f; roll = 19; break;
            case ParkMascot.Falcon: y = 1.45f; x = -1.65f; roll = -24; break;
            case ParkMascot.Wolf: x = -1.86f; y = -.91f; yaw = -18; break;
            case ParkMascot.Elephant: y = -.55f; break;
        }
        float snap = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.105f, .195f, seconds));
        face.SetOpening(snap, recoil, rattle);
        float lift = kind == ParkMascot.Falcon ? -.25f : kind == ParkMascot.Umi ? .93f : .57f;
        x = x * remaining + .05f * shake;
        y = (y - .26f * dip) * remaining + lift * arc + .10f * leap + .085f * shake;
        stage.localPosition = Vector3.forward * depth;
        pivot.localPosition = new Vector3(x, y, 0);
        pivot.localRotation = Quaternion.Euler(-9 * arc + 4 * shake, yaw * remaining, roll * remaining + 3 * rattle);
    }

    internal void Dispose()
    {
        if (!stage) return;
        stage.gameObject.SetActive(false);
        Object.Destroy(stage.gameObject);
    }
}

internal sealed class ParkMascotFace
{
    private readonly ParkMascot kind;
    private readonly Transform mouth;
    private readonly Vector3 closedMouth;
    private readonly Transform jaw;
    private readonly Vector3 closedJaw;
    private readonly Transform mechanism;
    private readonly Transform beakHinge;

    internal ParkMascotFace(Transform pivot, Transform actor, ParkMascot kind)
    {
        this.kind = kind;
        Transform face = actor.Find(kind == ParkMascot.Terry ? "Морда" : "Голова");
        actor.SetParent(pivot, false);
        actor.localRotation = Quaternion.Euler(0, 180, 0);
        float scale = 1f / face.localScale.y;
        actor.localScale = Vector3.one * scale;
        actor.localPosition = -(actor.localRotation * (face.localPosition * scale));
        // Windy31 uses a single card and follows only the camera motion.
        mouth = actor.Find("Пасть");
        if (mouth)
        {
            closedMouth = mouth.localPosition;
            jaw = actor.Find("Челюсть");
            closedJaw = jaw.localPosition;
            mechanism = ParkMascots.CreateJawMechanism(mouth);
        }
        Transform lowerBeak = actor.Find("Подклювье");
        if (lowerBeak)
        {
            beakHinge = new GameObject("Шарнир клюва").transform;
            beakHinge.SetParent(actor, false);
            Vector3 offset = lowerBeak.localRotation * Vector3.up * (lowerBeak.localScale.y * .5f);
            beakHinge.localPosition = lowerBeak.localPosition - offset;
            lowerBeak.SetParent(beakHinge, false);
            lowerBeak.localPosition = offset;
        }
    }

    internal void SetOpening(float snap, float recoil = 0, float rattle = 0)
    {
        if (beakHinge)
        {
            float angle = kind == ParkMascot.Kesha ? 47f : 38f;
            beakHinge.localRotation = Quaternion.Euler(snap * (angle - 9 * recoil + 3 * rattle), 0, 0);
        }
        if (mouth)
        {
            float travel = kind switch
            {
                ParkMascot.Wolf => .52f,
                ParkMascot.Elephant => .49f,
                ParkMascot.Umi => .65f,
                _ => .58f
            };
            float width = mouth.localScale.x;
            float opening = snap * width * (travel + .05f * rattle - .09f * recoil);
            mouth.localScale = new Vector3(width, width * .064f + opening, mouth.localScale.z);
            mouth.localPosition = closedMouth + Vector3.down * (opening * .5f);
            jaw.localPosition = closedJaw + Vector3.down * opening;
            mechanism.gameObject.SetActive(snap > .18f);
            mechanism.localPosition = mouth.localPosition + Vector3.forward * (width * .11f);
            mechanism.localScale = new Vector3(width, opening, width);
        }
    }
}
