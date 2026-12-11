// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Dec 2026. It was then tested in Unity
// by Phoenix Toon. Editor tool that builds the Broadway level for the final.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Builds the final-exam level in a NEW scene (Assets/Venator/Scenes/Broadway.unity). The proof-of-concept
/// scene is not touched, so it stays as a fallback.
///
/// Menu: Venator > Build Final Level (Broadway)
/// Run Weeks 02, 03 and 04 first (the prefabs it uses must exist).
///
/// Layout (north is +Z):
///   Broadway: one long street, x -14..14, z 0..96, start at the south end.
///   Four districts, two on each side. Each has an IN door and an OUT door onto Broadway, a walled arena, and a Hag.
///     south row:  HOTEL (west)      HARBOR (east)
///     north row:  CHINATOWN (west)  THEATER (east)
///   Clock Tower at the north end (z 96..128). A gate stays shut until all four district Hags are banished.
///   Inside, ramps climb 30 m to the roof, where the final Brine Hag waits.
/// Safe to run again.
/// </summary>
public static class VenatorFinalSetup
{
    const string Root = "Assets/Venator";
    const string PrefabDir = Root + "/Prefabs";
    const string MatDir = Root + "/Materials";
    const string SceneDir = Root + "/Scenes";
    const string ScenePath = SceneDir + "/Broadway.unity";

    static Transform greybox;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    class District
    {
        public string id, name, hagName;
        public int number;
        public float side;     // -1 west, +1 east
        public float z0;       // south edge of the block
        public Color wall, floor, accent;
        public int weapon;     // WeaponType index
        public float hp, swipe, spit, speed;
        public bool slamFromStart;
        public float spitSpeed;
    }

    static readonly District[] Districts =
    {
        new District { id = "boss_hotel",     name = "HOTEL",     hagName = "AMBER BRINE HAG",   number = 1, side = -1, z0 = 0,
            wall = new Color(0.30f, 0.20f, 0.13f), floor = new Color(0.20f, 0.13f, 0.09f), accent = new Color(1f, 0.62f, 0.15f),
            weapon = (int)WeaponType.Shotgun,    hp = 300f, swipe = 16f, spit = 10f, speed = 3.4f, slamFromStart = true,  spitSpeed = 14f },
        new District { id = "boss_harbor",    name = "HARBOR",    hagName = "AZURE BRINE HAG",   number = 2, side = 1,  z0 = 0,
            wall = new Color(0.12f, 0.22f, 0.30f), floor = new Color(0.10f, 0.15f, 0.20f), accent = new Color(0.2f, 0.65f, 1f),
            weapon = (int)WeaponType.Smg,        hp = 350f, swipe = 18f, spit = 12f, speed = 3.6f, slamFromStart = false, spitSpeed = 14f },
        new District { id = "boss_chinatown", name = "CHINATOWN", hagName = "CRIMSON BRINE HAG", number = 3, side = -1, z0 = 48,
            wall = new Color(0.32f, 0.08f, 0.08f), floor = new Color(0.17f, 0.07f, 0.07f), accent = new Color(1f, 0.15f, 0.12f),
            weapon = (int)WeaponType.HandCannon, hp = 420f, swipe = 20f, spit = 12f, speed = 4.6f, slamFromStart = false, spitSpeed = 15f },
        new District { id = "boss_theater",   name = "THEATER",   hagName = "VIOLET BRINE HAG",  number = 4, side = 1,  z0 = 48,
            wall = new Color(0.22f, 0.10f, 0.30f), floor = new Color(0.13f, 0.07f, 0.18f), accent = new Color(0.7f, 0.25f, 1f),
            weapon = (int)WeaponType.BurstRifle, hp = 480f, swipe = 22f, spit = 16f, speed = 3.8f, slamFromStart = false, spitSpeed = 21f },
    };

