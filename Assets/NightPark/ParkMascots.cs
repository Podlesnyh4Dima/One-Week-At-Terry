using UnityEngine;
using UnityEngine.Rendering;

public enum ParkMascot { Terry, Larry, Umi, Kesha, Falcon, Wolf, Elephant }

internal static class ParkMascots
{
    public const int SurveillanceLayer = 30;
    private const float ElephantScale = 2.45f;
    private const float WolfScale = 1.88f;
    public const float ElephantHeight = 1.37f * ElephantScale;
    public const float WolfHeight = 1.62f * WolfScale;

    // Each ring describes height and radius in a unit-sized mesh. Faces have
    // separate vertices so the normals stay sharp even on stretched parts.
    private static Mesh bodyMesh, tipMesh;
    private static Mesh Body => bodyMesh ? bodyMesh : bodyMesh = BuildMesh("Корпус", 8,
        (-.5f, .22f), (-.29f, .44f), (.08f, .5f), (.35f, .4f), (.5f, .21f));
    private static Mesh Tip => tipMesh ? tipMesh : tipMesh = BuildMesh("Острие", 6,
        (-.5f, .44f), (-.23f, .5f), (.5f, .025f));

    private static Mesh BuildMesh(string name, int sides, params (float height, float radius)[] rings)
    {
        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();
        Vector3 Point(int ring, int side)
        {
            float angle = (side % sides) * (2 * Mathf.PI / sides);
            var (height, radius) = rings[ring];
            return new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        for (int ring = 1; ring < rings.Length; ring++)
            for (int side = 0; side < sides; side++)
                Face(Point(ring - 1, side), Point(ring - 1, side + 1),
                    Point(ring, side + 1), Point(ring, side));

        foreach (int end in new[] { 0, rings.Length - 1 })
        {
            int start = vertices.Count;
            for (int side = 0; side < sides; side++)
                vertices.Add(Point(end, end == 0 ? sides - side : side));
            for (int i = 1; i < sides - 1; i++)
                triangles.AddRange(new[] { start, start + i, start + i + 1 });
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    // The hinges and actuator sit inside the opening and only exist in close-ups.
    public static Transform CreateJawMechanism(Transform mouth)
    {
        Transform mechanism = new GameObject("Привод челюсти").transform;
        mechanism.SetParent(mouth.parent, false);
        var material = mouth.GetComponent<Renderer>().sharedMaterial;
        Color steel = new Color(.38f, .4f, .42f);
        Color dark = new Color(.12f, .105f, .098f);
        void Link(string name, Vector3 position, Vector3 size, Color color, float tilt = 0)
        {
            var part = new GameObject(name);
            part.transform.SetParent(mechanism, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            part.AddComponent<MeshFilter>().sharedMesh = Body;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
        }

        foreach (int side in new[] { -1, 1 })
        {
            Link("Направляющая", new Vector3(side*.26f,0,0), new Vector3(.062f,.76f,.04f), steel, side*6);
            Link("Поршень", new Vector3(side*.25f,-.17f,.006f), new Vector3(.102f,.37f,.044f), dark);
            Link("Перекладина", new Vector3(0,side*.33f,.008f), new Vector3(.608f,.092f,.04f), steel);
            Link("Шарнир", new Vector3(side*.268f,.3f,.03f), new Vector3(.084f,.14f,.035f), dark);
        }
        Link("Внутренний блок", Vector3.zero, new Vector3(.32f,.49f,.035f), dark);
        for (int i = -1; i <= 1; i++)
            Link("Решётка", new Vector3(0,i*.108f,.024f), new Vector3(.225f,.04f,.018f), steel);
        return mechanism;
    }

    public static bool IsLionHead(Transform part) => part.localPosition.y > 1.86f;

    public static Transform Create(ParkMascot kind, Material material)
    {
        bool lion = kind == ParkMascot.Terry;
        var actor = new GameObject(lion ? "Лев Терри" : kind == ParkMascot.Umi ? "Уми" : kind == ParkMascot.Kesha ? "Попугай Кеша" : "Черепаха Ларри").transform;
        Color amber = new Color(1f, .68f, .2f), brown = new Color(.57f,.21f,.07f);
        Color green = new Color(.32f,.74f,.41f), shell = new Color(.14f,.39f,.25f);
        void Part(string name, Vector3 position, Vector3 size, Color color, float tilt = 0f, bool pointed = false, float pitch = 0f)
        {
            var g = new GameObject(name);
            g.AddComponent<MeshFilter>().sharedMesh = pointed ? Tip : Body;
            g.transform.SetParent(actor, false);
            g.transform.localRotation = Quaternion.Euler(pitch, 0, tilt);
            g.transform.localPosition = position;
            g.transform.localScale = size;
            var renderer = g.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            if (name == "Зрачок")
                tint.SetColor("_EmissiveColor", color * 4f);
            else if (kind == ParkMascot.Umi)
                tint.SetColor("_EmissiveColor", color * .24f);
            renderer.SetPropertyBlock(tint);
            if (lion || kind == ParkMascot.Kesha)
            {
                g.layer = SurveillanceLayer;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        Color iron = new Color(.035f, .024f, .028f);
        Color red = new Color(.58f, .038f, .044f);
        Color teal = new Color(.025f, .42f, .43f);
        Color purple = new Color(.33f, .09f, .43f);
        Color navy = new Color(.06f, .055f, .13f);
        Color ivory = new Color(.98f, .84f, .58f);
        void Eye(int side, Vector3 center, float diameter, Color iris)
        {
            Part("Глаз", center, new Vector3(1.45f, 1.58f, .83f) * diameter, iron, side * 12);
            Part("Зрачок", center + Vector3.forward * (.415f * diameter),
                new Vector3(.16f, .22f, .13f) * diameter, Color.Lerp(iris, Color.white, .65f));
        }

        void Bow(Vector3 center, float width, Color color)
        {
            foreach (int side in new[] { -1, 1 })
                Part("Бабочка", center + Vector3.right * (side * width * .25f),
                    new Vector3(.57f,.55f,.24f) * width, color, side * 90, true);
            Part("Узел", center + Vector3.forward * (.06f * width), Vector3.one * width * .28f, color);
        }

        void Beak(Vector3 hinge, float width, float length)
        {
            // The broad end of each tapered piece sits at the hinge.
            void Half(string name, float pitch, float height, float reach, Color color)
            {
                Vector3 axis = Quaternion.Euler(pitch, 0, 0) * Vector3.up;
                Part(name, hinge + axis * (reach * .5f), new Vector3(width, reach, height),
                    color, pointed: true, pitch: pitch);
            }

            Half("Надклювье", 88, width * .66f, length, amber);
            Half("Подклювье", 116, width * .38f, length * .81f, new Color(.86f,.42f,.055f));
        }

        void Mouth(Vector3 top, float width, Color chin)
        {
            Vector3 Size(float x, float y, float z) => new Vector3(x, y, z) * width;
            Part("Верхняя челюсть", top + Size(0,.026f,0), Size(.93f,.14f,.22f), chin);
            Part("Пасть", top + Size(0,-.047f,.012f), Size(.86f,.055f,.19f), iron);
            Part("Челюсть", top + Size(0,-.122f,0), Size(.89f,.14f,.22f), chin);
        }

        if (kind == ParkMascot.Elephant)
        {
            actor.name = "Слон Год";
            actor.localScale = new Vector3(2.12f, ElephantScale, 2.12f);
            Color skin = new Color(.52f,.49f,.46f);
            Part("Попона", new Vector3(0,.27f,-.79f), new Vector3(1.16f,.38f,1.35f), teal);
            Part("Налобник", new Vector3(0,.38f,.17f), new Vector3(.56f,.2f,.47f), teal);
            Part("Медальон", new Vector3(0,.342f,.39f), Vector3.one*.123f, amber);
            Mouth(new Vector3(0,-.16f,.365f), .59f, skin);
            Part("Голова", Vector3.zero, Vector3.one*.9f, skin);
            Part("Туловище", new Vector3(0,-.26f,-.65f), new Vector3(1.1f,1.2f,1.7f), skin);
            Part("Хобот", new Vector3(0,-.21f,.45f), new Vector3(.29f,.59f,.3f), skin);
            Part("Шарнир", new Vector3(0,-.5f,.46f), new Vector3(.22f,.13f,.23f), iron);
            Part("Хобот", new Vector3(0,-.69f,.54f), new Vector3(.21f,.4f,.23f), skin, pitch: -24);
            foreach (int side in new[]{-1,1})
            {
                Part("Ухо", new Vector3(side*.53f,.03f,-.14f), new Vector3(.72f,.86f,.16f), skin);
                Eye(side, new Vector3(side*.22f,.08f,.36f), .145f, amber);
                Part("Внутри уха", new Vector3(side*.59f,.03f,-.06f), new Vector3(.46f,.58f,.06f), new Color(.55f,.23f,.23f));
                Part("Подвеска", new Vector3(side*.165f,.34f,.344f), Vector3.one*.09f, amber);
                Part("Кайма", new Vector3(side*.55f,.093f,-.76f), new Vector3(.09f,.12f,1.3f), amber);

                foreach (float z in new[]{-.2f,-1.02f})
                    Part("Нога", new Vector3(side*.34f,-.92f,z), new Vector3(.35f,.9f,.4f), skin);
            }
            return actor;
        }
        if (kind == ParkMascot.Wolf || kind == ParkMascot.Falcon)
        {
            bool wolf = kind == ParkMascot.Wolf;
            actor.name = wolf ? "Волк Клык" : "Сокол Савелий";
            Color coat = wolf ? Color.gray : brown;

            Part("Голова", Vector3.zero, Vector3.one*.62f, coat);
            if (wolf)
            {
                actor.localScale = Vector3.one * WolfScale;
                Part("Тело", new Vector3(0,-.626f,-.058f), new Vector3(.66f,.952f,.47f), coat);
                Part("Грудка", new Vector3(0,-.634f,.112f), new Vector3(.41f,.68f,.18f), ivory);
                Part("Хвост", new Vector3(0,-.874f,-.527f), new Vector3(.27f,.92f,.26f), coat, pitch: -74);
                Part("Морда", new Vector3(0,-.07f,.32f), new Vector3(.37f,.16f,.4f), ivory);
                Part("Нос", new Vector3(0,-.035f,.49f), new Vector3(.18f,.12f,.11f), iron);
                Bow(new Vector3(0,-.369f,.226f), .37f, red);
                Mouth(new Vector3(0,-.143f,.413f), .368f, Color.gray);
            }
            else
            {
                Part("Тело", new Vector3(0,-.35f,-.4f), new Vector3(.65f,.75f,1.3f), coat);
                Part("Грудка", new Vector3(0,-.41f,.14f), new Vector3(.48f,.64f,.27f), ivory);
                Part("Ремешок", new Vector3(0,.216f,0), new Vector3(.61f,.1f,.57f), iron);
                Beak(new Vector3(0,-.079f,.235f), .247f, .32f);
            }
            foreach (int side in new[]{-1,1})
            {
                Eye(side, new Vector3(side*.145f,.05f,.255f), .115f, amber);
                Part("Надбровье", new Vector3(side*.15f,.127f,.245f), new Vector3(.235f,.055f,.095f), wolf ? iron : ivory, side*20);
                if (wolf)
                {
                    Part("Ухо", new Vector3(side*.19f,.32f,-.04f), new Vector3(.23f,.4f,.21f), coat, -side*13, true);
                    Part("Бакенбарды", new Vector3(side*.24f,-.106f,.139f), new Vector3(.18f,.27f,.15f), ivory, -side*122, true);
                    Part("Бедро", new Vector3(side*.17f,-1.052f,-.041f), new Vector3(.25f,.46f,.28f), coat);
                    Part("Колено", new Vector3(side*.17f,-1.25f,0), Vector3.one*.184f, iron);
                    Part("Голень", new Vector3(side*.17f,-1.405f,-.015f), new Vector3(.204f,.34f,.228f), coat);
                    Part("Лапа", new Vector3(side*.17f,-1.526f,.072f), new Vector3(.25f,.188f,.405f), coat);
                    Part("Плечо", new Vector3(side*.367f,-.487f,-.047f), new Vector3(.21f,.48f,.205f), coat, side*24);
                    Part("Локоть", new Vector3(side*.46f,-.697f,-.044f), Vector3.one*.164f, iron);
                    Part("Предплечье", new Vector3(side*.463f,-.807f,.089f), new Vector3(.175f,.37f,.183f), coat, pitch: -50);
                    Part("Кисть", new Vector3(side*.47f,-.925f,.255f), new Vector3(.20f,.22f,.207f), coat);
                }
                else
                {
                    Part("Оправа", new Vector3(side*.136f,.263f,.17f), new Vector3(.268f,.227f,.112f), amber, side*10);
                    Part("Линза", new Vector3(side*.136f,.263f,.213f), new Vector3(.207f,.17f,.07f), teal, side*10);
                    Part("Крыло", new Vector3(side*.62f,-.17f,-.35f), new Vector3(1.1f,.19f,.65f), coat, side*11);
                    Part("Светлое перо", new Vector3(side*.634f,-.143f,-.06f), new Vector3(.83f,.09f,.135f), ivory, side*11);
                    for (int i = 0; i < 3; i++)
                        Part("Перо", new Vector3(side*(1.12f-.09f*i),-.09f-.045f*i,-.2f-.18f*i),
                            new Vector3(.12f,.68f,.24f), iron, -side*(82+7*i), true);
                }
            }
            return actor;
        }
        if (kind == ParkMascot.Kesha)
        {
            Color plumage = new Color(.92f,.23f,.12f);
            Part("Хвост", new Vector3(0,1.15f,-.35f), new Vector3(.4f,1.15f,.4f), plumage);
            Part("Туловище", new Vector3(0,1.8f,0), new Vector3(.85f,1.2f,.75f), plumage);
            Part("Голова", new Vector3(0,2.43f,.08f), Vector3.one*.72f, plumage);
            Part("Грудка", new Vector3(0,1.71f,.275f), new Vector3(.6f,.87f,.27f), teal);
            Beak(new Vector3(0,2.362f,.345f), .341f, .365f);
            Part("Хохолок", new Vector3(0,2.85f,.02f), new Vector3(.23f,.4f,.28f), plumage, pointed: true, pitch: -35);
            foreach (int side in new[]{-1,1})
            {
                Part("Хохолок", new Vector3(side*.135f,2.79f,.02f), new Vector3(.17f,.32f,.24f), plumage, -side*31, true, -28);
                Part("Щека", new Vector3(side*.184f,2.47f,.345f), new Vector3(.26f,.28f,.13f), ivory);
                Eye(side, new Vector3(side*.18f,2.51f,.397f), .135f, Color.cyan);
                Part("Крыло", new Vector3(side*.42f,1.75f,0), new Vector3(.3f,.94f,.65f), teal, side*170, true);
            }
            return actor;
        }
        if (kind == ParkMascot.Umi)
        {
            actor.localScale = Vector3.one * 1.85f;
            Color fur = new Color(.91f,.82f,.7f);
            Bow(new Vector3(0,.738f,.285f), .34f, purple);
            Mouth(new Vector3(0,.998f,.35f), .333f, fur);
            for (int i = 0; i < 3; i++)
                Part("Пуговица", new Vector3(0,.586f-i*.129f,.26f), Vector3.one*.066f, amber);
            Part("Нос", new Vector3(0,1.027f,.375f), new Vector3(.11f,.075f,.072f), iron);
            Part("Туловище", new Vector3(0,.54f,0), new Vector3(.6f,.95f,.52f), purple);
            Part("Голова", new Vector3(0,1.08f,.08f), Vector3.one*.59f, fur);
            foreach (int side in new[]{-1,1})
            {
                Part("Ухо", new Vector3(side*.17f,1.53f,.07f), new Vector3(.17f,.64f,.16f), fur, -side*10);
                Part("Внутри уха", new Vector3(side*.18f,1.55f,.134f), new Vector3(.09f,.47f,.05f), new Color(.65f,.29f,.43f), -side*10);
                Eye(side, new Vector3(side*.115f,1.125f,.34f), .107f, Color.red);

                for (int i = -1; i <= 1; i++)
                    Part("Ус", new Vector3(side*.251f,1.033f+i*.039f,.286f), new Vector3(.201f,.012f,.014f), iron, side*i*13);
                Part("Лапа", new Vector3(side*.19f,.105f,.09f), new Vector3(.24f,.21f,.44f), fur);
            }
            return actor;
        }
        if (lion)
        {
            Part("Туловище", new Vector3(0,1.35f,0), new Vector3(1.2f,2,1), red);
            Part("Манишка", new Vector3(0,1.446f,.445f), new Vector3(.59f,.83f,.21f), ivory);
            Bow(new Vector3(0,1.78f,.623f), .655f, red);
            Part("Поля цилиндра", new Vector3(0,3.456f,.169f), new Vector3(1.19f,.104f,.92f), navy, -6);
            Part("Цилиндр", new Vector3(.027f,3.709f,.169f), new Vector3(.865f,.642f,.77f), navy, -6);
            Part("Лента", new Vector3(.012f,3.58f,.169f), new Vector3(.865f,.155f,.78f), red, -6);
            Part("Грива", new Vector3(0,2.62f,0), new Vector3(1.62f,1.62f,1.1f), brown);
            Part("Нос", new Vector3(0,2.586f,.946f), new Vector3(.29f,.175f,.15f), iron);
            Mouth(new Vector3(0,2.383f,.779f), .69f, amber);
            for (int i = 0; i < 12; i++)
            {
                float angle = 30f * i;
                Vector3 radial = Quaternion.Euler(0, 0, angle) * Vector3.up;
                Part("Прядь гривы", new Vector3(0,2.62f,.14f) + radial * .71f,
                    new Vector3(.49f,.57f,.58f), i % 2 == 0 ? brown : brown * .76f, angle, true);
            }
            foreach (int side in new[] { -1, 1 })
            {
                Part("Ухо", new Vector3(side*.54f,3.19f,.3f), new Vector3(.4f,.42f,.24f), amber);
                Part("Щека", new Vector3(side*.135f,2.5f,.79f), new Vector3(.34f,.23f,.27f), ivory);
                Part("Лацкан", new Vector3(side*.24f,1.503f,.47f), new Vector3(.157f,.88f,.142f), navy, -side*22);

                string suffix = side < 0 ? " Л" : " П";
                Part("Плечо" + suffix, new Vector3(side*.618f,1.647f,.015f),
                    new Vector3(.39f,.755f,.4f), red, side*27);
                Part("Локоть" + suffix, new Vector3(side*.765f,1.352f,.02f), Vector3.one*.287f, navy);
                Part("Предплечье" + suffix, new Vector3(side*.794f,1.137f,.15f),
                    new Vector3(.338f,.562f,.348f), red, side*7, pitch: -31);
                Part("Манжета" + suffix, new Vector3(side*.818f,.952f,.26f),
                    new Vector3(.37f,.153f,.38f), amber, side*7, pitch: -31);
                Part("Кисть" + suffix, new Vector3(side*.834f,.805f,.351f),
                    new Vector3(.34f,.374f,.39f), amber, side*7, pitch: -22);
                Part("Большой палец" + suffix, new Vector3(side*.705f,.835f,.464f),
                    new Vector3(.152f,.231f,.175f), amber, side*17);
                for (int j = -1; j <= 1; j++)
                    Part("Ус", new Vector3(side*.435f,2.494f+j*.059f,.769f), new Vector3(.433f,.022f,.023f), iron, side*j*14);
                Part("Надбровье", new Vector3(side*.23f,2.895f,.725f), new Vector3(.39f,.102f,.135f), brown, side*19);
            }
            Part("Морда", new Vector3(0,2.62f,.47f), new Vector3(1.1f,1.1f,.68f), amber);
        }
        else
        {
            Part("Панцирь", new Vector3(0,.75f,0),new Vector3(2.05f,1.4f,2.45f),shell);
            Part("Пластрон", new Vector3(0,.43f,1.022f), new Vector3(1.25f,.76f,.48f), amber);
            Part("Улыбка", new Vector3(0,.826f,1.592f), new Vector3(.435f,.075f,.062f), iron);
            Part("Обод", new Vector3(0,.61f,0), new Vector3(2.15f,.23f,2.54f), new Color(.62f,.52f,.22f));
            for (int i = -1; i <= 1; i++)
                Part("Щиток", new Vector3(i*.53f,1.34f-.14f*i*i,0), new Vector3(.66f,.32f,1.24f), green, -i*28);
            Part("Голова", new Vector3(0,.95f,1.05f),new Vector3(.98f,.95f,1.15f),green);
        }
        foreach (int side in new[]{-1,1})
        {
            Eye(side, lion ? new Vector3(side*.23f,2.75f,.76f) : new Vector3(side*.2f,1.11f,1.51f), .18f, amber);
            Part("Лапа",new Vector3(side*(lion?.4f:.85f),.31f,.18f),new Vector3(.52f,.65f,.8f),lion?amber:green);
        }
        return actor;
    }
}
