using UnityEngine;
using UnityEngine.Pool;

// One stake stab: a wooden stake that shoots out from the player to full reach and pulls
// back over `duration`, following the player. Visual only; StakeWeapon deals the damage.
// A combo stab is wider and takes the combo color. Placeholder until the stake has a sprite.
[RequireComponent(typeof(LineRenderer))]
public class StakeStab : MonoBehaviour
{
    [Tooltip("Gap between the player's centre and the stake's back end, units.")]
    [SerializeField] float startOffset = 0.2f;
    [Tooltip("Part of `duration` the stake takes to reach full length.")]
    [Range(0.05f, 1f)] [SerializeField] float outPart = 0.35f;
    [SerializeField] Color color = new Color(0.78f, 0.55f, 0.32f, 1f);
    [SerializeField] Color comboColor = new Color(1f, 0.85f, 0.3f, 1f);
    [Tooltip("Line width multiplier for a combo stab.")]
    [SerializeField] float comboWidth = 1.6f;

    readonly Vector3[] positions = new Vector3[2];

    IObjectPool<StakeStab> pool;
    LineRenderer line;
    Transform owner;
    Vector2 originOffset;
    Vector2 dir;
    float reach;
    float duration;
    float baseWidth;
    float elapsed;
    bool playing;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        baseWidth = line.widthMultiplier;
    }

    // `originOffset` is where the stab leaves the owner, relative to its position.
    public void Play(IObjectPool<StakeStab> pool, Transform owner, Vector2 originOffset, Vector2 dir, float reach,
        float duration, bool combo)
    {
        this.pool = pool;
        this.owner = owner;
        this.originOffset = originOffset;
        this.dir = dir;
        this.reach = reach;
        this.duration = Mathf.Max(0.01f, duration);
        Color c = combo ? comboColor : color;
        line.startColor = c;
        line.endColor = c;
        line.widthMultiplier = combo ? baseWidth * comboWidth : baseWidth;
        elapsed = 0f;
        playing = true;
        Draw(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!playing || dt <= 0f) return; // paused

        elapsed += dt;
        if (elapsed >= duration || owner == null) Finish();
        else Draw(elapsed / duration);
    }

    // Out fast, back slower.
    void Draw(float t)
    {
        float extend = t < outPart ? t / outPart : 1f - (t - outPart) / (1f - outPart);
        Vector2 origin = (Vector2)owner.position + originOffset;
        Vector2 back = origin + dir * startOffset;
        Vector2 tip = origin + dir * Mathf.Max(startOffset, reach * extend);
        positions[0] = new Vector3(back.x, back.y, 0f);
        positions[1] = new Vector3(tip.x, tip.y, 0f);
        line.SetPositions(positions);
    }

    void Finish()
    {
        playing = false;
        owner = null;
        if (pool != null) pool.Release(this);
        else Destroy(gameObject);
    }
}
