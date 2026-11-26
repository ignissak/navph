using UnityEngine;

// Healing pickup on the club floor. BloodDropSpawner places it, collects it and returns it to the pool.
public class BloodDrop : MonoBehaviour
{
  public void Place(Vector2 position)
  {
    transform.position = new Vector3(position.x, position.y, transform.position.z);
  }
}
