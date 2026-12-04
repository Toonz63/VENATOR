// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Editor tool that adds Week 03 to the scene.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for VENATOR Week 03.
/// Menu: Venator > Build Week 03 (add to current scene)
/// Open District01_Greybox first. It does NOT rebuild the level, it adds to what you already have:
///   - builds the pickup prefabs (Silver Marks, Aether, Bolts, Vitality) and the Wardlight prefab
///   - swaps the four placeholder lamps in the scene for real Wardlights
///   - adds PlayerResources, Interactor, BanishFinisher and the new HUD to the Player prefab (and removes DebugHUD)
///   - makes Grims drop pickups when banished
///   - adds a "Game Systems" object with the DistrictManager and SaveSystem
/// Safe to run again.
/// </summary>
public static class VenatorWeek03Setup
{
    const string Root = "Assets/Venator";
    const string PrefabDir = Root + "/Prefabs";
    const string MatDir = Root + "/Materials";

    [MenuItem("Venator/Build Week 03 (add to current scene)", priority = 2)]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("VENATOR", "Stop Play mode first, then run this again.", "OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("VENATOR", "Open the District01_Greybox scene first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(PrefabDir + "/Player.prefab") || !File.Exists(PrefabDir + "/Grim.prefab"))
        {
            EditorUtility.DisplayDialog("VENATOR", "Player.prefab or Grim.prefab is missing. Run Venator > Build Week 02 Test Scene first.", "OK");
            return;
        }
        EnsureFolder(PrefabDir);
        EnsureFolder(MatDir);

        // ---- prefabs
        var marks = BuildPickup("Pickup_Marks", PickupType.Marks, 5, PrimitiveType.Cylinder,
            new Vector3(0.3f, 0.025f, 0.3f), new Vector3(90f, 0f, 0f),
            Mat("M_Pickup_Marks", new Color(0.82f, 0.84f, 0.9f), 1.5f), new Color(0.8f, 0.85f, 1f));
        var aether = BuildPickup("Pickup_Aether", PickupType.Aether, 10, PrimitiveType.Sphere,
            Vector3.one * 0.32f, Vector3.zero,
            Mat("M_Pickup_Aether", new Color(0.25f, 0.55f, 1f), 3f), new Color(0.3f, 0.6f, 1f));
        var bolts = BuildPickup("Pickup_Bolts", PickupType.Bolts, 6, PrimitiveType.Cube,
            new Vector3(0.42f, 0.2f, 0.2f), Vector3.zero,
            Mat("M_Pickup_Bolts", new Color(0.55f, 0.38f, 0.2f), 0.6f), new Color(1f, 0.7f, 0.35f));
        var vitality = BuildPickup("Pickup_Vitality", PickupType.Vitality, 20, PrimitiveType.Sphere,
            Vector3.one * 0.36f, Vector3.zero,
            Mat("M_Pickup_Vitality", new Color(0.9f, 0.12f, 0.15f), 3f), new Color(1f, 0.25f, 0.25f));
        var wardlight = BuildWardlightPrefab();

        if (!EditPlayerPrefab()) return;
        EditGrimPrefab(marks, aether, bolts, vitality);

