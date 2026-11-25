using System.Collections.Generic;
using UnityEngine;

// The wave formulas as plain static functions, so they can be checked without a scene.
public static class WaveMath
{
  // Regular enemies spawned during wave n (1-based): baseCount + countPerWave * (n - 1).
  public static int EnemyCount(int wave, int baseCount, int countPerWave) =>
    baseCount + countPerWave * (Mathf.Max(1, wave) - 1);

  public static float HpMultiplier(int wave, float growthPerWave, HpGrowthMode mode)
  {
    int steps = Mathf.Max(1, wave) - 1;
    return mode == HpGrowthMode.Compound
      ? Mathf.Pow(1f + growthPerWave, steps)
      : 1f + growthPerWave * steps;
  }

  // Enemy damage grows linearly: 1 + g(n-1), GDD §3.8 (+4 % per wave).
  public static float DamageMultiplier(int wave, float growthPerWave) =>
    1f + growthPerWave * (Mathf.Max(1, wave) - 1);

  // Wave number after `runTime` seconds, waves advance on time only. Stops at the last wave.
  public static int WaveAt(float runTime, float waveDuration, int totalWaves) =>
    Mathf.Min(totalWaves, 1 + Mathf.FloorToInt(Mathf.Max(0f, runTime) / waveDuration));

  // The enemy's own firstWave (GDD §3.7) also applies, so a roster line cannot unlock it early.
  public static bool IsActive(in RosterEntry e, int wave) =>
    e.enemy != null && e.weight > 0f && wave >= Mathf.Max(e.minWave, e.enemy.firstWave)
    && (e.maxWave == 0 || wave <= e.maxWave);

  // Fills `active` with the roster indices allowed in this wave; returns how many.
  public static int FilterRoster(IReadOnlyList<RosterEntry> roster, int wave, List<int> active)
  {
    active.Clear();
    for (int i = 0; i < roster.Count; i++)
      if (IsActive(roster[i], wave)) active.Add(i);
    return active.Count;
  }

  // Weighted pick among `active`; roll is in [0, 1). Returns a roster index, or -1 when none.
  public static int PickWeighted(IReadOnlyList<RosterEntry> roster, List<int> active, float roll)
  {
    float total = 0f;
    for (int i = 0; i < active.Count; i++) total += roster[active[i]].weight;
    if (total <= 0f) return -1;

    float target = roll * total;
    for (int i = 0; i < active.Count; i++)
    {
      target -= roster[active[i]].weight;
      if (target < 0f) return active[i];
    }
    return active[active.Count - 1]; // roll == 1 or rounding
  }
}
