using UnityEngine;

// Flashes the player white for a moment on every hit (GDD §4.1). Needs the SpriteFlash material
// on the sprite. Counts in game time, like the enemies' flash, so a pause holds it.
[RequireComponent(typeof(PlayerStats), typeof(SpriteRenderer))]
public class PlayerHitFlash : MonoBehaviour
{
    [Tooltip("Seconds the player stays white after a hit.")]
    [SerializeField] float flashTime = 0.1f;

    PlayerStats stats;
    SpriteFlash flash;
    float flashLeft;

    void Awake()
    {
        stats = GetComponent<PlayerStats>();
        flash = new SpriteFlash(GetComponent<SpriteRenderer>());
    }

    void OnEnable() => stats.Damaged += OnDamaged;

    void OnDisable()
    {
        stats.Damaged -= OnDamaged;
        flashLeft = 0f;
        flash.Set(false);
    }

    void OnDamaged(DamageInfo info)
    {
        flashLeft = flashTime;
        flash.Set(true);
    }

    void Update()
    {
        if (flashLeft <= 0f) return;
        flashLeft -= Time.deltaTime;
        if (flashLeft <= 0f) flash.Set(false);
    }
}
