using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Key hint that follows the device used last, drawn as text with key caps and button glyphs.
// Markup: [Esc] is a keyboard key ([up] [down] [left] [right] are arrow keys); {confirm} {back}
// {prev} {next} {pause} {dpad} {lstick} {rstick} and the face buttons {up} {down} {left} {right}
// are gamepad buttons, shown as Xbox or PlayStation buttons to match the pad.
// The host Text only gives the font, size, colour and alignment; it is left empty.
public class ControlHint : MonoBehaviour
{
    Text host;
    string keyboard;
    string gamepad;
    RectTransform row;
    int shown = -1; // 0 keyboard, 1 Xbox, 2 PlayStation

    int Scale => Mathf.Max(2, Mathf.FloorToInt(host.fontSize * 1.5f / KeyGlyphs.Size)); // UI units per texel

    public static ControlHint Attach(Text text, string keyboard, string gamepad)
    {
        var hint = text.gameObject.AddComponent<ControlHint>();
        hint.host = text;
        hint.keyboard = keyboard;
        hint.gamepad = gamepad;
        text.text = "";
        return hint;
    }

    // Built in Update, not Attach: callers set the host's colour after attaching.
    void Update()
    {
        int mode = !MenuInput.UsingGamepad ? 0 : MenuInput.PlayStation ? 2 : 1;
        if (mode == shown) return;
        shown = mode;
        Build(mode == 0 ? keyboard : gamepad, mode == 2);
    }

    void Build(string markup, bool playStation)
    {
        if (row != null)
        {
            row.gameObject.SetActive(false); // Destroy waits for the end of the frame
            Destroy(row.gameObject);
        }
        row = RuntimeUI.CreateRect(transform, "Keys");
        RuntimeUI.Stretch(row);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = host.alignment;
        layout.spacing = Scale;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var run = new StringBuilder();
        for (int i = 0; i < markup.Length; i++)
        {
            char c = markup[i];
            char close = c == '[' ? ']' : c == '{' ? '}' : '\0';
            int end = close != '\0' ? markup.IndexOf(close, i + 1) : -1;
            if (end < 0)
            {
                run.Append(c);
                continue;
            }
            AddText(run);
            string token = markup.Substring(i + 1, end - i - 1);
            if (c == '[') AddKey(token);
            else AddButton(token, playStation);
            i = end;
        }
        AddText(run);
    }

    void AddText(StringBuilder run)
    {
        if (run.Length == 0) return;
        Text text = RuntimeUI.CreateText(row, "Text", host.fontSize, TextAnchor.MiddleCenter);
        text.font = host.font;
        text.color = host.color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.text = run.ToString();
        run.Clear();
    }

    void AddKey(string label)
    {
        int scale = Scale;
        Image cap = RuntimeUI.CreateImage(row, $"Key {label}", Color.white);
        cap.sprite = KeyGlyphs.KeyCap;
        cap.type = Image.Type.Sliced;
        cap.pixelsPerUnitMultiplier = 1f / scale;
        cap.raycastTarget = false;
        var size = cap.gameObject.AddComponent<LayoutElement>();
        size.minWidth = size.minHeight = KeyGlyphs.Size * scale;
        var layout = cap.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(3 * scale, 3 * scale, scale, 2 * scale);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        if (TryArrow(label, out Direction direction))
        {
            int arrowScale = Mathf.Max(1, Mathf.RoundToInt(host.fontSize * 0.8f / PixelArrowSprites.Size));
            Image arrow = RuntimeUI.CreateImage(cap.transform, "Arrow", KeyGlyphs.KeyInk);
            arrow.sprite = PixelArrowSprites.Fill;
            arrow.raycastTarget = false;
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, PixelArrowSprites.Rotation(direction));
            RuntimeUI.Size(arrow, PixelArrowSprites.Size * arrowScale, PixelArrowSprites.Size * arrowScale);
            return;
        }

        Text text = RuntimeUI.CreateText(cap.transform, "Label", Mathf.RoundToInt(host.fontSize * 0.75f), TextAnchor.MiddleCenter);
        text.font = host.font;
        text.color = KeyGlyphs.KeyInk;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.text = label;
    }

    void AddButton(string token, bool playStation)
    {
        Sprite sprite = token switch
        {
            "confirm" or "down" => KeyGlyphs.Button(KeyGlyphs.Face.South, playStation),
            "back" or "right" => KeyGlyphs.Button(KeyGlyphs.Face.East, playStation),
            "up" => KeyGlyphs.Button(KeyGlyphs.Face.North, playStation),
            "left" => KeyGlyphs.Button(KeyGlyphs.Face.West, playStation),
            "prev" => KeyGlyphs.Shoulder(false, playStation),
            "next" => KeyGlyphs.Shoulder(true, playStation),
            "pause" => KeyGlyphs.Menu,
            "dpad" => KeyGlyphs.DPad,
            "lstick" => KeyGlyphs.Stick(false),
            "rstick" => KeyGlyphs.Stick(true),
            _ => null
        };
        if (sprite == null)
        {
            Debug.LogWarning($"ControlHint: unknown gamepad button '{token}'.", this);
            return;
        }

        int scale = Scale;
        Image glyph = RuntimeUI.CreateImage(row, token, Color.white);
        glyph.sprite = sprite;
        glyph.raycastTarget = false;
        RuntimeUI.Size(glyph, sprite.rect.width * scale, sprite.rect.height * scale);
    }

    static bool TryArrow(string label, out Direction direction)
    {
        switch (label)
        {
            case "up": direction = Direction.Up; return true;
            case "down": direction = Direction.Down; return true;
            case "left": direction = Direction.Left; return true;
            case "right": direction = Direction.Right; return true;
            default: direction = default; return false;
        }
    }
}