        // ---- scene
        int placed = PlaceWardlights(wardlight);
        AddGameSystems();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<b>VENATOR:</b> Week 03 added to {scene.name}: {placed} Wardlight(s) placed, pickups, HUD, Banish finisher and SaveSystem are ready. Press Play.");
    }

    [MenuItem("Venator/Delete Save File", priority = 30)]
    public static void DeleteSave()
    {
        string path = Path.Combine(Application.persistentDataPath, "venator_save.json");
        if (File.Exists(path))
        {
            File.Delete(path);
            Debug.Log("VENATOR: deleted the save file at " + path);
        }
        else Debug.Log("VENATOR: there is no save file at " + path);
    }

    // ------------------------------------------------------------------ prefabs
    static Pickup BuildPickup(string prefabName, PickupType type, int amount, PrimitiveType shape,
                              Vector3 scale, Vector3 euler, Material mat, Color glow)
    {
        var root = new GameObject(prefabName);
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.9f;

        var vis = GameObject.CreatePrimitive(shape);
        vis.name = "Visual";
        Object.DestroyImmediate(vis.GetComponent<Collider>());
        vis.transform.SetParent(root.transform, false);
        vis.transform.localScale = scale;
        vis.transform.localRotation = Quaternion.Euler(euler);
        var r = vis.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;

        var lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(root.transform, false);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 3f;
        l.intensity = 1.2f;
        l.color = glow;
        l.shadows = LightShadows.None;

        var pk = root.AddComponent<Pickup>();
        pk.type = type;
        pk.amount = amount;
        pk.visual = vis.transform;

        var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{prefabName}.prefab");
        Object.DestroyImmediate(root);
        return saved.GetComponent<Pickup>();
    }

    static Wardlight BuildWardlightPrefab()
    {
        var postMat = Mat("M_Grey_LampPost", new Color(0.08f, 0.09f, 0.12f));
        var flameMat = Mat("M_Grey_LampFlame", new Color(1f, 0.75f, 0.35f), 5f);

        var root = new GameObject("Wardlight");

        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "Post";
        post.transform.SetParent(root.transform, false);
        post.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        post.transform.localScale = new Vector3(0.18f, 1.6f, 0.18f);
        post.GetComponent<Renderer>().sharedMaterial = postMat;

        var foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
        foot.name = "Base";
        foot.transform.SetParent(root.transform, false);
        foot.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        foot.transform.localScale = new Vector3(0.6f, 0.4f, 0.6f);
        foot.GetComponent<Renderer>().sharedMaterial = postMat;

        var lantern = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lantern.name = "Lantern Top";
        Object.DestroyImmediate(lantern.GetComponent<Collider>());
        lantern.transform.SetParent(root.transform, false);
        lantern.transform.localPosition = new Vector3(0f, 3.62f, 0f);
        lantern.transform.localScale = new Vector3(0.4f, 0.1f, 0.4f);
        lantern.GetComponent<Renderer>().sharedMaterial = postMat;

        var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Flame";
        Object.DestroyImmediate(flame.GetComponent<Collider>());
        flame.transform.SetParent(root.transform, false);
        flame.transform.localPosition = new Vector3(0f, 3.35f, 0f);
        flame.transform.localScale = Vector3.one * 0.12f;
        var fr = flame.GetComponent<Renderer>();
        fr.sharedMaterial = flameMat;
        fr.shadowCastingMode = ShadowCastingMode.Off;

        var lightGo = new GameObject("Lamp Light");
        lightGo.transform.SetParent(flame.transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 12f;
        light.intensity = 0f; // dark until relit
        light.color = new Color(1f, 0.7f, 0.35f);
        light.shadows = LightShadows.Soft;

        var wl = root.AddComponent<Wardlight>();
        wl.flame = flame.transform;
        wl.flameRenderer = fr;
        wl.flameLight = light;

        var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Wardlight.prefab");
        Object.DestroyImmediate(root);
        return saved.GetComponent<Wardlight>();
    }

    static bool EditPlayerPrefab()
    {
        string path = PrefabDir + "/Player.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var debugHud = contents.GetComponent<DebugHUD>();
            if (debugHud != null) Object.DestroyImmediate(debugHud); // the real HUD replaces it

            var cam = contents.GetComponentInChildren<Camera>();
            Ensure<PlayerResources>(contents);

            var interactor = Ensure<Interactor>(contents);
            if (cam != null) interactor.cam = cam.transform;

            var banish = Ensure<BanishFinisher>(contents);
            if (cam != null) banish.cam = cam.transform;

            Ensure<HUDController>(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void EditGrimPrefab(Pickup marks, Pickup aether, Pickup bolts, Pickup vitality)
    {
        string path = PrefabDir + "/Grim.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var drop = Ensure<DropOnBanish>(contents);
            drop.marksPrefab = marks;
            drop.aetherPrefab = aether;
            drop.boltsPrefab = bolts;
            drop.vitalityPrefab = vitality;
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ------------------------------------------------------------------ scene
    static int PlaceWardlights(Wardlight prefab)
    {
        var scene = SceneManager.GetActiveScene();
        var posts = new List<Transform>();
        var flames = new List<Transform>();
        int existing = 0;

        foreach (var rootGo in scene.GetRootGameObjects())
        {
            existing += rootGo.GetComponentsInChildren<Wardlight>(true).Length;
            foreach (var t in rootGo.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Wardlight (placeholder)") posts.Add(t);
                else if (t.name == "Flame") flames.Add(t);
            }
        }

        // remember where each placeholder lamp stood (the post is centered 1.6 m above the ground)
        var spots = new List<Vector3>();
        foreach (var post in posts)
        {
            spots.Add(post.position - Vector3.up * 1.6f);
            foreach (var f in flames)
            {
                if (f == null) continue;
                if (Mathf.Abs(f.position.x - post.position.x) < 0.05f && Mathf.Abs(f.position.z - post.position.z) < 0.05f)
                    Object.DestroyImmediate(f.gameObject);
            }
        }
        foreach (var post in posts)
            if (post != null) Object.DestroyImmediate(post.gameObject);

        if (spots.Count == 0)
        {
            if (existing == 0) Debug.LogWarning("VENATOR: no placeholder lamps were found in this scene, so no Wardlights were placed.");
            return 0;
        }

        spots = spots.OrderBy(s => s.z).ToList();
        var parent = FindOrCreateRoot("Wardlights");
        for (int i = 0; i < spots.Count; i++)
        {
            int number = existing + i + 1;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent.transform);
            go.transform.position = spots[i];
            go.name = $"Wardlight {number:00}";

            var so = new SerializedObject(go.GetComponent<Wardlight>());
            so.FindProperty("id").stringValue = $"wardlight_{number:00}";
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return spots.Count;
    }

    static void AddGameSystems()
    {
        var scene = SceneManager.GetActiveScene();
        DistrictManager dm = null;
        SaveSystem ss = null;
        foreach (var rootGo in scene.GetRootGameObjects())
        {
            if (dm == null) dm = rootGo.GetComponentInChildren<DistrictManager>(true);
            if (ss == null) ss = rootGo.GetComponentInChildren<SaveSystem>(true);
        }

        GameObject host = dm != null ? dm.gameObject : ss != null ? ss.gameObject : new GameObject("Game Systems");
        if (dm == null) dm = host.AddComponent<DistrictManager>();
        if (ss == null) ss = host.AddComponent<SaveSystem>();

        var grim = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Grim.prefab");
        if (grim != null) dm.grimPrefab = grim.GetComponent<EnemyAI>();
        EditorUtility.SetDirty(dm);
        EditorUtility.SetDirty(ss);
    }

    static GameObject FindOrCreateRoot(string name)
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go;
        return new GameObject(name);
    }

    // ------------------------------------------------------------------ util
    static T Ensure<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static Material Mat(string name, Color color, float emission = 0f)
    {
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
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
