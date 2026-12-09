using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Collection (GDD §5.2): the content database in four tabs, a card grid on the left
// and the selected entry on the right. Entries not met yet (CollectionProgress) show as a silhouette and "???".
// Q/E or Tab switch tabs, 1-4 jump to one, arrows/WASD browse, Esc goes back.
// The mouse clicks tabs and cards, hovers cards and scrolls the grid.
public class CollectionScreen : MonoBehaviour
{
    const int Columns = 5;
    const float CardWidth = 190f;
    const float CardHeight = 210f;
    const float CardSpacing = 16f;
    const float GridPadding = 24f;
    const float Margin = 60f;
    const string Accent = "#19D3F3"; // NeonPalette.Cyan

    static readonly string[] TabNames = { "Weapons", "Evolutions", "Passive items", "Enemies & bosses" };

    [SerializeField] ContentDatabase content;
    [Tooltip("Menu that opens this screen and gets the focus back on Esc. Empty = standalone.")]
    [SerializeField] MainMenu menu;
    [Tooltip("Standalone only: scene loaded on Esc. Empty = Esc does nothing.")]
    [SerializeField] string backScene;
    [SerializeField] bool openOnStart;
    [Tooltip("Shows every entry as unlocked. Can be toggled in Play mode.")]
    [SerializeField] bool revealAll;
    [Tooltip("Headings, tabs and the icon letters. Empty = the built-in font.")]
    [SerializeField] Font headingFont;
    [SerializeField] Color panelColor = NeonPalette.WithAlpha(NeonPalette.Violet, 0.2f);
    [SerializeField] Color cardColor = NeonPalette.WithAlpha(NeonPalette.Violet, 0.35f);
    [SerializeField] Color cardSelectedColor = NeonPalette.Violet;
    [Tooltip("Tint of a locked entry's sprite.")]
    [SerializeField] Color silhouetteColor = new Color(0.04f, 0.02f, 0.07f, 1f);

    class Entry
    {
        public string id;
        public string name;
        public string kind;
        public string description;
        public string details;
        public string lockedHint;
        public Sprite icon;
        public Color tint = Color.white;
        public bool boss;
    }

    class Card
    {
        public GameObject root;
        public Image background;
        public Outline outline;
        public Image icon;
        public Text letter;
        public Text name;
    }

    class TabButton
    {
        public Image background;
        public Outline outline;
        public Text label;
    }

    readonly List<Entry>[] entries = { new List<Entry>(), new List<Entry>(), new List<Entry>(), new List<Entry>() };
    readonly int[] selectedPerTab = new int[TabNames.Length];
    readonly List<Card> cards = new List<Card>();
    TabButton[] tabButtons;

    GameObject root;
    Text counter;
    ScrollRect scroll;
    RectTransform gridContent;
    Image detailIcon;
    Text detailLetter;
    Text detailName;
    Text detailKind;
    Text detailDescription;
    Text detailStats;

