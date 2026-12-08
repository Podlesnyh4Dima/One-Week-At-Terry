using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed class ParkTerry0511Model
{
    internal const float EyeHeight = 3.03f;

    private static readonly Color Fabric = new(.28f, .22f, .18f);
    private static readonly Color Mane = new(.16f, .048f, .062f);
    private static readonly Color Steel = new(.34f, .36f, .38f);
    private static readonly Color Iron = new(.11f, .12f, .135f);
    private static readonly Color Socket = new(.004f, .004f, .005f);
    private static readonly Color Blood = new(.19f, .036f, .024f);
    private static readonly Color WireRed = new(.32f, .06f, .047f);
    private readonly Material material;

    internal Transform Root { get; }

    internal ParkTerry0511Model(Material material)
    {
        this.material = material;
        Root = new GameObject("Terry 0511").transform;
        BuildBody();
        BuildHead();
    }

    private void BuildBody()
    {
        Part(Root, "Каркас корпуса", PrimitiveType.Sphere, new Vector3(0, 1.86f, -.10f),
            new Vector3(.73f, 1.15f, .43f), Socket);
        Part(Root, "Пояс", PrimitiveType.Sphere, new Vector3(0, 1.20f, -.03f),
            new Vector3(.79f, .47f, .49f), Fabric);
        Part(Root, "Стойка грудной клетки", PrimitiveType.Cube, new Vector3(0, 1.87f, .38f),
            new Vector3(.083f, .92f, .07f), Steel, .58f);
        Part(Root, "Шея", PrimitiveType.Cylinder, new Vector3(0, 2.48f, -.08f),
            new Vector3(.30f, .26f, .30f), Iron, .6f);

        foreach (float side in new[] { -1f, 1f })
        {
            Part(Root, "Разорванный бок костюма", PrimitiveType.Capsule,
                new Vector3(side * .39f, 1.78f, .03f), new Vector3(.28f, .61f, .51f), Fabric)
                .localRotation = Quaternion.Euler(4f, 0, side * 9f);
            for (int rib = 0; rib < 4; rib++)
            {
                float y = 2.20f - rib * .196f;
                Bend(Root, "Стальное ребро", Steel, .047f, false,
                    new Vector3(side * .045f, y - .06f, .40f), new Vector3(side * .18f, y - .075f, .40f),
                    new Vector3(side * .30f, y - .015f, .31f), new Vector3(side * .41f, y + .085f, .09f));
                Part(Root, "Болт", PrimitiveType.Sphere, new Vector3(side * .037f, y - .07f, .425f),
                    Vector3.one * .042f, Iron, .7f);
            }

            Part(Root, "Бедро костюма", PrimitiveType.Capsule, new Vector3(side * .25f, .83f, -.01f),
                new Vector3(.39f, .43f, .41f), Fabric).localRotation = Quaternion.Euler(0, 0, side * 7f);
            Part(Root, "Открытый шарнир колена", PrimitiveType.Sphere, new Vector3(side * .30f, .56f, .035f),
                new Vector3(.33f, .27f, .28f), Steel, .55f);
            Part(Root, "Голень", PrimitiveType.Capsule, new Vector3(side * .31f, .36f, -.045f),
                new Vector3(.33f, .29f, .36f), Fabric);
            Part(Root, "Ступня", PrimitiveType.Sphere, new Vector3(side * .31f, .12f, .12f),
                new Vector3(.48f, .24f, .62f), Fabric);

            float drop = side > 0 ? .14f : 0f;
            Part(Root, "Разбитое плечо", PrimitiveType.Sphere, new Vector3(side * .55f, 2.26f - drop, 0),
                new Vector3(.39f, .42f, .43f), side > 0 ? Steel : Fabric, side > 0 ? .65f : 0);
            Bend(Root, "Поршень руки", Iron, .095f, true, new Vector3(side * .57f, 2.18f - drop, .02f),
                new Vector3(side * .70f, 1.64f - drop, .085f), new Vector3(side * .81f, 1.12f - drop, .14f));
            Part(Root, "Рукав", PrimitiveType.Capsule, new Vector3(side * .77f, 1.43f - drop, .10f),
                new Vector3(.27f, .30f, .29f), Fabric).localRotation = Quaternion.Euler(0, 0, side * 12f);
            Part(Root, "Стальная ладонь", PrimitiveType.Sphere, new Vector3(side * .82f, 1.08f - drop, .12f),
                new Vector3(.23f, .26f, .14f), Iron, .7f);
            for (int digit = 0; digit < 3; digit++)
            {
                float x = side * (.74f + digit * .067f);
                Bend(Root, "Палец эндоскелета", Steel, .035f, true,
                    new Vector3(x, 1.04f - drop, .12f), new Vector3(x + side * .016f, .91f - drop, .17f),
                    new Vector3(x, .85f - drop, .22f));
            }
        }

        Bend(Root, "Свисающий красный провод", WireRed, .025f, true, new(.17f, 2.34f, .27f),
            new(.30f, 1.96f, .40f), new(.21f, 1.61f, .42f), new(.34f, 1.24f, .26f), new(.43f, 1.07f, .34f));
        Bend(Root, "Свисающий провод", Iron, .034f, true, new(.26f, 2.27f, .27f),
            new(.34f, 1.99f, .36f), new(.31f, 1.50f, .46f), new(.47f, 1.09f, .35f));
        Bend(Root, "Оборванный провод руки", WireRed, .024f, true, new(.59f, 2.16f, .19f),
            new(.78f, 1.85f, .19f), new(.93f, 1.31f, .24f), new(.94f, .94f, .24f));
        Part(Root, "Засохший потёк", PrimitiveType.Sphere, new Vector3(-.25f, 1.31f, .19f),
            new Vector3(.12f, .27f, .06f), Blood).localRotation = Quaternion.Euler(0, 0, -17f);
    }

    private void BuildHead()
    {
        Transform head = new GameObject("Корпус головы").transform;
        head.SetParent(Root, false);
        head.localPosition = new Vector3(0, 2.92f, .03f);
        head.localRotation = Quaternion.Euler(3f, -4f, -5f);
        Part(head, "Грива", PrimitiveType.Sphere, Vector3.zero, new Vector3(1.33f, 1.12f, .76f), Mane);
        Part(head, "Лицевая маска", PrimitiveType.Sphere, new Vector3(0, .04f, .28f),
            new Vector3(.93f, .76f, .40f), Fabric);
        for (int tuft = 0; tuft < 12; tuft++)
        {
            float angle = tuft * Mathf.PI / 6f;
            float x = Mathf.Cos(angle);
            float y = Mathf.Sin(angle);
            var shred = Part(head, "Рваная грива", PrimitiveType.Capsule,
                new Vector3(x * .52f, y * .44f, .16f), new Vector3(.19f, .23f + .065f * (tuft % 3), .29f),
                tuft % 3 == 0 ? Blood : Mane);
            shred.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg - 90f);
        }
        foreach (float side in new[] { -1f, 1f })
        {
            Part(head, "Ухо", PrimitiveType.Sphere, new Vector3(side * .46f, .33f, .12f),
                new Vector3(.29f, .30f, .19f), Mane);
            Part(head, "Пустая глазница", PrimitiveType.Sphere, new Vector3(side * .205f, .145f, .455f),
                new Vector3(.265f, .276f, .13f), Socket);
            Part(head, "Белая точка", PrimitiveType.Sphere, new Vector3(side * .204f, .148f, .522f),
                Vector3.one * .034f, Color.white, 0, 4f);
            Part(head, "Подушка морды", PrimitiveType.Sphere, new Vector3(side * .161f, -.055f, .443f),
                new Vector3(.36f, .19f, .29f), Fabric);
        }
        Part(head, "Нос", PrimitiveType.Sphere, new Vector3(.005f, -.035f, .588f),
            new Vector3(.23f, .135f, .13f), Iron);
        Part(head, "Пасть", PrimitiveType.Sphere, new Vector3(.018f, -.25f, .43f),
            new Vector3(.67f, .31f, .27f), Socket).localRotation = Quaternion.Euler(0, 0, -14f);

        var jaw = new GameObject("Перекошенная челюсть").transform;
        jaw.SetParent(head, false);
        jaw.localPosition = new Vector3(.03f, -.33f, .46f);
        jaw.localRotation = Quaternion.Euler(14f, 3f, -19f);
        Part(jaw, "Нижняя обшивка", PrimitiveType.Sphere, new Vector3(0, -.052f, -.01f),
            new Vector3(.66f, .17f, .26f), Mane);
        Part(jaw, "Нижняя зубная рейка", PrimitiveType.Cube, new Vector3(0, .01f, .102f),
            new Vector3(.51f, .052f, .08f), Iron, .7f);
        for (int i = 0; i < 6; i++)
        {
            float x = -.23f + i * .092f;
            if (i != 2)
                Part(jaw, "Нижний металлический зуб", PrimitiveType.Cube, new Vector3(x, .056f, .123f),
                    new Vector3(.063f, .075f, .048f), Steel, .65f);
            if (i != 4)
                Part(head, "Верхний металлический зуб", PrimitiveType.Cube, new Vector3(x, -.156f - .11f * x, .548f),
                    new Vector3(.064f, .087f, .053f), Steel, .65f).localRotation = Quaternion.Euler(0, 0, i * 4f - 10f);
        }
        Bend(head, "Шарнир челюсти", Steel, .066f, false, new(.315f, -.08f, .44f), new(.337f, -.375f, .496f));

        Transform hat = new GameObject("Сломанный цилиндр").transform;
        hat.SetParent(head, false);
        hat.localPosition = new Vector3(.015f, .39f, -.012f);
        hat.localRotation = Quaternion.Euler(2f, 0f, 9f);
        Part(hat, "Поля", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.19f, .044f, .92f), Iron);
        Part(hat, "Тулья", PrimitiveType.Cylinder, new Vector3(0, .23f, 0), new Vector3(.72f, .23f, .60f), Iron)
            .localRotation = Quaternion.Euler(-3f, 0, -5f);
        Part(hat, "Бордовая лента", PrimitiveType.Cylinder, new Vector3(0, .075f, 0),
            new Vector3(.76f, .065f, .64f), Mane);
        Part(hat, "Обломок края", PrimitiveType.Cube, new Vector3(-.31f, .37f, -.04f),
            new Vector3(.31f, .14f, .5f), Fabric).localRotation = Quaternion.Euler(-6f, 8f, -23f);
    }

    private void Bend(Transform parent, string label, Color color, float thickness, bool round, params Vector3[] points)
    {
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 segment = points[i] - points[i - 1];
            var slat = Part(parent, label, round ? PrimitiveType.Cylinder : PrimitiveType.Cube,
                (points[i] + points[i - 1]) / 2f,
                new Vector3(thickness, segment.magnitude * (round ? .52f : 1.06f), thickness), color, .4f);
            slat.localRotation = Quaternion.FromToRotation(Vector3.up, segment);
        }
    }

    private Transform Part(Transform parent, string label, PrimitiveType shape, Vector3 position, Vector3 scale,
        Color color, float metallic = 0, float emission = .12f)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = label;
        part.layer = ParkMascots.SurveillanceLayer;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        var surface = new MaterialPropertyBlock();
        surface.SetColor("_BaseColor", color);
        surface.SetColor("_EmissiveColor", color * emission);
        surface.SetFloat("_Metallic", metallic);
        surface.SetFloat("_Smoothness", metallic > 0 ? .49f : .21f);
        renderer.SetPropertyBlock(surface);
        return part.transform;
    }
}
