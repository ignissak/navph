using UnityEngine;
using UnityEngine.Pool;

// Shot thrown in an arc at where the player stood, e.g. the Disco skeleton's bone (GDD §3.7).
// It only hurts on the floor: when it lands and while it lies there, until it hits once or
// its time runs out. The root moves along the floor; only the visual rises with the arc.
public class LobbedProjectile : EnemyProjectile
{
  const float MinFlightTime = 0.2f;

  [Header("Arc")]
  [Tooltip("Peak height of the arc, units.")]
  [SerializeField] float arcHeight = 1f;
  [Tooltip("Seconds it lies on the floor after landing.")]
  [SerializeField] float groundTime = 2.5f;
  [Tooltip("Child sprite lifted by the arc. The shadow stays on the root.")]
  [SerializeField] SpriteRenderer visual;
  [Tooltip("Optional spin animation, stopped on landing.")]
  [SerializeField] Animator spin;
  [Tooltip("Optional sprite shown while it lies on the floor, e.g. a frame without motion lines.")]
  [SerializeField] Sprite restingSprite;

  Vector2 start;
  Vector2 landing;
  float flightTime;
  float speed;
  bool landed;
  Sprite flyingSprite;

  void Awake()
  {
    if (visual != null) flyingSprite = visual.sprite;
  }

  void OnValidate()
  {
    arcHeight = Mathf.Max(0f, arcHeight);
    groundTime = Mathf.Max(0f, groundTime);
  }

  public override void Launch(IObjectPool<EnemyProjectile> pool, Vector2 origin, Vector2 direction, float speed,
    float damage, PlayerStats target, Transform targetTransform, PlayerMovement targetMovement)
  {
    base.Launch(pool, origin, direction, speed, damage, target, targetTransform, targetMovement);
    start = origin;
    this.speed = Mathf.Max(0.01f, speed);
    // Aimed at where the player is now, not where they will be, so moving dodges it.
    landing = targetTransform != null ? (Vector2)targetTransform.position : origin + direction.normalized * speed;
    flightTime = Mathf.Max(MinFlightTime, Vector2.Distance(start, landing) / this.speed);
    landed = false;
    Lift(0f);
    SetResting(false);
  }

  // Moves the landing spot after Launch, e.g. the side shots of a boss volley.
  public void ShiftLanding(Vector2 offset)
  {
    landing += offset;
    flightTime = Mathf.Max(MinFlightTime, Vector2.Distance(start, landing) / speed);
  }

  // Swept back along the floor like a straight shot.
  public override void Reflect(Vector2 direction, in DamageInfo hit, LayerMask enemyMask)
  {
    base.Reflect(direction, hit, enemyMask);
    Lift(0f);
    SetResting(false);
  }

  protected override void UpdateFlight(float dt)
  {
    if (!landed)
    {
      float t = Mathf.Clamp01(Age / flightTime);
      Vector2 pos = Vector2.Lerp(start, landing, t);
      transform.position = new Vector3(pos.x, pos.y, transform.position.z);
      Lift(4f * arcHeight * t * (1f - t));
      if (t < 1f) return;
      landed = true;
      SetResting(true);
      if (Landed()) return;
    }

    if (TryHitPlayer(transform.position)) return;
    if (Age >= flightTime + groundTime) Release();
  }

  // Called once when the shot lands. True when the shot is done there (released), e.g. the
  // cleaning lady's bleach turning into a puddle; false keeps it lying on the floor.
  protected virtual bool Landed() => false;

  void Lift(float height)
  {
    if (visual != null) visual.transform.localPosition = new Vector3(0f, height, 0f);
  }

  // Lying on the floor: no spin, and the resting frame if there is one.
  void SetResting(bool resting)
  {
    if (spin != null) spin.enabled = !resting;
    if (visual != null && restingSprite != null) visual.sprite = resting ? restingSprite : flyingSprite;
  }
}
