using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedurální interiér inspirovaný Blender Room Generator:
/// chodba + 3 místnosti, dveře, nábytek (low-poly boxy).
/// Když má dům parkour, zadní místnost je velká a vysoká parkourová hala.
/// </summary>
public static class HouseInteriorBuilder
{
    static readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();

    // ---------- ROZMĚRY (tady si to můžeš zvětšit / zmenšit) ----------
    const float H = 4.8f;                  // výška stropu
    const float WallT = 0.12f;       // tloušťka zdí
    const float DoorW = 2.4f;        // šířka dveří
    const float DoorH = 3.4f;        // výška dveří
    const float HallW = 6f;          // šířka chodby


    const float StairDrop = 4f;      // o kolik je parkour pod domem
    const float StairLen = 8f;       // délka schodiště
    const int StairSteps = 16;

    public struct BuiltRoom
    {
        public GameObject root;
        public Transform exitDoor;   // dveře ven (spawn)
        public Transform floorRoot;
        public float width, depth, height;
        public List<Vector3> openFloorSpots; // volná místa na podlaze pro mise
    }

    public static BuiltRoom Build(string houseType, Vector3 origin, int seed)
    {
        var rng = new System.Random(seed);
        var root = new GameObject("Interior_" + houseType);
        root.transform.position = origin;

        bool parkour = HouseInteriorMission.TypeFor(seed) == HouseInteriorMission.MissionType.Parkour;

        float hallD = 14f + (float)rng.NextDouble() * 2f;
        float roomW = 10f + (float)rng.NextDouble() * 1.5f;
        float roomD = 10f + (float)rng.NextDouble() * 1.5f;

        var spots = new List<Vector3>();
        var dishSpots = new List<Vector3>();
        Color wallCol = WallColor(houseType);
        Color floorCol = new Color(0.48f, 0.34f, 0.22f);
        Color ceilCol = new Color(0.93f, 0.92f, 0.88f);
        Color wood = new Color(0.42f, 0.28f, 0.16f);
        Color fabric = new Color(0.25f, 0.35f, 0.52f);

        // --- CHODBA (jižní vstup) ---
        // severní stěnu dodá zadní místnost (null = stěnu nestavět)
        float hx0 = -HallW * 0.5f, hx1 = HallW * 0.5f;
        BuildBoxRoom(root.transform, "Hall", hx0, 0f, hx1, hallD, H, wallCol, floorCol, ceilCol,
            doorS: false, doorN: null, doorW: true, doorE: true);

        // dveře ven na plné jižní stěně (nedá se jimi vypadnout z mapy)
        var exit = MakeDoorLeaf(root.transform, "ExitDoor",
            new Vector3(0f, 1.25f, 0.1f), new Vector3(1.4f, 2.5f, 0.08f), new Color(0.32f, 0.18f, 0.09f));

        PointLight(root.transform, new Vector3(0f, H - 0.3f, hallD * 0.3f), 2.0f, 14f);
        PointLight(root.transform, new Vector3(0f, H - 0.3f, hallD * 0.75f), 2.0f, 14f);

        // boční místnosti jsou vycentrované na dveře z chodby
        float sideZ0 = (hallD - roomD) * 0.5f, sideZ1 = sideZ0 + roomD;

        // --- LEVÁ MÍSTNOST (obyvák) ---
        float lx0 = hx0 - roomW, lx1 = hx0;
        BuildBoxRoom(root.transform, "RoomL", lx0, sideZ0, lx1, sideZ1, H, wallCol, floorCol, ceilCol,
            doorS: false, doorN: false, doorW: false, doorE: null);
        MakeDoorFrame(root.transform, new Vector3(hx0, DoorH * 0.5f, hallD * 0.5f), true);
        FurnishLiving(root.transform, lx0, sideZ0, lx1, sideZ1, wood, fabric, spots);
        PointLight(root.transform, new Vector3((lx0 + lx1) * 0.5f, H - 0.3f, hallD * 0.5f), 2.6f, 17f);

        // --- PRAVÁ MÍSTNOST (kuchyně) ---
        float rx0 = hx1, rx1 = hx1 + roomW;
        Color kitchenWall = new Color(0.76f, 0.83f, 0.75f);
        Color tile = new Color(0.78f, 0.78f, 0.75f);
        BuildBoxRoom(root.transform, "RoomR", rx0, sideZ0, rx1, sideZ1, H, kitchenWall, tile, ceilCol,
            doorS: false, doorN: false, doorW: null, doorE: false);
        MakeDoorFrame(root.transform, new Vector3(hx1, DoorH * 0.5f, hallD * 0.5f), true);
        FurnishKitchen(root.transform, rx0, sideZ0, rx1, sideZ1, wood, spots, dishSpots);
        PointLight(root.transform, new Vector3((rx0 + rx1) * 0.5f, H - 0.3f, hallD * 0.5f), 2.4f, 17f);

        // --- ZADNÍ MÍSTNOST (ložnice nebo parkourová hala) ---
        float backW = parkour ? HouseParkourRun.HallWidth : roomW * 1.4f;
        float backD = parkour ? HouseParkourRun.HallDepth : roomD;
        float backH = parkour ? HouseParkourRun.HallHeight : H;
        float bx0 = -backW * 0.5f, bx1 = backW * 0.5f;
        float bz0 = parkour ? hallD + StairLen : hallD, bz1 = bz0 + backD;
        Color bedWall = new Color(0.72f, 0.78f, 0.88f);
        if (parkour)
        {
            BuildStairs(root.transform, hallD, wallCol, ceilCol, wood);
            BuildBasement(root.transform, bx0, bz0, bx1, bz1, backH, bedWall, floorCol, ceilCol);
            // halu si zařídí a nasvítí HouseParkourRun
        }
        else
        {
            BuildBoxRoom(root.transform, "RoomB", bx0, bz0, bx1, bz1, H, bedWall, floorCol, ceilCol,
                doorS: true, doorN: false, doorW: false, doorE: false);
            MakeDoorFrame(root.transform, new Vector3(0f, DoorH * 0.5f, hallD), false);
            FurnishBedroom(root.transform, bx0, bz0, bx1, bz1, wood, fabric, spots);
            PointLight(root.transform, new Vector3(0f, H - 0.3f, (bz0 + bz1) * 0.5f), 2.4f, 18f);
        }

        // volná místa i v chodbě
        spots.Add(new Vector3(0f, 0.05f, hallD * 0.35f));
        spots.Add(new Vector3(0f, 0.05f, hallD * 0.7f));

        var info = root.AddComponent<HouseInteriorInfo>();
        info.spots = spots;
        info.dishSpots = dishSpots;
        info.parkourStart = new Vector3(0f, -StairDrop, bz0);
        info.broomStart = new Vector3(-HallW * 0.5f + 0.5f, 0f, 5.2f);
        info.monsterStart = new Vector3(0f, 0.85f, hallD - 1f);
        info.exitDoor = exit.transform;
        info.height = H;

        return new BuiltRoom
        {
            root = root,
            exitDoor = exit.transform,
            floorRoot = root.transform,
            width = rx1 - lx0,
            depth = bz1,
            height = H,
            openFloorSpots = spots
        };
    }

