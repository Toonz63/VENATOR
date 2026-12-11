// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Dec 2026. It was then tested in Unity
// by Phoenix Toon. Updates the HUD district name when the player enters an area.
using UnityEngine;

/// <summary>A trigger box. When the Venator walks in, the HUD shows this area's name.</summary>
[RequireComponent(typeof(BoxCollider))]
public class DistrictZone : MonoBehaviour
{
    public int districtNumber;
    public string zoneName = "BROADWAY";

    void Reset() { GetComponent<BoxCollider>().isTrigger = true; }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<FirstPersonController>() == null) return;
        var dm = DistrictManager.Instance;
        if (dm == null) return;
        dm.districtNumber = districtNumber;
        dm.districtName = zoneName;
    }
}
