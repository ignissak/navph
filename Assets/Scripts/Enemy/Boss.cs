using UnityEngine;

// A boss (GDD §3.5): the shared enemy runtime plus the special attack from its BossSO.
// The boss stops, shows an aim line that follows the player, holds the aim still so a
// moving player can step out of it, then fires along the held line (the DJ's beat).
public class Boss : Enemy
{
  static readonly int WalkState = Animator.StringToHash("Walk");
  static readonly int ChargeState = Animator.StringToHash("Charge");
  static readonly int AttackState = Animator.StringToHash("Attack");

  [Tooltip("Plays the Walk, Charge and Attack states.")]
  [SerializeField] Animator animator;
  [Tooltip("Aim line shown before the shot. Tiled sprite with its pivot on the left edge.")]
  [SerializeField] SpriteRenderer aimLine;

  enum Phase { Ready, Aiming, Locked, Recovering }

  BossSO boss;
  Phase phase;
  float timer;
  Vector2 aim;
  Color aimColor;

  protected override void Awake()
  {
    base.Awake();
    if (aimLine != null) aimColor = aimLine.color;
  }

  protected override void OnSpawn()
  {
    boss = Data as BossSO;
    // The first special comes half a cooldown after the spawn.
    SetPhase(Phase.Ready, boss != null ? boss.specialCooldown * 0.5f : 0f);
  }

  protected override bool IsHolding => phase != Phase.Ready;

  protected BossSO BossData => boss;
  protected Animator Animator => animator;

  // The special is a volley along the held aim: the first shot at the player, the others
  // side by side across the aim. A boss with another special (SBSkár's charge) overrides these three.
  protected virtual bool HasSpecial => boss != null && boss.special != null;
  protected virtual Vector2 AimLineSize => new Vector2(boss.SpecialSpeedUnits * boss.special.Lifetime, boss.special.Radius * 2f);
  protected virtual void FireSpecial(Vector2 pos, Vector2 aim)
  {
    Vector2 side = new Vector2(-aim.y, aim.x).normalized * boss.SpecialSpreadUnits;
    for (int i = 0; i < boss.specialShots; i++)
    {
      // 0, +1, -1, +2, -2 ... gaps from the middle shot.
      int step = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1);
      Vector2 offset = side * step;
      // Straight shots fan out so the gap is `spread` at the special's range.
      Vector2 dir = aim.normalized * boss.specialRange + offset;
      EnemyProjectile shot = Manager.FireProjectile(boss.special, pos, dir, HitDamage(boss.specialDamage),
        boss.SpecialSpeedUnits, deflectable: false);
      if (shot is LobbedProjectile lobbed) lobbed.ShiftLanding(offset);
    }
  }

  protected override void AttackStep(float dt, Vector2 pos, Vector2 dir, float dist)
  {
    if (!HasSpecial) return;
    timer -= dt;
    switch (phase)
    {
      case Phase.Ready:
        if (timer > 0f || dist > boss.specialRange) return;
        aim = dist > 0.0001f ? dir : Vector2.right;
        SetPhase(Phase.Aiming, boss.specialAimTime);
        break;

      case Phase.Aiming:
        if (dist > 0.0001f) aim = dir;
        if (timer <= 0f) SetPhase(Phase.Locked, boss.specialLockTime);
        break;

      case Phase.Locked:
        if (timer > 0f) break;
        FireSpecial(pos, aim);
        SetPhase(Phase.Recovering, boss.specialRecovery);
        break;

      case Phase.Recovering:
        if (timer <= 0f) SetPhase(Phase.Ready, boss.specialCooldown);
        break;
    }

    // Standing still, so face the aim rather than the (zero) walk.
    if (phase != Phase.Ready && Sprite != null && Mathf.Abs(aim.x) > 0.01f) Sprite.flipX = aim.x < 0f;
    PlaceAimLine();
  }

  void SetPhase(Phase next, float time)
  {
    phase = next;
    timer = time;
    if (aimLine != null)
    {
      aimLine.enabled = next == Phase.Aiming || next == Phase.Locked;
      // As long as the shot's reach and as wide as its hit.
      if (next == Phase.Aiming) aimLine.size = AimLineSize;
    }
    if (animator == null) return;
    if (next == Phase.Ready) animator.Play(WalkState);
    else if (next == Phase.Aiming) animator.Play(ChargeState);
    else if (next == Phase.Recovering) animator.Play(AttackState);
  }

  // Pulses while it follows the player, solid once the aim holds still.
  void PlaceAimLine()
  {
    if (aimLine == null || !aimLine.enabled) return;
    aimLine.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
    Color c = aimColor;
    if (phase == Phase.Aiming) c.a *= 0.3f + 0.4f * Mathf.PingPong(timer * 4f, 1f);
    aimLine.color = c;
  }

  public override void TakeDamage(DamageInfo info)
  {
    DamageInfo newInfo = info;
    if (!info.IsCrit)
    {
      newInfo = info.WithAmount(info.Amount / 2);
      newInfo = newInfo.WithKind(DamageKind.Reduced);
    }
    base.TakeDamage(newInfo);
  }
}
