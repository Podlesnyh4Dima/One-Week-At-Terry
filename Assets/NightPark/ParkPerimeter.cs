using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public sealed class ParkPerimeter : MonoBehaviour
{
    [SerializeField] private Material iron, amber, blue;
    private readonly List<CombineInstance> pieces = new();
    private readonly List<Mesh> generated = new();
    private Mesh cube, sphere;
    internal Transform YardFenceBay { get; private set; }

    private void Awake()
    {
        bulbTint = new MaterialPropertyBlock();
        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");

        // Follow the edge of the grass. The south opening lines up with the ticket gates.
        Vector3[] perimeter = {
            new(-3, 0, -44), new(-45, 0, -44), new(-45, 0, 44),
            new(45, 0, 44), new(45, 0, -44), new(3, 0, -44)
        };
        for (int i = 1; i < perimeter.Length; i++)
            Fence(perimeter[i - 1], perimeter[i]);

        // Span each public promenade in three places, with the supports outside the paving.
        foreach (float z in new[] { -23f, 0f, 23f })
            foreach (float x in new[] { -25f, 0f, 25f })
                Garland(new Vector3(x, 0, z), Vector3.forward);
        foreach (float x in new[] { -12.5f, 12.5f })
            foreach (float z in new[] { -34f, -11f, 12f, 34f })
                Garland(new Vector3(x, 0, z), Vector3.right);
    }

    private void Fence(Vector3 start, Vector3 end)
    {
        Vector3 direction = (end - start).normalized;
        Quaternion rotation = Quaternion.LookRotation(direction);
        int bays = Mathf.CeilToInt(Vector3.Distance(start, end) / 3f);
        float length = Vector3.Distance(start, end) / bays;
        for (int i = 0; i < bays; i++)
        {
            Vector3 foot = start + direction * (length * i);
            bool yardBay = start.x == 45f && foot.z >= 11f && foot.z < 14f;
            if (yardBay && pieces.Count > 0) Build("Ограда перед хоздвором", iron);
            Add(cube, foot + Vector3.up * 1.15f, rotation, new Vector3(.13f, 2.3f, .13f));
            Vector3 middle = foot + direction * (length / 2);
            foreach (float height in new[] { .27f, 1.85f })
                Add(cube, middle + Vector3.up * height, rotation, new Vector3(.08f, .09f, length));
            for (int bar = 1; bar <= 10; bar++)
                Add(cube, foot + direction * (length * bar / 11) + Vector3.up * 1.08f,
                    rotation, new Vector3(.045f, 2.05f, .045f));
            if (yardBay) YardFenceBay = Build("Подвижная секция у хоздвора", iron).transform;
        }
        Add(cube, end + Vector3.up * 1.15f, rotation, new Vector3(.13f, 2.3f, .13f));
        GameObject section = Build("Секция ограды", iron);
        var barrier = new GameObject("Граница парка").AddComponent<BoxCollider>();
        barrier.transform.SetParent(section.transform, false);
        barrier.transform.localPosition = (start + end) / 2 + Vector3.up * 1.1f;
        barrier.transform.localRotation = rotation;
        barrier.size = new Vector3(.14f, 2.2f, length * bays);
    }

    private static readonly int Emission = Shader.PropertyToID("_EmissiveColor");
    private readonly List<(MeshRenderer bulbs, Color glow, float phase)> bulbGroups = new();
    private readonly List<Light> garlandLights = new();
    private MaterialPropertyBlock bulbTint;
    private float garlandPower = 1f;

    public void SetGarlandPower(float power)
    {
        garlandPower = Mathf.Clamp01(power);
        foreach (Light lamp in garlandLights)
        {
            lamp.intensity = 115f * garlandPower;
            lamp.enabled = garlandPower > 0;
        }
    }

    private void Update()
    {
        float time = Time.time * 2.4f;
        foreach (var group in bulbGroups)
        {
            float noise = Mathf.PerlinNoise(group.phase, time + group.phase);
            float brightness = Mathf.Lerp(.58f, 1f, Mathf.SmoothStep(0f, 1f, noise));
            bulbTint.SetColor(Emission, group.glow * (brightness * garlandPower));
            group.bulbs.SetPropertyBlock(bulbTint);
        }
    }

    private void Garland(Vector3 centre, Vector3 across)
    {
        Vector3 left = centre - across * 4f, right = centre + across * 4f;
        foreach (Vector3 foot in new[] { left, right })
            Add(cube, foot + Vector3.up * 2.5f, Quaternion.identity, new Vector3(.11f, 5f, .11f));
        Vector3 Socket(float t) => Vector3.Lerp(left, right, t) + Vector3.up * (5f - 3.2f * t * (1f - t));
        for (int i = 1; i <= 12; i++)
        {
            Vector3 a = Socket((i - 1) / 12f), b = Socket(i / 12f);
            Add(cube, (a + b) / 2, Quaternion.LookRotation(b - a), new Vector3(.035f, .035f, (b - a).magnitude));
        }
        Build("Подвес гирлянды", iron);
        for (int colour = 0; colour < 2; colour++)
        {
            for (int i = 1; i < 8; i++)
                if ((i % 4 == 0 ? 1 : 0) == colour)
                    Add(sphere, Socket(i / 8f) - Vector3.up * .07f, Quaternion.identity, new Vector3(.10f, .14f, .10f));
            Material glass = colour == 0 ? amber : blue;
            var bulbs = Build("Лампочки гирлянды", glass).GetComponent<MeshRenderer>();
            Color glow = glass.GetColor(Emission) * .22f;
            bulbGroups.Add((bulbs, glow, .37f + bulbGroups.Count * 5.73f));
            bulbTint.SetColor(Emission, glow);
            bulbs.SetPropertyBlock(bulbTint);
        }
        var lamp = new GameObject("Свет гирлянды").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.localPosition = Socket(.5f) - Vector3.up * .25f;
        lamp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        lamp.type = LightType.Spot;
        lamp.spotAngle = 100f;
        lamp.innerSpotAngle = 45f;
        lamp.gameObject.AddComponent<HDAdditionalLightData>();
        lamp.color = new Color(1f, .78f, .55f);
        lamp.lightUnit = LightUnit.Candela;
        lamp.intensity = 115f;
        lamp.range = 8f;
        lamp.shadows = LightShadows.None;
        garlandLights.Add(lamp);
    }

    private void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        pieces.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position, rotation, scale) });
    }

    private GameObject Build(string label, Material material)
    {
        var part = new GameObject(label);
        part.transform.SetParent(transform, false);
        var mesh = new Mesh { name = label };
        mesh.CombineMeshes(pieces.ToArray());
        pieces.Clear();
        generated.Add(mesh);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        return part;
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in generated) Destroy(mesh);
    }
}
