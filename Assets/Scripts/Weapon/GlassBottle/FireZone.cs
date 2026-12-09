using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One Molotov fire (GDD §6). Burns where a bottle broke or where a fire spread to, and for `duration`
// seconds damages every enemy inside `radius` once per `tickInterval`. The first tick lands one interval
// after it catches, like the glass. Once, `spreadDelay` seconds after it catches, it hands itself to
// `spread` (MolotovWeapon decides where the fire goes). Loops its frames scaled to the radius and fades
// in and out. Temporary art until #112.
[RequireComponent(typeof(SpriteRenderer))]
public class FireZone : MonoBehaviour
{
    [SerializeField] Sprite[] frames;
    [SerializeField] float framesPerSecond = 10f;
    [Tooltip("Seconds between damage ticks.")]
    [SerializeField] float tickInterval = 0.5f;
    [Tooltip("Seconds the fire takes to appear.")]
    [SerializeField] float fadeInTime = 0.15f;
    [Tooltip("Seconds the fire takes to die out once it is done. It deals no damage meanwhile.")]
    [SerializeField] float fadeTime = 0.3f;
    [SerializeField] Color comboColor = new Color(1f, 0.95f, 0.6f, 1f);

    readonly List<Target> overlaps = new List<Target>();

    IObjectPool<FireZone> pool;
    SpriteRenderer sprite;
    Color baseColor;
    Color tint;
    float spriteRadius = 0.5f;

    Action<FireZone> spread;
    LayerMask enemyMask;
    float spreadDelay;

    bool playing;
    float elapsed;
    float nextTickAt;
    int ticksLeft;
    float fadeElapsed;
    float frameOffset;

    public Vector2 Position => transform.position;
    public float Radius { get; private set; }
    public DamageInfo Tick { get; private set; }
    public float Duration { get; private set; }
    public int SpreadsLeft { get; private set; }

    float TickInterval => Mathf.Max(tickInterval, 0.01f);

    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        baseColor = sprite.color;
        Sprite first = frames != null && frames.Length > 0 ? frames[0] : sprite.sprite;
        // From the rect, not bounds: a tight sprite mesh trims transparent edges.
        if (first != null && first.rect.width > 0f) spriteRadius = first.rect.width * 0.5f / first.pixelsPerUnit;
    }

    // `spread` is called once, `spreadDelay` seconds after the fire catches, while `spreadsLeft` > 0.
    public void Play(IObjectPool<FireZone> pool, Vector2 position, in DamageInfo tick, float radius,
        float duration, int spreadsLeft, float spreadDelay, Action<FireZone> spread, LayerMask enemyMask)
    {
        this.pool = pool;
        Tick = tick;
        Radius = Mathf.Max(radius, 0f);
        Duration = Mathf.Max(duration, 0f);
        SpreadsLeft = Mathf.Max(spreadsLeft, 0);
        this.spreadDelay = spreadDelay;
        this.spread = SpreadsLeft > 0 ? spread : null;
        this.enemyMask = enemyMask;
        tint = tick.IsCombo ? comboColor : baseColor;

        transform.position = new Vector3(position.x, position.y, transform.position.z);
        float scale = Radius / spriteRadius;
        transform.localScale = new Vector3(scale, scale, 1f);
        elapsed = 0f;
        fadeElapsed = 0f;
        nextTickAt = TickInterval;
        ticksLeft = Duration > 0f ? Mathf.Max(1, Mathf.FloorToInt(Duration / TickInterval + 0.001f)) : 0;
        // Neighbouring fires do not flicker in step.
        frameOffset = UnityEngine.Random.value * 10f;
        playing = true;
        Draw(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;

        // One tick per frame at most, as the glass.
        if (ticksLeft > 0 && elapsed >= nextTickAt)
        {
            ticksLeft--;
            nextTickAt += TickInterval;
            DamageTick();
        }

        if (spread != null && elapsed >= spreadDelay)
        {
            Action<FireZone> spreadNow = spread;
            spread = null;
            spreadNow(this);
        }

        if (ticksLeft > 0 || elapsed < Duration)
        {
            Draw(fadeInTime > 0f ? Mathf.Clamp01(elapsed / fadeInTime) : 1f);
            return;
        }

        fadeElapsed += dt;
        float alpha = fadeTime > 0f ? 1f - fadeElapsed / fadeTime : 0f;
        Draw(alpha);
        if (alpha <= 0f) Finish();
    }

    void DamageTick()
    {
        Vector2 center = transform.position;
        // Not limited to the screen: the fire burns whatever stands in it.
        TargetingService.Query(center, Radius, enemyMask, overlaps, onScreenOnly: false);
        for (int i = 0; i < overlaps.Count; i++) DamageResolver.Apply(overlaps[i].collider, Tick, center);
    }

    void Draw(float alpha)
    {
        if (frames != null && frames.Length > 0)
        {
            int frame = (int)((elapsed + frameOffset) * framesPerSecond) % frames.Length;
            sprite.sprite = frames[frame];
        }
        Color c = tint;
        c.a *= Mathf.Clamp01(alpha);
        sprite.color = c;
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        spread = null;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
