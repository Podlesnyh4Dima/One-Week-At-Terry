using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed class ParkAttractionEasterEgg : IDisposable
{
    private static readonly Color Amber = new(1f, .52f, .17f);
    private static readonly Color Cyan = new(.22f, .75f, 1f);
    private static readonly Color Paper = new(1f, .84f, .57f);
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Emission = Shader.PropertyToID("_EmissiveColor");
    private readonly GameObject root;
    private readonly Material material;
    private readonly Transform location;
    private readonly double started;
    private readonly float seconds;
    private readonly Action<float> animate;
    private readonly List<(Renderer renderer, bool hidden)> replaced = new();
    private AudioClip clip;

    internal static bool Supports(int channel) => channel is 1 or 3 or 4 or 5 or 6 or 7 or 9 or 10 or 12;

    internal ParkAttractionEasterEgg(int channel, Camera camera, Material material, double now)
    {
        this.material = material;
        started = now;
        location = camera.transform.parent;
        root = new GameObject("Пасхалка камеры " + channel.ToString("00"));
        root.transform.SetParent(location, false);
        (seconds, animate) = channel switch
        {
            1 => (2.6f, Entrance()),
            3 => (2.65f, Restaurant()),
            4 => (2.8f, Carousel()),
            5 => (2.5f, FoodCourt()),
            6 => (2.7f, Dodgems()),
            7 => (3.15f, Turtle()),
            9 => (2.8f, Ship()),
            10 => (2.65f, Coaster()),
            12 => (2.75f, DropTower()),
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
        animate(0);
    }

    internal bool Tick(double now)
    {
        float elapsed = (float)(now - started);
        if (elapsed >= seconds) return false;
        animate(elapsed);
        return true;
    }

    public void Dispose()
    {
        foreach (var (renderer, hidden) in replaced)
            if (renderer) renderer.forceRenderingOff = hidden;
        if (root)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }
        if (clip) Object.Destroy(clip);
    }

    private Action<float> Entrance()
    {
        Transform[] bulbs = Named("Лампа").OrderBy(t => t.localPosition.x)
            .Select(t => Part(root.transform, PrimitiveType.Sphere, t.localPosition - Vector3.forward * .09f,
                Vector3.one * .36f, Amber, 4f)).ToArray();
        Transform ticket = Group();
        for (int i = 0; i < 2; i++)
        {
            Transform half = Group(ticket);
            float side = i == 0 ? -1f : 1f;
            Part(half, PrimitiveType.Cube, new Vector3(side * .18f, 0, 0),
                new Vector3(.36f, .32f, .025f), Paper, .65f);
            Part(half, PrimitiveType.Cube, new Vector3(side * .16f, 0, -.014f),
                new Vector3(.13f, .16f, .005f), new Color(.32f, .12f, .065f));
        }
        Cue((.12f, 880, .05f, .12f), (1.76f, 150, .09f, .46f), (1.86f, 94, .08f, .34f));
        return t =>
        {
            for (int i = 0; i < bulbs.Length; i++)
                bulbs[i].gameObject.SetActive(t >= .12f * i && t < 2.15f);
            ticket.gameObject.SetActive(t >= .65f && t < 2.18f);
            float reach = Ease(.65f, 1.15f, t);
            float pull = Ease(1.63f, 2.18f, t);
            ticket.localPosition = new Vector3(5f + .46f * pull, 1.77f - .74f * pull,
                -1.6f - .42f * reach - .38f * pull);
            float fold = Ease(1.32f, 1.71f, t) * 62f;
            ticket.GetChild(0).localRotation = Quaternion.Euler(0, -fold, 0);
            ticket.GetChild(1).localRotation = Quaternion.Euler(0, fold, 0);
        };
    }

    private Action<float> Restaurant()
    {
        Transform cup = Group();
        Part(cup, PrimitiveType.Cylinder, new Vector3(0, .28f, 0), new Vector3(.53f, .29f, .53f),
            new Color(.77f, .15f, .12f), .38f);
        Part(cup, PrimitiveType.Cylinder, new Vector3(0, .58f, 0), new Vector3(.56f, .04f, .56f), Paper, .7f);
        Part(cup, PrimitiveType.Cylinder, new Vector3(.1f, .73f, 0), new Vector3(.06f, .15f, .06f), Paper, .35f);
        Cue((.47f, 218, .24f, .4f), (1.13f, 295, .2f, .32f), (1.91f, 165, .16f, .4f));
        return t =>
        {
            float offset = .72f * (Ease(.33f, .95f, t) - Ease(1.08f, 1.46f, t) + Ease(1.82f, 2.08f, t));
            cup.localPosition = new Vector3(-3f, 1.045f, -5.6f - offset);
        };
    }

    private Action<float> Carousel()
    {
        Transform seat = Group();
        Part(seat, PrimitiveType.Cube, new Vector3(0, 1.68f, 0), new Vector3(1.28f, .52f, .73f), Color.white, .4f);
        Part(seat, PrimitiveType.Sphere, new Vector3(.44f, 2.12f, 0), new Vector3(.54f, .8f, .61f), Color.white, .32f);
        Part(seat, PrimitiveType.Cylinder, new Vector3(0, 3.04f, 0), new Vector3(.11f, 1.51f, .11f), Paper, .2f);
        Cue((.49f, 659, .75f, .42f));
        return t =>
        {
            float angle = Mathf.Lerp(38f, 298f, Ease(.06f, 2.72f, t)) * Mathf.Deg2Rad;
            seat.localPosition = new Vector3(3.42f * Mathf.Cos(angle), .07f * Mathf.Sin(t * 5), 3.42f * Mathf.Sin(angle));
            seat.localRotation = Quaternion.Euler(0, -angle * Mathf.Rad2Deg + 90, 0);
        };
    }

    private Action<float> FoodCourt()
    {
        Transform bell = Part(root.transform, PrimitiveType.Sphere, new Vector3(5.43f, 1.97f, -1.94f),
            new Vector3(.38f, .19f, .38f), Amber, .8f);
        Transform bag = Group();
        Part(bag, PrimitiveType.Cube, new Vector3(0, .36f, 0), new Vector3(.66f, .72f, .34f), Paper, .55f);
        Part(bag, PrimitiveType.Cube, new Vector3(0, .73f, 0), new Vector3(.66f, .065f, .2f), Paper, .45f);
        Part(bag, PrimitiveType.Cube, new Vector3(0, .38f, -.172f), new Vector3(.29f, .23f, .01f),
            new Color(.58f, .15f, .075f));
        Cue((.28f, 1220, .32f, .45f), (.67f, 243, .38f, .34f));
        return t =>
        {
            bell.localPosition = new Vector3(5.43f, 1.97f + Mathf.Abs(Mathf.Sin(t * 45)) *
                .06f * (Ease(.23f, .29f, t) - Ease(.34f, .68f, t)), -1.94f);
            float slide = Ease(.37f, 1.29f, t);
            float drop = Ease(1.59f, 2.15f, t);
            bag.localPosition = new Vector3(4.35f - .3f * slide, 2f - .94f * drop, -1.68f - .61f * slide - .17f * drop);
            bag.localRotation = Quaternion.Euler(-14f * drop, 8f, 0);
            bag.gameObject.SetActive(t < 2.11f);
        };
    }

    private Action<float> Dodgems()
    {
        Transform car = Group();
        foreach (Transform original in location)
            if (Mathf.Abs(original.localPosition.x + 4.8f) < .05f &&
                original.name is "Резиновый бампер" or "Кузов" or "Спинка" or "Токосъёмник")
                Replace(original, car);
        Transform[] sparks = Glints(9, Cyan);
        Cue((.13f, 91, .53f, .4f), (.91f, 410, .4f, .63f), (1.82f, 100, .49f, .38f));
        return t =>
        {
            car.localPosition = Vector3.forward * (2.12f * (Ease(.1f, .7f, t) - Ease(1.71f, 2.5f, t)));
            for (int i = 0; i < sparks.Length; i++)
            {
                float travel = (t - .83f - .045f * i) / .77f;
                sparks[i].gameObject.SetActive(travel is >= 0f and < 1f);
                sparks[i].localPosition = new Vector3(Mathf.Lerp(-6.7f, 6.7f, travel),
                    .34f + .17f * Mathf.Abs(Mathf.Sin(t * 44f + i)), -2.12f + i % 3 * .26f);
            }
        };
    }

    private Action<float> Turtle()
    {
        var parts = new List<Transform>();
        foreach (Transform original in location)
            if (original.name is "Панцирь" or "Пластина панциря" or "Голова" or "Глаз" or "Лапа" or "Тёмный вход")
                parts.Add(Replace(original, root.transform));
        Vector3[] rest = parts.Select(p => p.localPosition).ToArray();
        Cue((.12f, 72, .9f, .3f), (1.27f, 53, .78f, .41f));
        return t =>
        {
            float inhale = .41f * Mathf.Sin(Mathf.PI * Ease(.08f, 2.98f, t));
            float crest = Mathf.Lerp(-5.3f, 5.2f, Ease(.74f, 2.74f, t));
            for (int i = 0; i < parts.Count; i++)
            {
                float distance = (rest[i].z - crest) / 1.55f;
                float ripple = parts[i].name == "Пластина панциря" ? .46f * Mathf.Exp(-distance * distance) : 0f;
                parts[i].localPosition = rest[i] + Vector3.up * (inhale + ripple);
            }
        };
    }

    private Action<float> Ship()
    {
        Transform[] ripples = Enumerable.Range(0, 13).Select(i =>
            Part(root.transform, PrimitiveType.Sphere, Vector3.zero,
                new Vector3(.85f + i % 3 * .5f, .017f, .08f), Cyan, 1.8f)).ToArray();
        Transform[] climb = Enumerable.Range(0, 4).Select(i =>
            Part(root.transform, PrimitiveType.Sphere, Vector3.zero,
                new Vector3(.33f, .065f, .14f), Cyan, 2.2f)).ToArray();
        Cue((.34f, 102, .65f, .57f), (.96f, 79, .71f, .47f), (1.62f, 134, .44f, .4f));
        return t =>
        {
            for (int i = 0; i < ripples.Length; i++)
            {
                float progress = (t - .27f - .064f * i) / 1.35f;
                ripples[i].gameObject.SetActive(progress is >= 0 and < 1);
                ripples[i].localPosition = new Vector3((i % 7 - 3) * 1.36f +
                    .29f * Mathf.Sin(t * 9f + i), .459f, Mathf.Lerp(-.77f, -2.32f, progress));
                ripples[i].localRotation = Quaternion.Euler(0, 22f * Mathf.Sin(t * 7f + i), 0);
            }
            float height = Mathf.Lerp(.49f, 1.77f, Ease(1.28f, 2.05f, t));
            for (int i = 0; i < climb.Length; i++)
            {
                climb[i].gameObject.SetActive(t >= 1.28f && t < 2.09f);
                float side = i < 2 ? -1 : 1;
                climb[i].localPosition = new Vector3(side * 1.75f, height - i % 2 * .12f,
                    -1.7f + (height - 3.55f) * .34f - .13f);
            }
        };
    }

    private Action<float> Coaster()
    {
        Vector3[] path = Named("Поперечина").Where(p => p.localPosition.z < .1f)
            .OrderBy(p => p.localPosition.x).Select(p => p.localPosition).ToArray();
        Transform[] sparks = Glints(8, Amber);
        Transform shadow = Group();
        Color dark = new(.005f, .008f, .013f);
        Part(shadow, PrimitiveType.Sphere, Vector3.zero, new Vector3(2.4f, .022f, .91f), dark);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * .68f;
            Part(shadow, PrimitiveType.Sphere, new Vector3(x, 0, .56f), new Vector3(.31f, .021f, .33f), dark);
            Part(shadow, PrimitiveType.Cube, new Vector3(x - .2f, 0, .79f), new Vector3(.12f, .02f, .57f), dark);
            Part(shadow, PrimitiveType.Cube, new Vector3(x + .2f, 0, .79f), new Vector3(.12f, .02f, .57f), dark);
        }
        Cue((.22f, 86, .32f, .38f), (.61f, 132, .33f, .52f), (.93f, 177, .46f, .63f),
            (1.27f, 105, .52f, .53f), (1.62f, 74, .36f, .34f));
        return t =>
        {
            float travel = Mathf.Pow(Ease(.35f, 2.12f, t), 1.5f);
            for (int i = 0; i < sparks.Length; i++)
            {
                float progress = travel - i * .016f;
                sparks[i].gameObject.SetActive(t >= .36f && t < 2.09f && progress > 0);
                sparks[i].localPosition = Along(path, progress) +
                    new Vector3(0, .16f + .19f * Mathf.Abs(Mathf.Sin(t * 44f + i)), (i % 2 - .5f) * .9f);
            }
            Vector3 point = Along(path, travel);
            shadow.localPosition = new Vector3(point.x + .7f, .022f, point.z - 1.12f);
            shadow.gameObject.SetActive(t >= .58f && t < 2.13f);
        };
    }

    private Action<float> DropTower()
    {
        Transform platform = Group();
        foreach (Transform original in location)
            if (original.name is "Каретка" or "Сиденье") Replace(original, platform);
        Transform[] lights = Enumerable.Range(0, 5).Select(i =>
        {
            float x = (i - 2) * .86f;
            return Part(root.transform, PrimitiveType.Sphere, new Vector3(x, .44f, -2.49f),
                Vector3.one * .23f, Amber, 3.3f);
        }).ToArray();
        Cue((.12f, 145, .48f, .39f), (.67f, 258, .12f, .31f), (1.43f, 64, .48f, .89f), (1.47f, 111, .36f, .57f));
        return t =>
        {
            platform.localPosition = Vector3.up * (.85f * (Ease(.12f, .72f, t) - Ease(2.28f, 2.74f, t)));
            foreach (Transform light in lights)
                light.gameObject.SetActive(t < 1.43f || t >= 1.75f);
        };
    }

    private IEnumerable<Transform> Named(string label) => location.Cast<Transform>().Where(child => child.name == label);

    private Transform Group(Transform parent = null)
    {
        var group = new GameObject("Детали пасхалки").transform;
        group.SetParent(parent ? parent : root.transform, false);
        return group;
    }

    private Transform Replace(Transform original, Transform parent)
    {
        var source = original.GetComponent<MeshRenderer>();
        var copy = new GameObject(original.name) { layer = ParkMascots.SurveillanceLayer };
        copy.transform.SetParent(parent, false);
        copy.transform.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
        copy.transform.localScale = original.localScale;
        copy.AddComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
        var renderer = copy.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = source.sharedMaterials;
        var block = new MaterialPropertyBlock();
        source.GetPropertyBlock(block);
        renderer.SetPropertyBlock(block);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        replaced.Add((source, source.forceRenderingOff));
        source.forceRenderingOff = true;
        return copy.transform;
    }

    private Transform Part(Transform parent, PrimitiveType primitive, Vector3 position, Vector3 size,
        Color color, float emission = 0f)
    {
        GameObject part = GameObject.CreatePrimitive(primitive);
        part.layer = ParkMascots.SurveillanceLayer;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        var tint = new MaterialPropertyBlock();
        tint.SetColor(BaseColor, color);
        tint.SetColor(Emission, color * emission);
        renderer.SetPropertyBlock(tint);
        return part.transform;
    }

    private Transform[] Glints(int count, Color color) => Enumerable.Range(0, count).Select(i =>
        Part(root.transform, PrimitiveType.Sphere, Vector3.zero,
            new Vector3(.13f + i % 3 * .06f, .075f, .17f), color, 5f)).ToArray();

    private static float Ease(float from, float to, float t) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

    private static Vector3 Along(Vector3[] path, float progress)
    {
        if (path.Length < 2) return path.Length == 1 ? path[0] : Vector3.zero;
        float segment = Mathf.Clamp01(progress) * (path.Length - 1);
        int index = Mathf.Min(Mathf.FloorToInt(segment), path.Length - 2);
        return Vector3.Lerp(path[index], path[index + 1], segment - index);
    }

    private void Cue(params (float start, float pitch, float duration, float noise)[] events)
    {
        const int rate = 22050;
        var samples = new float[Mathf.CeilToInt(events.Max(e => e.start + e.duration) * rate)];
        var random = new System.Random(19);
        foreach (var e in events)
        {
            int offset = Mathf.RoundToInt(e.start * rate);
            float grain = 0;
            for (int i = 0; i < e.duration * rate && offset + i < samples.Length; i++)
            {
                float time = (float)i / rate;
                float white = (float)(random.NextDouble() * 2 - 1);
                grain = .75f * grain + .25f * white;
                float tone = Mathf.Sin(2 * Mathf.PI * e.pitch * time);
                float envelope = Mathf.Min(1f, time * 150f) * Mathf.Pow(1f - time / e.duration, 2f);
                samples[offset + i] += .35f * envelope * ((1f - e.noise) * tone + e.noise * (white + grain));
            }
        }
        clip = AudioClip.Create(root.name, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        var source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.volume = .65f;
        source.Play();
    }
}
