using UnityEngine;

// The score formula (GDD §3.8): kills × wave multiplier + boss bonus + remaining-HP bonus on a win.
// Plain static functions, so they can be checked without a scene.
public static class ScoreMath
{
  // Wave 1 is ×1 and each later wave adds `perWave`. With 1 the multiplier equals the wave number.
  public static float WaveMultiplier(int wave, float perWave) =>
    1f + Mathf.Max(0f, perWave) * (Mathf.Max(1, wave) - 1);

  public static int KillPoints(int pointsPerKill, int wave, float perWave) =>
    Mathf.RoundToInt(Mathf.Max(0, pointsPerKill) * WaveMultiplier(wave, perWave));

  // Scales with the wave like a kill, so a later boss is worth more.
  public static int BossBonus(int bossBonus, int wave, float perWave) =>
    Mathf.RoundToInt(Mathf.Max(0, bossBonus) * WaveMultiplier(wave, perWave));

  // Only a won run gets it. Whole HP only, so 0.4 HP left gives nothing.
  public static int HpBonus(bool won, float remainingHp, int pointsPerHp) =>
    won ? Mathf.FloorToInt(Mathf.Max(0f, remainingHp)) * Mathf.Max(0, pointsPerHp) : 0;
}
