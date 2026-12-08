using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// What a bottle leaves on the floor when it hits an enemy. Taken at the throw, like the
// hit itself, so a level-up while the bottle flies does not change it.
public readonly struct GlassDrop
{
    public readonly IObjectPool<GlassZone> Pool;
    public readonly DamageInfo Tick;
    public readonly float Duration;
    // Called where the bottle broke instead of dropping glass (Molotov: fire). Optional.
    public readonly Action<Vector2, GlassDrop> Landed;

    public GlassDrop(IObjectPool<GlassZone> pool, in DamageInfo tick, float duration,
        Action<Vector2, GlassDrop> landed = null)
    {
        Pool = pool;
        Tick = tick;
        Duration = duration;
        Landed = landed;
    }

    // default (no pool or callback) or no duration: the bottle leaves nothing.
    public bool IsValid => (Pool != null || Landed != null) && Duration > 0f;

    public void Drop(Vector2 position, LayerMask enemyMask)
    {
        if (!IsValid) return;
        if (Landed != null) Landed(position, this);
        else Pool.Get().Play(Pool, position, Tick, Duration, enemyMask);
    }
}

// Glass a shattered bottle leaves on the floor (GDD §6.3). It stays where the bottle broke
// and for `duration` seconds damages every enemy inside `radius` once per `tickInterval`.
// The first tick lands one interval after the glass does, so it never stacks with the bottle's
// own hit: 2 s of glass at 0.5 s is 4 ticks, 3 s is 6. Then it fades out and returns to the pool.
[RequireComponent(typeof(SpriteRenderer))]
public class GlassZone : MonoBehaviour
{
    [Tooltip("Damage radius around the glass, units.")]
    [SerializeField] float radius = 0.5f;
    [Tooltip("Seconds between damage ticks.")]
    [SerializeField] float tickInterval = 0.5f;
    [Tooltip("Seconds the glass takes to fade out once it is done. It deals no damage meanwhile.")]
    [SerializeField] float fadeTime = 0.3f;

    readonly List<Target> overlaps = new List<Target>();

    IObjectPool<GlassZone> pool;
    SpriteRenderer sprite;
    Color baseColor;

    DamageInfo tick;
    LayerMask enemyMask;
    float duration;

    bool playing;
    float elapsed;
    float nextTickAt;
    int ticksLeft;
    float fadeElapsed;

    // Floored, never 0: an unauthored 0 would tick every single frame.
    float TickInterval => Mathf.Max(tickInterval, 0.01f);

    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        baseColor = sprite.color;
    }

    public void Play(IObjectPool<GlassZone> pool, Vector2 position, in DamageInfo tick, float duration,
        LayerMask enemyMask)
    {
        this.pool = pool;
        this.tick = tick;
        this.duration = Mathf.Max(duration, 0f);
        this.enemyMask = enemyMask;

        transform.position = new Vector3(position.x, position.y, transform.position.z);
        elapsed = 0f;
        fadeElapsed = 0f;
        nextTickAt = TickInterval;
        // The slack keeps a tick that falls exactly on the end (2 s / 0.5 s) from rounding away.
        // Any glass at all gets at least one tick, so glass shorter than an interval still hurts.
        ticksLeft = this.duration > 0f ? Mathf.Max(1, Mathf.FloorToInt(this.duration / TickInterval + 0.001f)) : 0;
        playing = true;
        SetAlpha(1f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;

        // One tick per frame at most: a lag spike delays ticks rather than landing them all
        // at once, and the glass still deals every one of them.
        if (ticksLeft > 0 && elapsed >= nextTickAt)
        {
            ticksLeft--;
            nextTickAt += TickInterval;
            DamageTick();
        }
        if (ticksLeft > 0 || elapsed < duration) return;

        // Fades only once it is done, so glass at full colour always still hurts.
        fadeElapsed += dt;
        float alpha = fadeTime > 0f ? 1f - fadeElapsed / fadeTime : 0f;
        SetAlpha(alpha);
        if (alpha <= 0f) Finish();
    }

    void DamageTick()
    {
        Vector2 center = transform.position;
        // Not limited to the screen: the glass hurts whatever stands in it.
        TargetingService.Query(center, radius, enemyMask, overlaps, onScreenOnly: false);
        for (int i = 0; i < overlaps.Count; i++) DamageResolver.Apply(overlaps[i].collider, tick, center);
    }

    void SetAlpha(float alpha)
    {
        Color color = baseColor;
        color.a *= Mathf.Clamp01(alpha);
        sprite.color = color;
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
