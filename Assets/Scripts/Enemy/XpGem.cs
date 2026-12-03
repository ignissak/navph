using UnityEngine;

// XP pickup dropped by a dead enemy. EnemyManager moves it (magnet) and collects it.
// A strong gem is the same pickup worth more, shown with its own (red) sprite.
[RequireComponent(typeof(SpriteRenderer))]
public class XpGem : MonoBehaviour
{
  [Tooltip("Sprite of a strong gem. The prefab's own sprite is the normal one.")]
  [SerializeField] Sprite strongSprite;

  SpriteRenderer body;
  Sprite normalSprite;

  public float Value { get; private set; }

  void Awake()
  {
    body = GetComponent<SpriteRenderer>();
    normalSprite = body.sprite;
  }

  public void Setup(Vector2 position, float value, bool strong = false)
  {
    Value = value;
    body.sprite = strong && strongSprite != null ? strongSprite : normalSprite;
    transform.position = new Vector3(position.x, position.y, transform.position.z);
  }
}
