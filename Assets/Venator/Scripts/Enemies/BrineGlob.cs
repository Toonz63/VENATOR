// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. The Hag's spit projectile.
using UnityEngine;

/// <summary>
/// A glob of brine spat by the Brine Hag. Flies straight, sphere-casts along its path (so it never
/// tunnels through walls) and hurts whatever IDamageable it hits first. Ignores the Hag's own colliders.
/// </summary>
public class BrineGlob : MonoBehaviour
{
    public float radius = 0.35f;
    public float lifetime = 4f;

    Vector3 velocity;
    float damage;
    Transform owner;
    float dieAt;
    bool launched;

    public void Launch(Vector3 initialVelocity, float hitDamage, Transform shooter)
    {
        velocity = initialVelocity;
        damage = hitDamage;
        owner = shooter;
        dieAt = Time.time + lifetime;
        launched = true;
    }

    void Update()
    {
        if (!launched) return;
        if (Time.time >= dieAt) { Destroy(gameObject); return; }

        Vector3 step = velocity * Time.deltaTime;
        float dist = step.magnitude;
        if (dist <= 0f) return;

        if (VenatorPhysics.SphereCast(transform.position, radius, step / dist, dist, owner, out RaycastHit hit))
        {
            var target = hit.collider.GetComponentInParent<IDamageable>();
            target?.TakeDamage(damage, hit.point);
            Destroy(gameObject);
            return;
        }
        transform.position += step;
    }
}
