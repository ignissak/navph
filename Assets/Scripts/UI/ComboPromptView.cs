using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Combo of one weapon slot (#33, GDD §5.3), shown above the slot while it holds a weapon.
// Built from code and driven by the ComboTracker events of its slot. While the player uses a
// gamepad the arrows become the face buttons that type them (KeyGlyphs, Xbox or PlayStation).
//   Idle    - the arrows; bright with a full bar when ready, dimmed while cooling down
//   Input   - typed arrows turn cyan and pop, the next one bobs, the bar is the time left
//   Error   - wrong arrow: its cell turns pink, the panel shakes, "MISS"
//   Success - gold cells, white flash, punch scale, "CRIT!", confetti
public class ComboPromptView : MonoBehaviour
{
    enum State { Hidden, Idle, Input, Error, Success }

    // Canvas units at the 1920x1080 reference: a 90 x 46 panel over the 88 px slots.
    const float CellSize = 26f;
    const float CellGap = 2f;
    const float Padding = 4f;
    const float Border = 2f;
    const float TimerHeight = 4f;
    const int ArrowPixelScale = 2;
    const float VerticalOffset = 6f;
    const int LabelFontSize = 22;
    const float LabelGap = 14f;

    const float ErrorDuration = 0.45f;
    const float SuccessDuration = 0.7f;
    const float HitPopDuration = 0.1f;
    const float CoolingArrowAlpha = 0.3f;
    const int ParticleCount = 12;

    static readonly Color CellIdle = new Color32(0x2A, 0x14, 0x50, 0xFF);
    static readonly Color[] ParticleColors = { NeonPalette.Gold, NeonPalette.Pink, NeonPalette.Cyan, Color.white };

    class Cell
    {
        public RectTransform rect, arrow;
        public Image background, outline, fill, button;
        public float hitTime = -1f;
    }

    struct Particle
    {
        public RectTransform rect;
        public Image image;
        public Vector2 position, velocity;
    }

    ComboTracker tracker;
    int slot;
    Font font;

    State state = State.Hidden;
    float stateTime, clock;
    int progress;
    int errorIndex = -1;
    // Idle is static: it is drawn once on entering it and again only when readiness flips.
    bool idleDrawn, idleReady;
    int padMode = -1; // 0 arrows, 1 Xbox buttons, 2 PlayStation buttons
    Direction[] directions = new Direction[0];

    RectTransform root, panel, timerFill, label;
    CanvasGroup group;
    Image border, flash, timerImage;
    Text labelText;
    float panelHeight, timerWidth;
    Cell[] cells = new Cell[0];
    Particle[] particles = new Particle[0];

    public static ComboPromptView Create(RectTransform slotRect, ComboTracker tracker, int slot, Font font)
    {
        RectTransform rect = RuntimeUI.CreateRect(slotRect, "ComboPrompt");
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, VerticalOffset);

        // Own canvas: draws over the neighbouring slots and animates without rebuilding the bar.
        var canvas = rect.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        Canvas parent = slotRect.GetComponentInParent<Canvas>();
        canvas.sortingOrder = (parent != null ? parent.sortingOrder : 0) + 1;

        var view = rect.gameObject.AddComponent<ComboPromptView>();
        view.tracker = tracker;
        view.slot = slot;
        view.font = font != null ? font : RuntimeUI.DefaultFont;
        view.root = rect;
        view.group = rect.gameObject.AddComponent<CanvasGroup>();
        view.group.interactable = false;
        view.group.blocksRaycasts = false;
        view.Hook();
        return view;
    }

    // Create() hooks the first time; these cover later disable/enable.
    void OnEnable()
    {
        if (tracker != null) Hook();
    }

    void OnDisable()
    {
        if (tracker == null) return;
        tracker.SequenceChanged -= OnSequenceChanged;
        tracker.Advanced -= OnAdvanced;
        tracker.Ended -= OnEnded;
    }

    void Hook()
    {
        tracker.SequenceChanged += OnSequenceChanged;
        tracker.Advanced += OnAdvanced;
        tracker.Ended += OnEnded;
        OnSequenceChanged(slot);
    }

    void OnSequenceChanged(int index)
    {
        if (index != slot) return;
        IReadOnlyList<Direction> sequence = tracker.Sequence(slot);
        progress = 0;
        if (sequence.Count == 0)
        {
            SetState(State.Hidden);
            return;
        }

        EnsureBuilt(sequence.Count);
        directions = new Direction[sequence.Count];
        for (int i = 0; i < cells.Length; i++)
        {
            directions[i] = sequence[i];
            cells[i].arrow.localRotation = Quaternion.Euler(0f, 0f, PixelArrowSprites.Rotation(sequence[i]));
            cells[i].hitTime = -1f;
        }
        ApplyGlyphs();
        SetState(State.Idle);
        Render();
    }

    void ApplyGlyphs()
    {
        padMode = !MenuInput.UsingGamepad ? 0 : MenuInput.PlayStation ? 2 : 1;
        for (int i = 0; i < cells.Length; i++)
        {
            bool pad = padMode != 0;
            cells[i].arrow.gameObject.SetActive(!pad);
            cells[i].button.gameObject.SetActive(pad);
            if (pad) cells[i].button.sprite = KeyGlyphs.Button(FaceFor(directions[i]), padMode == 2);
        }
    }

    // Matches the Combo bindings: Y/Triangle up, A/Cross down, X/Square left, B/Circle right.
    static KeyGlyphs.Face FaceFor(Direction direction) => direction switch
    {
        Direction.Up => KeyGlyphs.Face.North,
        Direction.Down => KeyGlyphs.Face.South,
        Direction.Left => KeyGlyphs.Face.West,
        _ => KeyGlyphs.Face.East
    };

    void OnAdvanced(int index)
    {
        if (index != slot || state == State.Hidden) return;
        progress = tracker.Progress(slot);
        if (progress > 0 && progress <= cells.Length) cells[progress - 1].hitTime = clock;
        if (state != State.Input) SetState(State.Input);
    }

    void OnEnded(int index, ComboTracker.End end)
    {
        if (index != slot || state == State.Hidden) return;
        switch (end)
        {
            case ComboTracker.End.Completed:
                SetState(State.Success);
                SpawnParticles();
                break;
            case ComboTracker.End.Failed:
                errorIndex = progress;
                SetState(State.Error);
                break;
            default:
                SetState(State.Idle);
                break;
        }
        progress = 0;
    }

    void Update()
    {
        if (state == State.Hidden) return;

        int mode = !MenuInput.UsingGamepad ? 0 : MenuInput.PlayStation ? 2 : 1;
        if (mode != padMode)
        {
            ApplyGlyphs();
            idleDrawn = false;
        }

        // deltaTime is 0 while paused, so the prompt freezes with the combo.
        float dt = Time.deltaTime;
        clock += dt;
        stateTime += dt;

        if ((state == State.Error && stateTime >= ErrorDuration)
            || (state == State.Success && stateTime >= SuccessDuration))
            SetState(State.Idle);

        if (state == State.Idle)
        {
            bool ready = tracker.IsReady(slot);
            if (idleDrawn && ready == idleReady) return;
            idleDrawn = true;
            idleReady = ready;
        }
        Render();
    }

    void SetState(State next)
    {
        state = next;
        stateTime = 0f;
        idleDrawn = false;
        group.alpha = next == State.Hidden ? 0f : 1f;
        if (label == null) return;

        bool show = next == State.Error || next == State.Success;
        label.gameObject.SetActive(show);
        if (show)
        {
            labelText.text = next == State.Success ? "CRIT!" : "MISS";
            labelText.color = next == State.Success ? NeonPalette.Gold : NeonPalette.Pink;
        }
        if (next != State.Success)
            for (int i = 0; i < particles.Length; i++) particles[i].rect.gameObject.SetActive(false);
        if (next == State.Idle)
            for (int i = 0; i < cells.Length; i++) cells[i].hitTime = -1f;
    }

    void Render()
    {
        float st = stateTime;
        float scale = 1f;
        Vector2 shake = Vector2.zero;

        if (state == State.Error)
        {
            float amplitude = AccessibilitySettings.ReduceFlashing ? 2f : 4f;
            float k = 1f - Mathf.Clamp01(st / 0.25f);
            shake.x = Mathf.Sin(st * 70f) * amplitude * k;
        }
        else if (state == State.Success && st < 0.18f)
        {
            scale = 1f + 0.22f * Mathf.Sin(Mathf.PI * st / 0.18f);
        }

        panel.localScale = new Vector3(scale, scale, 1f);
        panel.anchoredPosition = Snap(shake);
        border.color = state == State.Error ? NeonPalette.Pink
            : state == State.Success ? NeonPalette.Gold
            : NeonPalette.Violet;

        RenderCells(st);
        RenderTimer();
        flash.color = NeonPalette.WithAlpha(Color.white, state == State.Success
            ? 0.9f * AccessibilitySettings.FlashStrength * (1f - Mathf.Clamp01(st / 0.15f))
            : 0f);
        RenderLabel(st);
        RenderParticles(st);
    }

    void RenderCells(float st)
    {
        bool ready = tracker.IsReady(slot);
        // Steps at 3 Hz, within the reduce-flashing limit.
        float bobStep = (Mathf.Repeat(clock * 3f, 1f) < 0.5f ? 1f : 0f) * ArrowPixelScale;

        for (int i = 0; i < cells.Length; i++)
        {
            Cell cell = cells[i];
            Color background = CellIdle;
            Color fill = Color.white;
            Color outline = NeonPalette.Dark;
            float cellScale = 1f;
            float bob = 0f;

            switch (state)
            {
                case State.Idle:
                    if (!ready) fill = NeonPalette.WithAlpha(Color.white, CoolingArrowAlpha);
                    break;

                case State.Input:
                    if (i < progress) fill = NeonPalette.Cyan;
                    else if (i == progress) bob = bobStep;
                    else fill = NeonPalette.WithAlpha(Color.white, 0.6f);
                    break;

                case State.Error:
                    if (i == errorIndex) background = NeonPalette.Pink;
                    else if (i < errorIndex) fill = NeonPalette.WithAlpha(NeonPalette.Cyan, 0.6f);
                    else fill = NeonPalette.WithAlpha(Color.white, 0.25f);
                    break;

                case State.Success:
                {
                    background = NeonPalette.Gold;
                    fill = NeonPalette.Dark;
                    outline = Color.clear;
                    float k = (st - i * 0.04f) / 0.14f; // staggered pop, left to right
                    if (k >= 0f && k < 1f) cellScale = Mathf.Lerp(1.35f, 1f, k);
                    break;
                }
            }

            if (state == State.Input && cell.hitTime >= 0f)
            {
                float k = (clock - cell.hitTime) / HitPopDuration;
                if (k < 1f) cellScale = Mathf.Lerp(1.35f, 1f, k);
            }

            // A coloured button can't take the cyan tint, so its cell lights up instead.
            if (padMode != 0 && state == State.Input && i < progress) background = NeonPalette.Cyan;

            cell.background.color = background;
            cell.fill.color = fill;
            cell.outline.color = NeonPalette.WithAlpha(outline, outline.a * fill.a);
            cell.button.color = NeonPalette.WithAlpha(Color.white, fill.a);
            cell.rect.localScale = new Vector3(cellScale, cellScale, 1f);
            cell.arrow.anchoredPosition = new Vector2(0f, bob);
            cell.button.rectTransform.anchoredPosition = new Vector2(0f, bob);
        }
    }

    // Full when ready, empty while cooling down (the slot shows the cooldown),
    // the time left while typing.
    void RenderTimer()
    {
        float ratio;
        Color color;
        switch (state)
        {
            case State.Input:
                ratio = tracker.InputRemainingNormalized;
                if (ratio >= 0.3f) color = NeonPalette.Cyan;
                else if (AccessibilitySettings.ReduceFlashing) color = NeonPalette.Pink;
                else color = Mathf.Repeat(clock * 8f, 1f) < 0.5f ? NeonPalette.Pink : Color.white;
                break;
            case State.Error:
                ratio = 1f;
                color = NeonPalette.Pink;
                break;
            case State.Success:
                ratio = 1f;
                color = NeonPalette.Gold;
                break;
            default:
                ratio = tracker.IsReady(slot) ? 1f : 0f;
                color = NeonPalette.Cyan;
                break;
        }
        // Whole pixels, so the bar shrinks in pixel steps.
        timerFill.sizeDelta = new Vector2(Mathf.Round(timerWidth * ratio), TimerHeight);
        timerImage.color = color;
    }

    void RenderLabel(float st)
    {
        if (!label.gameObject.activeSelf) return;
        float rise, scale = 1f, alpha;
        if (state == State.Success)
        {
            rise = Mathf.Lerp(0f, 16f, EaseOutCubic(Mathf.Clamp01(st / 0.3f)));
            scale = Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(st / 0.12f));
            alpha = 1f - Mathf.Clamp01((st - 0.45f) / (SuccessDuration - 0.45f));
        }
        else
        {
            rise = Mathf.Lerp(0f, 8f, EaseOutCubic(Mathf.Clamp01(st / 0.25f)));
            alpha = 1f - Mathf.Clamp01((st - 0.25f) / (ErrorDuration - 0.25f));
        }
        label.anchoredPosition = Snap(new Vector2(0f, panelHeight * 0.5f + LabelGap + rise));
        label.localScale = new Vector3(scale, scale, 1f);
        labelText.color = NeonPalette.WithAlpha(labelText.color, alpha);
    }

    void SpawnParticles()
    {
        for (int i = 0; i < particles.Length; i++)
        {
            float angle = i / (float)particles.Length * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            float speed = Random.Range(160f, 260f);
            Particle p = particles[i];
            p.position = Vector2.zero;
            p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f + 0.3f) * speed;
            p.image.color = ParticleColors[i % ParticleColors.Length];
            p.rect.gameObject.SetActive(true);
            particles[i] = p;
        }
    }

    void RenderParticles(float st)
    {
        if (state != State.Success) return;
        float dt = Time.deltaTime;
        float drag = Mathf.Exp(-5f * dt);
        float alpha = 1f - Mathf.Clamp01((st - 0.2f) / 0.35f);
        for (int i = 0; i < particles.Length; i++)
        {
            Particle p = particles[i];
            p.velocity *= drag;
            p.velocity.y -= 120f * dt; // a bit of gravity
            p.position += p.velocity * dt;
            p.rect.anchoredPosition = Snap(p.position);
            p.image.color = NeonPalette.WithAlpha(p.image.color, alpha);
            particles[i] = p;
        }
    }

    // Rebuilt only when the arrow count changes (combos are 3-4 arrows).
    void EnsureBuilt(int count)
    {
        if (panel != null && cells.Length == count) return;
        for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);

        float inset = Border + Padding;
        float panelWidth = count * CellSize + (count - 1) * CellGap + 2f * inset;
        panelHeight = 2f * Border + 3f * Padding + CellSize + TimerHeight;
        timerWidth = panelWidth - 2f * inset;
        root.sizeDelta = new Vector2(panelWidth, panelHeight);

        // Border colour behind a dark inner fill.
        panel = NewRect("Panel", root, new Vector2(panelWidth, panelHeight), Vector2.zero);
        border = AddImage(panel, NeonPalette.Violet);
        RectTransform inner = NewRect("Inner", panel, new Vector2(panelWidth - 2f * Border, panelHeight - 2f * Border), Vector2.zero);
        AddImage(inner, NeonPalette.WithAlpha(NeonPalette.Dark, 0.92f));

        float arrowSize = PixelArrowSprites.Size * ArrowPixelScale;
        cells = new Cell[count];
        float x0 = -panelWidth * 0.5f + inset + CellSize * 0.5f;
        float cellY = panelHeight * 0.5f - inset - CellSize * 0.5f;
        for (int i = 0; i < count; i++)
        {
            var cell = new Cell();
            cell.rect = NewRect($"Cell{i}", panel, new Vector2(CellSize, CellSize), new Vector2(x0 + i * (CellSize + CellGap), cellY));
            cell.background = AddImage(cell.rect, CellIdle);
            cell.arrow = NewRect("Arrow", cell.rect, new Vector2(arrowSize, arrowSize), Vector2.zero);
            cell.outline = AddImage(NewRect("Outline", cell.arrow, new Vector2(arrowSize, arrowSize), Vector2.zero), NeonPalette.Dark, PixelArrowSprites.Outline);
            cell.fill = AddImage(NewRect("Fill", cell.arrow, new Vector2(arrowSize, arrowSize), Vector2.zero), Color.white, PixelArrowSprites.Fill);
            float buttonSize = KeyGlyphs.Size * ArrowPixelScale;
            cell.button = AddImage(NewRect("Button", cell.rect, new Vector2(buttonSize, buttonSize), Vector2.zero), Color.white);
            cell.button.gameObject.SetActive(false);
            cells[i] = cell;
        }

        // Timer bar, shrinks towards the left.
        float timerY = -panelHeight * 0.5f + inset + TimerHeight * 0.5f;
        RectTransform timerBackground = NewRect("Timer", panel, new Vector2(timerWidth, TimerHeight), new Vector2(0f, timerY));
        AddImage(timerBackground, CellIdle);
        timerFill = NewRect("Fill", timerBackground, new Vector2(timerWidth, TimerHeight), Vector2.zero);
        timerFill.anchorMin = timerFill.anchorMax = timerFill.pivot = new Vector2(0f, 0.5f);
        timerFill.anchoredPosition = Vector2.zero;
        timerImage = AddImage(timerFill, NeonPalette.Cyan);

        flash = AddImage(NewRect("Flash", panel, new Vector2(panelWidth, panelHeight), Vector2.zero), Color.clear);

        // Hard pixel drop shadow, crisper than an outline on a pixel font.
        label = NewRect("Label", root, new Vector2(220f, 36f), new Vector2(0f, panelHeight * 0.5f + LabelGap));
        labelText = label.gameObject.AddComponent<Text>();
        labelText.font = font;
        labelText.fontSize = LabelFontSize;
        labelText.alignment = TextAnchor.MiddleCenter;
        labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
        labelText.verticalOverflow = VerticalWrapMode.Overflow;
        labelText.raycastTarget = false;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = NeonPalette.Dark;
        shadow.effectDistance = new Vector2(2f, -2f);
        label.gameObject.SetActive(false);

        particles = new Particle[ParticleCount];
        float particleSize = 2f * ArrowPixelScale;
        for (int i = 0; i < ParticleCount; i++)
        {
            RectTransform rect = NewRect($"Spark{i}", root, new Vector2(particleSize, particleSize), Vector2.zero);
            particles[i] = new Particle { rect = rect, image = AddImage(rect, Color.white) };
            rect.gameObject.SetActive(false);
        }
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        RectTransform rect = RuntimeUI.CreateRect(parent, name);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    static Image AddImage(RectTransform rect, Color color, Sprite sprite = null)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Vector2 Snap(Vector2 v) => new Vector2(Mathf.Round(v.x), Mathf.Round(v.y));
    static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
}
