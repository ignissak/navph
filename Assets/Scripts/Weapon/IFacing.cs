using UnityEngine;

// Implemented by the player movement component. Lets directional weapons (Broom)
// aim where the player faces without naming the movement class.
public interface IFacing
{
    // Unit vector; the last move direction while standing still.
    Vector2 Facing { get; }
}
