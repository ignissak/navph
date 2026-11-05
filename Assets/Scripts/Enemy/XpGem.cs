using UnityEngine;

// XP pickup dropped by a dead enemy. EnemyManager moves it (magnet) and collects it.
public class XpGem : MonoBehaviour
{
  public float Value { get; private set; }

  public void Setup(Vector2 position, float value)
  {
    Value = value;
    transform.position = new Vector3(position.x, position.y, transform.position.z);
  }
}
