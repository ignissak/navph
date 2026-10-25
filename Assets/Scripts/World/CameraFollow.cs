using UnityEngine;

// Keeps the camera centered on the player. LateUpdate runs after the player has moved,
// so the camera never lags a frame behind (that would show as jitter).
public class CameraFollow : MonoBehaviour
{
    const float SearchInterval = 0.5f;

    [SerializeField] Transform target;

    float nextSearchTime;

    public Transform Target
    {
        get => target;
        set => target = value;
    }

    void LateUpdate()
    {
        if (target == null && !TryFindTarget()) return;

        Vector3 p = target.position;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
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
