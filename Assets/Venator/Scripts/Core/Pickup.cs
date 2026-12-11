// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Silver Marks, Aether, Bolts and Vitality pickups.
using UnityEngine;

public enum PickupType { Marks, Aether, Bolts, Vitality }

/// <summary>
/// A floating collectible: Silver Marks, Aether, crossbow Bolts, or a Vitality orb.
/// The visual child bobs and spins. Close pickups drift toward the player, but only when the
/// player could actually use them (a Vitality orb stays put at full health).
/// </summary>
public class Pickup : MonoBehaviour
{
    public PickupType type = PickupType.Marks;
    public int amount = 5;
    [Tooltip("The mesh that bobs and spins (a child, so the trigger collider stays still).")]
    public Transform visual;
    public float bobHeight = 0.12f;
    public float bobSpeed = 2.2f;
    public float spinSpeed = 100f;
    public float magnetRange = 3.5f;
    public float magnetSpeed = 9f;
    public float magnetDelay = 0.6f;

    HealthSystem health;
    WeaponController weapons;
    PlayerResources resources;
    Transform player;
    Vector3 visualStart;
    float born, phase;
    bool used;

    void Start()
    {
        born = Time.time;
        phase = Random.value * 6.28f;
        if (visual == null) visual = transform;
        visualStart = visual.localPosition;

        var fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null)
        {
            player = fpc.transform;
            health = fpc.GetComponent<HealthSystem>();
            weapons = fpc.GetComponent<WeaponController>();
            resources = fpc.GetComponent<PlayerResources>();
        }
    }

    void Update()
    {
        visual.localPosition = visualStart + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        if (player != null && Time.time - born >= magnetDelay && CanUse())
        {
            Vector3 target = player.position + Vector3.up;
            if ((target - transform.position).sqrMagnitude <= magnetRange * magnetRange)
                transform.position = Vector3.MoveTowards(transform.position, target, magnetSpeed * Time.deltaTime);
        }
    }

    void OnTriggerEnter(Collider other) { Collect(other); }
    void OnTriggerStay(Collider other) { Collect(other); }

    void Collect(Collider other)
    {
        if (used || other.GetComponentInParent<FirstPersonController>() == null) return;
        if (!CanUse()) return;
        used = true;
        Use();
        AudioManager.Play(Sfx.Pickup);
        Destroy(gameObject);
    }

    bool CanUse()
    {
        switch (type)
        {
            case PickupType.Marks: return resources != null;
            case PickupType.Aether: return resources != null && resources.Aether < resources.maxAether;
            case PickupType.Bolts: return weapons != null && weapons.Reserve < weapons.maxReserve;
            case PickupType.Vitality: return health != null && !health.IsDead && health.Current < health.maxVitality;
        }
        return false;
    }

    void Use()
    {
        switch (type)
        {
            case PickupType.Marks:
                resources.AddMarks(amount);
                HUDController.Toast($"+{amount} Silver Marks");
                break;
            case PickupType.Aether:
                HUDController.Toast($"+{resources.AddAether(amount)} Aether");
                break;
            case PickupType.Bolts:
                HUDController.Toast($"+{weapons.AddReserve(amount)} Bolts");
                break;
            case PickupType.Vitality:
                health.Heal(amount);
                HUDController.Toast($"+{amount} Vitality");
                break;
        }
    }
}
