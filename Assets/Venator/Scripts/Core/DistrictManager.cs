// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Respawns the district's Grims on rest or load.
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One per district scene. Remembers where every Grim started and puts them all back
/// (fresh and at full health) whenever the player rests at a Wardlight or loads a save.
/// Also tells the HUD which district this is. Sovereigns are not touched (they are bosses).
/// </summary>
public class DistrictManager : MonoBehaviour
{
    public static DistrictManager Instance { get; private set; }

    public int districtNumber = 1;
    public string districtName = "HARBOR GATE";
    [Tooltip("The Grim prefab that is spawned again on every Wardlight rest.")]
    public EnemyAI grimPrefab;

    struct Spawn
    {
        public Vector3 position;
        public Quaternion rotation;
        public Transform parent;
    }

    readonly List<Spawn> spawns = new List<Spawn>();

    void Awake()
    {
        Instance = this;
#pragma warning disable CS0618 // the sort-mode overload is marked obsolete in newer Unity 6 versions, but still works
        foreach (var grim in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
#pragma warning restore CS0618
        {
            spawns.Add(new Spawn
            {
                position = grim.transform.position,
                rotation = grim.transform.rotation,
                parent = grim.transform.parent
            });
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void RespawnGrims()
    {
        if (grimPrefab == null)
        {
            Debug.LogWarning("VENATOR: DistrictManager has no Grim prefab assigned, so Grims were not respawned.");
            return;
        }

#pragma warning disable CS0618
        foreach (var grim in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
#pragma warning restore CS0618
            Destroy(grim.gameObject);

        foreach (var s in spawns)
            Instantiate(grimPrefab, s.position, s.rotation, s.parent);
    }
}
