// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Dec 2026. It was then tested in Unity
// by Phoenix Toon. Makes a light flicker like a dying gas lamp.
using UnityEngine;

/// <summary>Makes a Light flicker. Used on street lamps, arena lights and the Venator's lantern.</summary>
[RequireComponent(typeof(Light))]
public class FlickerLight : MonoBehaviour
{
    [Range(0f, 1f)] public float amount = 0.3f;
    public float speed = 6f;
    [Tooltip("Chance per second that the light cuts out for a split second (0 = never).")]
    public float blackoutChance = 0f;

    Light lamp;
    float baseIntensity;
    float seed;
    float blackoutUntil;

    void Awake()
    {
        lamp = GetComponent<Light>();
        baseIntensity = lamp.intensity;
        seed = Random.value * 100f;
    }

    void Update()
    {
        if (blackoutChance > 0f && Time.time > blackoutUntil && Random.value < blackoutChance * Time.deltaTime)
            blackoutUntil = Time.time + Random.Range(0.05f, 0.25f);

        float n = Mathf.PerlinNoise(seed, Time.time * speed);
        float k = 1f - amount * n;
        lamp.intensity = Time.time < blackoutUntil ? baseIntensity * 0.1f : baseIntensity * k;
    }
}
