using UnityEngine;
using UnityEngine.Pool;

// What a Sound System activation leaves behind. Taken at the drop, so a level-up while the
// speaker stands does not change it.
public readonly struct SpeakerDrop
{
    public readonly IObjectPool<BoomBoxPulse> Pulses;
    public readonly DamageInfo Hit;
    public readonly float Radius;
    public readonly float PulseDuration;
    public readonly float Lifetime;
    public readonly float TickInterval;
    public readonly LayerMask EnemyMask;

    public SpeakerDrop(IObjectPool<BoomBoxPulse> pulses, in DamageInfo hit, float radius, float pulseDuration,
        float lifetime, float tickInterval, LayerMask enemyMask)
    {
        Pulses = pulses;
        Hit = hit;
        Radius = radius;
        PulseDuration = pulseDuration;
        Lifetime = lifetime;
        TickInterval = tickInterval;
        EnemyMask = enemyMask;
    }

    // No pulses, no size, no lifetime or no tick: the activation leaves no speaker.
    public bool IsValid => Pulses != null && Radius > 0f && Lifetime > 0f && TickInterval > 0f;
}

// A Sound System speaker (GDD §6). Stays where it was dropped and every `tickInterval` plays a
// Boom Box pulse around itself until its `lifetime` is over, then fades out and returns to the
// pool. The first pulse comes one interval after the drop: the player's own ring has just
// covered the spot. Placeholder look until there is art: the sprite thumps on every pulse.
[RequireComponent(typeof(SpriteRenderer))]
public class BoomBoxSpeaker : MonoBehaviour
{
    [Tooltip("Seconds the speaker takes to fade out once its lifetime is over. It pulses no more meanwhile.")]
    [SerializeField] float fadeTime = 0.3f;
    [Tooltip("Scale added on a pulse (0.2 = +20 %), easing back before the next one.")]
    [SerializeField] float thump = 0.2f;
    [Tooltip("Seconds the thump takes to ease back.")]
    [SerializeField] float thumpTime = 0.2f;
    [Tooltip("Tint of a speaker dropped by a combo. Its every pulse crits.")]
    [SerializeField] Color comboColor = new Color(1f, 0.85f, 0.4f, 1f);

    IObjectPool<BoomBoxSpeaker> pool;
    SpriteRenderer sprite;
    Color baseColor;
    Vector3 baseScale;

    SpeakerDrop drop;
    Color tint;

    bool playing;
    bool ending;
    float elapsed;
    float nextPulseAt;
    float sincePulse;
    float fadeElapsed;

    // Still pulsing: not yet fading out or back in the pool.
    public bool IsActive => playing && !ending;

    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        baseColor = sprite.color;
        baseScale = transform.localScale;
    }

    public void Play(IObjectPool<BoomBoxSpeaker> pool, Vector2 position, in SpeakerDrop drop)
    {
        this.pool = pool;
        this.drop = drop;
        tint = drop.Hit.IsCombo ? comboColor : baseColor;

        transform.position = new Vector3(position.x, position.y, transform.position.z);
        elapsed = 0f;
        fadeElapsed = 0f;
        nextPulseAt = drop.TickInterval;
        sincePulse = thumpTime;
        ending = false;
        playing = true;
        Draw(1f);
    }

    // Cut short, e.g. a newer speaker took its place: fades out without another pulse.
    public void Stop()
    {
        if (IsActive) ending = true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        sincePulse += dt;

        if (!ending)
        {
            // One pulse per frame at most: a lag spike delays pulses rather than stacking them.
            if (elapsed >= nextPulseAt && nextPulseAt <= drop.Lifetime)
            {
                nextPulseAt += drop.TickInterval;
                Pulse();
            }
            Draw(1f);
            if (elapsed < drop.Lifetime) return;
            ending = true;
        }

        fadeElapsed += dt;
        float alpha = fadeTime > 0f ? 1f - fadeElapsed / fadeTime : 0f;
        Draw(alpha);
        if (alpha <= 0f) Finish();
    }

    void Pulse()
    {
        sincePulse = 0f;
        drop.Pulses.Get().Play(drop.Pulses, (Vector2)transform.position, drop.Hit,
            drop.Radius, drop.PulseDuration, drop.EnemyMask);
    }

    void Draw(float alpha)
    {
        float t = thumpTime > 0f ? Mathf.Clamp01(sincePulse / thumpTime) : 1f;
        float inv = 1f - t;
        transform.localScale = baseScale * (1f + thump * inv * inv);

        Color c = tint;
        c.a *= Mathf.Clamp01(alpha);
        sprite.color = c;
    }

    void Finish()
    {
        if (!playing) return;
        playing = false;
        ending = false;
        drop = default;
        transform.localScale = baseScale;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
