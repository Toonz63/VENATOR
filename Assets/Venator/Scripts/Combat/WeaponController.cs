// GENERATIVE AI DISCLOSURE: Student-written file. Claude (Anthropic) added SetAmmo for loading
// saves, the AudioManager sound lines, and (Dec 11) the multi-weapon system (Shotgun, SMG, Hand Cannon,
// Burst Rifle, weapon switching and unlocks) at Phoenix Toon's request in Dec 2026.
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum WeaponType { Crossbow, Shotgun, Smg, HandCannon, BurstRifle }

/// <summary>
/// The Venator's guns, reload (R), and whip lash (right mouse). Weapons: 1 Repeater Crossbow (start), 2 Shotgun,
/// 3 SMG, 4 Hand Cannon, 5 Burst Rifle. The four extra guns are unlocked by banishing the four district Hags.
/// Scroll wheel or 1-5 switches. All guns share one reserve of Bolts and reuse the crossbow sounds at other pitches.
/// Bolts aim at whatever is under the crosshair, so they hit what the player is looking at
/// even though they spawn from the crossbow on the right side of the screen.
/// </summary>
[RequireComponent(typeof(VenatorInput))]
public class WeaponController : MonoBehaviour
{
    [Header("References")]
    public Camera cam;
    public Transform muzzle;
    public Projectile boltPrefab;
    public Animator viewmodelAnimator;

    [Header("Repeater Crossbow (the starting weapon)")]
    public float boltSpeed = 60f;
    public float boltDamage = 25f;
    public float fireInterval = 0.22f;
    public int magazineSize = 18;
    public int startingReserve = 42;
    public int maxReserve = 60;
    public float reloadTime = 1.4f;

    class Stats
    {
        public string name;
        public int magazine;
        public float damage;
        public int pellets = 1;
        public float spread;       // degrees
        public float interval;
        public float reloadTime;
        public bool auto;
        public int burst = 1;
        public float speed = 60f;
        public float shotPitch = 1f;
        public float reloadPitch = 1f;
    }

    Stats[] stats;
    readonly int[] loadedPer = new int[5];
    int current;
    int unlockedMask = 1;

    public int Loaded => loadedPer[current];
    public int Reserve { get; private set; }
    public bool IsReloading { get; private set; }
    public string CurrentName => stats[current].name;
    public int CurrentWeapon => current;
    public int UnlockedMask => unlockedMask;
    public bool IsUnlocked(WeaponType t) => (unlockedMask & (1 << (int)t)) != 0;

    VenatorInput input;
    MouseLook look;
    HealthSystem health;
    FirstPersonController mover;
    WhipWeapon whip;
    float nextFireTime;
    bool prevFire, bursting;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int FireHash = Animator.StringToHash("Fire");
    static readonly int ReloadHash = Animator.StringToHash("Reload");
    static readonly int LashHash = Animator.StringToHash("Lash");

    void Awake()
    {
        input = GetComponent<VenatorInput>();
        look = GetComponent<MouseLook>();
        health = GetComponent<HealthSystem>();
        mover = GetComponent<FirstPersonController>();
        whip = GetComponent<WhipWeapon>();
        if (cam == null) cam = GetComponentInChildren<Camera>();

        stats = new[]
        {
            new Stats { name = "CROSSBOW",    magazine = magazineSize, damage = boltDamage, interval = fireInterval, reloadTime = reloadTime, auto = true,  speed = boltSpeed, shotPitch = 1f,    reloadPitch = 1f },
            new Stats { name = "SHOTGUN",     magazine = 6,  damage = 9f,  pellets = 8, spread = 5f, interval = 0.85f, reloadTime = 2.0f, auto = false, speed = 55f, shotPitch = 0.62f, reloadPitch = 0.85f },
            new Stats { name = "SMG",         magazine = 30, damage = 8f,  spread = 2.5f, interval = 0.07f, reloadTime = 1.6f, auto = true,  speed = 65f, shotPitch = 1.4f,  reloadPitch = 1.2f },
            new Stats { name = "HAND CANNON", magazine = 6,  damage = 95f, interval = 0.6f, reloadTime = 1.8f, auto = false, speed = 80f, shotPitch = 0.5f,  reloadPitch = 0.8f },
            new Stats { name = "BURST RIFLE", magazine = 24, damage = 17f, spread = 0.8f, burst = 3, interval = 0.45f, reloadTime = 1.7f, auto = false, speed = 70f, shotPitch = 1.1f,  reloadPitch = 1f },
        };
        for (int i = 0; i < stats.Length; i++) loadedPer[i] = stats[i].magazine;
        Reserve = Mathf.Min(startingReserve, maxReserve);
    }

    void Update()
    {
        if (AnimReady && mover != null)
            viewmodelAnimator.SetFloat(SpeedHash, mover.IsGrounded ? mover.PlanarSpeed : 0f);

        bool held = input.FireHeld;
        bool pressed = held && !prevFire;
        prevFire = held;

        if (health != null && health.IsDead) return;
        // don't shoot while the cursor is free, or on the click that re-locks it
        if (look != null && (!look.IsLocked || Time.frameCount - look.LockedFrame < 2)) return;

        HandleWeaponSwitch();

        if (input.ReloadPressed) TryReload();

        if (input.LashPressed && !IsReloading && !bursting && whip != null && whip.Lash())
            Trigger(LashHash);

        var st = stats[current];
        bool want = st.auto ? held : pressed;
        if (want && !IsReloading && !bursting && Time.time >= nextFireTime)
        {
            if (Loaded > 0) Fire();
            else if (Reserve > 0) TryReload();
            else nextFireTime = Time.time + 0.3f; // empty
        }
    }