    // ---------- rooms ----------

    // door: true = stěna s dveřmi, false = plná stěna, null = žádná (dodá ji sousední místnost)
    static void BuildBoxRoom(Transform parent, string name,
        float x0, float z0, float x1, float z1, float h,
        Color wall, Color floor, Color ceil,
        bool? doorS, bool? doorN, bool? doorW, bool? doorE)
    {
        var room = new GameObject(name).transform;
        room.SetParent(parent, false);
        float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
        float w = x1 - x0, d = z1 - z0;

        Box(room, "Floor", new Vector3(cx, -WallT * 0.5f, cz), new Vector3(w, WallT, d), floor);
        Box(room, "Ceil", new Vector3(cx, h + WallT * 0.5f, cz), new Vector3(w, WallT, d), ceil);

        Wall(room, "WallS", x0, z0, x1, z0, h, wall, doorS, true);
        Wall(room, "WallN", x0, z1, x1, z1, h, wall, doorN, true);
        Wall(room, "WallW", x0, z0, x0, z1, h, wall, doorW, false);
        Wall(room, "WallE", x1, z0, x1, z1, h, wall, doorE, false);
    }

    static void Wall(Transform p, string n, float x0, float z0, float x1, float z1, float h, Color c,
        bool? door, bool alongX)
    {
        if (door == null) return;

        float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
        float len = alongX ? x1 - x0 : z1 - z0;

        if (door == false)
        {
            Vector3 size = alongX ? new Vector3(len, h, WallT) : new Vector3(WallT, h, len);
            Box(p, n, new Vector3(cx, h * 0.5f, cz), size, c);
            return;
        }

        float side = (len - DoorW) * 0.5f;
        if (side > 0.05f)
        {
            float off = (DoorW + side) * 0.5f;
            Vector3 dir = alongX ? Vector3.right : Vector3.forward;
            Vector3 size = alongX ? new Vector3(side, h, WallT) : new Vector3(WallT, h, side);
            Vector3 mid = new Vector3(cx, h * 0.5f, cz);
            Box(p, n + "A", mid - dir * off, size, c);
            Box(p, n + "B", mid + dir * off, size, c);
        }
        // překlad nad dveřmi
        Vector3 top = alongX ? new Vector3(DoorW, h - DoorH, WallT) : new Vector3(WallT, h - DoorH, DoorW);
        Box(p, n + "Top", new Vector3(cx, (DoorH + h) * 0.5f, cz), top, c);
    }

