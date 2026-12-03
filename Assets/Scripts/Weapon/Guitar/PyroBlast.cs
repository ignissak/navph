using UnityEngine;
using UnityEngine.Pool;

// One Pyro Show explosion: plays its frames once, scaled to the blast radius, and fades out.
// Visual only; PyroShowWeapon deals the damage.
[RequireComponent(typeof(SpriteRenderer))]
public class PyroBlast : MonoBehaviour
{
    [SerializeField] Sprite[] frames;
    [Tooltip("Seconds the blast stays visible.")]
    [SerializeField] float lifetime = 0.3f;
    [Tooltip("Share of the lifetime (0-1) after which the blast fades out.")]
    [Range(0f, 1f)] [SerializeField] float fadeFrom = 0.5f;
    [SerializeField] Color comboColor = new Color(1f, 0.95f, 0.55f, 1f);

    IObjectPool<PyroBlast> pool;
    SpriteRenderer sprite;
    Color baseColor;
    Color tint;
    float spriteRadius = 1f;
    float elapsed;
    bool playing;

    void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        baseColor = sprite.color;
        Sprite first = frames != null && frames.Length > 0 ? frames[0] : sprite.sprite;
        // From the rect, not bounds: a tight sprite mesh trims the small first frame.
        if (first != null && first.rect.width > 0f) spriteRadius = first.rect.width * 0.5f / first.pixelsPerUnit;
    }

    public void Play(IObjectPool<PyroBlast> pool, Vector2 at, float radius, bool combo)
    {
        this.pool = pool;
        transform.position = new Vector3(at.x, at.y, transform.position.z);
        float scale = radius / spriteRadius;
        transform.localScale = new Vector3(scale, scale, 1f);
        tint = combo ? comboColor : baseColor;
        elapsed = 0f;
        playing = true;
        Draw(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        float t = elapsed / Mathf.Max(lifetime, 0.01f);
        if (t >= 1f) Finish();
        else Draw(t);
    }

    void Draw(float t)
    {
        if (frames != null && frames.Length > 0)
            sprite.sprite = frames[Mathf.Min((int)(t * frames.Length), frames.Length - 1)];
        Color c = tint;
        if (t > fadeFrom && fadeFrom < 1f) c.a *= 1f - (t - fadeFrom) / (1f - fadeFrom);
        sprite.color = c;
    }

    void Finish()
    {
        playing = false;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}