// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Silver Marks, Aether and Relics.
using System;
using UnityEngine;

/// <summary>
/// The Silver Marks, Aether, and Relics the Venator is carrying (Week 03).
/// Sub-weapons will spend Aether in Week 04. Relics are awarded by Sovereigns from Week 04 on.
/// </summary>
public class PlayerResources : MonoBehaviour
{
    public int maxAether = 100;
    public int startingAether = 50;
    public int totalRelics = 8;

    public int Marks { get; private set; }
    public int Aether { get; private set; }
    public int Relics { get; private set; }

    public event Action OnChanged;

    void Awake()
    {
        Aether = Mathf.Min(startingAether, maxAether);
    }

    public void AddMarks(int amount)
    {
        if (amount <= 0) return;
        Marks += amount;
        OnChanged?.Invoke();
    }

    /// <summary>Returns how much Aether was actually added (0 when already full).</summary>
    public int AddAether(int amount)
    {
        int before = Aether;
        Aether = Mathf.Clamp(Aether + amount, 0, maxAether);
        OnChanged?.Invoke();
        return Aether - before;
    }

    public bool SpendAether(int amount)
    {
        if (amount > Aether) return false;
        Aether -= amount;
        OnChanged?.Invoke();
        return true;
    }

    public void AddRelic()
    {
        Relics = Mathf.Min(totalRelics, Relics + 1);
        OnChanged?.Invoke();
    }

    /// <summary>Used by SaveSystem when a save is loaded.</summary>
    public void SetState(int marks, int aether)
    {
        Marks = Mathf.Max(0, marks);
        Aether = Mathf.Clamp(aether, 0, maxAether);
        OnChanged?.Invoke();
    }
}