    static void MakeDoorFrame(Transform p, Vector3 pos, bool alongZ)
    {
        Color frame = new Color(0.12f, 0.1f, 0.09f);
        float t = 0.16f;
        Vector3 dir = alongZ ? Vector3.forward : Vector3.right;
        Vector3 post = alongZ ? new Vector3(t, DoorH, 0.08f) : new Vector3(0.08f, DoorH, t);
        Vector3 beam = alongZ ? new Vector3(t, 0.08f, DoorW) : new Vector3(DoorW, 0.08f, t);
        Box(p, "FrameL", pos - dir * (DoorW * 0.5f), post, frame);
        Box(p, "FrameR", pos + dir * (DoorW * 0.5f), post, frame);
        Box(p, "FrameT", pos + Vector3.up * (DoorH * 0.5f), beam, frame);
    }

    static GameObject MakeDoorLeaf(Transform p, string name, Vector3 pos, Vector3 scale, Color c)
    {
        var go = Box(p, name, pos, scale, c);
        // bez collideru – interakce řeší HouseEntrySystem podle vzdálenosti
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        return go;
    }

    // ---------- furniture (u zdí, aby byl uprostřed prostor) ----------

    static void FurnishLiving(Transform p, float x0, float z0, float x1, float z1, Color wood, Color fabric, List<Vector3> spots)
    {
        float cx = (x0 + x1) * 0.5f;
        // gauč u severní stěny
        Box(p, "Sofa", new Vector3(cx, 0.35f, z1 - 0.6f), new Vector3(2.6f, 0.7f, 0.9f), fabric);
        Box(p, "SofaBack", new Vector3(cx, 0.75f, z1 - 0.25f), new Vector3(2.6f, 0.7f, 0.2f), fabric);
        // stolek a koberec
        Box(p, "Table", new Vector3(cx, 0.35f, z1 - 1.9f), new Vector3(1.2f, 0.08f, 0.65f), wood);
        Box(p, "Rug", new Vector3(cx, 0.02f, z1 - 1.9f), new Vector3(3.2f, 0.03f, 2.2f), new Color(0.45f, 0.15f, 0.15f));
        // TV skříňka
        Box(p, "TVStand", new Vector3(cx, 0.25f, z0 + 0.4f), new Vector3(1.8f, 0.5f, 0.45f), wood);
        Box(p, "TV", new Vector3(cx, 1.0f, z0 + 0.4f), new Vector3(1.5f, 0.85f, 0.08f), new Color(0.08f, 0.08f, 0.1f));
        // regál
        Box(p, "Shelf", new Vector3(x0 + 0.3f, 1.1f, (z0 + z1) * 0.5f), new Vector3(0.4f, 2.2f, 1.6f), wood);

        spots.Add(new Vector3(cx, 0.05f, (z0 + z1) * 0.5f - 0.5f));
        spots.Add(new Vector3(x1 - 1.2f, 0.05f, z0 + 1.4f));
        spots.Add(new Vector3(x0 + 1.3f, 0.05f, z0 + 1.6f));
    }