    int tab;
    int selected;
    int openedFrame = -1;
    bool shownRevealAll;

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Build();
        root.SetActive(false);
    }

    void OnEnable()
    {
        if (menu != null) menu.CollectionRequested += Open;
    }

    void OnDisable()
    {
        if (menu != null) menu.CollectionRequested -= Open;
    }

    void Start()
    {
        if (openOnStart) Open();
    }

    public void Open()
    {
        if (content == null)
        {
            Debug.LogError("CollectionScreen: no ContentDatabase assigned.", this);
            return;
        }

        LoadEntries();
        root.SetActive(true);
        if (menu != null) menu.Suspend();
        openedFrame = Time.frameCount; // the key that opened the screen is not ours
        Canvas.ForceUpdateCanvases();  // the viewport needs its real size before the first scroll
        ShowTab(tab);
    }

    void Close()
    {
        if (menu != null)
        {
            root.SetActive(false);
            menu.Resume();
            return;
        }

        if (string.IsNullOrEmpty(backScene)) return;
        if (Application.CanStreamedLevelBeLoaded(backScene)) SceneManager.LoadScene(backScene);
        else Debug.LogWarning($"CollectionScreen: scene '{backScene}' is not in the Build Settings.", this);
    }

    void Update()
    {
        if (!IsOpen) return;
        if (revealAll != shownRevealAll) ShowTab(tab);
        if (Time.frameCount == openedFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Close();
        else if (kb.qKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && kb.shiftKey.isPressed)) ShowTab(tab - 1);
        else if (kb.eKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) ShowTab(tab + 1);
        else if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) ShowTab(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) ShowTab(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) ShowTab(2);
        else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) ShowTab(3);
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Move(-1);
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Move(1);
        else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Move(-Columns);
        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Move(Columns);
    }

    bool IsUnlocked(Entry entry) => revealAll || CollectionProgress.IsUnlocked(entry.id);

    void ShowTab(int index)
    {
        selectedPerTab[tab] = selected;
        tab = (index % TabNames.Length + TabNames.Length) % TabNames.Length;
        shownRevealAll = revealAll;

        for (int i = 0; i < tabButtons.Length; i++)
        {
            bool on = i == tab;
            tabButtons[i].background.color = on ? cardSelectedColor : cardColor;
            tabButtons[i].outline.enabled = on;
            tabButtons[i].label.color = on ? NeonPalette.Cyan : Color.white;
        }

        List<Entry> list = entries[tab];
        while (cards.Count < list.Count) cards.Add(BuildCard(cards.Count));
        for (int i = 0; i < cards.Count; i++)
        {
            bool used = i < list.Count;
            cards[i].root.SetActive(used);
            if (used) FillCard(cards[i], list[i]);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(gridContent);
        gridContent.anchoredPosition = Vector2.zero;
        UpdateCounter();
        Select(selectedPerTab[tab]);
    }

    // Left/right step through the list; up/down move a row, and down from the second-to-last row lands on the last card even when that row is shorter.
    void Move(int delta)
    {
        int count = entries[tab].Count;
        if (count == 0) return;
        int target = selected + delta;
        if (target < 0) return;
        if (target >= count)
        {
            bool lastRow = selected / Columns == (count - 1) / Columns;
            if (delta == 1 || lastRow) return;
            target = count - 1;
        }
        Select(target);
    }

    void Select(int index)
    {
        List<Entry> list = entries[tab];
        selected = list.Count == 0 ? 0 : Mathf.Clamp(index, 0, list.Count - 1);
        for (int i = 0; i < list.Count; i++)
        {
            bool on = i == selected;
            cards[i].background.color = on ? cardSelectedColor : cardColor;
            cards[i].outline.enabled = on;
        }

        ShowDetails(list.Count > 0 ? list[selected] : null);
        if (list.Count > 0) ScrollTo((RectTransform)cards[selected].root.transform);
    }

    void FillCard(Card card, Entry entry)
    {
        bool unlocked = IsUnlocked(entry);
        SetIcon(card.icon, card.letter, entry, unlocked);
        card.name.text = unlocked ? entry.name : "???";
    }

    void ShowDetails(Entry entry)
    {
        if (entry == null)
        {
            detailIcon.enabled = false;
            detailLetter.enabled = false;
            detailName.text = "";
            detailKind.text = "";
            detailDescription.text = "Nothing here yet.";
            detailStats.text = "";
            return;
        }

        bool unlocked = IsUnlocked(entry);
        SetIcon(detailIcon, detailLetter, entry, unlocked);
        detailName.text = unlocked ? entry.name : "???";
        detailKind.text = unlocked ? entry.kind : "NOT DISCOVERED";
        detailKind.color = unlocked && entry.boss ? NeonPalette.Gold : NeonPalette.Cyan;
        detailDescription.text = unlocked ? entry.description : entry.lockedHint;
        detailStats.text = unlocked ? entry.details : "";
    }

    // A missing sprite falls back to the name's first letter; a locked one is a dark
    // silhouette of the sprite, or "?".
    void SetIcon(Image icon, Text letter, Entry entry, bool unlocked)
    {
        bool hasSprite = entry.icon != null;
        icon.enabled = hasSprite;
        icon.sprite = entry.icon;
        icon.color = unlocked ? entry.tint : silhouetteColor;
        letter.enabled = !hasSprite;
        letter.text = unlocked && !string.IsNullOrEmpty(entry.name) ? entry.name.Substring(0, 1).ToUpperInvariant() : "?";
    }

    void UpdateCounter()
    {
        int total = 0;
        int unlocked = 0;
        foreach (List<Entry> list in entries)
            foreach (Entry entry in list)
            {
                total++;
                if (IsUnlocked(entry)) unlocked++;
            }
        counter.text = $"{unlocked} / {total}";
    }

    void ScrollTo(RectTransform card)
    {
        float viewHeight = scroll.viewport.rect.height;
        if (viewHeight <= 0f) return;
        float contentHeight = gridContent.rect.height;
        // Grid cells are anchored to the content's top-left corner.
        float top = -card.anchoredPosition.y - card.rect.height * (1f - card.pivot.y);
        float bottom = top + card.rect.height;

        float y = gridContent.anchoredPosition.y;
        if (top - CardSpacing < y) y = top - CardSpacing;
        else if (bottom + CardSpacing > y + viewHeight) y = bottom + CardSpacing - viewHeight;
        y = Mathf.Clamp(y, 0f, Mathf.Max(0f, contentHeight - viewHeight));

        scroll.velocity = Vector2.zero;
        gridContent.anchoredPosition = new Vector2(gridContent.anchoredPosition.x, y);
    }

    // Hover selects only when the mouse itself moves, not when keyboard scrolling
    // slides a card under a resting cursor, and not while the grid is dragged.
    static bool PointerMoved()
    {
        Mouse mouse = Mouse.current;
        return mouse != null && !mouse.leftButton.isPressed && mouse.delta.ReadValue() != Vector2.zero;
    }

    void LoadEntries()
    {
        foreach (List<Entry> list in entries) list.Clear();
        foreach (WeaponDataSO weapon in content.Weapons)
            if (weapon != null) entries[0].Add(FromWeapon(weapon));
        foreach (WeaponDataSO evolution in content.Evolutions)
            if (evolution != null) entries[1].Add(FromEvolution(evolution, content.EvolvesFrom(evolution)));
        foreach (PassiveItemSO passive in content.Passives)
            if (passive != null) entries[2].Add(FromPassive(passive, content.Weapons));
        foreach (EnemySO enemy in content.Enemies)
            if (enemy != null) entries[3].Add(FromEnemy(enemy));
    }

    static Entry FromWeapon(WeaponDataSO data) => new Entry
    {
        id = data.id,
        name = NameOf(data.displayName, data),
        kind = "WEAPON",
        description = data.description,
        details = WeaponDetails(data),
        lockedHint = "Take it in a run to add it to the collection.",
        icon = data.icon,
    };

    // `from` is the weapon that evolves into it; null when no weapon links to it yet.
    static Entry FromEvolution(WeaponDataSO data, WeaponDataSO from)
    {
        bool linked = from != null && from.HasEvolution;
        string weapon = linked ? NameOf(from.displayName, from) : "";
        string passive = linked ? NameOf(from.evolutionPassive.displayName, from.evolutionPassive) : "";
        var sb = new StringBuilder();
        if (linked) Line(sb, "Evolves from", $"{weapon} + {passive}");
        return new Entry
        {
            id = data.id,
            name = NameOf(data.displayName, data),
            kind = "EVOLUTION",
            description = data.description,
            details = sb.Append(WeaponDetails(data)).ToString(),
            lockedHint = linked
                ? $"Max out {weapon} while holding {passive} and evolve it in a run."
                : "Evolve a weapon in a run to add it to the collection.",
            icon = data.icon,
        };
    }

    static Entry FromPassive(PassiveItemSO data, IReadOnlyList<WeaponDataSO> weapons) => new Entry
    {
        id = data.id,
        name = NameOf(data.displayName, data),
        kind = "PASSIVE ITEM",
        description = data.description,
        details = PassiveDetails(data, weapons),
        lockedHint = "Take it in a run to add it to the collection.",
        icon = data.icon,
    };

    // No Collection picture: the prefab's sprite, tinted like in the game.
    static Entry FromEnemy(EnemySO data)
    {
        SpriteRenderer body = data.prefab != null ? data.prefab.GetComponent<SpriteRenderer>() : null;
        bool useBody = data.icon == null && body != null;
        return new Entry
        {
            id = data.id,
            name = NameOf(data.displayName, data),
            kind = data.isBoss ? "BOSS" : "ENEMY",
            description = data.description,
            details = EnemyDetails(data),
            lockedHint = "Defeat it to add it to the collection.",
            icon = useBody ? body.sprite : data.icon,
            tint = useBody ? body.color : Color.white,
            boss = data.isBoss,
        };
    }

    static string NameOf(string displayName, Object asset) =>
        string.IsNullOrEmpty(displayName) ? asset.name : displayName;

    static string WeaponDetails(WeaponDataSO data)
    {
        var sb = new StringBuilder();
        int max = data.MaxLevel;
        Line(sb, "Max level", max > 1 ? $"{max}  (values: level 1 > {max})" : max.ToString(CultureInfo.InvariantCulture));
        if (max > 0)
        {
            WeaponLevel first = data.LevelAt(1);
            WeaponLevel last = data.LevelAt(max);
            Range(sb, "Damage", first.damage, last.damage, "");
            Range(sb, "Interval", first.interval, last.interval, " s");
            Range(sb, "Area", first.area, last.area, "");
            Range(sb, "Count", first.count, last.count, "");
            Range(sb, "Bounces", first.bounces, last.bounces, "");
            Range(sb, "Duration", first.duration, last.duration, " s");
            Range(sb, "Delay", first.delay, last.delay, " s");
            Range(sb, "Lifetime", first.lifetime, last.lifetime, " s");
            Range(sb, "Speed", first.speed, last.speed, "");

            float critFirst = data.critChance + first.critBonus;
            float critLast = data.critChance + last.critBonus;
            if (critFirst > 0f || critLast > 0f)
                Line(sb, "Crit chance", Mathf.Approximately(critFirst, critLast)
                    ? Percent(critFirst)
                    : $"{Percent(critFirst)} > {Percent(critLast)}");
        }
        if (data.comboSequence != null && data.comboSequence.Length > 0)
            Line(sb, "Combo", string.Join(" ", data.comboSequence));
        if (data.HasEvolution)
            Line(sb, "Evolves into", $"{NameOf(data.evolution.displayName, data.evolution)} " +
                $"(max level + {NameOf(data.evolutionPassive.displayName, data.evolutionPassive)})");

        // Level 1's text is the item description, so the list starts at level 2.
        bool header = false;
        for (int level = 2; level <= max; level++)
            AppendLevel(sb, level, data.LevelAt(level).upgradeText, "Upgrades", ref header);
        return sb.ToString().TrimEnd('\n');
    }

    static string PassiveDetails(PassiveItemSO data, IReadOnlyList<WeaponDataSO> weapons)
    {
        var sb = new StringBuilder();
        int max = data.MaxLevel;
        Line(sb, "Max level", max.ToString(CultureInfo.InvariantCulture));
        if (max > 0)
        {
            PassiveLevel top = data.LevelAt(max);
            var bonuses = new List<string>();
            if (top.damageBonus != 0f) bonuses.Add(SignedPercent(top.damageBonus) + " damage");
            if (top.intervalBonus != 0f) bonuses.Add(SignedPercent(top.intervalBonus) + " attack interval");
            if (top.areaBonus != 0f) bonuses.Add(SignedPercent(top.areaBonus) + " range");
            if (top.countBonus != 0) bonuses.Add((top.countBonus > 0 ? "+" : "") + top.countBonus + " count");
            if (top.xpGainBonus != 0f) bonuses.Add(SignedPercent(top.xpGainBonus) + " XP gain");
            if (top.armor != 0f) bonuses.Add("-" + Number(top.armor) + " damage taken per hit");
            if (top.moveSpeedBonus != 0f) bonuses.Add(SignedPercent(top.moveSpeedBonus) + " move speed");
            if (top.magnetBonus != 0f) bonuses.Add(SignedPercent(top.magnetBonus) + " pickup range");
            if (bonuses.Count > 0) Line(sb, $"At level {max}", string.Join(", ", bonuses));
        }
        if (data is DanceShoesSO shoes)
            Line(sb, "Groove", $"+{Percent(shoes.damagePerStack)} damage per stack, max {shoes.maxStacks} stacks");
        foreach (WeaponDataSO weapon in weapons)
            if (weapon != null && weapon.HasEvolution && weapon.evolutionPassive == data)
                Line(sb, "Evolves", $"{NameOf(weapon.displayName, weapon)} into " +
                    $"{NameOf(weapon.evolution.displayName, weapon.evolution)}");

        bool header = false;
        for (int level = 1; level <= max; level++)
            AppendLevel(sb, level, data.LevelAt(level).upgradeText, "Levels", ref header);
        return sb.ToString().TrimEnd('\n');
    }

    static string EnemyDetails(EnemySO data)
    {
        var sb = new StringBuilder();
        Line(sb, "HP", Number(data.hp));
        Line(sb, "Damage", data.attack == EnemyAttack.Aura ? Number(data.damage) + " / s" : Number(data.damage));
        Line(sb, "Speed", Number(data.speedPx) + " px/s");
        Line(sb, "XP", Number(data.xp));
        Line(sb, "From wave", data.firstWave.ToString(CultureInfo.InvariantCulture));
        Line(sb, "Movement", data.movement.ToString());
        Line(sb, "Attack", data.attack.ToString());
        return sb.ToString().TrimEnd('\n');
    }

    static void Line(StringBuilder sb, string label, string value) =>
        sb.Append("<color=").Append(Accent).Append('>').Append(label).Append("</color>  ").Append(value).Append('\n');

    static void Range(StringBuilder sb, string label, float first, float last, string unit)
    {
        if (first == 0f && last == 0f) return;
        Line(sb, label, Mathf.Approximately(first, last)
            ? Number(first) + unit
            : $"{Number(first)}{unit} > {Number(last)}{unit}");
    }

    static void AppendLevel(StringBuilder sb, int level, string text, string heading, ref bool header)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!header)
        {
            sb.Append("\n<color=").Append(Accent).Append('>').Append(heading).Append("</color>\n");
            header = true;
        }
        sb.Append("Lv ").Append(level).Append("  ").Append(text.Trim()).Append('\n');
    }

    static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    static string Percent(float fraction) => (fraction * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    static string SignedPercent(float fraction) => (fraction > 0f ? "+" : "") + Percent(fraction);

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "CollectionCanvas", 50);
        root = canvas.gameObject;

        // Raycast target: blocks clicks to the menu underneath.
        Image background = RuntimeUI.CreateImage(root.transform, "Background", NeonPalette.WithAlpha(NeonPalette.Dark, 0.9f));
        RuntimeUI.Stretch(background.rectTransform);

        Text heading = CreateHeading(root.transform, "Heading", 64, TextAnchor.MiddleLeft);
        heading.text = "COLLECTION";
        PlaceTop(heading.rectTransform, 36f, 80f);

        counter = CreateHeading(root.transform, "Counter", 48, TextAnchor.MiddleRight);
        counter.color = NeonPalette.Cyan;
        PlaceTop(counter.rectTransform, 36f, 80f);

        BuildTabs();

        const float bodyTop = 230f;
        const float bodyBottom = 110f;
        float gridWidth = Columns * CardWidth + (Columns - 1) * CardSpacing + 2f * GridPadding;
        BuildGrid(bodyTop, bodyBottom, gridWidth);
        BuildDetails(bodyTop, bodyBottom, Margin + gridWidth + 30f);

        Text hint = RuntimeUI.CreateText(root.transform, "Hint", 24, TextAnchor.MiddleCenter);
        hint.text = "Q/E or Tab: switch tab     Arrows or WASD: browse     Esc: back     Mouse: click, wheel to scroll";
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0f, 0f);
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.offsetMin = new Vector2(Margin, 30f);
        hintRect.offsetMax = new Vector2(-Margin, 80f);
    }

    void BuildTabs()
    {
        RectTransform row = RuntimeUI.CreateRect(root.transform, "Tabs");
        PlaceTop(row, 140f, 64f);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        tabButtons = new TabButton[TabNames.Length];
        for (int i = 0; i < TabNames.Length; i++)
        {
            Image background = RuntimeUI.CreateImage(row, TabNames[i], cardColor);
            RuntimeUI.Size(background, 420f, 64f);
            Outline outline = AddOutline(background);

            Text label = CreateHeading(background.transform, "Label", 24, TextAnchor.MiddleCenter);
            label.text = TabNames[i].ToUpperInvariant();
            RuntimeUI.Stretch(label.rectTransform);

            int index = i;
            background.gameObject.AddComponent<UIPointerRelay>().Clicked = () => ShowTab(index);
            tabButtons[i] = new TabButton { background = background, outline = outline, label = label };
        }
    }

    void BuildGrid(float top, float bottom, float width)
    {
        Image panel = RuntimeUI.CreateImage(root.transform, "Grid", panelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 0.5f);
        panelRect.offsetMin = new Vector2(Margin, bottom);
        panelRect.offsetMax = new Vector2(Margin + width, -top);

        // Transparent but raycast: the wheel scrolls over empty space too.
        Image viewport = RuntimeUI.CreateImage(panelRect, "Viewport", new Color(0f, 0f, 0f, 0f));
        RuntimeUI.Stretch(viewport.rectTransform);
        viewport.gameObject.AddComponent<RectMask2D>();

        gridContent = RuntimeUI.CreateRect(viewport.transform, "Cards");
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = new Vector2(1f, 1f);
        gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.offsetMin = Vector2.zero;
        gridContent.offsetMax = Vector2.zero;
        var grid = gridContent.gameObject.AddComponent<GridLayoutGroup>();
        int padding = Mathf.RoundToInt(GridPadding);
        grid.padding = new RectOffset(padding, padding, padding, padding);
        grid.cellSize = new Vector2(CardWidth, CardHeight);
        grid.spacing = new Vector2(CardSpacing, CardSpacing);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        var fitter = gridContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = panel.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport.rectTransform;
        scroll.content = gridContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        scroll.scrollSensitivity = 40f;
    }

    void BuildDetails(float top, float bottom, float left)
    {
        Image panel = RuntimeUI.CreateImage(root.transform, "Details", panelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = new Vector2(left, bottom);
        panelRect.offsetMax = new Vector2(-Margin, -top);
        panel.gameObject.AddComponent<RectMask2D>();

        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 28, 28);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        RectTransform header = RuntimeUI.CreateRect(panelRect, "Header");
        var headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 24f;
        headerLayout.childAlignment = TextAnchor.MiddleLeft;
        headerLayout.childControlWidth = true;
        headerLayout.childControlHeight = true;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = false;

        Image iconBox = RuntimeUI.CreateImage(header, "IconBox", cardColor);
        iconBox.raycastTarget = false;
        RuntimeUI.Size(iconBox, 140f, 140f);
        detailIcon = CreateIcon(iconBox.transform, 12f);
        detailLetter = CreateLetter(iconBox.transform, 80);

        RectTransform titles = RuntimeUI.CreateRect(header, "Titles");
        var titlesLayout = titles.gameObject.AddComponent<VerticalLayoutGroup>();
        titlesLayout.spacing = 8f;
        titlesLayout.childAlignment = TextAnchor.MiddleLeft;
        titlesLayout.childControlWidth = true;
        titlesLayout.childControlHeight = true;
        titlesLayout.childForceExpandWidth = true;
        titlesLayout.childForceExpandHeight = false;
        LayoutElement titlesElement = titles.gameObject.AddComponent<LayoutElement>();
        titlesElement.flexibleWidth = 1f;
        titlesElement.minHeight = 140f;

        detailName = CreateHeading(titles, "Name", 40, TextAnchor.MiddleLeft);
        detailKind = RuntimeUI.CreateText(titles, "Kind", 24, TextAnchor.MiddleLeft);
        detailKind.fontStyle = FontStyle.Bold;

        detailDescription = RuntimeUI.CreateText(panelRect, "Description", 24, TextAnchor.UpperLeft);
        detailDescription.supportRichText = false;
        detailStats = RuntimeUI.CreateText(panelRect, "Stats", 21, TextAnchor.UpperLeft);
        detailStats.lineSpacing = 1.05f;
    }

    Card BuildCard(int index)
    {
        var card = new Card();
        card.background = RuntimeUI.CreateImage(gridContent, $"Card{index + 1}", cardColor);
        card.root = card.background.gameObject;
        card.outline = AddOutline(card.background);

        var relay = card.root.AddComponent<UIPointerRelay>();
        relay.Entered = () => { if (PointerMoved()) Select(index); };
        relay.Clicked = () => Select(index);

        RectTransform art = RuntimeUI.CreateRect(card.root.transform, "Art");
        art.anchorMin = new Vector2(0f, 0.3f);
        art.anchorMax = Vector2.one;
        art.offsetMin = new Vector2(16f, 0f);
        art.offsetMax = new Vector2(-16f, -16f);
        card.icon = CreateIcon(art, 0f);
        card.letter = CreateLetter(art, 72);

        card.name = RuntimeUI.CreateText(card.root.transform, "Name", 22, TextAnchor.MiddleCenter);
        card.name.fontStyle = FontStyle.Bold;
        RectTransform nameRect = card.name.rectTransform;
        nameRect.anchorMin = Vector2.zero;
        nameRect.anchorMax = new Vector2(1f, 0.3f);
        nameRect.offsetMin = new Vector2(8f, 6f);
        nameRect.offsetMax = new Vector2(-8f, 0f);
        return card;
    }

    Image CreateIcon(Transform parent, float inset)
    {
        Image icon = RuntimeUI.CreateImage(parent, "Icon", Color.white);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        RuntimeUI.Stretch(icon.rectTransform);
        icon.rectTransform.offsetMin = new Vector2(inset, inset);
        icon.rectTransform.offsetMax = new Vector2(-inset, -inset);
        return icon;
    }

    Text CreateLetter(Transform parent, int size)
    {
        Text letter = CreateHeading(parent, "Letter", size, TextAnchor.MiddleCenter);
        letter.color = NeonPalette.WithAlpha(Color.white, 0.8f);
        RuntimeUI.Stretch(letter.rectTransform);
        return letter;
    }

    Text CreateHeading(Transform parent, string name, int size, TextAnchor anchor)
    {
        Text text = RuntimeUI.CreateText(parent, name, size, anchor);
        if (headingFont != null) text.font = headingFont;
        return text;
    }

    static Outline AddOutline(Graphic graphic)
    {
        Outline outline = graphic.gameObject.AddComponent<Outline>();
        outline.effectColor = NeonPalette.Cyan;
        outline.effectDistance = new Vector2(4f, -4f);
        outline.enabled = false;
        return outline;
    }

    // Full-width strip at a fixed distance from the top, inside the side margins.
    static void PlaceTop(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(Margin, -top - height);
        rect.offsetMax = new Vector2(-Margin, -top);
    }
}
