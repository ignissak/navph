using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One Boom Box pulse: a ring that grows from the owner to `radius` over `duration`
// with an ease-out, damaging every enemy it passes over. Each enemy is hit at most
// once per pulse. The ring stays centred on the owner, so knockback always points
// away from where the player is now.
[RequireComponent(typeof(SpriteRenderer))]
public class BoomBoxPulse : MonoBehaviour
{
    [Tooltip("Ring frames, played once over the expansion.")]
    [SerializeField] Sprite[] frames;
    [Tooltip("Share of the expansion (0-1) after which the ring starts to fade out.")]
    [Range(0f, 1f)] [SerializeField] float fadeFrom = 0.6f;

    readonly HashSet<Collider2D> hitThisPulse = new HashSet<Collider2D>();
    readonly List<Target> overlaps = new List<Target>();

    IObjectPool<BoomBoxPulse> pool;
    SpriteRenderer sprite;
    Color baseColor;
    // Ring radius of the sprite at scale 1, units.
    float spriteRadius = 1f;

    Transform owner;
    DamageInfo hit;
    float radius;
    float duration;
    LayerMask enemyMask;

    bool playing;
    float elapsed;

    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        baseColor = sprite.color;
        Sprite first = frames != null && frames.Length > 0 ? frames[0] : sprite.sprite;
        if (first != null && first.bounds.extents.x > 0f) spriteRadius = first.bounds.extents.x;
    }

    public void Play(IObjectPool<BoomBoxPulse> pool, Transform owner, in DamageInfo hit,
        float radius, float duration, LayerMask enemyMask)
    {
        this.pool = pool;
        this.owner = owner;
        this.hit = hit;
        this.radius = Mathf.Max(radius, 0f);
        // Floored: an unauthored 0 makes an instant pulse rather than a division by zero.
        this.duration = Mathf.Max(duration, 0.01f);
        this.enemyMask = enemyMask;

        hitThisPulse.Clear();
        elapsed = 0f;
        playing = true;
        FollowOwner();
        Draw(0f);
    }

    // A ring that stays at `at` rather than following an owner (Sound System speakers).
    public void Play(IObjectPool<BoomBoxPulse> pool, Vector2 at, in DamageInfo hit,
        float radius, float duration, LayerMask enemyMask)
    {
        transform.position = new Vector3(at.x, at.y, transform.position.z);
        Play(pool, (Transform)null, hit, radius, duration, enemyMask);
    }

    // Normalized ring radius at normalized time t: fast out of the player, slowing at the edge.
    public static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        float t = Mathf.Clamp01(elapsed / duration);
        FollowOwner();
        Draw(t);
        HitInside(radius * EaseOut(t));
        if (t >= 1f) Finish();
    }

    void HitInside(float currentRadius)
    {
        if (currentRadius <= 0f) return;
        Vector2 center = transform.position;
        // Not limited to the screen: the pulse hits whatever the ring reaches.
        TargetingService.Query(center, currentRadius, enemyMask, overlaps, onScreenOnly: false);
        for (int i = 0; i < overlaps.Count; i++)
        {
            Collider2D target = overlaps[i].collider;
            if (hitThisPulse.Add(target)) DamageResolver.Apply(target, hit, center);
        }
    }

    void Draw(float t)
    {
        float scale = radius * EaseOut(t) / spriteRadius;
        transform.localScale = new Vector3(scale, scale, 1f);

        if (frames != null && frames.Length > 0)
            sprite.sprite = frames[Mathf.Min((int)(t * frames.Length), frames.Length - 1)];

        float alpha = t <= fadeFrom || fadeFrom >= 1f ? 1f : 1f - (t - fadeFrom) / (1f - fadeFrom);
        Color color = baseColor;
        color.a *= alpha;
        sprite.color = color;
    }

    // With the owner gone the ring finishes where it is.
    void FollowOwner()
    {
        if (owner == null) return;
        Vector3 p = owner.position;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        owner = null;
        hitThisPulse.Clear();
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
