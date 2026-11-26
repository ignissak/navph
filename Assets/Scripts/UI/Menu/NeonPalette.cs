using UnityEngine;

// Game palette (GDD §4.3).
public static class NeonPalette
{
    public static readonly Color Pink = Hex(0xFF2E93);   // player damage, crits, enemy shots
    public static readonly Color Cyan = Hex(0x19D3F3);   // XP, UI accents
    public static readonly Color Violet = Hex(0x7B2FF7); // UI backgrounds
    public static readonly Color Gold = Hex(0xFFC94D);   // level-up, bosses, rewards
    public static readonly Color Dark = Hex(0x12081F);   // base, contrast for readability

    public static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    static Color Hex(int rgb) =>
        new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 255);
}
