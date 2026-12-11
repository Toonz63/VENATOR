// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Dec 2026. It was then tested in Unity
// by Phoenix Toon. Tracks which district Hags are banished, weapon unlocks, and the tower gate.
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One per level. Remembers which of the four district Hags have been banished, hands out the weapon each one
/// guards, opens the Clock Tower gate once all four are gone, and tells the SaveSystem so progress is kept.
/// </summary>
public class BossProgress : MonoBehaviour
{
    public static BossProgress Instance { get; private set; }

    [Tooltip("The barrier in front of the Clock Tower. It disappears when enough Hags are banished.")]
    public GameObject towerGate;
    public int bossesRequired = 4;

    readonly List<string> defeated = new List<string>();

    public int DefeatedCount => defeated.Count;
    public List<string> Defeated => defeated;
    public bool GateOpen => defeated.Count >= bossesRequired;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void Start() { UpdateGate(false); }

    /// <summary>BossAI calls this when a Hag is banished.</summary>
    public void ReportBanished(BossAI boss)
    {
        Debug.Log($"[BossProgress] banished: id='{(boss ? boss.bossId : "null")}' final={(boss && boss.isFinal)} reward={(boss ? boss.rewardWeapon : -9)}");
        if (boss == null || boss.isFinal || string.IsNullOrEmpty(boss.bossId)) return;
        if (defeated.Contains(boss.bossId)) return;
        defeated.Add(boss.bossId);

        string rewardName = null;
        if (boss.rewardWeapon >= 0)
        {
            var weapons = FindAnyObjectByType<WeaponController>();
            if (weapons != null) { weapons.Unlock((WeaponType)boss.rewardWeapon, false); weapons.Select(boss.rewardWeapon); rewardName = weapons.CurrentName; }
        }

        UpdateGate(true, rewardName);
        if (SaveSystem.Instance != null) SaveSystem.Instance.SaveProgress();
    }

    /// <summary>SaveSystem calls this when a save is loaded.</summary>
    public void ApplySave(List<string> ids, int weaponMask, int currentWeapon)
    {
        defeated.Clear();
        if (ids != null) defeated.AddRange(ids);

        foreach (var boss in FindObjectsByType<BossAI>(FindObjectsSortMode.None))
            if (!boss.isFinal && defeated.Contains(boss.bossId))
                Destroy(boss.gameObject);

        var weapons = FindAnyObjectByType<WeaponController>();
        if (weapons != null) weapons.SetUnlocked(weaponMask, currentWeapon);

        UpdateGate(false);
    }

    void UpdateGate(bool announce, string reward = null)
    {
        bool open = GateOpen;
        if (towerGate != null && towerGate.activeSelf == open) towerGate.SetActive(!open);
        if (open && announce) HUDController.Toast("THE CLOCK TOWER GATE IS OPEN  -  all four Hags are banished");
        else if (announce) HUDController.Toast($"HAG BANISHED  ({defeated.Count}/{bossesRequired})");
        if (announce && reward != null) HUDController.Toast($"NEW WEAPON: {reward}   (keys 1-5 / scroll to switch)");
    }
}
