// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Nov-Dec 2026. It was then tested in Unity
// by Phoenix Toon. Menus, objective, boss bar, win and lose.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runs the "game around the game" (Week 04): title screen, how-to-play, pause menu, the objective line,
/// the boss health bar, and the WIN and LOSE screens. Builds its own Canvas at runtime (like the HUD),
/// so nothing has to be wired up by hand.
///
///   WIN   banish the Brine Hag.
///   LOSE  the Venator is defeated while fighting the Brine Hag (anywhere else, a defeat just returns you to the last Wardlight).
///
/// Esc opens / closes the pause menu. Menus use the mouse. Time is frozen while any menu is open.
/// </summary>
[DefaultExecutionOrder(200)] // after SaveSystem (100), so a loaded save is already applied when the title shows
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    public static bool MenuOpen { get; private set; }

    /// <summary>Set before reloading the scene so the title screen is skipped (Retry, Play Again).</summary>
    static bool skipTitleOnce;
    /// <summary>Set before reloading the scene to land on the main menu (not the title screen).</summary>
    static bool openMainOnce;

    public float endScreenDelay = 2f;

    enum Menu { None, Title, Main, HowTo, Credits, Pause, Win, Lose }

    class MenuButton
    {
        public RectTransform rect;
        public Image bg;
        public TMP_Text label;
        public Action onClick;
        public Func<bool> visible;
    }

    class MenuPage
    {
        public GameObject root;
        public readonly List<MenuButton> buttons = new List<MenuButton>();
        public float firstButtonY;
        public Action onOpen;
    }

    static readonly Color Cream = new Color(0.92f, 0.89f, 0.78f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
    static readonly Color Red = new Color(0.85f, 0.3f, 0.25f);
    static readonly Color ButtonNormal = new Color(0.1f, 0.08f, 0.06f, 0.92f);
    static readonly Color ButtonHover = new Color(0.5f, 0.33f, 0.1f, 0.96f);

    // player pieces
    FirstPersonController fpc;
    HealthSystem health;
    PlayerResources resources;
    MouseLook look;
    readonly List<Behaviour> frozenWhileMenu = new List<Behaviour>();

    // boss
    BossAI[] bosses = new BossAI[0];
    BossAI finalBoss;
    bool bossBanished;

    // state
    Menu current = Menu.None;
    Menu cameFrom = Menu.Pause;
    bool frozen;
    float playTime;
    int deaths;
    float pendingWinAt, pendingLoseAt;
    bool built;

    // ui
    readonly Dictionary<Menu, MenuPage> pages = new Dictionary<Menu, MenuPage>();
    TMP_Text objectiveText, winStatsText, loseHintText;
    RectTransform bossBarRoot, bossFill;
    TMP_Text bossNameText;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        MouseLook.InputBlocked = false;
        MenuOpen = false;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
        MouseLook.InputBlocked = false;
        MenuOpen = false;
    }

    void Start()
    {
        if (TMP_Settings.defaultFontAsset == null)
        {
            Debug.LogError("VENATOR: TextMeshPro Essentials are missing, so the menus cannot be built. Use Window > TextMeshPro > Import TMP Essential Resources, then press Play again.");
            enabled = false;
            return;
        }

        fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null)
        {
            health = fpc.GetComponent<HealthSystem>();
            resources = fpc.GetComponent<PlayerResources>();
            look = fpc.GetComponent<MouseLook>();
            AddFrozen(fpc.GetComponent<MouseLook>());
            AddFrozen(fpc);
            AddFrozen(fpc.GetComponent<Interactor>());
            AddFrozen(fpc.GetComponent<WeaponController>());
            AddFrozen(health);
            if (health != null) health.OnDeath += OnPlayerDeath;
        }

#pragma warning disable CS0618
        bosses = FindObjectsByType<BossAI>(FindObjectsSortMode.None);
