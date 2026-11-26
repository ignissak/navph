using UnityEngine;

// A boss whose special is a straight charge instead of a shot (SBSkár, GDD §3.5). The BossSO
// special fields still set the timing, the charge speed (specialSpeedPx) and its damage
// (specialDamage); `special` stays empty.
[CreateAssetMenu(fileName = "ChargeBoss", menuName = "Vampire Disco/Charge Boss")]
public class ChargeBossSO : BossSO
{
  [Header("Charge")]
  [Tooltip("How far one charge runs, units. A wall stops it earlier.")]
  public float chargeDistance = 7f;
  [Tooltip("Push on the player when the charge hits.")]
  public float chargeKnockback = 1.5f;

  protected override void OnValidate()
  {
    base.OnValidate();
    chargeDistance = Mathf.Max(0f, chargeDistance);
    chargeKnockback = Mathf.Max(0f, chargeKnockback);
  }
}
