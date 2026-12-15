using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Card picker for the run-start weapon pick and level-up choices (GDD §6.1).
// Pure view: shows up to N cards, reports the picked index. Pausing is the caller's job.
// Select with 1-N, arrows/A-D, the D-pad or a stick + Enter/Space or A, or a mouse click.
// Taking a card needs a second press: the first one marks it (border, the others fade out),
// the same key, button or click again takes it. Moving away or Esc/B lets go of the mark.
public class ItemChoiceScreen : MonoBehaviour
{
    [SerializeField] int maxCards = 3;
    [Tooltip("Font of every text on the screen, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;
    [SerializeField] Color dimColor = new Color(0f, 0f, 0f, 0.75f);
    [SerializeField] Color cardColor = new Color(0.16f, 0.08f, 0.24f, 1f);
    [SerializeField] Color cardSelectedColor = new Color(0.55f, 0.15f, 0.6f, 1f);
    [SerializeField] Color newColor = new Color(1f, 0.85f, 0.2f, 1f);

    [Header("Evolution card")]
    [SerializeField] Color evolutionCardColor = new Color(0.29f, 0.16f, 0.2f, 1f);
    [SerializeField] Color evolutionSelectedColor = new Color(0.6f, 0.36f, 0.22f, 1f);
    [Tooltip("Border colour; it pulses towards the pulse colour and back.")]
    [SerializeField] Color evolutionBorderColor = NeonPalette.Gold;
    [SerializeField] Color evolutionPulseColor = NeonPalette.Pink;
    [Tooltip("Seconds for one pulse there and back.")]
    [SerializeField, Min(0.1f)] float evolutionPulsePeriod = 3f;
    [Tooltip("Border of the card marked by the first press.")]
    [SerializeField] Color confirmBorderColor = NeonPalette.Cyan;
    [Tooltip("Opacity of the other cards while one is marked.")]
    [SerializeField, Range(0f, 1f)] float unmarkedAlpha = 0.35f;

    class Card
    {
        public GameObject root;
        public Image background;
        public Outline border;
        public Outline confirmBorder;
        public CanvasGroup group;
        public Image icon;
        public Text name;
        public Text level;
        public Text description;
        public bool evolution;
    }

    GameObject root;
    Text title;
    readonly List<Card> cards = new List<Card>();
    int shownCount;
    int selected;
    int marked = -1; // card waiting for the confirming press, -1 = none
    GameObject hint;
    GameObject confirmHint;
    Action<int> onPicked;

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Build();
        root.SetActive(false);
    }

    public void Show(string heading, IReadOnlyList<ItemChoice> choices, Action<int> picked)
    {
        if (root == null) Build();
        onPicked = picked;
        title.text = heading;
        shownCount = Mathf.Min(choices.Count, cards.Count);

        for (int i = 0; i < cards.Count; i++)
        {
            bool visible = i < shownCount;
            cards[i].root.SetActive(visible);
            if (!visible) continue;

            ItemChoice choice = choices[i];
            Card card = cards[i];
            card.evolution = choice.IsEvolution;
            card.border.enabled = card.evolution;
            card.icon.sprite = choice.Icon;
            card.icon.enabled = choice.Icon != null;
            card.name.text = $"{i + 1}. {choice.DisplayName}";
            card.level.text = choice.IsEvolution ? "EVOLUTION"
                : choice.IsNew ? (choice.Kind == SlotKind.Active ? "NEW WEAPON" : "NEW ITEM")
                : $"Level {choice.CurrentLevel} > {choice.NextLevel}";
            card.level.color = choice.IsEvolution ? evolutionBorderColor : choice.IsNew ? newColor : Color.white;
            card.description.text = choice.Description;
        }

        Select(0);
        Mark(-1);
        root.SetActive(true);
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
        onPicked = null;
    }

    // Runs at timeScale 0: Update still ticks and Input System keyboard state updates.
    void Update()
    {
        if (!IsOpen || shownCount == 0) return;
        PulseEvolutionBorders();
        Keyboard kb = Keyboard.current;

        if (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)) Press(0);
        else if (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)) Press(1);
        else if (kb != null && (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)) Press(2);
        else if (MenuInput.Left) Select(selected - 1);
        else if (MenuInput.Right) Select(selected + 1);
        else if (MenuInput.Submit) Press(selected);
        else if (MenuInput.Cancel) Mark(-1);
    }

    // Moving to another card lets go of the mark.
    void Select(int index)
    {
        if (shownCount == 0) return;
        selected = (index % shownCount + shownCount) % shownCount;
        for (int i = 0; i < cards.Count; i++)
        {
            bool on = i == selected;
            cards[i].background.color = cards[i].evolution
                ? (on ? evolutionSelectedColor : evolutionCardColor)
                : (on ? cardSelectedColor : cardColor);
        }
        if (marked != selected) Mark(-1);
    }

    // First press marks the card, a second press on the same card takes it.
    void Press(int index)
    {
        if (index < 0 || index >= shownCount) return;
        if (marked == index)
        {
            Pick(index);
            return;
        }
        Select(index);
        Mark(index);
    }

    void Mark(int index)
    {
        marked = index;
        for (int i = 0; i < cards.Count; i++)
        {
            cards[i].confirmBorder.enabled = i == marked;
            cards[i].group.alpha = marked < 0 || i == marked ? 1f : unmarkedAlpha;
        }
        hint.SetActive(marked < 0);
        confirmHint.SetActive(marked >= 0);
    }

    // Unscaled time: the screen is open while the game is paused.
    void PulseEvolutionBorders()
    {
        float t = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / evolutionPulsePeriod);
        Color color = Color.Lerp(evolutionBorderColor, evolutionPulseColor, t);
        for (int i = 0; i < shownCount; i++)
            if (cards[i].evolution) cards[i].border.effectColor = color;
    }

    void Pick(int index)
    {
        if (index < 0 || index >= shownCount || onPicked == null) return;
        Mark(-1);
        // Cleared before invoking: the callback may immediately Show() the next roll.
        Action<int> callback = onPicked;
        onPicked = null;
        callback(index);
    }

    void Build()
    {
        RuntimeUI.EnsureEventSystem();
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "ItemChoiceCanvas", 100);
        root = canvas.gameObject;

        Image dim = RuntimeUI.CreateImage(root.transform, "Dim", dimColor);
        RuntimeUI.Stretch(dim.rectTransform);

        var column = RuntimeUI.CreateRect(root.transform, "Column");
        RuntimeUI.Stretch(column);
        var columnLayout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        columnLayout.childAlignment = TextAnchor.MiddleCenter;
        columnLayout.spacing = 40f;
        columnLayout.childControlWidth = true;
        columnLayout.childControlHeight = true;
        columnLayout.childForceExpandWidth = false;
        columnLayout.childForceExpandHeight = false;

        title = CreateText(column, "Title", 64, TextAnchor.MiddleCenter);
        RuntimeUI.Size(title, 1200f, 90f);

        var row = RuntimeUI.CreateRect(column, "Cards");
        var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.spacing = 40f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        for (int i = 0; i < maxCards; i++) cards.Add(BuildCard(row, i));

        Text hintText = CreateText(column, "Hint", 28, TextAnchor.MiddleCenter);
        ControlHint.Attach(hintText, "[1] [2] [3] or [left][right] choose     [Enter] select, or click a card",
            "{dpad} choose     {confirm} select");
        hintText.color = new Color(1f, 1f, 1f, 0.6f);
        RuntimeUI.Size(hintText, 1200f, 40f);
        hint = hintText.gameObject;

        Text confirmText = CreateText(column, "Confirm hint", 28, TextAnchor.MiddleCenter);
        ControlHint.Attach(confirmText, "[Enter] or click again to take it     [Esc] back",
            "{confirm} again to take it     {back} back");
        confirmText.color = confirmBorderColor;
        RuntimeUI.Size(confirmText, 1200f, 40f);
        confirmHint = confirmText.gameObject;
        confirmHint.SetActive(false);
    }

    Card BuildCard(Transform parent, int index)
    {
        var card = new Card();
        card.background = RuntimeUI.CreateImage(parent, $"Card{index + 1}", cardColor);
        card.root = card.background.gameObject;
        RuntimeUI.Size(card.background, 360f, 480f);

        card.border = card.root.AddComponent<Outline>();
        card.border.effectColor = evolutionBorderColor;
        card.border.effectDistance = new Vector2(5f, -5f);
        card.border.enabled = false;

        // Wider than the evolution border, so both show on a marked evolution card.
        card.confirmBorder = card.root.AddComponent<Outline>();
        card.confirmBorder.effectColor = confirmBorderColor;
        card.confirmBorder.effectDistance = new Vector2(8f, -8f);
        card.confirmBorder.enabled = false;
        card.group = card.root.AddComponent<CanvasGroup>();

        var button = card.root.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() =>
        {
            // A clicked card stays selected in the EventSystem, and its Submit would press it again.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Press(index);
        });

        var layout = card.root.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 24, 24);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        card.icon = RuntimeUI.CreateImage(card.root.transform, "Icon", Color.white);
        card.icon.preserveAspect = true;
        card.icon.raycastTarget = false;
        RuntimeUI.Size(card.icon, 0f, 128f);

        card.name = CreateText(card.root.transform, "Name", 36, TextAnchor.MiddleCenter);
        RuntimeUI.Size(card.name, 0f, 50f);
        card.level = CreateText(card.root.transform, "Level", 26, TextAnchor.MiddleCenter);
        RuntimeUI.Size(card.level, 0f, 36f);
        card.description = CreateText(card.root.transform, "Description", 26, TextAnchor.UpperCenter);
        RuntimeUI.Size(card.description, 0f, 180f);
        return card;
    }

    Text CreateText(Transform parent, string name, int size, TextAnchor anchor)
    {
        Text text = RuntimeUI.CreateText(parent, name, size, anchor);
        if (headingFont != null) text.font = headingFont;
        return text;
    }
}