#pragma warning restore CS0618
        foreach (var b in bosses) if (b.isFinal) finalBoss = b;
        if (finalBoss == null && bosses.Length == 1) finalBoss = bosses[0]; // the single-Hag proof of concept level
        if (finalBoss != null) finalBoss.Health.OnBanished += OnBossBanished;
        else Debug.LogWarning("VENATOR: no Brine Hag (BossAI) was found in this scene, so there is nothing to win. Run Venator > Build Week 04.");

        BuildUI();
        built = true;

        if (skipTitleOnce) { skipTitleOnce = false; openMainOnce = false; }
        else if (openMainOnce) { openMainOnce = false; Open(Menu.Main); }
        else Open(Menu.Title);
    }

    void AddFrozen(Behaviour b)
    {
        if (b != null) frozenWhileMenu.Add(b);
    }

    // ------------------------------------------------------------------ game flow
    void OnPlayerDeath()
    {
        deaths++;
        if (bossBanished || finalBoss == null || ActiveBoss() == null) return; // normal defeat: HealthSystem returns the Venator to the last Wardlight
        pendingLoseAt = Time.unscaledTime + 1.0f;
    }

    void OnBossBanished()
    {
        bossBanished = true;
        pendingLoseAt = 0f;
        pendingWinAt = Time.unscaledTime + endScreenDelay;
    }

    void ShowWin()
    {
        int lit = 0;
        foreach (var w in Wardlight.All) if (w.IsLit) lit++;
        int minutes = Mathf.FloorToInt(playTime / 60f);
        int seconds = Mathf.FloorToInt(playTime % 60f);
        winStatsText.text =
            $"Time   {minutes}:{seconds:00}\n" +
            $"Silver Marks   {(resources != null ? resources.Marks : 0)}\n" +
            $"Defeats   {deaths}\n" +
            $"Wardlights lit   {lit}/{Wardlight.All.Count}\n\n" +
            $"<color=#FFD166>All {(BossProgress.Instance != null ? BossProgress.Instance.bossesRequired : 4)} district Hags and the final Brine Hag are banished.</color>\n" +
            "<size=70%>Broadway is safe  -  for tonight.</size>";
        Open(Menu.Win);
        AudioManager.Play(Sfx.Win);
    }

    void ShowLose()
    {
        bool hasSave = SaveSystem.Instance != null && SaveSystem.Instance.HasSave;
        loseHintText.text = hasSave
            ? "Retry to wake at your last Wardlight."
            : "You have not lit a Wardlight yet, so a retry starts the district over.";
        Open(Menu.Lose);
        AudioManager.Play(Sfx.Lose);
    }

    void ReloadScene(bool skipTitle)
    {
        skipTitleOnce = skipTitle;
        Time.timeScale = 1f;
        MouseLook.InputBlocked = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void GoToMainMenu()
    {
        openMainOnce = true;
        ReloadScene(false);
    }

    void NewHunt()
    {
        if (SaveSystem.Instance != null) SaveSystem.Instance.DeleteSave();
        ReloadScene(true);
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ menus open / close
    void Open(Menu menu)
    {
        if (!built) return;
        if (menu == Menu.HowTo || menu == Menu.Credits) cameFrom = current == Menu.Main ? Menu.Main : Menu.Pause;
        current = menu;
        SetFrozen(menu != Menu.None);
        foreach (var kv in pages) kv.Value.root.SetActive(kv.Key == menu);
        AudioManager.SetMusic(menu == Menu.Win || menu == Menu.Lose ? "" : menu == Menu.None || menu == Menu.Pause ? "district" : "menu");
        if (menu != Menu.None) pages[menu].onOpen?.Invoke();
    }

    void CloseMenus() => Open(Menu.None);

    void SetFrozen(bool on)
    {
        if (frozen == on) return;
        frozen = on;
        MenuOpen = on;
        MouseLook.InputBlocked = on;
        Time.timeScale = on ? 0f : 1f;
        foreach (var b in frozenWhileMenu) if (b != null) b.enabled = !on;

        if (on)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.visible = false;
            if (look != null) look.Relock();
            else Cursor.lockState = CursorLockMode.Locked;
        }
    }

    void HandleEscape()
    {
        switch (current)
        {
            case Menu.Pause: CloseMenus(); break;
            case Menu.HowTo: Open(cameFrom); break;
            case Menu.Credits: Open(cameFrom); break;
        }
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (!built) return;
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (current == Menu.None)
        {
            playTime += Time.deltaTime;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Open(Menu.Pause);
            else
            {
                if (pendingWinAt > 0f && Time.unscaledTime >= pendingWinAt) { pendingWinAt = 0f; ShowWin(); }
                else if (pendingLoseAt > 0f && Time.unscaledTime >= pendingLoseAt) { pendingLoseAt = 0f; ShowLose(); }
            }
        }
        else
        {
            if (current == Menu.Title)
            {
                bool anyKey = kb != null && kb.anyKey.wasPressedThisFrame;
                bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
                if (anyKey || click) Open(Menu.Main);
            }
            else
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) HandleEscape();
                UpdateButtons(mouse);
            }
        }

        UpdateObjective();
        UpdateBossBar();
    }

    void UpdateButtons(Mouse mouse)
    {
        if (!pages.TryGetValue(current, out var page)) return;

        float y = page.firstButtonY;
        foreach (var b in page.buttons)
        {
            bool show = b.visible == null || b.visible();
            b.rect.gameObject.SetActive(show);
            if (!show) continue;
            b.rect.anchoredPosition = new Vector2(0f, y);
            y -= 80f;
        }

        if (mouse == null) return;
        Vector2 pos = mouse.position.ReadValue();
        bool click = mouse.leftButton.wasPressedThisFrame;
        MenuButton clicked = null;

        foreach (var b in page.buttons)
        {
            if (!b.rect.gameObject.activeSelf) continue;
            bool hover = RectTransformUtility.RectangleContainsScreenPoint(b.rect, pos, null);
            b.bg.color = hover ? ButtonHover : ButtonNormal;
            b.label.color = hover ? Gold : Cream;
            if (hover && click) clicked = b;
        }
        if (clicked != null)
        {
            AudioManager.Play(Sfx.MenuClick);
            clicked.onClick?.Invoke();
        }
    }

    void UpdateObjective()
    {
        if (objectiveText == null) return;
        if (current == Menu.Title || current == Menu.Main) { objectiveText.text = ""; return; }

        if (finalBoss == null) { objectiveText.text = ""; return; }

        var active = ActiveBoss();
        var progress = BossProgress.Instance;
        if (bossBanished)
        {
            objectiveText.text = "<color=#FFD166>THE FINAL HAG IS BANISHED</color>";
        }
        else if (active != null)
        {
            objectiveText.text = $"OBJECTIVE:  BANISH {active.displayName}\n<size=70%>Hurt her until she glows gold, then press E up close.</size>";
        }
        else if (progress != null && !progress.GateOpen)
        {
            objectiveText.text = $"OBJECTIVE:  BANISH THE FOUR DISTRICT HAGS  ({progress.DefeatedCount}/{progress.bossesRequired})\n" +
                                 "<size=70%>Enter each district through its IN door off Broadway. Each Hag guards a new weapon.</size>";
        }
        else if (progress != null)
        {
            objectiveText.text = "OBJECTIVE:  CLIMB THE CLOCK TOWER AND BANISH THE FINAL HAG\n<size=70%>The tower gate at the north end of Broadway is open.</size>";
        }
        else
        {
            int lit = 0;
            foreach (var w in Wardlight.All) if (w.IsLit) lit++;
            objectiveText.text = $"OBJECTIVE:  REACH THE PIER AND BANISH THE BRINE HAG\n<size=70%>Wardlights lit  {lit}/{Wardlight.All.Count}   (Esc = pause / how to play)</size>";
        }
    }

    /// <summary>The Hag that is awake and fighting right now (null if none).</summary>
    BossAI ActiveBoss()
    {
        BossAI best = null;
        float bestDist = float.MaxValue;
        foreach (var b in bosses)
        {
            if (b == null || !b.IsFighting) continue;
            float d = fpc != null ? (b.transform.position - fpc.transform.position).sqrMagnitude : 0f;
            if (d < bestDist) { bestDist = d; best = b; }
        }
        return best;
    }

    void UpdateBossBar()
    {
        if (bossBarRoot == null) return;
        var boss = ActiveBoss();
        bool show = boss != null && current != Menu.Title && current != Menu.Main;
        bossBarRoot.gameObject.SetActive(show);
        if (!show) return;

        float f = Mathf.Clamp01(boss.Health.Current / boss.Health.maxHealth);
        bossFill.gameObject.SetActive(f > 0.001f);
        bossFill.anchorMax = new Vector2(f, 1f);
        bossNameText.text = boss.IsEnraged ? boss.displayName + "  -  ENRAGED" : boss.displayName;
        bossNameText.color = boss.Health.IsStaggered ? Gold : Cream;
    }

    // ------------------------------------------------------------------ UI building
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

    MenuPage MakePage(Menu menu, Transform canvas, float firstButtonY)
    {
        var rt = MakeRect(menu + " Page", canvas, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var bg = rt.gameObject.AddComponent<Image>();
        bg.color = menu == Menu.Pause ? new Color(0.02f, 0.015f, 0.03f, 0.82f) : Color.black; // every screen except Pause is solid black
        bg.raycastTarget = false;
        var page = new MenuPage { root = rt.gameObject, firstButtonY = firstButtonY };
        pages[menu] = page;
        rt.gameObject.SetActive(false);
        return page;
    }

    MenuButton AddButton(MenuPage page, string text, Action onClick, Func<bool> visible = null)
    {
        var rt = MakeRect("Button " + text, page.root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 64f));
        var bg = rt.gameObject.AddComponent<Image>();
        bg.color = ButtonNormal;
        bg.raycastTarget = false;
        var label = MakeLabel("Label", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 64f),
                              text, 34f, TextAlignmentOptions.Center, Cream);
        var button = new MenuButton { rect = rt, bg = bg, label = label, onClick = onClick, visible = visible };
        page.buttons.Add(button);
        return button;
    }

    /// <summary>A button that shows the master volume and steps it 100, 75, 50, 25, 0 and back to 100.</summary>
    void AddVolumeButton(MenuPage page)
    {
        MenuButton b = null;
        string Text() => $"VOLUME:  {Mathf.RoundToInt(AudioManager.MasterVolume * 100f)}%";
        b = AddButton(page, Text(), () =>
        {
            int step = Mathf.RoundToInt(AudioManager.MasterVolume * 4f);
            step = (step + 4) % 5;
            AudioManager.MasterVolume = step / 4f;
            b.label.text = Text();
        });
        page.onOpen = () => b.label.text = Text();
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f; // match height, so the menus keep the same vertical layout on ultrawide screens
        Transform root = canvasGo.transform;

        Vector2 TL = new Vector2(0f, 1f), TC = new Vector2(0.5f, 1f), C = new Vector2(0.5f, 0.5f);

        // always-on bits: objective (top-left, under the district name) and the boss bar (top-center)
        objectiveText = MakeLabel("Objective", root, TL, TL, new Vector2(40f, -76f), new Vector2(1100f, 80f), "", 26f, TextAlignmentOptions.TopLeft, Gold);

        bossBarRoot = MakeRect("Boss Bar", root, TC, TC, new Vector2(0f, -84f), new Vector2(900f, 60f));
        bossNameText = MakeLabel("Boss Name", bossBarRoot, C, C, new Vector2(0f, 14f), new Vector2(900f, 30f), "", 26f, TextAlignmentOptions.Center, Cream);
        var frame = MakeBlock("Boss Bar Frame", bossBarRoot, C, C, new Vector2(0f, -14f), new Vector2(900f, 22f), new Color(0f, 0f, 0f, 0.7f));
        var fillImg = MakeBlock("Boss Bar Fill", frame.transform, C, C, Vector2.zero, Vector2.zero, new Color(0.35f, 0.75f, 0.45f));
        bossFill = fillImg.rectTransform;
        bossFill.anchorMin = Vector2.zero;
        bossFill.anchorMax = Vector2.one;
        bossFill.offsetMin = new Vector2(3f, 3f);
        bossFill.offsetMax = new Vector2(-3f, -3f);
        bossBarRoot.gameObject.SetActive(false);

        BuildTitlePage(root, C);
        BuildMainPage(root, C);
        BuildHowToPage(root, C);
        BuildCreditsPage(root, C);
        BuildPausePage(root, C);
        BuildWinPage(root, C);
        BuildLosePage(root, C);
    }

    void BuildTitlePage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Title, root, 0f);
        MakeLabel("Title", p.root.transform, C, C, new Vector2(0f, 150f), new Vector2(1400f, 190f), "VENATOR", 170f, TextAlignmentOptions.Center, Gold);
        MakeLabel("Tagline", p.root.transform, C, C, new Vector2(0f, 20f), new Vector2(1400f, 50f), "the last hunter of an old bloodline", 38f, TextAlignmentOptions.Center, Cream);
        MakeLabel("Prompt", p.root.transform, C, C, new Vector2(0f, -220f), new Vector2(1400f, 50f), "PRESS ANY KEY", 34f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.8f));
        MakeLabel("Footer", p.root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1400f, 40f),
            "Toonz  -  Final Build", 22f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.6f));
    }

    void BuildMainPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Main, root, 100f);
        MakeLabel("Title", p.root.transform, C, C, new Vector2(0f, 320f), new Vector2(1400f, 130f), "VENATOR", 110f, TextAlignmentOptions.Center, Gold);
        MakeLabel("Blurb", p.root.transform, C, C, new Vector2(0f, 200f), new Vector2(1300f, 110f),
            "New York, 1920s. The veil has torn open and the Sovereigns have taken the city.\nFight down Broadway, banish the five Brine Hags, and end the nightmare.",
            28f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.85f));
        MakeLabel("Footer", p.root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1400f, 40f),
            "Toonz  -  Final Build", 22f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.6f));

        AddButton(p, "CONTINUE HUNT", CloseMenus, () => SaveSystem.Instance != null && SaveSystem.Instance.HasSave);
        AddButton(p, "NEW HUNT", NewHunt);
        AddButton(p, "HOW TO PLAY", () => Open(Menu.HowTo));
        AddVolumeButton(p);
        AddButton(p, "CREDITS", () => Open(Menu.Credits));
        AddButton(p, "QUIT", QuitGame);
    }

    void BuildHowToPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.HowTo, root, -430f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 440f), new Vector2(1400f, 90f), "HOW TO PLAY", 70f, TextAlignmentOptions.Center, Gold);

        var body = MakeLabel("Body", p.root.transform, C, C, new Vector2(0f, 20f), new Vector2(1560f, 800f),
            "<color=#FFD166>WHAT IS VENATOR?</color>\n" +
            "You are the Venator, the last hunter of the Van Helsing line. A veil has torn open over 1920s New York and monster lords called Sovereigns are taking the city. You are fighting down Broadway, the one road through the city.\n\n" +
            "<color=#FFD166>OBJECTIVE</color>\n" +
            "Walk down Broadway and enter the four districts (Hotel, Harbor, Chinatown, Theater) through their IN doors. Each is ruled by a coloured Brine Hag: banish her to win a new weapon and leave through the OUT door. When all four are banished the Clock Tower gate opens. Climb to the roof and banish the final Brine Hag.  You LOSE if a Hag defeats you.\n\n" +
            "<color=#FFD166>CONTROLS</color>\n" +
            "WASD move   -   Mouse look   -   Space jump   -   Shift sprint   -   sprint then Ctrl to slide under low gaps\n" +
            "Left mouse: fire (hold)   -   R: reload   -   Right mouse: silver whip   -   H: drink a Tonic   -   E: use / BANISH   -   Esc: pause\n" +
            "1-5 or mouse wheel: switch weapon   -   F1: show / hide the controls on screen   -   F9: load save   -   F11: new hunt (deletes save)   -   F10: quit\n\n" +
            "<color=#FFD166>RULES</color>\n" +
            "-  Vitality never regenerates on its own. A Tonic heals 40%.\n" +
            "-  Grims and the Hag flash red before they strike. Whip them during the flash to interrupt (not the Hag's Tide Slam: run out of the red circle).\n" +
            "-  Hurt an enemy enough and it glows gold (Staggered). Get close, look at it and press E to BANISH it. It dies and you regain 25 Vitality.\n" +
            "-  Wardlights are checkpoints: press E to refill Vitality and Tonics and save. Resting brings the Grims back.\n" +
            "-  Weapons: 1 Crossbow, 2 Shotgun (Amber Hag), 3 SMG (Azure Hag), 4 Hand Cannon (Crimson Hag), 5 Burst Rifle (Violet Hag). All share one Bolt reserve.\n" +
            "-  Walk into pickups: Silver Marks, Aether, Bolts and Vitality orbs.\n" +
            "-  If you fall in the street you return to the last Wardlight.",
            28f, TextAlignmentOptions.TopLeft, Cream);
        body.enableAutoSizing = true;
        body.fontSizeMin = 18f;
        body.fontSizeMax = 28f;
        body.lineSpacing = 4f;

        AddButton(p, "BACK", () => Open(cameFrom));
    }

    void BuildCreditsPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Credits, root, -430f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 440f), new Vector2(1400f, 90f), "CREDITS", 70f, TextAlignmentOptions.Center, Gold);

        // Sounds are from Freesound.org. They were trimmed and volume-adjusted for the game. Keep this in step with AUDIO_CREDITS.md.
        var body = MakeLabel("Body", p.root.transform, C, C, new Vector2(0f, 20f), new Vector2(1560f, 800f),
            "<color=#FFD166>GAME</color>\n" +
            "VENATOR by Toonz  -  Phoenix Toon (solo developer). Made with Unity.\n" +
            "Some scripts were drafted by Claude (Anthropic) at Phoenix's request.\n" +
            "Each of those files says so at the top.\n" +
            "The 3D models (Grim and the first-person arms) were made by Claude (Anthropic).\n\n" +
            "<color=#FFD166>MUSIC</color>   (Freesound.org)\n" +
            "\"purgatory_ambient\" by X3nus  -  CC BY 4.0\n\n" +
            "<color=#FFD166>SOUND EFFECTS</color>   (Freesound.org)\n" +
            "Crossbow: \"Crossbow Firing and Hitting Target\" by Ali_6868  -  CC0\n" +
            "Reload: \"Assault Rifle Reload\" by qubodup  -  CC0\n" +
            "Whip: \"whip crack B\" by cetsoundcrew  -  CC BY 4.0\n" +
            "Banish: \"custom_electrical_lance_impact_02152026\" by Artninja  -  CC BY 4.0\n" +
            "Pickup: \"pickup_item_pop_effect\" by LSpec  -  CC0\n" +
            "Wardlight: \"Zippo lighter ignite\" by RSSC  -  CC0\n" +
            "Menu click: \"Click menu\" by SLV443  -  CC0\n" +
            "Hag swipe: \"Slash1\" by Wenpire  -  CC0\n" +
            "Hag slam: \"GROSS IMPACT\" by magnuswaker  -  CC0\n" +
            "Hag spit: \"Waboba Moon Ball Water Splash 1\" by qubodup  -  CC0\n" +
            "Hag roars: \"Zombie/Monster roars, growls, grunts, devouring sounds (juicy)\" by umnachtung  -  CC BY 4.0\n" +
            "Victory: \"victory\" by Loyalty_Freak_Music  -  CC0\n" +
            "Defeat: \"Victory and Defeat Soundbites\" by Quazy1  -  CC BY 4.0\n\n" +
            "<size=75%>CC BY 4.0: creativecommons.org/licenses/by/4.0   -   CC0: creativecommons.org/publicdomain/zero/1.0</size>",
            24f, TextAlignmentOptions.TopLeft, Cream);
        body.enableAutoSizing = true;
        body.fontSizeMin = 16f;
        body.fontSizeMax = 24f;
        body.lineSpacing = 4f;

        AddButton(p, "BACK", () => Open(cameFrom));
    }

    void BuildPausePage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Pause, root, 150f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 300f), new Vector2(1400f, 120f), "PAUSED", 100f, TextAlignmentOptions.Center, Gold);
        AddButton(p, "RESUME", CloseMenus);
        AddButton(p, "HOW TO PLAY", () => Open(Menu.HowTo));
        AddVolumeButton(p);
        AddButton(p, "CREDITS", () => Open(Menu.Credits));
        AddButton(p, "RESTART FROM LAST WARDLIGHT", () => ReloadScene(true));
        AddButton(p, "MAIN MENU", GoToMainMenu);
        AddButton(p, "QUIT GAME", QuitGame);
    }

    void BuildWinPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Win, root, -170f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 340f), new Vector2(1700f, 110f), "THE BRINE HAG IS BANISHED", 80f, TextAlignmentOptions.Center, Gold);
        MakeLabel("Sub", p.root.transform, C, C, new Vector2(0f, 250f), new Vector2(1400f, 50f), "VICTORY  -  Broadway is yours.", 38f, TextAlignmentOptions.Center, Cream);
        winStatsText = MakeLabel("Stats", p.root.transform, C, C, new Vector2(0f, 60f), new Vector2(900f, 320f), "", 36f, TextAlignmentOptions.Center, Cream);
        AddButton(p, "PLAY AGAIN", NewHunt);
        AddButton(p, "MAIN MENU", GoToMainMenu);
        AddButton(p, "QUIT GAME", QuitGame);
    }

    void BuildLosePage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Lose, root, -10f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 330f), new Vector2(1500f, 130f), "YOU HAVE FALLEN", 100f, TextAlignmentOptions.Center, Red);
        MakeLabel("Sub", p.root.transform, C, C, new Vector2(0f, 230f), new Vector2(1400f, 50f), "DEFEAT  -  The Brine Hag claims another hunter.", 38f, TextAlignmentOptions.Center, Cream);
        loseHintText = MakeLabel("Hint", p.root.transform, C, C, new Vector2(0f, 150f), new Vector2(1400f, 50f), "", 28f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.8f));
        AddButton(p, "RETRY", () => ReloadScene(true));
        AddButton(p, "MAIN MENU", GoToMainMenu);
        AddButton(p, "QUIT GAME", QuitGame);
    }
}
