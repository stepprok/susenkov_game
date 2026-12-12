// Patří do složky Assets/Editor. Otevřeš v menu: Nástroje > Generátor zastávek
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class BusStopGenerator : EditorWindow
{
    Transform road;                         // jeden velký mesh silnice (i s případnými dětmi)
    readonly List<Vector3>[] areas = { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
    int drawing = -1;                       // která zóna se právě kreslí
    static readonly Color[] Colors = { Color.green, new Color(0.2f, 0.6f, 1f), new Color(0.8f, 0.4f, 1f) };

    // trojúhelníky silnice rozdělené do čtverců, ať je hledání rychlé
    readonly List<Vector3[]> tris = new List<Vector3[]>();
    readonly Dictionary<Vector2Int, List<int>> grid = new Dictionary<Vector2Int, List<int>>();
    const float Cell = 5f;

    GameObject prefab;                      // nepovinný vzhled zastávky
    int zoneChoice;                         // 0 = náhodná
    string stopName = "";
    float offset = 2f;                      // vzdálenost od kraje silnice
    Vector2 scroll;

    static readonly string[][] Names =
    {
        new[] { "Náměstí", "Pekárna", "U Parku", "Škola", "Nádraží", "U Mostu", "Tržnice", "Radnice" },
        new[] { "Továrna", "Sídliště", "U Řeky", "Hřiště", "Pošta", "Na Kopci", "Zahrady", "Sklady" },
        new[] { "Přístav", "Maják", "Lesní", "Vyhlídka", "Stará cihelna", "U Jezera", "Konečná", "Mlýn" },
    };

    [MenuItem("Nástroje/Generátor zastávek")]
    static void Open() => GetWindow<BusStopGenerator>("Zastávky");

    // ------------------------------------------------ pamatování nastavení
    static string Key(string k) => "busgen_" + Application.dataPath + "_" + k;

    static string Id(Object o) => o ? GlobalObjectId.GetGlobalObjectIdSlow(o).ToString() : "";

    static T FromId<T>(string s) where T : Object =>
        GlobalObjectId.TryParse(s, out var id) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as T : null;

    [System.Serializable] class Area { public List<Vector3> points; }

    void OnEnable()
    {
        road = FromId<Transform>(EditorPrefs.GetString(Key("road")));
        prefab = FromId<GameObject>(EditorPrefs.GetString(Key("prefab")));
        for (int i = 0; i < 3; i++)
        {
            var a = JsonUtility.FromJson<Area>(EditorPrefs.GetString(Key("area" + i), "{}"));
            areas[i].Clear();
            if (a != null && a.points != null) areas[i].AddRange(a.points);
        }
        SceneView.duringSceneGui += OnScene;
    }

    void OnDisable() => SceneView.duringSceneGui -= OnScene;

    void SaveSettings()
    {
        EditorPrefs.SetString(Key("road"), Id(road));
        EditorPrefs.SetString(Key("prefab"), Id(prefab));
        for (int i = 0; i < 3; i++)
            EditorPrefs.SetString(Key("area" + i), JsonUtility.ToJson(new Area { points = areas[i] }));
    }

    // ------------------------------------------------ KRESLENÍ ZÓN VE SCÉNĚ
    void OnScene(SceneView view)
    {
        for (int i = 0; i < 3; i++)
        {
            if (areas[i].Count == 0) continue;
            Handles.color = Colors[i];
            var line = areas[i].Select(p => p + Vector3.up * 2f).ToList();
            line.Add(line[0]);
            Handles.DrawAAPolyLine(6f, line.ToArray());
            Handles.Label(line[0], "ZÓNA " + (i + 1), EditorStyles.whiteLargeLabel);
        }

        if (drawing < 0) return;
        var e = Event.current;
        HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));   // klik neoznačuje objekty

        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Backspace && areas[drawing].Count > 0)
        {
            areas[drawing].RemoveAt(areas[drawing].Count - 1);
            SaveSettings(); e.Use(); view.Repaint();
        }
        if (e.type != EventType.MouseDown || e.button != 0 || e.alt) return;

        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        var plane = new Plane(Vector3.up, road ? road.position : Vector3.zero);
        if (Physics.Raycast(ray, out var hit, 100000f)) areas[drawing].Add(hit.point);
        else if (plane.Raycast(ray, out float dist)) areas[drawing].Add(ray.GetPoint(dist));
        SaveSettings(); e.Use(); view.Repaint();
    }

    static bool Inside(List<Vector3> poly, Vector3 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            if ((poly[i].z > p.z) != (poly[j].z > p.z) &&
                p.x < (poly[j].x - poly[i].x) * (p.z - poly[i].z) / (poly[j].z - poly[i].z) + poly[i].x)
                inside = !inside;
        return inside;
    }

    // ------------------------------------------------ OKNO
    void OnGUI()
    {
        var manager = FindFirstObjectByType<BusStopManager>(FindObjectsInactive.Include);
        if (!manager) { EditorGUILayout.HelpBox("Otevři scénu, kde je BusStopManager.", MessageType.Warning); return; }

        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUI.BeginChangeCheck();
        road = (Transform)EditorGUILayout.ObjectField("Silnice (mesh)", road, typeof(Transform), true);
        prefab = (GameObject)EditorGUILayout.ObjectField("Vzhled (nepovinné)", prefab, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck()) SaveSettings();

        for (int i = 0; i < 3; i++)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Zóna " + (i + 1) + ": " + areas[i].Count + " bodů");
            if (GUILayout.Button(drawing == i ? "Hotovo" : "Kreslit", GUILayout.Width(70)))
            {
                drawing = drawing == i ? -1 : i;
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("Smazat", GUILayout.Width(60))) { areas[i].Clear(); SaveSettings(); SceneView.RepaintAll(); }
            EditorGUILayout.EndHorizontal();
        }
        if (drawing >= 0)
            EditorGUILayout.HelpBox("Klikej ve scéně body kolem zóny " + (drawing + 1) + " (hranice veď středem řeky). Backspace smaže poslední bod.", MessageType.Info);

        zoneChoice = EditorGUILayout.Popup("Zóna", zoneChoice, new[] { "Náhodná", "1", "2", "3" });
        stopName = EditorGUILayout.TextField("Název (prázdné = sám)", stopName);
        offset = EditorGUILayout.Slider("Od kraje silnice (m)", offset, 0.5f, 8f);

        if (GUILayout.Button("VYGENEROVAT ZASTÁVKU", GUILayout.Height(34))) Generate(manager);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Zastávky (úpravy se uloží i do BusStopManageru)", EditorStyles.boldLabel);
        DrawList(manager);
        EditorGUILayout.EndScrollView();
    }

    void DrawList(BusStopManager manager)
    {
        var triggers = FindObjectsByType<BusStopTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var stops = manager.allStops ?? new BusStopInfo[0];

        for (int i = 0; i < stops.Length; i++)
        {
            var s = stops[i];
            if (s == null) continue;
            var t = triggers.FirstOrDefault(x => x.stopInfo != null && x.stopInfo.spawnPoint == s.spawnPoint);

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            string n = EditorGUILayout.DelayedTextField(s.stopName);
            int z = EditorGUILayout.IntPopup(Mathf.Clamp(s.worldIndex, 1, 3), new[] { "1", "2", "3" }, new[] { 1, 2, 3 }, GUILayout.Width(40));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(manager, "Úprava zastávky");
                s.stopName = n; s.worldIndex = z;
                Dirty(manager);
                if (t)
                {
                    Undo.RecordObject(t, "Úprava zastávky");
                    t.stopInfo.stopName = n; t.stopInfo.worldIndex = z;
                    Dirty(t);
                    var label = t.GetComponentInChildren<TextMesh>();
                    if (label) { Undo.RecordObject(label, "Úprava zastávky"); label.text = n; Dirty(label); }
                }
            }

            if (GUILayout.Button("Najít", GUILayout.Width(50)))
            {
                Object target = t ? t.gameObject : s.spawnPoint ? s.spawnPoint.gameObject : null;
                if (target) { Selection.activeObject = target; SceneView.FrameLastActiveSceneView(); }
            }
            bool delete = GUILayout.Button("X", GUILayout.Width(24));
            EditorGUILayout.EndHorizontal();

            if (delete)
            {
                Undo.RecordObject(manager, "Smazání zastávky");
                manager.allStops = stops.Where((_, j) => j != i).ToArray();
                Dirty(manager);
                if (t) Undo.DestroyObjectImmediate(t.gameObject);
                break;
            }
        }
    }

    static void Dirty(Component c)
    {
        EditorUtility.SetDirty(c);
        PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
    }

    // ------------------------------------------------ GENEROVÁNÍ
    void Generate(BusStopManager manager)
    {
        if (Application.isPlaying) { ShowNotification(new GUIContent("Nejdřív zastav hru")); return; }

        var zones = Enumerable.Range(0, 3).Where(i => areas[i].Count >= 3 && (zoneChoice == 0 || zoneChoice == i + 1)).ToList();
        if (!road || zones.Count == 0) { ShowNotification(new GUIContent("Nastav silnici a nakresli zónu")); return; }
        int zone = zones[Random.Range(0, zones.Count)];
        drawing = -1;

        if (!FindPlace(manager, areas[zone], out Vector3 pos, out Vector3 onRoad, out Vector3 along))
        {
            ShowNotification(new GUIContent("Volné místo nenalezeno, zkus to znovu"));
            return;
        }

        string name = stopName.Trim();
        if (name == "")
        {
            var used = new HashSet<string>((manager.allStops ?? new BusStopInfo[0]).Where(s => s != null).Select(s => s.stopName));
            var free = Names[zone].Where(n => !used.Contains(n)).ToList();
            name = free.Count > 0 ? free[Random.Range(0, free.Count)] : "Zastávka " + (used.Count + 1);
        }

        Vector3 toRoad = onRoad - pos; toRoad.y = 0;
        var look = Quaternion.LookRotation(toRoad.normalized);

        var go = new GameObject("Zastavka_" + name);
        go.transform.SetPositionAndRotation(pos, look);

        if (prefab)
        {
            var model = PrefabUtility.IsPartOfPrefabAsset(prefab)
                ? (GameObject)PrefabUtility.InstantiatePrefab(prefab)
                : Instantiate(prefab);
            model.transform.SetParent(go.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // okopírovaná existující zastávka nesmí mít druhý trigger
            foreach (var old in model.GetComponentsInChildren<BusStopTrigger>(true)) DestroyImmediate(old);
        }
        else BuildSimpleModel(go.transform, name);

        Transform spawn = Child(go.transform, "SpawnPoint", pos + look * new Vector3(1.8f, 1.1f, 0f), look);
        Transform bus = Child(go.transform, "BusPoint", onRoad, Quaternion.LookRotation(along));

        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0, 1.5f, 0);
        box.size = new Vector3(6, 3, 6);

        var sample = FindFirstObjectByType<BusStopTrigger>();   // nastavení podle tvé stávající zastávky
        var trigger = go.AddComponent<BusStopTrigger>();
        trigger.stopInfo = new BusStopInfo { stopName = name, worldIndex = zone + 1, spawnPoint = spawn };
        trigger.busPoint = bus;
        if (sample && sample != trigger)
        {
            trigger.promptUI = sample.promptUI;
            trigger.key = sample.key;
            trigger.requireKey = sample.requireKey;
        }

        Undo.RegisterCreatedObjectUndo(go, "Nová zastávka");
        Undo.RecordObject(manager, "Nová zastávka");
        var list = (manager.allStops ?? new BusStopInfo[0]).ToList();
        list.Add(new BusStopInfo { stopName = name, worldIndex = zone + 1, spawnPoint = spawn });
        manager.allStops = list.ToArray();
        Dirty(manager);

        stopName = "";
        Selection.activeGameObject = go;
        SceneView.FrameLastActiveSceneView();
    }

    static Vector2Int CellOf(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));

    void ReadRoad()
    {
        tris.Clear(); grid.Clear();
        foreach (var f in road.GetComponentsInChildren<MeshFilter>())
        {
            if (!f.sharedMesh) continue;
            var v = f.sharedMesh.vertices.Select(p => f.transform.TransformPoint(p)).ToArray();
            var idx = f.sharedMesh.triangles;
            for (int i = 0; i < idx.Length; i += 3)
            {
                Vector3 a = v[idx[i]], b = v[idx[i + 1]], c = v[idx[i + 2]];
                if (Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y) < 0.7f) continue;   // jen vodorovné plochy
                var min = CellOf(Mathf.Min(a.x, b.x, c.x), Mathf.Min(a.z, b.z, c.z));
                var max = CellOf(Mathf.Max(a.x, b.x, c.x), Mathf.Max(a.z, b.z, c.z));
                for (int x = min.x; x <= max.x; x++)
                    for (int y = min.y; y <= max.y; y++)
                    {
                        var key = new Vector2Int(x, y);
                        if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                        list.Add(tris.Count);
                    }
                tris.Add(new[] { a, b, c });
            }
        }
    }

    bool OnRoad(Vector3 p)
    {
        if (!grid.TryGetValue(CellOf(p.x, p.z), out var list)) return false;
        foreach (int i in list)
        {
            var t = tris[i];
            float d1 = Side(p, t[0], t[1]), d2 = Side(p, t[1], t[2]), d3 = Side(p, t[2], t[0]);
            bool neg = d1 < -0.001f || d2 < -0.001f || d3 < -0.001f;
            bool posi = d1 > 0.001f || d2 > 0.001f || d3 > 0.001f;
            if (!(neg && posi)) return true;
        }
        return false;
    }

    static float Side(Vector3 p, Vector3 a, Vector3 b) => (p.x - b.x) * (a.z - b.z) - (a.x - b.x) * (p.z - b.z);

    // kolik metrů se dá od bodu jít daným směrem, než silnice skončí
    float Run(Vector3 from, Vector3 dir)
    {
        float d = 0f;
        while (d < 30f && OnRoad(from + dir * (d + 0.5f))) d += 0.5f;
        return d;
    }

    bool FindPlace(BusStopManager manager, List<Vector3> area, out Vector3 pos, out Vector3 onRoad, out Vector3 along)
    {
        pos = onRoad = along = Vector3.zero;
        ReadRoad();
        Physics.SyncTransforms();
        var inZone = tris.Where(t => Inside(area, (t[0] + t[1] + t[2]) / 3f)).ToList();
        if (inZone.Count == 0) return false;

        // větší trojúhelníky se vybírají častěji, aby byl výběr rovnoměrný po silnici
        var sums = new float[inZone.Count];
        float total = 0f;
        for (int i = 0; i < inZone.Count; i++)
        {
            var t = inZone[i];
            total += Vector3.Cross(t[1] - t[0], t[2] - t[0]).magnitude;
            sums[i] = total;
        }

        for (int attempt = 0; attempt < 300; attempt++)
        {
            int n = System.Array.BinarySearch(sums, Random.value * total);
            var tri = inZone[Mathf.Min(n < 0 ? ~n : n, inZone.Count - 1)];
            float u = Random.value, v = Random.value;
            if (u + v > 1f) { u = 1f - u; v = 1f - v; }
            Vector3 p = tri[0] + (tri[1] - tri[0]) * u + (tri[2] - tri[0]) * v;

            // směr silnice = směr, kterým se po ní dá jít nejdál
            float best = 0f;
            for (int a = 0; a < 180; a += 10)
            {
                var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                float len = Run(p, d) + Run(p, -d);
                if (len > best) { best = len; along = d; }
            }
            if (best < 15f) continue;

            Vector3 side = Vector3.Cross(Vector3.up, along) * (Random.value < 0.5f ? -1 : 1);
            float toEdge = Run(p, side), width = toEdge + Run(p, -side);
            if (width > 25f) continue;   // křižovatka nebo náměstí

            onRoad = p + side * (toEdge - width * 0.5f);
            pos = p + side * (toEdge + offset);
            if (!Inside(area, pos)) continue;

            // celé místo pro zastávku musí být mimo silnici
            if (OnRoad(pos) || OnRoad(pos + along * 2.5f) || OnRoad(pos - along * 2.5f)) continue;

            float roadY = onRoad.y;
            var hits = Physics.RaycastAll(pos + Vector3.up * 20f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => Mathf.Abs(h.point.y - roadY)).ToArray();
            pos.y = hits.Length > 0 ? hits[0].point.y : roadY;
            if (Mathf.Abs(pos.y - roadY) > 2f) continue;

            if (Physics.CheckBox(pos + Vector3.up * 1.7f, new Vector3(1.5f, 1.2f, 1.5f), Quaternion.LookRotation(along), ~0, QueryTriggerInteraction.Ignore))
                continue;   // stojí tam budova, strom...

            Vector3 at = pos;
            if (manager.allStops != null && manager.allStops.Any(s => s != null && s.spawnPoint && Vector3.Distance(s.spawnPoint.position, at) < 20f))
                continue;   // moc blízko jiné zastávky

            return true;
        }
        return false;
    }

    static Transform Child(Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        var t = new GameObject(name).transform;
        t.SetPositionAndRotation(pos, rot);
        t.SetParent(parent, true);
        return t;
    }

    static void BuildSimpleModel(Transform parent, string name)
    {
        Part(parent, PrimitiveType.Cylinder, new Vector3(-1.2f, 1.3f, 0), new Vector3(0.12f, 1.3f, 0.12f));
        Part(parent, PrimitiveType.Cube, new Vector3(-1.2f, 2.8f, 0), new Vector3(1.8f, 0.5f, 0.1f));
        Part(parent, PrimitiveType.Cube, new Vector3(0, 0.5f, -0.6f), new Vector3(1.8f, 0.12f, 0.5f));   // lavička

        var text = new GameObject("Nazev").AddComponent<TextMesh>();
        text.transform.SetParent(parent, false);
        text.transform.localPosition = new Vector3(-1.2f, 3.3f, 0);
        text.transform.localRotation = Quaternion.Euler(0, 180, 0);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
        text.text = name;
        text.anchor = TextAnchor.MiddleCenter;
        text.fontSize = 64;
        text.characterSize = 0.07f;
    }

    static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale)
    {
        var g = GameObject.CreatePrimitive(type);
        DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
    }
}