    // ------------------------------------------------------------------ switching and unlocking
    void HandleWeaponSwitch()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame) Select(0);
            else if (kb.digit2Key.wasPressedThisFrame) Select(1);
            else if (kb.digit3Key.wasPressedThisFrame) Select(2);
            else if (kb.digit4Key.wasPressedThisFrame) Select(3);
            else if (kb.digit5Key.wasPressedThisFrame) Select(4);
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.1f) SelectNext(-1);
            else if (scroll < -0.1f) SelectNext(1);
        }
    }

    void SelectNext(int dir)
    {
        for (int step = 1; step <= 5; step++)
        {
            int i = ((current + dir * step) % 5 + 5) % 5;
            if (IsUnlocked((WeaponType)i)) { Select(i); return; }
        }
    }

    /// <summary>Switches to a weapon if it is unlocked. Cancels a reload in progress.</summary>
    public void Select(int index)
    {
        if (index < 0 || index >= 5 || index == current) return;
        if (!IsUnlocked((WeaponType)index)) return;
        StopAllCoroutines();
        IsReloading = false;
        bursting = false;
        current = index;
        nextFireTime = Time.time + 0.25f;
        HUDController.Toast(stats[current].name);
    }

    /// <summary>BossProgress calls this when a district Hag is banished.</summary>
    public void Unlock(WeaponType type, bool announce)
    {
        unlockedMask |= 1 << (int)type;
        if (announce) HUDController.Toast($"NEW WEAPON: {stats[(int)type].name}   (press {(int)type + 1})");
    }

    /// <summary>SaveSystem calls this when a save is loaded.</summary>
    public void SetUnlocked(int mask, int selected)
    {
        unlockedMask = mask | 1;
        if (selected >= 0 && selected < 5 && IsUnlocked((WeaponType)selected)) current = selected;
    }

    // ------------------------------------------------------------------ shooting
    void Fire()
    {
        var st = stats[current];
        if (st.burst > 1) StartCoroutine(BurstRoutine(st));
        else
        {
            FireShot(st);
            nextFireTime = Time.time + st.interval;
        }
    }

    IEnumerator BurstRoutine(Stats st)
    {
        bursting = true;
        for (int i = 0; i < st.burst; i++)
        {
            if (loadedPer[current] <= 0) break;
            FireShot(st);
            yield return new WaitForSeconds(0.06f);
        }
        bursting = false;
        nextFireTime = Time.time + st.interval;
    }

    void FireShot(Stats st)
    {
        loadedPer[current]--;

        Ray aim = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = VenatorPhysics.Raycast(aim, 300f, transform, out RaycastHit hit)
            ? hit.point
            : aim.origin + aim.direction * 300f;
        Vector3 origin = muzzle != null ? muzzle.position : aim.origin;
        Vector3 dir = (target - origin).normalized;

        if (boltPrefab != null)
        {
            for (int p = 0; p < st.pellets; p++)
            {
                Vector3 d = dir;
                if (st.spread > 0f)
                    d = (dir + Random.insideUnitSphere * Mathf.Tan(st.spread * Mathf.Deg2Rad)).normalized;
                Projectile bolt = Instantiate(boltPrefab, origin, Quaternion.LookRotation(d));
                bolt.Launch(d * st.speed, st.damage, transform);
            }
        }
        Trigger(FireHash);
        AudioManager.Play(Sfx.CrossbowShot, 1f, st.shotPitch);
    }

    public void TryReload()
    {
        var st = stats[current];
        if (IsReloading || bursting || Loaded >= st.magazine || Reserve <= 0) return;
        StartCoroutine(ReloadRoutine(current));
    }

    IEnumerator ReloadRoutine(int index)
    {
        var st = stats[index];
        IsReloading = true;
        Trigger(ReloadHash);
        AudioManager.Play(Sfx.Reload, 1f, st.reloadPitch);
        yield return new WaitForSeconds(st.reloadTime);
        int take = Mathf.Min(st.magazine - loadedPer[index], Reserve);
        loadedPer[index] += take;
        Reserve -= take;
        IsReloading = false;
    }

    /// <summary>Ammo pickups call this (Week 03).</summary>
    public int AddReserve(int amount)
    {
        int before = Reserve;
        Reserve = Mathf.Min(maxReserve, Reserve + amount);
        return Reserve - before;
    }

    /// <summary>SaveSystem calls this when a save is loaded (Week 03).</summary>
    public void SetAmmo(int loaded, int reserve)
    {
        loadedPer[current] = Mathf.Clamp(loaded, 0, stats[current].magazine);
        Reserve = Mathf.Clamp(reserve, 0, maxReserve);
    }

    bool AnimReady => viewmodelAnimator != null && viewmodelAnimator.runtimeAnimatorController != null;

    void Trigger(int hash)
    {
        if (AnimReady) viewmodelAnimator.SetTrigger(hash);
    }
}
