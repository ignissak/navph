using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Card picker for the run-start weapon pick and level-up choices (GDD §6.1).
// Pure view: shows up to N cards, reports the picked index. Pausing is the caller's job.
// Select with 1-N, arrows/A-D + Enter/Space, or a mouse click.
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

    class Card
    {
        public GameObject root;
        public Image background;
        public Outline border;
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
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Select(selected - 1);
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Select(selected + 1);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            Pick(selected);
    }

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

        Text hint = CreateText(column, "Hint", 28, TextAnchor.MiddleCenter);
        hint.text = "1-3 or arrows + Enter, or click a card";
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        RuntimeUI.Size(hint, 1200f, 40f);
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

        var button = card.root.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => Pick(index));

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
