using UnityEngine;
using UnityEngine.Rendering.Universal;

// Keeps the camera centered on the player. LateUpdate runs after the player has moved,
// so the camera never lags a frame behind (that would show as jitter).
public class CameraFollow : MonoBehaviour
{
    const float SearchInterval = 0.5f;

    [SerializeField] Transform target;

    float nextSearchTime;
    PixelPerfectCamera pixelPerfect;

    public Transform Target
    {
        get => target;
        set => target = value;
    }

    void Awake() => pixelPerfect = GetComponent<PixelPerfectCamera>();

    void LateUpdate()
    {
        if (target == null && !TryFindTarget()) return;

        Vector3 p = target.position;
        transform.position = new Vector3(Snap(p.x), Snap(p.y), transform.position.z);
    }

    // The view is rendered at the reference resolution and then enlarged, so a camera between two pixels makes edges
    // of sprites and tiles flicker by a pixel while moving. Snapping to whole art pixels keeps every frame crisp.
    float Snap(float value)
    {
        float ppu = pixelPerfect != null && pixelPerfect.assetsPPU > 0 ? pixelPerfect.assetsPPU : 32f;
        return Mathf.Round(value * ppu) / ppu;
    }

    // The player may be spawned after the camera, so look for it a couple of times a second.
    bool TryFindTarget()
    {
        if (Time.unscaledTime < nextSearchTime) return false;
        nextSearchTime = Time.unscaledTime + SearchInterval;
        target = PlayerLocator.Find();
        return target != null;
    }
}