    // ------------------------------------------------------------------ entry point
    [MenuItem("Venator/Build Final Level (Broadway)", priority = 4)]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("VENATOR", "Stop Play mode first, then run this again.", "OK");
            return;
        }
        string[] needed = { "Player", "Grim", "BrineHag", "Wardlight", "Pickup_Bolts", "Pickup_Vitality", "Pickup_Aether", "Pickup_Marks" };
        foreach (var n in needed)
        {
            if (!File.Exists($"{PrefabDir}/{n}.prefab"))
            {
                EditorUtility.DisplayDialog("VENATOR", $"{n}.prefab is missing. Run Venator > Build Week 02, 03 and 04 first.", "OK");
                return;
            }
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureFolder(MatDir);
        EnsureFolder(SceneDir);
        mats.Clear();

        var playerPrefab = LoadPrefab("Player");
        var grimPrefab = LoadPrefab("Grim");
        var hagPrefab = LoadPrefab("BrineHag");
        var wardlightPrefab = LoadPrefab("Wardlight");
        var bolts = LoadPrefab("Pickup_Bolts");
        var vitality = LoadPrefab("Pickup_Vitality");
        var aether = LoadPrefab("Pickup_Aether");
        var marks = LoadPrefab("Pickup_Marks");

        TunePlayerPrefab();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go.GetComponent<Camera>() != null) Object.DestroyImmediate(go); // the player brings a camera
            else if (go.TryGetComponent(out Light sun))
            {
                go.name = "Moonlight";
                go.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                sun.color = new Color(0.55f, 0.65f, 0.9f);
                sun.intensity = 0.12f;
                sun.shadows = LightShadows.None;
            }
        }

        var gbRoot = new GameObject("Broadway Greybox");
        gbRoot.AddComponent<NavMeshSurface>();
        gbRoot.AddComponent<NavMeshBaker>();
        greybox = gbRoot.transform;

        var pickupRoot = new GameObject("Pickups").transform;
        var grimRoot = new GameObject("Grims").transform;
        var wardRoot = new GameObject("Wardlights").transform;
        var bossRoot = new GameObject("Bosses").transform;
        var zoneRoot = new GameObject("Zones").transform;

        BuildBroadway();
        foreach (var d in Districts) BuildDistrict(d);
        GameObject gate = BuildTower();

        // ---- player
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 6f), Quaternion.identity);

        // ---- wardlights
        int wl = 0;
        void Ward(Vector3 pos)
        {
            wl++;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(wardlightPrefab, wardRoot);
            go.transform.position = pos;
            go.name = $"Wardlight {wl:00}";
            var so = new SerializedObject(go.GetComponent<Wardlight>());
            so.FindProperty("id").stringValue = $"wardlight_{wl:00}";
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        Ward(new Vector3(-6f, 0f, 9f));        // start of Broadway
        Ward(new Vector3(6f, 0f, 47f));        // middle of Broadway
        Ward(new Vector3(-6f, 0f, 86f));       // before the tower
        foreach (var d in Districts) Ward(new Vector3(d.side * 34f, 0f, d.z0 + 12f)); // arena entrance of each district
        Ward(new Vector3(-11.5f, 0f, 100.5f)); // tower base
        Ward(new Vector3(-11.5f, 30f, 100.5f));// tower top, before the final fight

        // ---- Grims
        void Grims(params Vector3[] spots)
        {
            foreach (var p in spots)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(grimPrefab, grimRoot);
                g.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }
        Grims(new Vector3(-4f, 0f, 22f), new Vector3(5f, 0f, 30f), new Vector3(-6f, 0f, 38f),
              new Vector3(6f, 0f, 58f), new Vector3(-5f, 0f, 68f), new Vector3(4f, 0f, 78f));
        foreach (var d in Districts)
        {
            float s = d.side, z = d.z0;
            Grims(new Vector3(s * 38f, 0f, z + 10f), new Vector3(s * 41f, 0f, z + 36f),
                  new Vector3(s * 47f, 0f, z + 14f), new Vector3(s * 44f, 0f, z + 26f));
        }
        Grims(new Vector3(0f, 30f, 108f), new Vector3(6f, 30f, 118f));

        // ---- bosses
        foreach (var d in Districts) PlaceBoss(hagPrefab, bossRoot, d);
        PlaceFinalBoss(hagPrefab, bossRoot);

        // ---- pickups
        void Pick(GameObject prefab, Vector3 pos, int amount)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pickupRoot);
            go.transform.position = pos + Vector3.up * 0.7f;
            var pk = go.GetComponent<Pickup>();
            if (pk != null) pk.amount = amount;
        }
        Pick(bolts, new Vector3(5f, 0f, 14f), 12);
        Pick(vitality, new Vector3(-5f, 0f, 44f), 25);
        Pick(bolts, new Vector3(-4f, 0f, 60f), 12);
        Pick(aether, new Vector3(4f, 0f, 70f), 20);
        Pick(vitality, new Vector3(5f, 0f, 84f), 25);
        foreach (var d in Districts)
        {
            float s = d.side, z = d.z0;
            Pick(bolts, new Vector3(s * 24f, 0f, z + 4f), 12);
            Pick(marks, new Vector3(s * 24f, 0f, z + 44f), 10);
            Pick(vitality, new Vector3(s * 36f, 0f, z + 20f), 25);
            Pick(bolts, new Vector3(s * 40f, 0f, z + 40f), 12);
            Pick(aether, new Vector3(s * 52f, 0f, z + 6f), 20);
            Pick(vitality, new Vector3(s * 52f, 0f, z + 42f), 30);   // near the boss
            Pick(bolts, new Vector3(s * 56f, 0f, z + 8f), 14);
        }
        Pick(bolts, new Vector3(11.5f, 7.5f, 100.5f), 12);
        Pick(vitality, new Vector3(11.5f, 15f, 123.5f), 25);
        Pick(bolts, new Vector3(-11.5f, 22.5f, 123.5f), 12);
        Pick(vitality, new Vector3(-6f, 30f, 108f), 30);
        Pick(vitality, new Vector3(8f, 30f, 104f), 30);
        Pick(bolts, new Vector3(-6f, 30f, 120f), 20);
        Pick(bolts, new Vector3(10f, 30f, 120f), 20);

        // ---- zones (HUD names)
        void Zone(string name, int number, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Zone " + name);
            go.transform.SetParent(zoneRoot, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var z = go.AddComponent<DistrictZone>();
            z.zoneName = name;
            z.districtNumber = number;
        }
        Zone("BROADWAY", 0, new Vector3(0f, 5f, 48f), new Vector3(28f, 14f, 96f));
        foreach (var d in Districts)
            Zone(d.name, d.number, new Vector3(d.side * 38f, 5f, d.z0 + 24f), new Vector3(48f, 14f, 48f));
        Zone("CLOCK TOWER", 5, new Vector3(0f, 17f, 112f), new Vector3(30f, 40f, 30f));

        // ---- game systems
        var systems = new GameObject("Game Systems");
        var dm = systems.AddComponent<DistrictManager>();
        dm.districtNumber = 0;
        dm.districtName = "BROADWAY";
        dm.grimPrefab = grimPrefab.GetComponent<EnemyAI>();
        systems.AddComponent<SaveSystem>();
        var progress = systems.AddComponent<BossProgress>();
        progress.towerGate = gate;
        progress.bossesRequired = Districts.Length;
        systems.AddComponent<GameManager>();

        // ---- save, build settings, clear the old save (it belongs to the old scene)
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "VENATOR";
        PlayerSettings.companyName = "Toonz";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        VenatorWeek03Setup.DeleteSave();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeGameObject = player;
        Debug.Log("<b>VENATOR:</b> Broadway built at " + ScenePath + " and set as the only scene in Build Settings. Press Play. " +
                  "Run Venator > Build Windows EXE when you are happy with it.");
    }

    // ------------------------------------------------------------------ player prefab tweak
    static void TunePlayerPrefab()
    {
        string path = PrefabDir + "/Player.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var weapons = contents.GetComponent<WeaponController>();
            if (weapons != null)
            {
                weapons.maxReserve = 150;
                weapons.startingReserve = 60;
            }
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    // ------------------------------------------------------------------ bosses
    static void PlaceBoss(GameObject prefab, Transform parent, District d)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = d.hagName;
        float yaw = d.side > 0 ? 270f : 90f; // face back toward Broadway
        float y = d.id == "boss_theater" ? 1.3f : 0.1f; // the Theater Hag stands on the stage
        go.transform.SetPositionAndRotation(new Vector3(d.side * 56f, y, d.z0 + 24f), Quaternion.Euler(0f, yaw, 0f));

        var hp = go.GetComponent<EnemyHealth>();
        hp.maxHealth = d.hp;
        var boss = go.GetComponent<BossAI>();
        boss.displayName = d.hagName;
        boss.bossId = d.id;
        boss.isFinal = false;
        boss.tint = d.accent;
        boss.tintModel = true;
        boss.rewardWeapon = d.weapon;
        boss.slamFromStart = d.slamFromStart;
        boss.swipeDamage = d.swipe;
        boss.spitDamage = d.spit;
        boss.spitSpeed = d.spitSpeed;
        boss.chaseSpeed = d.speed;
        boss.activateRange = 20f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hp);
        PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
    }

    static void PlaceFinalBoss(GameObject prefab, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = "THE BRINE HAG (final)";
        go.transform.SetPositionAndRotation(new Vector3(6f, 30.1f, 116f), Quaternion.Euler(0f, 200f, 0f));

        var hp = go.GetComponent<EnemyHealth>();
        hp.maxHealth = 800f;
        var boss = go.GetComponent<BossAI>();
        boss.displayName = "THE BRINE HAG";
        boss.bossId = "boss_final";
        boss.isFinal = true;
        boss.tint = new Color(0.35f, 1f, 0.55f);
        boss.tintModel = false;
        boss.rewardWeapon = -1;
        boss.slamFromStart = true;
        boss.swipeDamage = 25f;
        boss.spitDamage = 16f;
        boss.slamDamage = 30f;
        boss.chaseSpeed = 4.0f;
        boss.activateRange = 18f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hp);
        PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
    }

    // ------------------------------------------------------------------ Broadway
    static void BuildBroadway()
    {
        var road = Mat("M_Road", new Color(0.13f, 0.13f, 0.15f));
        var wall = Mat("M_BroadwayWall", new Color(0.16f, 0.17f, 0.22f));
        var prop = Mat("M_Wreck", new Color(0.10f, 0.10f, 0.12f));
        var crate = Mat("M_Crate", new Color(0.30f, 0.21f, 0.12f));

        Block("Broadway", new Vector3(0f, -0.5f, 49f), new Vector3(28f, 1f, 98f), road); // runs under the tower door too
        Block("Broadway South Wall", new Vector3(0f, 5f, -1f), new Vector3(32f, 10f, 2f), wall);

        // wrecked cars and barricades leave a gap in the middle so the street is always passable
        void Car(float x, float z, float yaw) => Block("Wrecked Car", new Vector3(x, 0.7f, z), new Vector3(2.2f, 1.4f, 4.4f), prop, new Vector3(0f, yaw, 0f));
        Car(-9f, 16f, 8f); Car(8f, 27f, -12f); Car(-8f, 36f, 4f); Car(9f, 55f, 15f);
        Car(-9f, 64f, -6f); Car(7f, 74f, 10f); Car(-8f, 82f, 0f);
        Block("Barricade", new Vector3(-9f, 0.6f, 44f), new Vector3(8f, 1.2f, 0.6f), crate);
        Block("Barricade", new Vector3(9f, 0.6f, 50f), new Vector3(8f, 1.2f, 0.6f), crate);
        Block("Barricade", new Vector3(-8f, 0.6f, 90f), new Vector3(10f, 1.2f, 0.6f), crate);

        // a few dying street lamps: long dark gaps between them
        Color lamp = new Color(1f, 0.72f, 0.4f);
        StreetLamp(new Vector3(-12.5f, 0f, 20f), lamp);
        StreetLamp(new Vector3(12.5f, 0f, 34f), lamp);
        StreetLamp(new Vector3(-12.5f, 0f, 58f), lamp);
        StreetLamp(new Vector3(12.5f, 0f, 70f), lamp);
        StreetLamp(new Vector3(-12.5f, 0f, 78f), lamp);
    }

    static void StreetLamp(Vector3 pos, Color color)
    {
        var post = Mat("M_LampPost", new Color(0.05f, 0.05f, 0.07f));
        var flame = Mat("M_LampFlame", new Color(1f, 0.75f, 0.35f), 4f);
        var p = Block("Street Lamp Post", pos + Vector3.up * 2.2f, new Vector3(0.2f, 4.4f, 0.2f), post);
        var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        f.name = "Street Lamp Flame";
        Object.DestroyImmediate(f.GetComponent<Collider>());
        f.transform.SetParent(greybox, false);
        f.transform.position = pos + Vector3.up * 4.5f;
        f.transform.localScale = Vector3.one * 0.35f;
        f.GetComponent<Renderer>().sharedMaterial = flame;
        PointLight(f.transform, Vector3.zero, color, 12f, 3f, 0.55f, 0.15f);
    }

    // ------------------------------------------------------------------ districts
    static void BuildDistrict(District d)
    {
        float s = d.side, z0 = d.z0;
        var wall = Mat("M_Wall_" + d.name, d.wall);
        var floor = Mat("M_Floor_" + d.name, d.floor);
        var glow = Mat("M_Glow_" + d.name, d.accent, 3f);
        float cx = s * 38f;           // block centre x
        float cz = z0 + 24f;

        // floor, outer walls, Broadway-side wall with an IN and an OUT door
        Block(d.name + " Floor", new Vector3(cx, -0.5f, cz), new Vector3(48f, 1f, 48f), floor);
        Block(d.name + " Outer Wall", new Vector3(s * 63f, 6f, cz), new Vector3(2f, 12f, 52f), wall);
        Block(d.name + " South Wall", new Vector3(cx + s * 2f, 6f, z0 - 1f), new Vector3(52f, 12f, 2f), wall);
        Block(d.name + " North Wall", new Vector3(cx + s * 2f, 6f, z0 + 49f), new Vector3(52f, 12f, 2f), wall);
        Block(d.name + " Door Post A", new Vector3(s * 15f, 5f, z0 + 1f), new Vector3(2f, 10f, 2f), wall);
        Block(d.name + " Door Wall", new Vector3(s * 15f, 5f, z0 + 24f), new Vector3(2f, 10f, 32f), wall);
        Block(d.name + " Door Post B", new Vector3(s * 15f, 5f, z0 + 47f), new Vector3(2f, 10f, 2f), wall);
        // door lintels
        Block(d.name + " IN Lintel", new Vector3(s * 15f, 8.5f, z0 + 5f), new Vector3(2f, 3f, 6f), wall);
        Block(d.name + " OUT Lintel", new Vector3(s * 15f, 8.5f, z0 + 43f), new Vector3(2f, 3f, 6f), wall);
        // the building between the two halls
        Block(d.name + " Building", new Vector3(s * 23f, 6f, z0 + 24f), new Vector3(14f, 12f, 32f), wall);
        // glowing door signs
        Block(d.name + " IN Sign", new Vector3(s * 13.8f, 7.2f, z0 + 5f), new Vector3(0.3f, 0.7f, 4f), glow);
        Block(d.name + " OUT Sign", new Vector3(s * 13.8f, 7.2f, z0 + 43f), new Vector3(0.3f, 0.7f, 4f), glow);

        // lights in the halls and arena
        PointLight(greybox, new Vector3(s * 22f, 3.5f, z0 + 4f), d.accent, 11f, 2.2f, 0.5f, 0.2f);
        PointLight(greybox, new Vector3(s * 22f, 3.5f, z0 + 44f), d.accent, 11f, 2.2f, 0.5f, 0.2f);
        PointLight(greybox, new Vector3(s * 38f, 6f, z0 + 12f), d.accent, 16f, 2.4f, 0.35f, 0f);
        PointLight(greybox, new Vector3(s * 38f, 6f, z0 + 36f), d.accent, 16f, 2.4f, 0.35f, 0f);
        PointLight(greybox, new Vector3(s * 55f, 7f, z0 + 24f), d.accent, 22f, 3.2f, 0.45f, 0.1f); // boss light

        switch (d.name)
        {
            case "HOTEL": HotelProps(d, wall); break;
            case "HARBOR": HarborProps(d); break;
            case "CHINATOWN": ChinatownProps(d, glow); break;
            case "THEATER": TheaterProps(d, wall, floor); break;
        }
    }

    static void HotelProps(District d, Material wall)
    {
        float s = d.side, z0 = d.z0;
        var wood = Mat("M_HotelWood", new Color(0.28f, 0.17f, 0.10f));
        var sofa = Mat("M_HotelSofa", new Color(0.35f, 0.10f, 0.10f));
        // room partitions with gaps
        Block("Partition", new Vector3(s * 38f, 2.5f, z0 + 8f), new Vector3(0.6f, 5f, 8f), wall);
        Block("Partition", new Vector3(s * 38f, 2.5f, z0 + 26f), new Vector3(0.6f, 5f, 10f), wall);
        Block("Partition", new Vector3(s * 46f, 2.5f, z0 + 18f), new Vector3(0.6f, 5f, 12f), wall);
        Block("Partition", new Vector3(s * 46f, 2.5f, z0 + 40f), new Vector3(0.6f, 5f, 8f), wall);
        Block("Partition", new Vector3(s * 52f, 2.5f, z0 + 33f), new Vector3(10f, 5f, 0.6f), wall);
        // furniture to hide behind
        Block("Sofa", new Vector3(s * 35f, 0.5f, z0 + 18f), new Vector3(1.6f, 1f, 4f), sofa);
        Block("Sofa", new Vector3(s * 42f, 0.5f, z0 + 34f), new Vector3(4f, 1f, 1.6f), sofa);
        Block("Reception Desk", new Vector3(s * 50f, 0.6f, z0 + 12f), new Vector3(2f, 1.2f, 8f), wood);
        Block("Wardrobe", new Vector3(s * 58f, 1.5f, z0 + 6f), new Vector3(2f, 3f, 3f), wood);
        Block("Wardrobe", new Vector3(s * 58f, 1.5f, z0 + 42f), new Vector3(2f, 3f, 3f), wood);
    }

    static void HarborProps(District d)
    {
        float s = d.side, z0 = d.z0;
        var crate = Mat("M_HarborCrate", new Color(0.22f, 0.28f, 0.30f));
        var rust = Mat("M_HarborContainer", new Color(0.35f, 0.15f, 0.10f));
        var water = Mat("M_HarborWater", new Color(0.04f, 0.10f, 0.16f), 0.4f);
        // shipping containers form lanes
        Block("Container", new Vector3(s * 38f, 1.4f, z0 + 14f), new Vector3(2.6f, 2.8f, 9f), rust);
        Block("Container", new Vector3(s * 44f, 1.4f, z0 + 32f), new Vector3(2.6f, 2.8f, 9f), crate);
        Block("Container", new Vector3(s * 50f, 1.4f, z0 + 16f), new Vector3(9f, 2.8f, 2.6f), rust);
        Block("Container", new Vector3(s * 40f, 1.4f, z0 + 40f), new Vector3(9f, 2.8f, 2.6f), crate);
        // crate stacks
        Block("Crate", new Vector3(s * 34f, 0.8f, z0 + 24f), new Vector3(1.6f, 1.6f, 1.6f), crate);
        Block("Crate", new Vector3(s * 35.8f, 0.8f, z0 + 24f), new Vector3(1.6f, 1.6f, 1.6f), crate);
        Block("Crate", new Vector3(s * 35f, 2.4f, z0 + 24f), new Vector3(1.6f, 1.6f, 1.6f), crate);
        Block("Crate", new Vector3(s * 48f, 0.8f, z0 + 40f), new Vector3(1.6f, 1.6f, 1.6f), crate);
        // dark water along the back wall (decoration, set a little below the floor so nobody walks on it)
        Block("Harbor Water", new Vector3(s * 60.5f, 0.03f, z0 + 24f), new Vector3(3f, 0.06f, 40f), water);
    }

    static void ChinatownProps(District d, Material glow)
    {
        float s = d.side, z0 = d.z0;
        var red = Mat("M_ChinaStall", new Color(0.40f, 0.06f, 0.06f));
        var gold = Mat("M_ChinaGold", new Color(0.75f, 0.55f, 0.10f), 1.5f);
        var dark = Mat("M_ChinaWood", new Color(0.12f, 0.06f, 0.05f));
        // market stalls
        void Stall(float x, float z)
        {
            Block("Stall Counter", new Vector3(s * x, 0.6f, z), new Vector3(3f, 1.2f, 1.6f), dark);
            Block("Stall Roof", new Vector3(s * x, 2.8f, z), new Vector3(4f, 0.3f, 2.6f), red);
            Block("Stall Post", new Vector3(s * x - 1.5f, 1.4f, z - 1f), new Vector3(0.2f, 2.8f, 0.2f), dark);
            Block("Stall Post", new Vector3(s * x + 1.5f, 1.4f, z - 1f), new Vector3(0.2f, 2.8f, 0.2f), dark);
        }
        Stall(36f, z0 + 14f); Stall(36f, z0 + 34f); Stall(46f, z0 + 20f); Stall(46f, z0 + 30f); Stall(54f, z0 + 8f); Stall(54f, z0 + 40f);
        // paifang gate arch in the middle of the arena
        Block("Arch Pillar", new Vector3(s * 42f, 3f, z0 + 21f), new Vector3(0.8f, 6f, 0.8f), red);
        Block("Arch Pillar", new Vector3(s * 42f, 3f, z0 + 27f), new Vector3(0.8f, 6f, 0.8f), red);
        Block("Arch Beam", new Vector3(s * 42f, 6.2f, z0 + 24f), new Vector3(1.2f, 0.8f, 7.6f), gold);
        // hanging paper lanterns with red lights
        for (int i = 0; i < 5; i++)
        {
            var lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lantern.name = "Paper Lantern";
            Object.DestroyImmediate(lantern.GetComponent<Collider>());
            lantern.transform.SetParent(greybox, false);
            lantern.transform.position = new Vector3(s * (34f + i * 5.5f), 4.2f, z0 + 24f + ((i % 2) * 2f - 1f) * 9f);
            lantern.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            lantern.GetComponent<Renderer>().sharedMaterial = glow;
            PointLight(lantern.transform, Vector3.zero, new Color(1f, 0.2f, 0.12f), 9f, 2.2f, 0.5f, 0.1f);
        }
    }

    static void TheaterProps(District d, Material wall, Material floor)
    {
        float s = d.side, z0 = d.z0;
        var seat = Mat("M_TheaterSeat", new Color(0.30f, 0.05f, 0.14f));
        var stage = Mat("M_TheaterStage", new Color(0.22f, 0.14f, 0.08f));
        var curtain = Mat("M_TheaterCurtain", new Color(0.35f, 0.04f, 0.10f));
        // rows of seats with aisles
        for (int row = 0; row < 4; row++)
        {
            float x = s * (36f + row * 4f);
            Block("Seats", new Vector3(x, 0.55f, z0 + 12f), new Vector3(1.4f, 1.1f, 9f), seat);
            Block("Seats", new Vector3(x, 0.55f, z0 + 36f), new Vector3(1.4f, 1.1f, 9f), seat);
        }
        // stage with a ramp up to it, the Hag stands on it
        Block("Stage", new Vector3(s * 58f, 0.6f, z0 + 24f), new Vector3(8f, 1.2f, 22f), stage);
        float rise = 1.2f, run = 6f;
        float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        var rot = Quaternion.Euler(0f, 0f, s > 0 ? angle : -angle);
        var ramp = Block("Stage Ramp", new Vector3(s * 51f, rise / 2f - 0.1f, z0 + 24f),
            new Vector3(Mathf.Sqrt(rise * rise + run * run), 0.4f, 8f), stage, rot.eulerAngles);
        Block("Curtain", new Vector3(s * 62f, 4f, z0 + 24f), new Vector3(0.6f, 8f, 22f), curtain);
        Block("Proscenium", new Vector3(s * 55f, 9f, z0 + 24f), new Vector3(1f, 1.5f, 24f), wall);
        // spotlight pillars
        Block("Pillar", new Vector3(s * 33f, 3f, z0 + 24f), new Vector3(1.2f, 6f, 1.2f), wall);
        Block("Pillar", new Vector3(s * 45f, 3f, z0 + 24f), new Vector3(1.2f, 6f, 1.2f), wall);
    }

    // ------------------------------------------------------------------ Clock Tower
    static GameObject BuildTower()
    {
        var stone = Mat("M_TowerStone", new Color(0.18f, 0.17f, 0.20f));
        var floor = Mat("M_TowerFloor", new Color(0.12f, 0.11f, 0.13f));
        var ramp = Mat("M_TowerRamp", new Color(0.24f, 0.20f, 0.16f));
        var gateMat = Mat("M_TowerGate", new Color(0.30f, 0.06f, 0.06f), 2f);
        var clock = Mat("M_ClockFace", new Color(0.8f, 0.75f, 0.55f), 1.5f);

        // outer walls, 36 m tall (6 m of parapet above the roof at 30 m)
        float h = 36f, zc = 112f;
        Block("Tower West Wall", new Vector3(-15f, h / 2f, zc), new Vector3(2f, h, 32f), stone);
        Block("Tower East Wall", new Vector3(15f, h / 2f, zc), new Vector3(2f, h, 32f), stone);
        Block("Tower North Wall", new Vector3(0f, h / 2f, 127f), new Vector3(32f, h, 2f), stone);
        // south wall with a 5 m door gap at x -14..-9 (the gate fills it)
        Block("Tower South Wall", new Vector3(3.5f, h / 2f, 97f), new Vector3(25f, h, 2f), stone);
        Block("Tower Door Lintel", new Vector3(-11.5f, 24f, 97f), new Vector3(5f, 24f, 2f), stone);
        var gate = Block("Tower Gate", new Vector3(-11.5f, 6f, 97f), new Vector3(5f, 12f, 1.6f), gateMat);

        // ground floor inside
        Block("Tower Floor", new Vector3(0f, -0.5f, zc), new Vector3(28f, 1f, 28f), floor);

        // ramps. Interior is x -14..14, z 98..126. Each ramp is 5 m wide, rises 7.5 m.
        // 1: south wall, west to east, ground to 7.5 m
        Ramp("Tower Ramp 1", new Vector3(-9f, 0f, 100.5f), new Vector3(9f, 7.5f, 100.5f), 5f, ramp);
        Landing("Tower Landing 1", new Vector3(11.5f, 7.5f, 100.5f), ramp);
        // 2: east wall, south to north, 7.5 to 15 m
        Ramp("Tower Ramp 2", new Vector3(11.5f, 7.5f, 103f), new Vector3(11.5f, 15f, 121f), 5f, ramp);
        Landing("Tower Landing 2", new Vector3(11.5f, 15f, 123.5f), ramp);
        // 3: north wall, east to west, 15 to 22.5 m
        Ramp("Tower Ramp 3", new Vector3(9f, 15f, 123.5f), new Vector3(-9f, 22.5f, 123.5f), 5f, ramp);
        Landing("Tower Landing 3", new Vector3(-11.5f, 22.5f, 123.5f), ramp);
        // 4: west wall, north to south, 22.5 to 30 m
        Ramp("Tower Ramp 4", new Vector3(-11.5f, 22.5f, 121f), new Vector3(-11.5f, 30f, 103f), 5f, ramp);
        // roof: the south-west corner landing plus the main slab (the strip over ramp 4 stays open)
        Landing("Tower Roof Corner", new Vector3(-11.5f, 30f, 100.5f), ramp);
        Block("Tower Roof", new Vector3(2.5f, 29.5f, 112f), new Vector3(23f, 1f, 28f), floor);

        // the clock face (decoration on the tower front, above Broadway)
        Block("Clock Face", new Vector3(0f, 26f, 95.9f), new Vector3(10f, 10f, 0.4f), clock);

        // lights: amber on the landings, sickly green on the roof
        Color amber = new Color(1f, 0.6f, 0.2f);
        PointLight(greybox, new Vector3(0f, 5f, 112f), amber, 16f, 2.2f, 0.5f, 0.15f);
        PointLight(greybox, new Vector3(11f, 10f, 112f), amber, 14f, 2.2f, 0.5f, 0.15f);
        PointLight(greybox, new Vector3(0f, 18f, 123f), amber, 14f, 2.2f, 0.5f, 0.15f);
        PointLight(greybox, new Vector3(-11f, 26f, 112f), amber, 14f, 2.2f, 0.5f, 0.15f);
        PointLight(greybox, new Vector3(2.5f, 34f, 112f), new Color(0.3f, 1f, 0.5f), 26f, 3.5f, 0.45f, 0.1f);
        PointLight(greybox, new Vector3(-11.5f, 3f, 99f), amber, 10f, 2f, 0.4f, 0.1f);
        return gate;
    }

    /// <summary>A sloped walkway whose top surface runs from start to end (centres of the ends, in world space).</summary>
    static void Ramp(string name, Vector3 start, Vector3 end, float width, Material mat)
    {
        Vector3 d = end - start;
        float length = d.magnitude;
        Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up); // local Z runs along the ramp
        const float thick = 1f;
        Vector3 mid = (start + end) / 2f;
        Vector3 up = rot * Vector3.up;
        var go = Block(name, mid - up * (thick / 2f), new Vector3(width, thick, length), mat, rot.eulerAngles);
    }

    static void Landing(string name, Vector3 topCentre, Material mat)
    {
        Block(name, topCentre - Vector3.up * 0.5f, new Vector3(5f, 1f, 5f), mat);
    }

    // ------------------------------------------------------------------ helpers
    static GameObject Block(string name, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(greybox, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Light PointLight(Transform parent, Vector3 localPos, Color color, float range, float intensity, float flickerAmount, float blackout)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        if (flickerAmount > 0f)
        {
            var f = go.AddComponent<FlickerLight>();
            f.amount = flickerAmount;
            f.blackoutChance = blackout;
            f.speed = Random.Range(4f, 9f);
        }
        return l;
    }

    static Material Mat(string name, Color color, float emission = 0f)
    {
        if (mats.TryGetValue(name, out var cached)) return cached;
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetColor("_Color", color);
        m.SetFloat("_Smoothness", 0f);
        m.SetFloat("_Metallic", 0f);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        mats[name] = m;
        return m;
    }

    static GameObject LoadPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
