// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. JSON save and load at Wardlights.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Saves the game to a JSON file whenever a Wardlight is lit or rested at, and loads it when the scene starts
/// (so quitting and coming back continues from the last Wardlight).
/// F9 = reload the last save.  F11 = delete the save and start a new hunt (testing).
/// Save file: venator_save.json inside Application.persistentDataPath.
/// </summary>
[DefaultExecutionOrder(100)] // run after the player, Wardlights, and the district have all started
public class SaveSystem : MonoBehaviour
{
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string scene;
        public string lastWardlight;
        public Vector3 position;
        public float yaw;
        public int marks;
        public int aether;
        public int loadedBolts;
        public int reserveBolts;
        public List<string> litWardlights = new List<string>();
        public List<string> defeatedBosses = new List<string>();
        public int weaponMask = 1;
        public int currentWeapon;
    }

    public static SaveSystem Instance { get; private set; }

    public bool loadOnStart = true;
    public string fileName = "venator_save.json";

    public string SavePath => Path.Combine(Application.persistentDataPath, fileName);
    public bool HasSave => File.Exists(SavePath);

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void Start() { if (loadOnStart) Load(); }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f9Key.wasPressedThisFrame) Load();
        if (kb.f11Key.wasPressedThisFrame)
        {
            DeleteSave();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    string lastId;
    Vector3 lastPos;
    float lastYaw;
    bool haveLast;

    /// <summary>Re-saves progress (boss defeated, weapon unlocked) without moving the respawn point.</summary>
    public bool SaveProgress()
    {
        return haveLast && Save(lastId, true);
    }

    public bool Save(string lastWardlightId, bool keepLastPosition = false)
    {
        var fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc == null) return false;

        var data = new SaveData
        {
            scene = SceneManager.GetActiveScene().name,
            lastWardlight = lastWardlightId,
            position = keepLastPosition && haveLast ? lastPos : fpc.transform.position,
            yaw = keepLastPosition && haveLast ? lastYaw : fpc.transform.eulerAngles.y
        };
        lastId = lastWardlightId;
        lastPos = data.position;
        lastYaw = data.yaw;
        haveLast = true;

        var res = fpc.GetComponent<PlayerResources>();
        if (res != null) { data.marks = res.Marks; data.aether = res.Aether; }

        var weapons = fpc.GetComponent<WeaponController>();
        if (weapons != null)
        {
            data.loadedBolts = weapons.Loaded; data.reserveBolts = weapons.Reserve;
            data.weaponMask = weapons.UnlockedMask; data.currentWeapon = weapons.CurrentWeapon;
        }
        if (BossProgress.Instance != null) data.defeatedBosses.AddRange(BossProgress.Instance.Defeated);

        foreach (var w in Wardlight.All)
            if (w.IsLit) data.litWardlights.Add(w.id);

        try
        {
            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("VENATOR: could not write the save file: " + e.Message);
            return false;
        }
        Debug.Log("VENATOR: game saved to " + SavePath);
        return true;
    }

    public bool Load()
    {
        if (!HasSave) return false;

        SaveData data;
        try
        {
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
        }
        catch (Exception e)
        {
            Debug.LogWarning("VENATOR: could not read the save file: " + e.Message);
            return false;
        }
        if (data == null || data.scene != SceneManager.GetActiveScene().name) return false;

        var fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc == null) return false;

        foreach (var w in Wardlight.All)
            w.SetLit(data.litWardlights.Contains(w.id), false);

        Quaternion rotation = Quaternion.Euler(0f, data.yaw, 0f);
        fpc.Teleport(data.position, rotation);

        var health = fpc.GetComponent<HealthSystem>();
        if (health != null)
        {
            health.SetRespawnPoint(data.position, rotation);
            health.RefillAll();
        }

        var res = fpc.GetComponent<PlayerResources>();
        if (res != null) res.SetState(data.marks, data.aether);

        var weapons = fpc.GetComponent<WeaponController>();
        if (BossProgress.Instance != null) BossProgress.Instance.ApplySave(data.defeatedBosses, data.weaponMask, data.currentWeapon);
        if (weapons != null) weapons.SetAmmo(data.loadedBolts, data.reserveBolts);
        lastId = data.lastWardlight;
        lastPos = data.position;
        lastYaw = data.yaw;
        haveLast = true;

        if (DistrictManager.Instance != null) DistrictManager.Instance.RespawnGrims();

        HUDController.Toast("CONTINUING from the last Wardlight");
        return true;
    }

    public void DeleteSave()
    {
        try { if (HasSave) File.Delete(SavePath); }
        catch (Exception e) { Debug.LogWarning("VENATOR: could not delete the save file: " + e.Message); }
    }
}
