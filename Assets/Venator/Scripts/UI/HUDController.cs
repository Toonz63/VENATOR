// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Runtime-built HUD.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The real HUD (replaces the Week 01 DebugHUD). It builds its own Canvas when the game starts,
/// so nothing has to be wired up by hand, and every value is read straight from the game state:
///   bottom-left  Vitality bar, Aether bar, Tonics
///   bottom-right Bolts (loaded / reserve)
///   top-left     district name      top-center  compass      top-right  Silver Marks and Relics
///   center       crosshair, interaction / Banish prompt, pickup messages
/// F1 hides the controls list. F10 quits a built game.
/// Needs TextMeshPro Essentials (Window > TextMeshPro > Import TMP Essential Resources, one time).
/// </summary>
public class HUDController : MonoBehaviour
{
    static HUDController instance;

    /// <summary>Shows a short message near the top of the screen ("+5 Silver Marks"). Safe to call any time.</summary>
    public static void Toast(string message)
    {
        if (instance != null) instance.ShowToast(message);
    }

    static readonly Color Cream = new Color(0.92f, 0.89f, 0.78f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
    static readonly string[] CompassNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

    HealthSystem health;
    WeaponController weapons;
    PlayerResources resources;
    Interactor interactor;
    FirstPersonController mover;
    Transform camT;

    RectTransform vitalityFill, aetherFill;
    TMP_Text tonicsText, boltsText, districtText, marksText, promptText, toastText, deathText, helpText, stateText;
    Image flash;
    readonly List<TMP_Text> compassTexts = new List<TMP_Text>();
    float toastUntil;
    bool showHelp = false;
    bool built;

    void Awake()
    {
        instance = this;
        health = GetComponent<HealthSystem>();
        weapons = GetComponent<WeaponController>();
        resources = GetComponent<PlayerResources>();
        interactor = GetComponent<Interactor>();
        mover = GetComponent<FirstPersonController>();
        var cam = GetComponentInChildren<Camera>();
        if (cam != null) camT = cam.transform;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        if (TMP_Settings.defaultFontAsset == null)
        {
            Debug.LogError("VENATOR HUD: TextMeshPro Essentials are missing. Use Window > TextMeshPro > Import TMP Essential Resources, then press Play again.");
            enabled = false;
            return;
        }
        BuildUI();
        built = true;
    }

    // ------------------------------------------------------------------ building the UI
    static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Image MakeBlock(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var rt = MakeRect(name, parent, anchor, pivot, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TMP_Text MakeLabel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
                              string text, float fontSize, TextAlignmentOptions align, Color color)
    {
        var rt = MakeRect(name, parent, anchor, pivot, pos, size);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    static RectTransform MakeBar(string name, Transform parent, Vector2 pos, Vector2 size, Color fill)
    {
        var frame = MakeBlock(name, parent, Vector2.zero, Vector2.zero, pos, size, new Color(0f, 0f, 0f, 0.65f));
        var fillImg = MakeBlock(name + " Fill", frame.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, fill);
        var rt = fillImg.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(3f, 3f);
        rt.offsetMax = new Vector2(-3f, -3f);
        return rt;
    }

    static void SetFill(RectTransform fill, float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        fill.gameObject.SetActive(fraction > 0.001f);
        fill.anchorMax = new Vector2(fraction, 1f);
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Transform root = canvasGo.transform;

        Vector2 BL = Vector2.zero, BR = new Vector2(1f, 0f), TL = new Vector2(0f, 1f), TR = Vector2.one;
        Vector2 TC = new Vector2(0.5f, 1f), BC = new Vector2(0.5f, 0f), C = new Vector2(0.5f, 0.5f);

        // red flash when hit (full screen)
        flash = MakeBlock("Damage Flash", root, BL, BL, Vector2.zero, Vector2.zero, new Color(0.6f, 0f, 0f, 0f));
        var frt = flash.rectTransform;
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;

        // crosshair
        MakeBlock("Crosshair H", root, C, C, Vector2.zero, new Vector2(18f, 2f), new Color(1f, 0.95f, 0.85f, 0.9f));
        MakeBlock("Crosshair V", root, C, C, Vector2.zero, new Vector2(2f, 18f), new Color(1f, 0.95f, 0.85f, 0.9f));

        // bottom-left: Vitality, Aether, Tonics
        MakeLabel("Vitality Label", root, BL, BL, new Vector2(40f, 104f), new Vector2(300f, 28f), "VITALITY", 22f, TextAlignmentOptions.Left, Cream);
        vitalityFill = MakeBar("Vitality Bar", root, new Vector2(40f, 70f), new Vector2(440f, 28f), new Color(0.72f, 0.16f, 0.16f));
        aetherFill = MakeBar("Aether Bar", root, new Vector2(40f, 44f), new Vector2(440f, 16f), new Color(0.25f, 0.55f, 0.95f));
        MakeLabel("Aether Label", root, BL, BL, new Vector2(492f, 38f), new Vector2(200f, 26f), "AETHER", 20f, TextAlignmentOptions.Left, Cream);
        tonicsText = MakeLabel("Tonics", root, BL, BL, new Vector2(492f, 68f), new Vector2(400f, 30f), "", 24f, TextAlignmentOptions.Left, Cream);

        // bottom-right: bolts
        boltsText = MakeLabel("Bolts", root, BR, BR, new Vector2(-40f, 50f), new Vector2(600f, 50f), "", 40f, TextAlignmentOptions.Right, Cream);

        // bottom-center: movement state
        stateText = MakeLabel("Move State", root, BC, BC, new Vector2(0f, 40f), new Vector2(400f, 30f), "", 22f, TextAlignmentOptions.Center, Cream);

        // top-left: district
        districtText = MakeLabel("District", root, TL, TL, new Vector2(40f, -30f), new Vector2(560f, 40f), "", 28f, TextAlignmentOptions.Left, Cream);

        // top-right: marks and relics, then the controls list
        marksText = MakeLabel("Marks", root, TR, TR, new Vector2(-40f, -30f), new Vector2(600f, 40f), "", 28f, TextAlignmentOptions.Right, Cream);
        helpText = MakeLabel("Help", root, TR, TR, new Vector2(-40f, -84f), new Vector2(720f, 260f),
            "WASD move   Mouse look\n" +
            "Shift sprint   Space jump   Sprint then Ctrl = slide\n" +
            "LMB fire (hold)   R reload   RMB whip lash   1-5 / wheel weapons\n" +
            "E use Wardlight / BANISH a glowing gold Grim\n" +
            "H tonic   K test damage\n" +
            "F9 load save   F11 new hunt (deletes save)\n" +
            "Esc pause menu   F1 hide help   F10 quit",
            22f, TextAlignmentOptions.TopRight, new Color(Cream.r, Cream.g, Cream.b, 0.85f));
        helpText.gameObject.SetActive(false); // controls live in HOW TO PLAY; F1 shows them

        // top-center: compass
        var compassRt = MakeRect("Compass", root, TC, TC, new Vector2(0f, -22f), new Vector2(560f, 44f));
        var compassBg = compassRt.gameObject.AddComponent<Image>();
        compassBg.color = new Color(0f, 0f, 0f, 0.35f);
        compassBg.raycastTarget = false;
        foreach (string n in CompassNames)
        {
            var t = MakeLabel("Compass " + n, compassRt, C, C, Vector2.zero, new Vector2(80f, 40f), n,
                              n.Length == 1 ? 30f : 22f, TextAlignmentOptions.Center, Cream);
            compassTexts.Add(t);
        }
        MakeBlock("Compass Tick", compassRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(3f, 10f), Gold);

        // center: prompt, toast, death message
        promptText = MakeLabel("Prompt", root, C, C, new Vector2(0f, -130f), new Vector2(900f, 60f), "", 36f, TextAlignmentOptions.Center, Gold);
        toastText = MakeLabel("Toast", root, TC, TC, new Vector2(0f, -90f), new Vector2(1100f, 50f), "", 30f, TextAlignmentOptions.Center, Cream);
        deathText = MakeLabel("Death", root, C, C, new Vector2(0f, 120f), new Vector2(1600f, 70f),
            "THE NIGHT PREVAILS...  returning to the last light", 48f, TextAlignmentOptions.Center, new Color(0.85f, 0.35f, 0.3f));
        deathText.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ every frame
    void ShowToast(string message)
    {
        if (!built) return;
        toastText.text = message;
        toastText.alpha = 1f;
        toastUntil = Time.time + 2.5f;
    }

    void Update()
    {
        if (!built) return;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.f1Key.wasPressedThisFrame)
            {
                showHelp = !showHelp;
                helpText.gameObject.SetActive(showHelp);
            }
            if (kb.f10Key.wasPressedThisFrame) Application.Quit();
        }

        if (health != null)
        {
            SetFill(vitalityFill, health.Current / health.maxVitality);
            tonicsText.text = $"TONICS  {health.Tonics}/{health.maxTonics}   [H]";

            float hit = 1f - (Time.time - health.LastHitTime) / 0.35f;
            var c = flash.color;
            c.a = Mathf.Clamp01(hit) * 0.3f;
            flash.color = c;

            deathText.gameObject.SetActive(health.IsDead);
        }

        if (resources != null)
        {
            SetFill(aetherFill, resources.Aether / (float)resources.maxAether);
            marksText.text = $"SILVER MARKS  {resources.Marks}      RELICS  {resources.Relics}/{resources.totalRelics}";
        }

        if (weapons != null)
            boltsText.text = weapons.IsReloading ? "RELOADING..." : $"{weapons.CurrentName}  {weapons.Loaded} / {weapons.Reserve}";

        if (mover != null)
            stateText.text = mover.IsSliding ? "SLIDING" : mover.IsCrouched ? "CROUCHED" : mover.IsSprinting ? "SPRINT" : "";

        var district = DistrictManager.Instance;
        districtText.text = district == null ? "" : district.districtNumber > 0 ? $"DISTRICT {district.districtNumber}  -  {district.districtName}" : district.districtName;

        promptText.text = interactor != null ? interactor.Prompt : "";

        if (Time.time >= toastUntil) toastText.text = "";
        else toastText.alpha = Mathf.Clamp01((toastUntil - Time.time) / 0.6f);

        UpdateCompass();
    }

    void UpdateCompass()
    {
        float heading = camT != null ? camT.eulerAngles.y : 0f;
        for (int i = 0; i < compassTexts.Count; i++)
        {
            float delta = Mathf.DeltaAngle(heading, i * 45f);   // -180..180, 0 = straight ahead
            float visibility = 1f - Mathf.Abs(delta) / 90f;
            var t = compassTexts[i];
            if (visibility <= 0f) { t.alpha = 0f; continue; }
            t.alpha = visibility;
            ((RectTransform)t.transform).anchoredPosition = new Vector2(delta / 90f * 250f, 0f);
        }
    }
}
