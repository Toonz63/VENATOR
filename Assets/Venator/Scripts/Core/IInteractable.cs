using UnityEngine;

/// <summary>
/// Anything the Venator can use with E.
/// Wardlights in Week 03; the Workbench, Elevated Terminal and Relic Gates later.
/// </summary>
public interface IInteractable
{
    /// <summary>Text shown on the HUD while the player is close enough to use it.</summary>
    string Prompt { get; }

    void Interact(GameObject player);
}