    static void FurnishKitchen(Transform p, float x0, float z0, float x1, float z1, Color wood, List<Vector3> spots, List<Vector3> dishSpots)
    {
        float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
        float len = (z1 - z0) - 1.6f;           // linka, vpředu místo na lednici
        float lineZ = z1 - 0.2f - len * 0.5f;
        Color cab = new Color(0.9f, 0.9f, 0.87f);
        Color top = new Color(0.22f, 0.22f, 0.25f);
        // linka podél východní stěny
        Box(p, "Cabinets", new Vector3(x1 - 0.45f, 0.45f, lineZ), new Vector3(0.65f, 0.9f, len), cab);
        Box(p, "Worktop", new Vector3(x1 - 0.45f, 0.92f, lineZ), new Vector3(0.7f, 0.06f, len + 0.05f), top);
        // dřez
        Box(p, "Sink", new Vector3(x1 - 0.45f, 0.98f, z1 - 0.7f), new Vector3(0.5f, 0.08f, 0.6f), new Color(0.7f, 0.75f, 0.8f));
        // lednice
        Box(p, "Fridge", new Vector3(x1 - 0.45f, 1.0f, z0 + 0.6f), new Vector3(0.7f, 2.0f, 0.8f), new Color(0.85f, 0.86f, 0.88f));
        // stůl uprostřed a židle
        Box(p, "KitchenTable", new Vector3(cx, 0.75f, cz), new Vector3(1.6f, 0.08f, 1.0f), wood);
        Box(p, "TableLeg", new Vector3(cx, 0.36f, cz), new Vector3(0.15f, 0.72f, 0.15f), wood);
        Box(p, "Chair", new Vector3(cx - 1.1f, 0.3f, cz), new Vector3(0.45f, 0.6f, 0.45f), wood);

        // talíře leží na lince (bez dřezu)
        for (int i = 0; i < 8; i++)
            dishSpots.Add(new Vector3(x1 - 0.55f, 0.98f, z1 - 1.3f - i * 0.5f));

        spots.Add(new Vector3(cx, 0.05f, z0 + 1.2f));
        spots.Add(new Vector3(x0 + 1.2f, 0.05f, z1 - 1.2f));
    }

    static void FurnishBedroom(Transform p, float x0, float z0, float x1, float z1, Color wood, Color fabric, List<Vector3> spots)
    {
        float cx = (x0 + x1) * 0.5f;
        Color cover = new Color(0.35f, 0.5f, 0.55f);
        // postel
        Box(p, "Bed", new Vector3(cx, 0.28f, z1 - 1.3f), new Vector3(2.0f, 0.35f, 2.4f), wood);
        Box(p, "Mattress", new Vector3(cx, 0.5f, z1 - 1.3f), new Vector3(1.9f, 0.2f, 2.3f), cover);
        Box(p, "Pillow", new Vector3(cx, 0.65f, z1 - 0.4f), new Vector3(1.4f, 0.15f, 0.4f), new Color(0.9f, 0.9f, 0.88f));
        // noční stolek a skříň
        Box(p, "Nightstand", new Vector3(cx - 1.4f, 0.3f, z1 - 0.4f), new Vector3(0.5f, 0.6f, 0.5f), wood);
        Box(p, "Wardrobe", new Vector3(x1 - 0.4f, 1.2f, (z0 + z1) * 0.5f), new Vector3(0.6f, 2.4f, 1.8f), wood);

        spots.Add(new Vector3(cx, 0.05f, z0 + 1.5f));
        spots.Add(new Vector3(x0 + 1.2f, 0.05f, z0 + 1.8f));
    }

    // ---------- schody do sklepa ----------

