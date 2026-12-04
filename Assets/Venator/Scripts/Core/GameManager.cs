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

    enum Menu { None, Title, Main, HowTo, Pause, Win, Lose }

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
    BossAI boss;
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

        boss = FindAnyObjectByType<BossAI>();
        if (boss != null) boss.Health.OnBanished += OnBossBanished;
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
        if (bossBanished || boss == null || !boss.IsFighting) return; // normal defeat: HealthSystem returns the Venator to the last Wardlight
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
        if (resources != null) resources.AddRelic();
        int lit = 0;
        foreach (var w in Wardlight.All) if (w.IsLit) lit++;
        int minutes = Mathf.FloorToInt(playTime / 60f);
        int seconds = Mathf.FloorToInt(playTime % 60f);
        winStatsText.text =
            $"Time   {minutes}:{seconds:00}\n" +
            $"Silver Marks   {(resources != null ? resources.Marks : 0)}\n" +
            $"Defeats   {deaths}\n" +
            $"Wardlights lit   {lit}/{Wardlight.All.Count}\n\n" +
            "<color=#FFD166>Relic earned: the Grapnel Chain</color>\n" +
            "<size=70%>(It opens new routes in the full game.)</size>";
        Open(Menu.Win);
    }

    void ShowLose()
    {
        bool hasSave = SaveSystem.Instance != null && SaveSystem.Instance.HasSave;
        loseHintText.text = hasSave
            ? "Retry to wake at your last Wardlight."
            : "You have not lit a Wardlight yet, so a retry starts the district over.";
        Open(Menu.Lose);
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
        if (menu == Menu.HowTo) cameFrom = current == Menu.Main ? Menu.Main : Menu.Pause;
        current = menu;
        SetFrozen(menu != Menu.None);
        foreach (var kv in pages) kv.Value.root.SetActive(kv.Key == menu);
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
        clicked?.onClick?.Invoke();
    }

    void UpdateObjective()
    {
        if (objectiveText == null) return;
        if (current == Menu.Title || current == Menu.Main) { objectiveText.text = ""; return; }

        if (boss == null) { objectiveText.text = ""; return; }

        if (bossBanished)
        {
            objectiveText.text = "<color=#FFD166>THE BRINE HAG IS BANISHED</color>";
        }
        else if (boss.IsFighting)
        {
            objectiveText.text = "OBJECTIVE:  BANISH THE BRINE HAG\n<size=70%>Hurt her until she glows gold, then press E up close.</size>";
        }
        else
        {
            int lit = 0;
            foreach (var w in Wardlight.All) if (w.IsLit) lit++;
            objectiveText.text = $"OBJECTIVE:  REACH THE PIER AND BANISH THE BRINE HAG\n<size=70%>Wardlights lit  {lit}/{Wardlight.All.Count}   (Esc = pause / how to play)</size>";
        }
    }

    void UpdateBossBar()
    {
        if (bossBarRoot == null) return;
        bool show = boss != null && boss.IsFighting && current != Menu.Title && current != Menu.Main;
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

    void AddButton(MenuPage page, string text, Action onClick, Func<bool> visible = null)
    {
        var rt = MakeRect("Button " + text, page.root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 64f));
        var bg = rt.gameObject.AddComponent<Image>();
        bg.color = ButtonNormal;
        bg.raycastTarget = false;
        var label = MakeLabel("Label", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 64f),
                              text, 34f, TextAlignmentOptions.Center, Cream);
        page.buttons.Add(new MenuButton { rect = rt, bg = bg, label = label, onClick = onClick, visible = visible });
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
            "Toonz  -  Proof of Concept", 22f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.6f));
    }

    void BuildMainPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Main, root, 60f);
        MakeLabel("Title", p.root.transform, C, C, new Vector2(0f, 320f), new Vector2(1400f, 130f), "VENATOR", 110f, TextAlignmentOptions.Center, Gold);
        MakeLabel("Blurb", p.root.transform, C, C, new Vector2(0f, 200f), new Vector2(1300f, 110f),
            "New York, 1920s. The veil has torn open and the Sovereigns have taken the city.\nFight through Harbor Gate and banish the Brine Hag.",
            28f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.85f));
        MakeLabel("Footer", p.root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1400f, 40f),
            "Toonz  -  Proof of Concept", 22f, TextAlignmentOptions.Center, new Color(Cream.r, Cream.g, Cream.b, 0.6f));

        AddButton(p, "CONTINUE HUNT", CloseMenus, () => SaveSystem.Instance != null && SaveSystem.Instance.HasSave);
        AddButton(p, "NEW HUNT", NewHunt);
        AddButton(p, "HOW TO PLAY", () => Open(Menu.HowTo));
        AddButton(p, "QUIT", QuitGame);
    }

    void BuildHowToPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.HowTo, root, -430f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 440f), new Vector2(1400f, 90f), "HOW TO PLAY", 70f, TextAlignmentOptions.Center, Gold);

        var body = MakeLabel("Body", p.root.transform, C, C, new Vector2(0f, 20f), new Vector2(1560f, 800f),
            "<color=#FFD166>WHAT IS VENATOR?</color>\n" +
            "You are the Venator, the last hunter of the Van Helsing line. A veil has torn open over 1920s New York and monster lords called Sovereigns are taking the city. You are fighting through the Harbor Gate district.\n\n" +
            "<color=#FFD166>OBJECTIVE</color>\n" +
            "Light the Wardlights, cross the gate, and banish the Brine Hag on the pier.  You WIN when she is banished.  You LOSE if she defeats you.\n\n" +
            "<color=#FFD166>CONTROLS</color>\n" +
            "WASD move   -   Mouse look   -   Space jump   -   Shift sprint   -   sprint then Ctrl to slide under low gaps\n" +
            "Left mouse: fire crossbow (hold)   -   R: reload   -   Right mouse: silver whip   -   H: drink a Tonic   -   E: use / BANISH   -   Esc: pause\n\n" +
            "<color=#FFD166>RULES</color>\n" +
            "-  Vitality never regenerates on its own. A Tonic heals 40%.\n" +
            "-  Grims and the Hag flash red before they strike. Whip them during the flash to interrupt (not the Hag's Tide Slam: run out of the red circle).\n" +
            "-  Hurt an enemy enough and it glows gold (Staggered). Get close, look at it and press E to BANISH it. It dies and you regain 25 Vitality.\n" +
            "-  Wardlights are checkpoints: press E to refill Vitality and Tonics and save. Resting brings the Grims back.\n" +
            "-  Walk into pickups: Silver Marks, Aether, Bolts and Vitality orbs.\n" +
            "-  If you fall in the street you return to the last Wardlight.",
            28f, TextAlignmentOptions.TopLeft, Cream);
        body.enableAutoSizing = true;
        body.fontSizeMin = 18f;
        body.fontSizeMax = 28f;
        body.lineSpacing = 4f;

        AddButton(p, "BACK", () => Open(cameFrom));
    }

    void BuildPausePage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Pause, root, 150f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 300f), new Vector2(1400f, 120f), "PAUSED", 100f, TextAlignmentOptions.Center, Gold);
        AddButton(p, "RESUME", CloseMenus);
        AddButton(p, "HOW TO PLAY", () => Open(Menu.HowTo));
        AddButton(p, "RESTART FROM LAST WARDLIGHT", () => ReloadScene(true));
        AddButton(p, "MAIN MENU", GoToMainMenu);
        AddButton(p, "QUIT GAME", QuitGame);
    }

    void BuildWinPage(Transform root, Vector2 C)
    {
        var p = MakePage(Menu.Win, root, -170f);
        MakeLabel("Header", p.root.transform, C, C, new Vector2(0f, 340f), new Vector2(1700f, 110f), "THE BRINE HAG IS BANISHED", 80f, TextAlignmentOptions.Center, Gold);
        MakeLabel("Sub", p.root.transform, C, C, new Vector2(0f, 250f), new Vector2(1400f, 50f), "VICTORY  -  Harbor Gate is yours.", 38f, TextAlignmentOptions.Center, Cream);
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
