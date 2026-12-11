// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Wardlight checkpoint: relight, rest, respawn point, save.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A Wardlight: an old gas lamp that works as a checkpoint.
/// Pressing E next to it relights it (it glows), sets the respawn point where the Venator stands,
/// refills Vitality and Tonics, respawns the district's Grims, and saves the game.
/// Resting at a lit Wardlight works again and again.
/// </summary>
public class Wardlight : MonoBehaviour, IInteractable
{
    public static readonly List<Wardlight> All = new List<Wardlight>();

    [Tooltip("Unique name used in the save file. Set by the Week 03 setup tool.")]
    public string id = "wardlight_01";
    public Transform flame;
    public Renderer flameRenderer;
    public Light flameLight;
    public Color litColor = new Color(1f, 0.75f, 0.35f);
    public Color unlitColor = new Color(0.22f, 0.2f, 0.2f);
    public float litScale = 0.35f;
    public float unlitScale = 0.12f;
    public float litIntensity = 4f;

    public bool IsLit { get; private set; }
    public string Prompt => IsLit ? "E  -  REST AT THE WARDLIGHT" : "E  -  RELIGHT THE WARDLIGHT";

    MaterialPropertyBlock block;
    Coroutine pop;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Awake()
    {
        block = new MaterialPropertyBlock();
        Apply(1f, 1f);
    }

    public void Interact(GameObject player)
    {
        bool firstTime = !IsLit;
        SetLit(true, true);
        AudioManager.Play(Sfx.Wardlight);

        var health = player.GetComponent<HealthSystem>();
        if (health != null)
        {
            health.SetRespawnPoint(player.transform.position, player.transform.rotation);
            health.RefillAll();
        }
        if (DistrictManager.Instance != null) DistrictManager.Instance.RespawnGrims();
        if (SaveSystem.Instance != null) SaveSystem.Instance.Save(id);

        HUDController.Toast(firstTime
            ? "WARDLIGHT LIT  -  Vitality and Tonics restored, progress saved"
            : "RESTED  -  Vitality and Tonics restored, progress saved");
    }

    /// <summary>Lights or darkens the lamp. SaveSystem uses this (without the effect) when a save loads.</summary>
    public void SetLit(bool lit, bool playEffect)
    {
        IsLit = lit;
        Apply(1f, 1f);
        if (playEffect && lit)
        {
            if (pop != null) StopCoroutine(pop);
            pop = StartCoroutine(Pop());
        }
    }

    IEnumerator Pop()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float k = 1f - t;
            Apply(1f + 1.4f * k, 1f + 2.5f * k);
            yield return null;
        }
        Apply(1f, 1f);
        pop = null;
    }

    void Apply(float scaleMultiplier, float intensityMultiplier)
    {
        if (flame != null) flame.localScale = Vector3.one * ((IsLit ? litScale : unlitScale) * scaleMultiplier);

        if (flameLight != null)
        {
            flameLight.color = litColor;
            flameLight.intensity = IsLit ? litIntensity * intensityMultiplier : 0f;
        }

        if (flameRenderer != null)
        {
            flameRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColor, IsLit ? litColor : unlitColor);
            block.SetColor(EmissionColor, IsLit ? litColor * 5f : Color.black);
            flameRenderer.SetPropertyBlock(block);
        }
    }
}
