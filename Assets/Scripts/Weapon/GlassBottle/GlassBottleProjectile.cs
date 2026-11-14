using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One thrown glass bottle: homes on a single enemy, damages it on arrival, then plays
// the Break state on top of it and returns to the pool. Damage lands when the bottle
// arrives; the shatter is feedback for a hit that already happened. When the shatter
// ends, the bottle leaves glass on the floor where it is (GlassZone).
//
// If the target dies mid-flight the bottle retargets to the nearest enemy within
// `retargetRadius`; with none, it flies straight on and hits the first enemy it
// touches. After `maxLifetime` it shatters where it is, without damage or glass.
[RequireComponent(typeof(SpriteRenderer))]
public class GlassBottleProjectile : MonoBehaviour
{
    [Tooltip("Distance to the target that counts as a hit, units.")]
    [SerializeField] float arriveDistance = 0.2f;
    [Tooltip("Hit radius while flying straight after the target died, units.")]
    [SerializeField] float hitRadius = 0.3f;
    [Tooltip("How far from the bottle a new target is searched for when the old one dies, units.")]
    [SerializeField] float retargetRadius = 4f;
    [Tooltip("Flight time cap, seconds. After it the bottle shatters without damage.")]
    [SerializeField] float maxLifetime = 3f;
    [Tooltip("Safety net if the Break state is missing or never ends, seconds.")]
    [SerializeField] float breakTimeout = 1f;
    [Tooltip("Tumble while flying, degrees per second. 0 keeps the bottle upright.")]
    [SerializeField] float spinSpeed = 540f;

    static readonly int BreakTrigger = Animator.StringToHash("Break");
    static readonly int BreakState = Animator.StringToHash("Break");

    enum Phase { Idle, Flying, Breaking }

    readonly List<Target> overlaps = new List<Target>();

    IObjectPool<GlassBottleProjectile> pool;
    SpriteRenderer sprite;
    Animator animator;
    Sprite flightSprite;

    Collider2D target;
    Collider2D stuckTo;
    DamageInfo hit;
    GlassDrop glass;
    Vector2 knockbackFrom;
    Vector2 heading;
    float speed;
    LayerMask enemyMask;

    Phase phase;
    float age;
    float breakElapsed;

    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        flightSprite = sprite.sprite;
    }

    // `knockbackFrom` is the thrower's position, so enemies are pushed away from the
    // player rather than away from whichever side the bottle arrived on.
    public void Launch(IObjectPool<GlassBottleProjectile> pool, Collider2D target, Vector2 knockbackFrom,
        in DamageInfo hit, in GlassDrop glass, float speed, LayerMask enemyMask)
    {
        this.pool = pool;
        this.target = target;
        this.knockbackFrom = knockbackFrom;
        this.hit = hit;
        this.glass = glass;
        // Floored: an unauthored 0 would leave the bottle hanging until maxLifetime.
        this.speed = Mathf.Max(speed, 0.01f);
        this.enemyMask = enemyMask;
        stuckTo = null;

        SetPosition(knockbackFrom);
        transform.rotation = Quaternion.identity;
        heading = Vector2.right;
        if (target != null)
        {
            Vector2 toTarget = (Vector2)target.transform.position - knockbackFrom;
            if (toTarget.sqrMagnitude > 0.0001f) heading = toTarget.normalized;
        }

        // A reused bottle still shows its last break frame. The Fly state's clip draws
        // the unbroken bottle; rebinding restarts the animator there and Update(0)
        // applies its first frame now rather than next frame. The sprite reset covers
        // a bottle without an animator.
        sprite.sprite = flightSprite;
        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }

        age = 0f;
        breakElapsed = 0f;
        phase = Phase.Flying;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (phase == Phase.Idle || dt <= 0f) return; // paused

        if (phase == Phase.Flying) Fly(dt);
        else TickBreak(dt);
    }

    void Fly(float dt)
    {
        age += dt;

        // One retarget attempt per lost target; with none left the bottle flies straight.
        if (target != null && !IsAlive(target)) target = FindNearest(transform.position, retargetRadius);

        Vector2 position = transform.position;
        float step = speed * dt;

        if (target != null)
        {
            Vector2 aim = target.transform.position;
            Vector2 toAim = aim - position;
            if (toAim.sqrMagnitude > 0.000001f) heading = toAim.normalized;
            // MoveTowards never overshoots, so a plain distance check is enough.
            position = Vector2.MoveTowards(position, aim, step);
            SetPosition(position);
            Spin(dt);
            if ((aim - position).sqrMagnitude <= arriveDistance * arriveDistance)
            {
                Impact(target);
                return;
            }
        }
        else
        {
            position += heading * step;
            SetPosition(position);
            Spin(dt);
            Collider2D touched = FindNearest(position, hitRadius);
            if (touched != null)
            {
                Impact(touched);
                return;
            }
        }

        // Times out without damage: whatever kept the bottle from its target earns no hit.
        if (age >= maxLifetime) Impact(null);
    }

    void Impact(Collider2D victim)
    {
        phase = Phase.Breaking;
        breakElapsed = 0f;
        target = null;
        stuckTo = victim;
        // The shatter is drawn upright.
        transform.rotation = Quaternion.identity;

        if (victim != null) DamageResolver.Apply(victim, hit, knockbackFrom);
        else glass = default; // only a bottle that hit someone leaves glass

        if (animator != null && animator.runtimeAnimatorController != null) animator.SetTrigger(BreakTrigger);
        else Finish(); // nothing to play
    }

    void TickBreak(float dt)
    {
        breakElapsed += dt;

        // Stay on the enemy while it lives, so the glass shatters on it; once it dies
        // the bottle finishes where it is.
        if (IsAlive(stuckTo)) SetPosition(stuckTo.transform.position);

        // The trigger takes effect on the animator's next update, so for a frame this
        // is still the flight state; the state-name check waits that out.
        bool finished = false;
        if (animator != null)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            finished = state.shortNameHash == BreakState && state.normalizedTime >= 1f;
        }
        if (finished || breakElapsed >= breakTimeout) Finish();
    }

    void Finish()
    {
        if (phase == Phase.Idle) return;
        phase = Phase.Idle;
        // Dropped once the shatter is over, where it ended: under the enemy if it still
        // lives, else where it fell. Dropped at the hit, a knocked-back enemy would show
        // a second pile on itself until the break animation ends.
        if (glass.IsValid) glass.Pool.Get().Play(glass.Pool, transform.position, glass.Tick, glass.Duration, enemyMask);
        target = null;
        stuckTo = null;
        glass = default;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }

    Collider2D FindNearest(Vector2 position, float radius)
    {
        // Not limited to the screen: a bottle near the edge still hits what it reaches.
        TargetingService.Query(position, radius, enemyMask, overlaps, onScreenOnly: false);
        return TargetingService.Nearest(overlaps, out Target nearest) ? nearest.collider : null;
    }

    // Dead dummies disable their collider; pooled enemies deactivate their GameObject.
    static bool IsAlive(Collider2D c) => c != null && c.isActiveAndEnabled;

    void Spin(float dt)
    {
        if (spinSpeed != 0f) transform.Rotate(0f, 0f, -spinSpeed * dt);
    }

    void SetPosition(Vector2 position)
    {
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }
}
