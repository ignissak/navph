using UnityEngine;
using UnityEngine.UI;

// Bottom bar (GDD §6.2): active slots then passive slots, each icon + level,
// bound by slot index and refreshed only through PlayerInventory.SlotChanged.
public class InventoryHUD : MonoBehaviour
{
    [SerializeField] PlayerInventory inventory;
    [SerializeField] float slotSize = 88f;
    [SerializeField] Color activeFrameColor = new Color(0.55f, 0.15f, 0.6f, 0.85f);
    [SerializeField] Color passiveFrameColor = new Color(0.15f, 0.35f, 0.6f, 0.85f);
    [Tooltip("Font of every text on the HUD, same as the menu. Empty = the built-in font.")]
    [SerializeField] Font headingFont;

    class Slot
    {
        public Image icon;
        public Text level;
    }

    Slot[] activeSlots;
    Slot[] passiveSlots;

    void Awake()
    {
        if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
        if (inventory == null)
        {
            Debug.LogError("InventoryHUD: no PlayerInventory assigned or found.", this);
            enabled = false;
            return;
        }
        Build();
    }

    void OnEnable()
    {
        if (inventory == null) return;
        inventory.SlotChanged += Refresh;
        for (int i = 0; i < activeSlots.Length; i++) Refresh(SlotKind.Active, i);
        for (int i = 0; i < passiveSlots.Length; i++) Refresh(SlotKind.Passive, i);
    }

    void OnDisable()
    {
        if (inventory != null) inventory.SlotChanged -= Refresh;
    }

    void Refresh(SlotKind kind, int index)
    {
        Slot[] slots = kind == SlotKind.Active ? activeSlots : passiveSlots;
        if (index < 0 || index >= slots.Length) return;

        Sprite icon = null;
        int level = 0;
        if (kind == SlotKind.Active)
        {
            Weapon weapon = inventory.GetWeapon(index);
            if (weapon != null)
            {
                icon = weapon.data != null ? weapon.data.icon : null;
                level = weapon.Level;
            }
        }
        else
        {
            PassiveItem item = inventory.GetPassive(index);
            if (item != null)
            {
                icon = item.Data != null ? item.Data.icon : null;
                level = item.Level;
            }
        }

        Slot slot = slots[index];
        slot.icon.sprite = icon;
        slot.icon.enabled = icon != null;
        slot.level.text = level > 0 ? level.ToString() : "";
    }

    void Build()
    {
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "InventoryHUDCanvas", 10);

        RectTransform bar = RuntimeUI.CreateRect(canvas.transform, "Bar");
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = new Vector2(0f, 16f);
        var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var fitter = bar.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        activeSlots = BuildSlots(bar, "Active", inventory.SlotCount(SlotKind.Active), activeFrameColor);
        RuntimeUI.Size(RuntimeUI.CreateRect(bar, "Gap"), slotSize * 0.5f, slotSize);
        passiveSlots = BuildSlots(bar, "Passive", inventory.SlotCount(SlotKind.Passive), passiveFrameColor);
    }

    Slot[] BuildSlots(Transform parent, string prefix, int count, Color frameColor)
    {
        var slots = new Slot[count];
        for (int i = 0; i < count; i++)
        {
            Image frame = RuntimeUI.CreateImage(parent, $"{prefix}{i + 1}", frameColor);
            frame.raycastTarget = false;
            RuntimeUI.Size(frame, slotSize, slotSize);

            Image icon = RuntimeUI.CreateImage(frame.transform, "Icon", Color.white);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            RuntimeUI.Stretch(icon.rectTransform);
            icon.rectTransform.offsetMin = new Vector2(8f, 8f);
            icon.rectTransform.offsetMax = new Vector2(-8f, -8f);

            Text level = RuntimeUI.CreateText(frame.transform, "Level", 24, TextAnchor.LowerRight);
            if (headingFont != null) level.font = headingFont;
            RuntimeUI.Stretch(level.rectTransform);
            level.rectTransform.offsetMin = new Vector2(4f, 2f);
            level.rectTransform.offsetMax = new Vector2(-6f, -2f);

            slots[i] = new Slot { icon = icon, level = level };
        }
        return slots;
    }
}
