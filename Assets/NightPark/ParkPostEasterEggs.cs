using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

internal sealed partial class ParkPostEasterEggs
{
    private enum Event { None, Train, Doorway, Button, Orders, Passenger, Fence, Roof, Garland, Ship }

    private readonly ParkRunController player;
    private readonly System.Random random = new();
    private bool trainSeen, doorwaySeen, buttonSeen;
    private bool tabletWasOpen;
    private double started, nextTrainCheck, nextButtonCheck;
    private int activePost;
    private Event active;
    private GameObject scene;
    private Transform moving;
    private Light trainLight;
    private AudioClip cue;
    private readonly HashSet<Event> ambientSeen = new();
    private int waitingPost = -1;
    private double nextAmbientCheck;
    private Action<float> ambientAnimation;
    private Action ambientCleanup;
    private float ambientDuration;

    internal ParkPostEasterEggs(ParkRunController player) => this.player = player;

    internal void Tick(double now, bool safe, bool tabletOpen, bool allowRandom)
    {
        bool tabletClosed = tabletWasOpen && !tabletOpen;
        tabletWasOpen = tabletOpen;
        bool available = safe && allowRandom;
        int post = player.CurrentPost;
        string location = player.PostName(post);
        if (!available || location != "Машинки") nextButtonCheck = 0d;
        else if (nextButtonCheck == 0d) nextButtonCheck = now + 4d;
        if (!available || waitingPost != post)
        {
            waitingPost = available ? post : -1;
            nextAmbientCheck = now + 5d;
        }
        if (active != Event.None)
        {
            if (!safe || activePost != post) Clear();
            else Animate((float)(now - started));
        }
        if (!available || active != Event.None) return;

        switch (location)
        {
            case "Ресторан" when !trainSeen && now >= nextTrainCheck:
                nextTrainCheck = now + 20;
                if (random.NextDouble() < .18)
                {
                    Begin(Event.Train, post, now);
                    trainSeen = true;
                }
                break;
            case "Цирковой шатёр" when tabletClosed && !doorwaySeen && random.NextDouble() < .15:
                Begin(Event.Doorway, post, now);
                doorwaySeen = true;
                break;
            case "Машинки" when !buttonSeen && now >= nextButtonCheck:
                nextButtonCheck = now + 20d;
                if (random.NextDouble() < .16) buttonSeen = TryStartButton(post, now);
                break;
            default:
                TryAmbient(location, post, now);
                break;
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void PreviewCurrentPost(double now)
    {
        int post = player.CurrentPost;
        string location = player.PostName(post);
        Event kind = location switch
        {
            "Ресторан" => Event.Train,
            "Цирковой шатёр" => Event.Doorway,
            "Машинки" => Event.Button,
            _ => AmbientAt(location)
        };
        if (kind == Event.None) return;

        Clear();
        if (kind == Event.Button) TryStartButton(post, now);
        else if (kind is Event.Train or Event.Doorway) Begin(kind, post, now);
        else TryStartAmbient(kind, post, now);
    }
#endif

    private bool TryStartButton(int post, double now)
    {
        Transform cover = player.PostCover(post);
        if (!cover || !cover.parent) return false;
        Begin(Event.Button, post, now);
        scene.transform.SetParent(cover.parent, false);
        moving = Part(scene.transform, PrimitiveType.Cube, new Vector3(-1.33f, .92f, .65f),
            new Vector3(.1f, .055f, .1f), new Color(.8f, .76f, .60f), new Color(1f, .43f, .12f));
        PlayCue(1f, scene.transform, new Vector3(-1.33f, .96f, .65f));
        return true;
    }

    private void Begin(Event kind, int post, double now)
    {
        active = kind;
        activePost = post;
        started = now;
        scene = new GameObject(kind switch
        {
            Event.Train => "Поезд без вагонов",
            Event.Doorway => "Кто-то у выхода",
            Event.Button => "Лишняя кнопка",
            Event.Orders => "Заказ на двоих",
            Event.Passenger => "Пассажир карусели",
            Event.Fence => "Вдоль забора",
            Event.Roof => "Над головой",
            Event.Garland => "Лишний свет",
            _ => "Корабль накренился"
        });
        scene.transform.SetParent(player.PostSeat(post).parent, false);
        if (kind == Event.Train) BuildTrain();
        else if (kind == Event.Doorway) BuildDoorway();
    }

    private void BuildTrain()
    {
        var headlight = new GameObject("Фара").transform;
        headlight.SetParent(scene.transform, false);
        moving = headlight;
        moving.localPosition = new Vector3(7f, 1.15f, -8f);
        moving.localRotation = Quaternion.LookRotation(new Vector3(-1f, -.06f, -.43f));
        trainLight = AddSpot(moving, 18f, 32f, new Color(1f, .82f, .55f), 0);
        PlayCue(3.35f, moving, Vector3.zero);
    }

    private void BuildDoorway()
    {
        var silhouette = new GameObject("Силуэт").transform;
        silhouette.SetParent(scene.transform, false);
        moving = silhouette;
        moving.localPosition = new Vector3(-2.2f, 0, -6.48f);
        Color black = new(.004f, .006f, .008f);
        Part(silhouette, PrimitiveType.Capsule, new Vector3(0, 1.64f, 0), new Vector3(.72f, .7f, .18f), black);
        Part(silhouette, PrimitiveType.Sphere, new Vector3(0, 2.64f, 0), new Vector3(.47f, .54f, .2f), black);
        Part(silhouette, PrimitiveType.Capsule, new Vector3(-.2f, .65f, 0), new Vector3(.26f, .65f, .16f), black);
        Part(silhouette, PrimitiveType.Capsule, new Vector3(.24f, .69f, 0), new Vector3(.26f, .68f, .16f), black);
        var lamp = new GameObject("Свет у выхода").transform;
        lamp.SetParent(scene.transform, false);
        lamp.localPosition = new Vector3(0, 3.2f, -6.53f);
        lamp.localRotation = Quaternion.Euler(66f, 180f, 0);
        AddSpot(lamp, 6f, 78f, new Color(1f, .72f, .46f), 110f);
        PlayCue(1.7f, scene.transform, new Vector3(.1f, .6f, -6.8f));
    }

    private void Animate(float elapsed)
    {
        switch (active)
        {
            case Event.Train when elapsed < 3.35f:
                float travel = Mathf.InverseLerp(0, 3.35f, elapsed);
                moving.localPosition = new Vector3(Mathf.Lerp(7f, -27f, travel), 1.15f, -8f);
                trainLight.intensity = 3700f * Mathf.Sin(Mathf.PI * travel) * Mathf.SmoothStep(0, 1, (travel - .19f) * 4f);
                break;
            case Event.Doorway when elapsed < 1.7f:
                float cross = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, 1.24f, elapsed));
                moving.localPosition = new Vector3(Mathf.Lerp(-2.2f, 2.1f, cross),
                    .055f * Mathf.Sin(cross * 11f), -6.48f);
                break;
            case Event.Button when elapsed < 1.8f:
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, .22f, elapsed));
                float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.48f, 1.8f, elapsed));
                moving.localPosition = new Vector3(-1.33f, Mathf.Lerp(.92f, .973f, rise * (1f - fall)), .65f);
                break;
            case var _ when ambientAnimation != null && elapsed < ambientDuration:
                ambientAnimation(elapsed);
                break;
            default:
                Clear();
                break;
        }
    }

    internal void Clear()
    {
        ambientCleanup?.Invoke();
        ambientCleanup = null;
        ambientAnimation = null;
        if (scene)
        {
            scene.SetActive(false);
            Object.Destroy(scene);
        }
        if (cue) Object.Destroy(cue);
        scene = null;
        cue = null;
        active = Event.None;
    }

    private static Light AddSpot(Transform mount, float range, float angle, Color color, float intensity)
    {
        var light = mount.gameObject.AddComponent<Light>();
        mount.gameObject.AddComponent<HDAdditionalLightData>();
        light.type = LightType.Spot;
        light.lightUnit = LightUnit.Candela;
        light.range = range;
        light.spotAngle = angle;
        light.color = color;
        light.intensity = intensity;
        return light;
    }

    private Transform Part(Transform parent, PrimitiveType shape, Vector3 position, Vector3 size, Color tint,
        Color emission = default)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = player.MascotMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", tint);
        properties.SetColor("_EmissiveColor", emission);
        renderer.SetPropertyBlock(properties);
        return part.transform;
    }

    private AudioSource PlayCue(float duration, Transform parent, Vector3 position)
    {
        const int rate = 22050;
        var samples = new float[Mathf.RoundToInt(duration * rate)];
        var noise = new System.Random(14);
        float low = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            float white = (float)noise.NextDouble() * 2f - 1f;
            low = .87f * low + .13f * white;
            samples[i] = active switch
            {
                Event.Train => TrainSound(t, duration, white, low),
                Event.Doorway => .34f * low * (Pulse(t - .2f, 15f) + .75f * Pulse(t - .73f, 14f)),
                Event.Orders => .36f * Mathf.Sin(2 * Mathf.PI * 1120f * t) * Pulse(t - .12f, 11f)
                    + .45f * low * (Pulse(t - .65f, 10f) + Pulse(t - 1.9f, 14f)),
                Event.Passenger => .28f * Mathf.Sin(2 * Mathf.PI * 523f * t) * Pulse(t - .1f, 5f)
                    + .55f * low * Pulse(t - 1.75f, 13f),
                Event.Fence => (.23f * white + .38f * Mathf.Sin(2 * Mathf.PI * 265f * t))
                    * Pulse(Mathf.Repeat(t, .11f), 55f) * Mathf.Sin(Mathf.PI * t / duration),
                Event.Roof => (.63f * low + .18f * Mathf.Sin(2 * Mathf.PI * 82f * t))
                    * (Pulse(t - .12f, 22f) + Pulse(t - .59f, 20f) + Pulse(t - 1.13f, 16f)),
                Event.Garland => .36f * (white - low) * Pulse(t - .05f, 14f),
                Event.Ship => (.24f * Mathf.Sin(2 * Mathf.PI * (112f * t - 8f * t * t)) + .62f * low)
                    * Mathf.Sin(Mathf.PI * t / duration) * (.5f + .5f * Mathf.Sin(t * 27f)),
                _ => (.34f * white + .16f * Mathf.Sin(2 * Mathf.PI * 680f * t)) * Pulse(t - .05f, 85f)
            };
        }
        cue = AudioClip.Create(scene.name, samples.Length, 1, rate, false);
        cue.SetData(samples, 0);
        var speaker = new GameObject("Источник звука");
        speaker.transform.SetParent(parent, false);
        speaker.transform.localPosition = position;
        var source = speaker.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 32f;
        source.volume = .65f;
        source.clip = cue;
        source.Play();
        return source;
    }

    private static float TrainSound(float t, float duration, float white, float low)
    {
        float clack = Pulse(Mathf.Repeat(t, .27f), 34f) + .66f * Pulse(Mathf.Repeat(t - .057f, .27f), 47f);
        float rumble = .46f * low + .11f * Mathf.Sin(2f * Mathf.PI * (67f * t - 3.9f * t * t));
        return (rumble + (.23f * white + .41f * low) * clack) * Mathf.Sin(Mathf.PI * t / duration);
    }

    private static float Pulse(float time, float decay) =>
        time < 0f ? 0f : Mathf.Min(1f, time * 500f) * Mathf.Exp(-time * decay);
}
