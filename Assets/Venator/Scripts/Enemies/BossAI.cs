// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Brine Hag boss AI.
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The Brine Hag, Sovereign of the Harbor Gate. Two phases:
///   Phase 1  Swipe (close range) and Brine Spit (long range). Both are telegraphed with a red glow and a rear-back.
///   Phase 2  (below 50% health) she is faster, her telegraphs are shorter, and she adds the Tide Slam,
///            a ground pound with a red danger circle that you must run out of (or jump).
/// The whip interrupts a Swipe or a Spit telegraph, but never a Tide Slam.
/// When her health drops to 25% she is Staggered (glows gold) and stunned for a few seconds: run up and press E to BANISH her.
/// She stays asleep until the Venator comes within activateRange of her.
/// </summary>
[RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
public class BossAI : MonoBehaviour
{
    public enum State { Dormant, Chase, Telegraph, Recover, Stunned, Banished }
    enum Attack { Swipe, Spit, Slam }

    public string displayName = "THE BRINE HAG";

    [Header("Final level (set by the Broadway setup tool)")]
    [Tooltip("Unique name saved when this Hag is banished.")]
    public string bossId = "";
    [Tooltip("The Clock Tower Hag. Banishing her wins the game.")]
    public bool isFinal;
    [Tooltip("Glow, spit and (if Tint Model is on) body color.")]
    public Color tint = new Color(0.35f, 1f, 0.55f);
    public bool tintModel;
    [Tooltip("WeaponType index unlocked when she is banished (-1 = none).")]
    public int rewardWeapon = -1;
    [Tooltip("Use the Tide Slam from the start instead of only in phase 2.")]
    public bool slamFromStart;

    [Header("Senses")]
    public float activateRange = 24f;
    public float loseInterestRange = 48f;
    public float eyeHeight = 2.2f;

    [Header("Movement")]
    public float chaseSpeed = 3.6f;
    public float enragedSpeedMultiplier = 1.35f;

    [Header("Swipe (close range)")]
    public float swipeTriggerRange = 4.2f;
    public float swipeHitRange = 5.2f;
    [Range(0f, 180f)] public float swipeAngle = 80f;
    public float swipeDamage = 20f;

    [Header("Brine Spit (long range)")]
    public float spitMinRange = 6f;
    public float spitMaxRange = 30f;
    public float spitSpeed = 14f;
    public float spitDamage = 12f;

    [Header("Tide Slam (phase 2 only)")]
    public float slamRadius = 6.5f;
    public float slamDamage = 25f;
    public float slamTelegraph = 1.1f;

    [Header("Timing")]
    public float telegraphTime = 0.9f;
    public float recoverTime = 1.0f;
    public float attackCooldown = 1.2f;
    public float stunTime = 3.5f;
    [Range(0f, 1f)] public float phaseTwoFraction = 0.5f;
    [Tooltip("Multiplies telegraph / recover / cooldown times in phase 2 (smaller = faster).")]
    public float enragedTimeScale = 0.7f;

    [Header("Visuals (assigned by the Week 04 setup tool)")]
    public Material slamZoneMaterial;
    public Material globMaterial;

    public State CurrentState { get; private set; } = State.Dormant;
    public bool IsEnraged { get; private set; }
    public EnemyHealth Health { get; private set; }
    /// <summary>True while she is awake and alive (the boss bar and the fight objective use this).</summary>
    public bool IsFighting => CurrentState != State.Dormant && CurrentState != State.Banished;

    NavMeshAgent agent;
    Animator anim;
    Transform player;
    HealthSystem playerHealth;
    Light glow;
    GameObject slamZone;
    Attack currentAttack;
    float stateTimer, nextAttackTime;
    Vector3 baseScale;
    bool wasStaggered;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int TelegraphHash = Animator.StringToHash("Telegraph");
    static readonly int AttackHash = Animator.StringToHash("Attack");
    static readonly int StaggerHash = Animator.StringToHash("Stagger");

    Color GreenGlow => tint;
    static readonly Color RedGlow = new Color(1f, 0.15f, 0.1f);
    static readonly Color GoldGlow = new Color(1f, 0.75f, 0.2f);

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        swipeDamage *= 1.35f; spitDamage *= 1.35f; slamDamage *= 1.35f; // final-build difficulty
        Health = GetComponent<EnemyHealth>();
        anim = GetComponentInChildren<Animator>();
        baseScale = transform.localScale;
        Health.OnBanished += OnBanished;
        Health.OnDamaged += OnDamaged;

        var glowGo = new GameObject("Boss Glow");
        glowGo.transform.SetParent(transform, false);
        glowGo.transform.localPosition = Vector3.up * 1.2f;
        glow = glowGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 9f;
        glow.color = GreenGlow;
        glow.intensity = 2f;
    }

    void Start()
    {
        var fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) { player = fpc.transform; playerHealth = fpc.GetComponent<HealthSystem>(); }

        // the NavMesh is built at runtime, so the agent starts disabled in the prefab and is switched on here
        agent.enabled = true;
        if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var hit, 4f, NavMesh.AllAreas))
            agent.Warp(hit.position);
        if (AgentReady) agent.isStopped = true;

        BuildSlamZone();
        ApplyColors();
    }

    /// <summary>Gives each district Hag her own color: body tint (optional) and the color of her spit.</summary>
    void ApplyColors()
    {
        if (globMaterial != null)
        {
            globMaterial = new Material(globMaterial);
            globMaterial.SetColor("_BaseColor", tint);
            globMaterial.SetColor("_Color", tint);
            globMaterial.EnableKeyword("_EMISSION");
            globMaterial.SetColor("_EmissionColor", tint * 3f);
        }
        if (!tintModel) return;
        var block = new MaterialPropertyBlock();
        Color body = Color.Lerp(Color.white, tint, 0.85f);
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", body);
            block.SetColor("_Color", body);
            r.SetPropertyBlock(block);
        }
    }

    bool AgentReady => agent.enabled && agent.isOnNavMesh;
    bool AnimReady => anim != null && anim.runtimeAnimatorController != null;
    float TimeScale => IsEnraged ? enragedTimeScale : 1f;

    void Update()
    {
        if (CurrentState == State.Banished) return;
        if (AnimReady) anim.SetFloat(SpeedHash, AgentReady ? agent.velocity.magnitude : 0f);
        if (!AgentReady || player == null) return;

        float dist = Vector3.Distance(transform.position, player.position);
        bool playerDead = playerHealth != null && playerHealth.IsDead;
        stateTimer -= Time.deltaTime;

        // phase change and stagger (health thresholds)
        if (!IsEnraged && IsFighting && Health.Current <= Health.maxHealth * phaseTwoFraction) EnterPhaseTwo();
        if (!wasStaggered && Health.IsStaggered && IsFighting)
        {
            wasStaggered = true;
            Enter(State.Stunned);
            HUDController.Toast("THE HAG IS STAGGERED  -  get close and press E to BANISH her!");
        }

        switch (CurrentState)
        {
            case State.Dormant:
                if (!playerDead && dist <= activateRange) Wake();
                break;

            case State.Chase:
                if (playerDead || dist > loseInterestRange) { GoDormant(); break; }
                agent.speed = chaseSpeed * (IsEnraged ? enragedSpeedMultiplier : 1f);
                agent.SetDestination(player.position);
                if (Time.time >= nextAttackTime) TryStartAttack(dist);
                break;

            case State.Telegraph:
                if (currentAttack != Attack.Slam) FacePlayer();
                PulseTelegraph();
                if (stateTimer <= 0f) ResolveAttack();
                break;

            case State.Recover:
                if (stateTimer <= 0f) Enter(State.Chase);
                break;

            case State.Stunned:
                if (stateTimer <= 0f) Enter(State.Chase);
                break;
        }
    }

    // ------------------------------------------------------------ states
    void Wake()
    {
        HUDController.Toast($"{displayName} RISES");
        Enter(State.Chase);
    }

    void GoDormant()
    {
        Enter(State.Dormant);
    }

    void EnterPhaseTwo()
    {
        IsEnraged = true;
        glow.intensity = 4f;
        AudioManager.PlayAt(Sfx.HagEnrage, transform.position);
        HUDController.Toast($"{displayName} IS ENRAGED  -  watch for the Tide Slam circle!");
    }

    void Enter(State s)
    {
        CurrentState = s;
        transform.localScale = baseScale;
        if (slamZone != null) slamZone.SetActive(false);
        SetGlow(s == State.Stunned ? GoldGlow : GreenGlow, IsEnraged ? 4f : 2f);
        if (AgentReady) agent.isStopped = s != State.Chase;

        switch (s)
        {
            case State.Telegraph:
                break; // set up by StartTelegraph
            case State.Recover:
                stateTimer = recoverTime * TimeScale;
                break;
            case State.Stunned:
                stateTimer = stunTime;
                nextAttackTime = Time.time + stunTime + 0.4f;
                if (AnimReady) anim.SetTrigger(StaggerHash);
                break;
            case State.Banished:
                if (AgentReady) agent.ResetPath();
                SetGlow(GoldGlow, 0f);
                break;
        }
    }

    void TryStartAttack(float dist)
    {
        bool canSlam = IsEnraged || slamFromStart;
        if (dist <= swipeTriggerRange)
        {
            StartTelegraph(canSlam && Random.value < 0.35f ? Attack.Slam : Attack.Swipe);
        }
        else if (canSlam && dist <= slamRadius + 2f && Random.value < 0.5f)
        {
            StartTelegraph(Attack.Slam);
        }
        else if (dist >= spitMinRange && dist <= spitMaxRange && HasLineOfSight())
        {
            StartTelegraph(Attack.Spit);
        }
    }

    void StartTelegraph(Attack attack)
    {
        currentAttack = attack;
        CurrentState = State.Telegraph;
        stateTimer = (attack == Attack.Slam ? slamTelegraph : telegraphTime) * TimeScale;
        if (AgentReady) agent.isStopped = true;
        SetGlow(RedGlow, 10f);
        if (AnimReady) anim.SetTrigger(TelegraphHash);
        AudioManager.PlayAt(attack == Attack.Slam ? Sfx.HagSlam : Sfx.HagGrowl, transform.position);

        if (attack == Attack.Slam && slamZone != null)
        {
            slamZone.transform.position = transform.position + Vector3.up * 0.06f;
            slamZone.transform.localScale = new Vector3(slamRadius * 2f, 0.02f, slamRadius * 2f);
            slamZone.SetActive(true);
        }
    }

    void PulseTelegraph()
    {
        // she rears back (grows a little) while winding up
        float total = (currentAttack == Attack.Slam ? slamTelegraph : telegraphTime) * TimeScale;
        float k = 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.01f, total));
        transform.localScale = baseScale * (1f + 0.15f * k);
    }

    void ResolveAttack()
    {
        if (AnimReady) anim.SetTrigger(AttackHash);
        if (slamZone != null) slamZone.SetActive(false);
        switch (currentAttack)
        {
            case Attack.Swipe: AudioManager.PlayAt(Sfx.HagSwipe, transform.position); break;
            case Attack.Spit: AudioManager.PlayAt(Sfx.HagSpit, transform.position); break;
            case Attack.Slam: AudioManager.PlayAt(Sfx.HagSlamHit, transform.position); break;
        }

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float flat = toPlayer.magnitude;

        switch (currentAttack)
        {
            case Attack.Swipe:
                if (flat <= swipeHitRange && Vector3.Angle(transform.forward, toPlayer) <= swipeAngle && playerHealth != null)
                    playerHealth.TakeDamage(swipeDamage, transform.position + Vector3.up * eyeHeight);
                break;

            case Attack.Spit:
                FireGlob();
                break;

            case Attack.Slam:
                bool grounded = player.position.y - transform.position.y < 0.9f; // jumping over the shockwave avoids it
                if (flat <= slamRadius && grounded && playerHealth != null)
                    playerHealth.TakeDamage(slamDamage, transform.position + Vector3.up);
                break;
        }

        nextAttackTime = Time.time + attackCooldown * TimeScale;
        Enter(State.Recover);
    }

    void FireGlob()
    {
        Vector3 origin = transform.position + Vector3.up * (eyeHeight * 0.8f) + transform.forward * 1.0f;
        Vector3 target = player.position + Vector3.up * 1.1f;
        Vector3 dir = (target - origin).normalized;

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Brine Glob";
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * 0.7f;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        var rend = go.GetComponent<Renderer>();
        if (rend != null && globMaterial != null) rend.sharedMaterial = globMaterial;

        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = GreenGlow;
        light.range = 5f;
        light.intensity = 2f;

        var glob = go.AddComponent<BrineGlob>();
        glob.Launch(dir * spitSpeed, spitDamage, transform);
    }

    // ------------------------------------------------------------ public hooks
    /// <summary>Called by the whip. Cancels a Swipe or Spit wind-up (but never the Tide Slam).</summary>
    public void Interrupt()
    {
        if (CurrentState != State.Telegraph || currentAttack == Attack.Slam) return;
        nextAttackTime = Time.time + 0.8f;
        Enter(State.Recover);
        stateTimer = 0.9f;
        HUDController.Toast("INTERRUPTED!");
    }

    void OnBanished()
    {
        Enter(State.Banished);
        if (BossProgress.Instance != null) BossProgress.Instance.ReportBanished(this);
    }

    void OnDamaged(float amount)
    {
        // shooting her from far away wakes her up too
        if (CurrentState == State.Dormant && AgentReady) Wake();
    }

    // ------------------------------------------------------------ helpers
    void BuildSlamZone()
    {
        slamZone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        slamZone.name = "Tide Slam Zone";
        var col = slamZone.GetComponent<Collider>();
        if (col != null) Destroy(col);
        var rend = slamZone.GetComponent<Renderer>();
        if (rend != null && slamZoneMaterial != null) rend.sharedMaterial = slamZoneMaterial;
        slamZone.SetActive(false);
    }

    void SetGlow(Color color, float intensity)
    {
        if (glow == null) return;
        glow.color = color;
        glow.intensity = intensity;
    }

    bool HasLineOfSight()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 1.2f;
        float dist = Vector3.Distance(eye, target);
        if (!VenatorPhysics.Raycast(new Ray(eye, (target - eye).normalized), dist + 1f, transform, out RaycastHit hit))
            return false;
        return hit.collider.transform.IsChildOf(player);
    }

    void FacePlayer()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 8f * Time.deltaTime);
    }

    void OnDestroy()
    {
        if (slamZone != null) Destroy(slamZone);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, activateRange);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, slamRadius);
    }
}
