using UnityEngine;

// Balance of the blood drop pickup (#43): how much it heals, how often and where it appears.
[CreateAssetMenu(fileName = "BloodDropConfig", menuName = "Vampire Disco/Blood drop config")]
public class BloodDropConfigSO : ScriptableObject
{
  [Header("Healing")]
  [Tooltip("Share of max HP one drop heals. 0.15 = 15 %.")]
  [Range(0f, 1f)] public float healShare = 0.15f;
  [Tooltip("Units from the player at which a drop is picked up.")]
  public float pickupRadius = 0.5f;
  [Tooltip("Speed a drop flies to the player once inside the player's magnet radius, like an XP gem.")]
  public float magnetSpeed = 9f;

  [Header("Spawning")]
  [Tooltip("Seconds between drops.")]
  public float spawnInterval = 30f;
  [Tooltip("Drops on the map at once. No new drop while this many are out.")]
  public int maxActive = 3;
  [Tooltip("Chance a drop lands inside the view. The rest land just past its edge.")]
  [Range(0f, 1f)] public float onScreenChance = 0.25f;
  [Tooltip("A drop inside the view lands at least this many units from the player.")]
  public float minPlayerDistance = 3f;
  [Tooltip("A drop outside the view lands this many units past the edge, at least.")]
  public float offScreenMin = 0.5f;
  [Tooltip("A drop outside the view lands this many units past the edge, at most.")]
  public float offScreenMax = 3f;
  [Tooltip("A drop left this far behind is recycled.")]
  public float despawnDistance = 30f;

  [Header("Placement")]
  [Tooltip("Spots that overlap a collider on these layers are rejected.")]
  public LayerMask obstacleMask = 1;
  public float obstacleRadius = 0.3f;
  public int placementTries = 8;

  void OnValidate()
  {
    pickupRadius = Mathf.Max(0.05f, pickupRadius);
    magnetSpeed = Mathf.Max(0f, magnetSpeed);
    spawnInterval = Mathf.Max(0.1f, spawnInterval);
    maxActive = Mathf.Max(1, maxActive);
    minPlayerDistance = Mathf.Max(0f, minPlayerDistance);
    offScreenMin = Mathf.Max(0f, offScreenMin);
    offScreenMax = Mathf.Max(offScreenMin, offScreenMax);
    despawnDistance = Mathf.Max(1f, despawnDistance);
    obstacleRadius = Mathf.Max(0f, obstacleRadius);
    placementTries = Mathf.Max(1, placementTries);
  }
}
