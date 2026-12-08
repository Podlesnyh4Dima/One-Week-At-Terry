using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed partial class ParkPostEasterEggs
{
    private static readonly Color Warm = new(1f, .67f, .39f);
    private static readonly Color Dark = new(.004f, .006f, .009f);

    private static Event AmbientAt(string location) => location switch
    {
        "Фудкорт" => Event.Orders,
        "Черепашье логово" => Event.Passenger,
        "Мусорка" => Event.Fence,
        "Станция для паровоза" => Event.Roof,
        "Колесо обозрения" => Event.Garland,
        "Свободное падение" => Event.Ship,
        _ => Event.None
    };

    private void TryAmbient(string location, int post, double now)
    {
        Event kind = AmbientAt(location);
        if (kind == Event.None || now < nextAmbientCheck || ambientSeen.Contains(kind)) return;
        nextAmbientCheck = now + 24d;
        if (random.NextDouble() < .16 && TryStartAmbient(kind, post, now)) ambientSeen.Add(kind);
    }

    private bool TryStartAmbient(Event kind, int post, double now)
    {
        Begin(kind, post, now);
        (ambientDuration, ambientAnimation) = kind switch
        {
            Event.Orders => (3.4f, BuildOrders(post)),
            Event.Passenger => (3.5f, BuildPassenger()),
            Event.Fence => (4f, BuildFence()),
            Event.Roof => (3.2f, BuildRoof()),
            Event.Garland => (3.2f, BuildGarland()),
            _ => (3.6f, BuildShip())
        };
        if (ambientAnimation == null)
        {
            Clear();
            return false;
        }
        ambientAnimation(0f);
        return true;
    }

    private Action<float> BuildOrders(int post)
    {
        Transform cover = player.PostCover(post);
        if (!cover || !cover.parent) return null;
        scene.transform.SetParent(cover.parent, false);
        var first = Cup("Ближний стакан");
        var second = Cup("Дальний стакан");
        Transform chime = Group("Звонок под навесом", scene.transform);
        chime.localPosition = new Vector3(.9f, 1.15f, -.65f);
        var lamp = Group("Тёплый свет над столиком", scene.transform);
        lamp.localPosition = new Vector3(.93f, 1.62f, .28f);
        lamp.localRotation = Quaternion.Euler(72f, 0f, 0f);
        Light light = AddSpot(lamp, 1.8f, 85f, Warm, 0f);
        PlayCue(2.8f, chime, Vector3.zero);

        return t =>
        {
            light.intensity = 4f * SceneEase(.30f, .7f, t) * (1f - SceneEase(2.95f, 3.4f, t));
            float slide = SceneEase(.39f, 1.05f, t);
            float follow = SceneEase(.58f, 1.3f, t);
            float returnSlide = SceneEase(1.95f, 2.72f, t);
            first.gameObject.SetActive(t > .36f);
            second.gameObject.SetActive(t > .53f && t < 2.72f);
            first.localPosition = new Vector3(Mathf.Lerp(.51f, .78f, slide), .95f, .54f);
            second.localPosition = new Vector3(Mathf.Lerp(.56f, 1.13f, follow - returnSlide), .95f, .72f);
        };
    }

    private Transform Cup(string label)
    {
        Transform cup = Group(label, scene.transform);
        Color paper = new(.8f, .73f, .52f);
        Part(cup, PrimitiveType.Cylinder, new Vector3(0, .13f, 0), new Vector3(.18f, .13f, .18f), paper, paper * .17f);
        Part(cup, PrimitiveType.Cylinder, new Vector3(0, .26f, 0), new Vector3(.195f, .018f, .195f), paper, paper * .22f);
        Part(cup, PrimitiveType.Cylinder, new Vector3(0, .28f, 0), new Vector3(.14f, .007f, .14f), Dark);
        return cup;
    }

    private Action<float> BuildPassenger()
    {
        Transform carousel = FindAttraction("Карусель");
        if (!carousel) return null;
        scene.transform.SetParent(carousel, false);
        var lamp = Group("Одинокая лампочка", scene.transform);
        lamp.localPosition = new Vector3(0, 4.55f, 4.68f);
        lamp.localRotation = Quaternion.Euler(90f, 0, 0);
        Part(lamp, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .23f, Warm, Warm * 3f);
        var spot = AddSpot(lamp, 6f, 68f, Warm, 170f);
        Transform figure = Group("Тень пассажира", scene.transform);
        Part(figure, PrimitiveType.Capsule, new Vector3(0, .99f, 0), new Vector3(.60f, .56f, .19f), Dark);
        Part(figure, PrimitiveType.Sphere, new Vector3(0, 1.8f, 0), new Vector3(.39f, .52f, .19f), Dark);
        foreach (float x in new[] { -.15f, .15f })
            Part(figure, PrimitiveType.Capsule, new Vector3(x, .37f, .02f), new Vector3(.22f, .36f, .15f), Dark);
        PlayCue(2.95f, scene.transform, new Vector3(0, 1.6f, 4.7f));
        return t =>
        {
            lamp.gameObject.SetActive(t > .08f && t < 3.12f);
            spot.intensity = 170f * SceneEase(.08f, .33f, t);
            figure.gameObject.SetActive(t > .36f && t < 2.94f);
            float step = SceneEase(1.35f, 2.86f, t);
            figure.localPosition = new Vector3(-.2f - 2.65f * step, Mathf.Lerp(1.55f, .68f, step), 4.68f - .98f * step);
            figure.localRotation = Quaternion.Euler(0, 15f + 36f * step, 6f * step * Mathf.Sin(t * 18f));
        };
    }

    private Action<float> BuildFence()
    {
        ParkPerimeter perimeter = Object.FindFirstObjectByType<ParkPerimeter>();
        if (!perimeter || !perimeter.YardFenceBay) return null;
        Transform bay = perimeter.YardFenceBay;
        Transform frame = bay.parent;
        Vector3 rest = bay.localPosition;
        Quaternion rotation = bay.localRotation;
        Vector3 pivot = new(45f, .25f, 10.3f);
        scene.transform.SetParent(frame, false);
        var lamp = Group("Качающаяся лампочка", scene.transform);
        lamp.localPosition = new Vector3(44.83f, 2.31f, 11.4f);
        Part(lamp, PrimitiveType.Cube, new Vector3(0, -.18f, 0), new Vector3(.034f, .40f, .034f), Dark);
        Part(lamp, PrimitiveType.Sphere, new Vector3(0, -.43f, 0), new Vector3(.19f, .26f, .19f), Warm, Warm * 2.1f);
        var spill = Group("Свет на ограде", lamp);
        spill.localRotation = Quaternion.Euler(61f, 26f, 0f);
        AddSpot(spill, 4.3f, 74f, Warm, 125f);
        var speaker = PlayCue(1.62f, scene.transform, new Vector3(44.9f, 1.55f, 22f)).transform;
        ambientCleanup = () => { if (bay) bay.SetLocalPositionAndRotation(rest, rotation); };
        return t =>
        {
            speaker.localPosition = new Vector3(44.9f, 1.55f, Mathf.Lerp(22f, 11.4f, SceneEase(.04f, 1.45f, t)));
            float elapsed = Mathf.Max(0, t - 1.12f);
            float angle = 10f * Mathf.Sin(elapsed * 10f) * Mathf.Exp(-elapsed * 1.15f);
            Quaternion tilt = Quaternion.Euler(0f, angle, 0f);
            bay.SetLocalPositionAndRotation(rest + pivot - tilt * pivot, rotation * tilt);
            lamp.localRotation = Quaternion.Euler(0f, 0f, angle * 2.9f);
        };
    }

    private Action<float> BuildRoof()
    {
        var puffs = new Transform[18];
        Color dust = new(.61f, .61f, .54f);
        for (int i = 0; i < puffs.Length; i++)
            puffs[i] = Part(scene.transform, PrimitiveType.Sphere, Vector3.zero,
                Vector3.one * (.052f + .022f * (i % 3)), dust, dust * .57f);
        Transform speaker = PlayCue(2.15f, scene.transform, new Vector3(-4.1f, 3.8f, -.7f)).transform;
        return t =>
        {
            speaker.localPosition = new Vector3(t < .4f ? -4.1f : t < .92f ? -1.65f : 1f, 3.8f, -.7f);
            for (int i = 0; i < puffs.Length; i++)
            {
                float age = t - 1.25f - (i % 6) * .075f;
                puffs[i].gameObject.SetActive(age >= 0f && age < 1.48f);
                float drift = (i % 7 - 3) * .145f;
                puffs[i].localPosition = new Vector3(.58f + drift + .18f * age * Mathf.Sin(i * 2.3f),
                    3.42f - age * (1.55f + i % 4 * .16f), .04f + .17f * (i % 4) + age * .44f);
            }
        };
    }

    private Action<float> BuildGarland()
    {
        Transform tent = FindAttraction("Цирковой шатёр");
        if (!tent) return null;
        var bulbs = new Transform[7];
        for (int i = 0; i < bulbs.Length; i++)
        {
            float fraction = (i + 1) / 8f;
            Vector3 socket = new(0f, 4.93f - 3.2f * fraction * (1f - fraction), 19f + 8f * fraction);
            bulbs[i] = Part(scene.transform, PrimitiveType.Sphere, scene.transform.InverseTransformPoint(socket),
                new Vector3(.19f, .23f, .19f), Warm, Warm * 4.6f);
        }
        var glow = Group("Пятно на шатре", scene.transform);
        glow.position = tent.TransformPoint(new Vector3(1.9f, 3.9f, 9.9f));
        var spot = AddSpot(glow, 6f, 26f, Warm, 0f);
        Vector3 upper = tent.TransformPoint(new Vector3(1.25f, 3.27f, 6.46f));
        Vector3 lower = tent.TransformPoint(new Vector3(1.25f, .65f, 6.46f));
        PlayCue(.8f, scene.transform, scene.transform.InverseTransformPoint(new Vector3(0, 4.1f, 23f)));
        return t =>
        {
            for (int i = 0; i < bulbs.Length; i++)
                bulbs[i].gameObject.SetActive(t >= i * .12f && t < i * .12f + .24f);
            glow.LookAt(Vector3.Lerp(upper, lower, SceneEase(1.2f, 2.57f, t)));
            spot.intensity = 430f * SceneEase(.66f, .98f, t) * (1f - SceneEase(2.41f, 2.92f, t));
        };
    }

    private Action<float> BuildShip()
    {
        Transform ship = FindAttraction("Пиратский корабль");
        if (!ship) return null;
        scene.transform.SetParent(ship, false);
        Transform hull = Group("Подвижный корпус", scene.transform);
        var originals = new List<(MeshRenderer renderer, bool hidden)>();
        var benches = new List<(Transform part, Vector3 rest)>();
        foreach (Transform original in ship)
        {
            if (original.name is not ("Корпус корабля" or "Палуба" or "Нос" or "Корма" or "Скамья" or "Парус" or "Подвес корабля"))
                continue;
            var source = original.GetComponent<MeshRenderer>();
            var filter = original.GetComponent<MeshFilter>();
            if (!source || !filter) continue;
            Transform copy = Group(original.name, hull);
            copy.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
            copy.localScale = original.localScale;
            copy.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = copy.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = source.shadowCastingMode;
            originals.Add((source, source.forceRenderingOff));
            source.forceRenderingOff = true;
            if (original.name == "Скамья") benches.Add((copy, copy.localPosition));
        }
        if (originals.Count == 0) return null;
        benches.Sort((a, b) => a.rest.x.CompareTo(b.rest.x));
        ambientCleanup = () =>
        {
            foreach (var (renderer, hidden) in originals)
                if (renderer) renderer.forceRenderingOff = hidden;
        };
        Transform lamp = Group("Блик по борту", scene.transform);
        lamp.localPosition = new Vector3(1f, 4.6f, 4.6f);
        lamp.LookAt(ship.TransformPoint(new Vector3(0, 1.8f, 0)));
        Light light = AddSpot(lamp, 10f, 74f, Warm, 0f);
        PlayCue(3.2f, scene.transform, new Vector3(0, 1.8f, 0));
        return t =>
        {
            float lean = SceneEase(.36f, 1.3f, t) - SceneEase(2.32f, 3.5f, t);
            light.intensity = lean * 240f;
            const float pivotHeight = 6.93f;
            Quaternion angle = Quaternion.Euler(0, 0, -6.5f * lean);
            hull.SetLocalPositionAndRotation(Vector3.up * pivotHeight - angle * (Vector3.up * pivotHeight), angle);
            for (int i = 0; i < benches.Count; i++)
            {
                float age = t - 1.17f - i * .22f;
                var (part, rest) = benches[i];
                part.localPosition = rest - Vector3.up * (.25f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .42f)));
            }
        };
    }

    private Transform FindAttraction(string label)
    {
        for (int i = 0; i < player.CameraCount; i++)
            if (player.PostName(i) == label) return player.PostSeat(i).parent;
        return null;
    }

    private static Transform Group(string label, Transform parent)
    {
        var group = new GameObject(label).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static float SceneEase(float from, float to, float t) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
}