    static void BuildStairs(Transform parent, float z0, Color wall, Color ceil, Color wood)
    {
        var stairs = new GameObject("Stairs").transform;
        stairs.SetParent(parent, false);

        float run = StairLen / StairSteps, rise = StairDrop / StairSteps;
        for (int i = 0; i < StairSteps; i++)
        {
            float top = -(i + 1) * rise;
            float h = top + StairDrop + WallT;   // schod je plný až na úroveň sklepa
            var step = Box(stairs, "Step" + i, new Vector3(0f, top - h * 0.5f, z0 + (i + 0.5f) * run),
                new Vector3(HallW, h, run), wood);
            Object.Destroy(step.GetComponent<Collider>());
        }

        // neviditelná rampa, po které se dá hladce jít dolů i nahoru
        float len = Mathf.Sqrt(StairLen * StairLen + StairDrop * StairDrop);
        var rot = Quaternion.Euler(Mathf.Atan2(StairDrop, StairLen) * Mathf.Rad2Deg, 0f, 0f);
        Vector3 mid = new Vector3(0f, -StairDrop * 0.5f, z0 + StairLen * 0.5f);
        var ramp = Box(stairs, "Ramp", mid - rot * Vector3.up * 0.1f, new Vector3(HallW, 0.2f, len), wood);
        ramp.transform.localRotation = rot;
        ramp.GetComponent<Renderer>().enabled = false;

        // zdi a strop schodiště
        float wallH = H + StairDrop;
        for (int s = -1; s <= 1; s += 2)
            Box(stairs, "Wall", new Vector3(s * HallW * 0.5f, H - wallH * 0.5f, z0 + StairLen * 0.5f),
                new Vector3(WallT, wallH, StairLen), wall);
        Box(stairs, "Ceil", new Vector3(0f, H + WallT * 0.5f, z0 + StairLen * 0.5f),
            new Vector3(HallW, WallT, StairLen), ceil);

        PointLight(stairs, new Vector3(0f, H - 0.5f, z0 + StairLen * 0.5f), 2.4f, 14f);
    }

    static void BuildBasement(Transform parent, float x0, float z0, float x1, float z1, float h,
        Color wall, Color floor, Color ceil)
    {
        var basement = new GameObject("Basement").transform;
        basement.SetParent(parent, false);
        basement.localPosition = new Vector3(0f, -StairDrop, 0f);

        BuildBoxRoom(basement, "ParkourHall", x0, z0, x1, z1, h, wall, floor, ceil,
            doorS: null, doorN: false, doorW: false, doorE: false);

        // jižní stěna s otvorem na schodiště
        float open = HallW * 0.5f, openH = StairDrop + H;
        Box(basement, "WallSL", new Vector3((x0 - open) * 0.5f, h * 0.5f, z0), new Vector3(-open - x0, h, WallT), wall);
        Box(basement, "WallSR", new Vector3((x1 + open) * 0.5f, h * 0.5f, z0), new Vector3(x1 - open, h, WallT), wall);
        Box(basement, "WallSTop", new Vector3(0f, (openH + h) * 0.5f, z0), new Vector3(HallW, h - openH, WallT), wall);
    }

    // ---------- helpers ----------

    static Color WallColor(string type)
    {
        if (string.IsNullOrEmpty(type)) return new Color(0.86f, 0.81f, 0.72f);
        type = type.ToLowerInvariant();
        if (type.Contains("shop")) return new Color(0.80f, 0.70f, 0.60f);
        if (type.Contains("cottage") || type.Contains("villa")) return new Color(0.86f, 0.81f, 0.72f);
        if (type.Contains("apartment") || type.Contains("tenement")) return new Color(0.78f, 0.80f, 0.82f);
        return new Color(0.86f, 0.81f, 0.72f);
    }

    static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Mat(color);
        return go;
    }

    static void PointLight(Transform parent, Vector3 localPos, float intensity, float range)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.intensity = intensity;
        l.range = range;
        l.color = new Color(1f, 0.93f, 0.8f);
    }

    static Material Mat(Color c)
    {
        if (matCache.TryGetValue(c, out var m) && m != null) return m;
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(sh) { color = c };
        matCache[c] = m;
        return m;
    }
}

/// <summary>Metadata vygenerovaného interiéru (volná místa pro mise).</summary>
public class HouseInteriorInfo : MonoBehaviour
{
    public List<Vector3> spots = new List<Vector3>();
    public List<Vector3> dishSpots = new List<Vector3>();
    public Vector3 parkourStart = new Vector3(0f, 0f, 2.5f);
    public Vector3 broomStart = new Vector3(-1f, 0f, 5f);
    public Vector3 monsterStart = new Vector3(0f, 0.85f, 5f);
    public Transform exitDoor;
    public float height = 4.8f;
}