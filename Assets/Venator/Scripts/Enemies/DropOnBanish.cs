// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Drops pickups when a Grim is banished.
using UnityEngine;

/// <summary>
/// Makes a Grim drop pickups when it is banished: always some Silver Marks,
/// and sometimes Aether, crossbow Bolts, or a Vitality orb.
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class DropOnBanish : MonoBehaviour
{
    public Pickup marksPrefab;
    public Pickup aetherPrefab;
    public Pickup boltsPrefab;
    public Pickup vitalityPrefab;

    public int minMarks = 3;
    public int maxMarks = 8;
    [Range(0f, 1f)] public float aetherChance = 0.3f;
    [Range(0f, 1f)] public float boltsChance = 0.4f;
    [Range(0f, 1f)] public float vitalityChance = 0.2f;
    public int aetherAmount = 10;
    public int boltsAmount = 6;
    public int vitalityAmount = 20;

    void Awake()
    {
        var health = GetComponent<EnemyHealth>();
        health.OnBanished += Drop;
    }

    void Drop()
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        Spawn(marksPrefab, origin, Random.Range(minMarks, maxMarks + 1));
        if (Random.value < aetherChance) Spawn(aetherPrefab, origin, aetherAmount);
        if (Random.value < boltsChance) Spawn(boltsPrefab, origin, boltsAmount);
        if (Random.value < vitalityChance) Spawn(vitalityPrefab, origin, vitalityAmount);
    }

    void Spawn(Pickup prefab, Vector3 origin, int amount)
    {
        if (prefab == null) return;
        Vector3 offset = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f));
        Pickup p = Instantiate(prefab, origin + offset, Quaternion.identity);
        p.amount = amount;
    }
}
