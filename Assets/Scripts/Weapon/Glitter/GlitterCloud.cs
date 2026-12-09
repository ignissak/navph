using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// What a glitter throw leaves where it lands. Taken at the throw, like the tick damage,
// so a level-up while the glitter flies does not change it.
public readonly struct GlitterDrop
{
    public readonly IObjectPool<GlitterCloud> Pool;
    public readonly DamageInfo Tick;
    public readonly float Radius;
    public readonly float Duration;
    public readonly bool Combo;
    // Called once when the cloud's time is up, with where it stood. Supernova explodes here. Optional.
    public readonly Action<Vector2, GlitterDrop> Expired;

    public GlitterDrop(IObjectPool<GlitterCloud> pool, in DamageInfo tick, float radius, float duration, bool combo,
        Action<Vector2, GlitterDrop> expired = null)
    {
        Pool = pool;
        Tick = tick;
        Radius = radius;
        Duration = duration;
        Combo = combo;
        Expired = expired;
    }

    // default (no pool), no size or no duration: the throw leaves no cloud.
    public bool IsValid => Pool != null && Radius > 0f && Duration > 0f;
}

// A glitter cloud (GDD §6.8). Bursts open where the throw lands, stays there and for `duration`
// seconds damages every enemy inside `radius` once per `tickInterval`. The first tick lands with
// the cloud: 2 s at 0.5 s is 4 ticks (0, 0.5, 1 and 1.5 s), 3 s is 6. Then it stops sparkling,
// fades out and returns to the pool. Placeholder look until there is art: square glitter specks
// and a faint ring that shows the damage area.
public class GlitterCloud : MonoBehaviour
{
    [Tooltip("Seconds between damage ticks.")]
    [SerializeField] float tickInterval = 0.5f;
    [Tooltip("Seconds the ring takes to fade out once the cloud is done. It deals no damage meanwhile.")]
    [SerializeField] float fadeTime = 0.4f;

    [Header("Look")]
    [Tooltip("One-off specks thrown outwards on landing. Optional.")]
    [SerializeField] ParticleSystem burst;
    [Tooltip("Burst specks per unit of radius.")]
    [SerializeField] float burstPerUnit = 40f;
    [Tooltip("Specks that twinkle inside the cloud while it lasts. Optional.")]
    [SerializeField] ParticleSystem sparkles;
    [Tooltip("Sparkles per second per square unit of cloud.")]
    [SerializeField] float sparkleDensity = 45f;
    [Tooltip("Outline of the damage area, drawn in local space. Optional.")]
    [SerializeField] LineRenderer ring;
    [SerializeField] int ringSegments = 40;
    [SerializeField] Color ringColor = new Color(1f, 0.55f, 0.9f, 0.35f);
    [SerializeField] Color comboRingColor = new Color(1f, 0.9f, 0.4f, 0.5f);

    readonly List<Target> overlaps = new List<Target>();

    IObjectPool<GlitterCloud> pool;
    Vector3[] ringPoints;
    float ringRadius = -1f;

    GlitterDrop drop;
    DamageInfo tick;
    LayerMask enemyMask;
    float radius;
    float duration;
    Color tint;

    bool playing;
    bool ending;
    float elapsed;
    float nextTickAt;
    int ticksLeft;
    float fadeElapsed;

    // Floored, never 0: an unauthored 0 would tick every single frame.
    float TickInterval => Mathf.Max(tickInterval, 0.01f);

    void Awake()
    {
        ringPoints = new Vector3[Mathf.Max(8, ringSegments)];
        if (ring != null)
        {
            ring.useWorldSpace = false;
            ring.loop = true;
        }
    }

