// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. E key handling and on-screen prompts.
using UnityEngine;

/// <summary>
/// Handles the E key. Finds the closest usable object (Wardlight, later Workbench / Terminal / Relic Gate)
/// that the player is near and facing, and exposes its prompt for the HUD.
/// A Banish finisher always takes priority over everything else.
/// </summary>
[RequireComponent(typeof(VenatorInput))]
public class Interactor : MonoBehaviour
{
    public Transform cam;
    public float range = 3.5f;
    [Range(0f, 180f)] public float viewAngle = 80f;

    /// <summary>What the HUD should show right now ("" when nothing is usable).</summary>
    public string Prompt { get; private set; } = "";

    VenatorInput input;
    HealthSystem health;
    BanishFinisher banish;
    IInteractable current;
    readonly Collider[] hits = new Collider[32];

    void Awake()
    {
        input = GetComponent<VenatorInput>();
        health = GetComponent<HealthSystem>();
        banish = GetComponent<BanishFinisher>();
        if (cam == null)
        {
            var c = GetComponentInChildren<Camera>();
            if (c != null) cam = c.transform;
        }
    }

    void Update()
    {
        current = null;
        Prompt = "";
        if (cam == null || (health != null && health.IsDead)) return;

        if (banish != null && banish.Target != null) Prompt = banish.Prompt;
        else FindInteractable();

        if (input.InteractPressed)
        {
            if (banish != null && banish.TryBanish()) return;
            if (current != null) current.Interact(gameObject);
        }
    }

    void FindInteractable()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, range, hits, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var it = hits[i].GetComponentInParent<IInteractable>();
            var comp = it as Component;
            if (comp == null) continue;

            Vector3 to = comp.transform.position + Vector3.up * 1.5f - cam.position;
            if (Vector3.Angle(cam.forward, to) > viewAngle) continue;

            float d = to.sqrMagnitude;
            if (d < best) { best = d; current = it; }
        }
        if (current != null) Prompt = current.Prompt;
    }
}
