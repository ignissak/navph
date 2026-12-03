using UnityEngine;

// SBSkár (GDD §3.5): walks at the player and, as its special, charges in a straight line.
// The aim line shows the charge path while it aims and holds still; then the bouncer runs
// along it at the special speed for `chargeDistance`, hits the player once on contact and
// stops early in front of a wall, so the player stays reachable (§4.2).
public class ChargeBoss : Boss
{
  const float PlayerRadius = 0.35f; // same as Enemy's
  static readonly int RestState = Animator.StringToHash("Rest");

  ChargeBossSO charge;
  ClubWorld world;
  Transform player;
  Collider2D playerBody;
  Vector2 chargeDir;
  float chargeLeft;
  bool hitThisCharge;

  public bool IsCharging { get; private set; }

  protected override void OnSpawn()
  {
    base.OnSpawn();
    charge = Data as ChargeBossSO;
    IsCharging = false;
    var streamer = FindAnyObjectByType<ClubStreamer>();
    world = streamer != null ? streamer.World : null;
    player = PlayerLocator.Find();
    playerBody = player != null ? player.GetComponent<Collider2D>() : null;
  }

  protected override bool HasSpecial => charge != null;
  protected override Vector2 AimLineSize => new Vector2(charge.chargeDistance, BodyRadius * 2f);
  protected override bool IsHolding => base.IsHolding || IsCharging;

  protected override void FireSpecial(Vector2 pos, Vector2 aim)
  {
    chargeDir = aim;
    chargeLeft = charge.chargeDistance;
    hitThisCharge = false;
    IsCharging = true;
  }

  protected override void AttackStep(float dt, Vector2 pos, Vector2 dir, float dist)
  {
    base.AttackStep(dt, pos, dir, dist);
    if (IsCharging) Charge(dt);
  }

  void Charge(float dt)
  {
    Vector2 pos = transform.position;
    float step = Mathf.Min(chargeLeft, BossData.SpecialSpeedUnits * EnrageMultiplier * dt);
    Vector2 next = pos + chargeDir * step;
    if (WallAhead(next))
    {
      EndCharge();
      return;
    }
    transform.position = new Vector3(next.x, next.y, transform.position.z);
    chargeLeft -= step;
    HitPlayer(next);
    if (chargeLeft <= 0f) EndCharge();
  }

  // Winded after the run until the recovery ends and Boss goes back to Walk.
  void EndCharge()
  {
    IsCharging = false;
    if (Animator != null) Animator.Play(RestState);
  }

  void HitPlayer(Vector2 pos)
  {
    if (hitThisCharge || playerBody == null) return;
    float reach = BodyRadius + PlayerRadius;
    if (((Vector2)player.position - pos).sqrMagnitude > reach * reach) return;
    hitThisCharge = true;
    var hit = new DamageInfo(HitDamage(BossData.specialDamage), DamageKind.PlayerHit, false, charge.chargeKnockback, gameObject);
    DamageResolver.Apply(playerBody, hit, pos);
    // The charge is the hit: no extra contact hit as it runs through the player.
    RestartAttackCooldown();
  }

  // The front of the body on a wall tile. Without a club map (test scenes) nothing blocks.
  bool WallAhead(Vector2 next)
  {
    if (world == null) return false;
    Vector2 front = next + chargeDir * BodyRadius;
    return world.IsWallTile(Mathf.FloorToInt(front.x), Mathf.FloorToInt(front.y));
  }
}