    public void Play(IObjectPool<GlitterCloud> pool, Vector2 position, in GlitterDrop drop, LayerMask enemyMask)
    {
        this.pool = pool;
        this.drop = drop;
        tick = drop.Tick;
        radius = Mathf.Max(drop.Radius, 0f);
        duration = Mathf.Max(drop.Duration, 0f);
        this.enemyMask = enemyMask;
        tint = drop.Combo ? comboRingColor : ringColor;

        // Moved before the particles start, so nothing is emitted at the cloud's last spot.
        transform.position = new Vector3(position.x, position.y, transform.position.z);
        elapsed = 0f;
        fadeElapsed = 0f;
        nextTickAt = 0f;
        // The slack keeps a tick that falls exactly on the end from rounding away.
        // Any cloud at all gets at least one tick.
        ticksLeft = duration > 0f ? Mathf.Max(1, Mathf.FloorToInt(duration / TickInterval + 0.001f)) : 0;
        ending = false;
        playing = true;

        PlayParticles();
        DrawRing(1f);
        TryTick(); // the first tick lands with the cloud
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        TryTick();

        if (!ending)
        {
            DrawRing(1f);
            if (ticksLeft > 0 || elapsed < duration) return;
            ending = true;
            if (sparkles != null) sparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            GlitterDrop done = drop;
            drop = default; // the callback holds the weapon; a pooled cloud must not keep it
            done.Expired?.Invoke(transform.position, done);
        }

        fadeElapsed += dt;
        float alpha = fadeTime > 0f ? 1f - fadeElapsed / fadeTime : 0f;
        DrawRing(alpha);
        if (alpha <= 0f && !IsAlive(sparkles) && !IsAlive(burst)) Finish();
    }

    // One tick per call at most: a lag spike delays ticks rather than landing them all
    // at once, and the cloud still deals every one of them.
    void TryTick()
    {
        if (ticksLeft <= 0 || elapsed < nextTickAt) return;
        ticksLeft--;
        nextTickAt += TickInterval;
        DamageTick();
    }

    void DamageTick()
    {
        Vector2 center = transform.position;
        // Not limited to the screen: the cloud hurts whatever stands in it.
        TargetingService.Query(center, radius, enemyMask, overlaps, onScreenOnly: false);
        for (int i = 0; i < overlaps.Count; i++) DamageResolver.Apply(overlaps[i].collider, tick, center);
    }

    // Sized from the cloud: the sparkles fill the circle at a fixed density, the burst
    // specks are thrown far enough to reach its edge before their drag stops them.
    void PlayParticles()
    {
        if (sparkles != null)
        {
            ParticleSystem.ShapeModule shape = sparkles.shape;
            shape.radius = radius;
            ParticleSystem.EmissionModule emission = sparkles.emission;
            emission.rateOverTime = sparkleDensity * Mathf.PI * radius * radius;
            sparkles.Clear(true);
            sparkles.Play(true);
        }
        if (burst != null)
        {
            ParticleSystem.MainModule main = burst.main;
            float drag = burst.limitVelocityOverLifetime.drag.constant;
            // With drag d a speck launched at v travels about v / d, so this keeps most of them
            // inside the cloud, where the ring says the damage is.
            float reach = radius * Mathf.Max(drag, 0.01f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(reach * 0.2f, reach * 0.8f);
            burst.Clear(true);
            // Played with no emission of its own, so the emitted specks simulate.
            burst.Play(true);
            burst.Emit(Mathf.Max(1, Mathf.RoundToInt(burstPerUnit * radius)));
        }
    }

    void DrawRing(float alpha)
    {
        if (ring == null) return;
        // Twinkles a little so the outline reads as glitter rather than a UI circle.
        Color c = tint;
        c.a *= Mathf.Clamp01(alpha) * (0.8f + 0.2f * Mathf.Sin(elapsed * 12f));
        ring.startColor = c;
        ring.endColor = c;
        if (Mathf.Approximately(ringRadius, radius)) return;
        ringRadius = radius;

        for (int i = 0; i < ringPoints.Length; i++)
        {
            float a = i * Mathf.PI * 2f / ringPoints.Length;
            ringPoints[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
        }
        ring.positionCount = ringPoints.Length;
        ring.SetPositions(ringPoints);
    }

    static bool IsAlive(ParticleSystem ps) => ps != null && ps.IsAlive(true);

    void Finish()
    {
        if (!playing) return;
        playing = false;
        if (sparkles != null) sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (burst != null) burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        drop = default;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
