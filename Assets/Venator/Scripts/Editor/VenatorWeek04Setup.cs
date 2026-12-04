// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Editor tool that adds Week 04 and builds the exe.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for VENATOR Week 04 (the proof of concept).
/// Menu: Venator > Build Week 04 (add to current scene)     (run Venator > Build Week 03 first, once)
/// Open District01_Greybox first. It adds to what you already have:
///   - builds the Brine Hag prefab (a big, glowing Grim with the BossAI script) and puts her on the pier
///   - puts a few ammo and Vitality pickups in the arena
///   - adds the GameManager (title screen, how-to-play, pause menu, objective, boss bar, win and lose screens)
///   - puts District01_Greybox in Build Settings and sets the game name / company / window mode
/// Menu: Venator > Build Windows EXE   makes Builds/VENATOR/VENATOR.exe
/// Safe to run again.
/// </summary>
public static class VenatorWeek04Setup
{
    const string Root = "Assets/Venator";
    const string PrefabDir = Root + "/Prefabs";
    const string MatDir = Root + "/Materials";

    [MenuItem("Venator/Build Week 04 (add to current scene)", priority = 3)]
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
        if (!File.Exists(PrefabDir + "/Grim.prefab") || !File.Exists(PrefabDir + "/Pickup_Bolts.prefab") || !File.Exists(PrefabDir + "/Wardlight.prefab"))
        {
            EditorUtility.DisplayDialog("VENATOR", "The Week 03 prefabs are missing. Run Venator > Build Week 03 (add to current scene) first, then this.", "OK");
            return;
        }
        EnsureFolder(MatDir);

        var hagPrefab = BuildBrineHagPrefab();
        if (hagPrefab == null) return;

        PlaceBoss(hagPrefab);
        PlaceArenaPickups();
        AddGameManager();
        SetupBuildSettings(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<b>VENATOR:</b> Week 04 added to {scene.name}: Brine Hag on the pier, GameManager (menus, objective, win / lose) ready, scene added to Build Settings. Press Play.");
    }

    [MenuItem("Venator/Build Windows EXE", priority = 20)]
    public static void BuildExe()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("VENATOR", "Stop Play mode first, then run this again.", "OK");
            return;
        }
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("VENATOR", "No scenes are in Build Settings. Run Venator > Build Week 04 first.", "OK");
            return;
        }

        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/VENATOR"));
        Directory.CreateDirectory(dir);
        string exe = Path.Combine(dir, "VENATOR.exe");

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"<b>VENATOR:</b> build finished ({report.summary.totalSize / (1024 * 1024)} MB): {exe}");
            EditorUtility.RevealInFinder(exe);
        }
        else
        {
            Debug.LogError($"VENATOR: build {report.summary.result}. Read the red messages above, or use File > Build Profiles > Windows > Build.");
        }
    }

    // ------------------------------------------------------------------ prefab
    static GameObject BuildBrineHagPrefab()
    {
        var grim = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Grim.prefab");
        if (grim == null) return null;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(grim);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        try
        {
            go.name = "Brine Hag";
            go.transform.localScale = Vector3.one * 2f;

            var ai = go.GetComponent<EnemyAI>();
            if (ai != null) Object.DestroyImmediate(ai);

            var health = go.GetComponent<EnemyHealth>();
            health.maxHealth = 400f;

            var agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null)
            {
                agent.radius = 0.7f;
                agent.height = 3.4f;
                agent.stoppingDistance = 3.0f;
                agent.angularSpeed = 200f;
                agent.acceleration = 10f;
                agent.enabled = false; // BossAI switches it on once the NavMesh has been baked
            }

            var boss = go.GetComponent<BossAI>();
            if (boss == null) boss = go.AddComponent<BossAI>();
            boss.slamZoneMaterial = Mat("M_BossSlamZone", new Color(0.85f, 0.1f, 0.08f), 2f);
            boss.globMaterial = Mat("M_BrineGlob", new Color(0.3f, 0.9f, 0.45f), 3f);

            var drop = go.GetComponent<DropOnBanish>();
            if (drop != null)
            {
                drop.minMarks = 30;
                drop.maxMarks = 40;
                drop.vitalityChance = 1f;
                drop.boltsChance = 1f;
                drop.aetherChance = 1f;
            }

            var saved = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/BrineHag.prefab");
            return saved;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    // ------------------------------------------------------------------ scene
    static void PlaceBoss(GameObject prefab)
    {
        var existing = Object.FindAnyObjectByType<BossAI>();
        if (existing != null)
        {
            Debug.Log("VENATOR: a Brine Hag is already in the scene, so a new one was not placed. Delete her and run this again if you want the updated prefab.");
            return;
        }
        // the pier is 16 x 20 m around z = 70; she waits at the far end, facing the ramp the Venator comes up
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 76f), Quaternion.Euler(0f, 180f, 0f));
        go.name = "Brine Hag";
    }

    static void PlaceArenaPickups()
    {
        if (GameObject.Find("Arena Pickups") != null) return;

        var bolts = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Pickup_Bolts.prefab");
        var vitality = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Pickup_Vitality.prefab");
        var aether = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Pickup_Aether.prefab");
        var parent = new GameObject("Arena Pickups");

        Place(bolts, parent.transform, new Vector3(-6f, 2.1f, 66f), 12);
        Place(bolts, parent.transform, new Vector3(6f, 2.1f, 66f), 12);
        Place(vitality, parent.transform, new Vector3(-5f, 2.1f, 72f), 30);
        Place(vitality, parent.transform, new Vector3(5f, 2.1f, 72f), 30);
        Place(aether, parent.transform, new Vector3(0f, 2.1f, 63f), 20);
    }

    static void Place(GameObject prefab, Transform parent, Vector3 position, int amount)
    {
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = position;
        var pk = go.GetComponent<Pickup>();
        if (pk != null) pk.amount = amount;
    }

    static void AddGameManager()
    {
        if (Object.FindAnyObjectByType<GameManager>() != null) return;

        var save = Object.FindAnyObjectByType<SaveSystem>();
        GameObject host = save != null ? save.gameObject : new GameObject("Game Systems");
        host.AddComponent<GameManager>();
    }

    static void SetupBuildSettings(Scene scene)
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene.path, true) };

        PlayerSettings.productName = "VENATOR";
        PlayerSettings.companyName = "Toonz";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
    }

    // ------------------------------------------------------------------ util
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
