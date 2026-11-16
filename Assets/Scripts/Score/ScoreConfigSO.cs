using UnityEngine;

// Score tuning (GDD §3.8). The GDD gives only the formula; these numbers are our proposal.
[CreateAssetMenu(fileName = "ScoreConfig", menuName = "Vampire Disco/Score config")]
public class ScoreConfigSO : ScriptableObject
{
  [Tooltip("Points for a kill in wave 1.")]
  public int pointsPerKill = 10;
  [Tooltip("Added to the wave multiplier each wave. 1 makes the multiplier equal to the wave number.")]
  public float waveMultiplierPerWave = 1f;
  [Tooltip("Boss bonus before the wave multiplier: 500 gives 5000 for the wave-10 boss.")]
  public int bossBonus = 500;
  [Tooltip("Points per whole HP left when the run is won.")]
  public int pointsPerHpOnWin = 100;

  public int KillPoints(int wave) => ScoreMath.KillPoints(pointsPerKill, wave, waveMultiplierPerWave);
  public int BossBonus(int wave) => ScoreMath.BossBonus(bossBonus, wave, waveMultiplierPerWave);
  public int HpBonus(bool won, float remainingHp) => ScoreMath.HpBonus(won, remainingHp, pointsPerHpOnWin);
}
