// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Banish finisher on Staggered enemies.
using UnityEngine;

/// <summary>
/// The Banish finisher. When a Grim is Staggered (glowing gold) and the Venator is close and
/// looking at it, the HUD shows "E - BANISH". Interactor calls TryBanish() when E is pressed:
/// the Grim is removed and the Venator regains Vitality, so aggressive play is also the safest play.
/// </summary>
public class BanishFinisher : MonoBehaviour
{
    public Transform cam;
    public float range = 3.2f;
    [Range(0f, 180f)] public float viewAngle = 55f;
    [Tooltip("Vitality restored by one Banish.")]
    public float healAmount = 25f;

    public string Prompt => "E  -  BANISH";

    /// <summary>The Staggered enemy that E would banish right now (null if none).</summary>
    public EnemyHealth Target { get; private set; }

    HealthSystem health;
    Animator viewmodelAnimator;
    readonly Collider[] hits = new Collider[32];

    static readonly int BanishHash = Animator.StringToHash("Banish");
    static readonly int LashHash = Animator.StringToHash("Lash");

    void Awake()
    {
        health = GetComponent<HealthSystem>();
        var weapons = GetComponent<WeaponController>();
        if (weapons != null) viewmodelAnimator = weapons.viewmodelAnimator;
        if (cam == null)
        {
            var c = GetComponentInChildren<Camera>();
            if (c != null) cam = c.transform;
        }
    }

    void Update()
    {
        Target = null;
        if (cam == null || (health != null && health.IsDead)) return;

        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, range, hits, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var enemy = hits[i].GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsBanished || !enemy.IsStaggered) continue;

            Vector3 toEnemy = enemy.transform.position + Vector3.up - cam.position;
            if (Vector3.Angle(cam.forward, toEnemy) > viewAngle) continue;

            float d = toEnemy.sqrMagnitude;
            if (d < best) { best = d; Target = enemy; }
        }
    }

    /// <summary>Banishes the current target. Returns true if a Banish happened.</summary>
    public bool TryBanish()
    {
        if (Target == null) return false;
        var enemy = Target;
        Target = null;

        enemy.Banish();
        AudioManager.Play(Sfx.Banish);
        if (health != null) health.Heal(healAmount);
        PlayAnimation();
        HUDController.Toast($"BANISHED  +{healAmount:0} Vitality");
        return true;
    }

    void PlayAnimation()
    {
        if (viewmodelAnimator == null || viewmodelAnimator.runtimeAnimatorController == null) return;
        // use a dedicated Banish animation if the arms controller has one, otherwise reuse the whip lash
        if (HasParameter(BanishHash)) viewmodelAnimator.SetTrigger(BanishHash);
        else if (HasParameter(LashHash)) viewmodelAnimator.SetTrigger(LashHash);
    }

    bool HasParameter(int hash)
    {
        foreach (var p in viewmodelAnimator.parameters)
            if (p.nameHash == hash) return true;
        return false;
    }
}
