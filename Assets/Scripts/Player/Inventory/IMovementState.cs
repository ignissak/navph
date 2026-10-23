// Implemented by the player movement component. Lets passives that react to
// movement (Dance shoes groove) read it without naming the movement class.
public interface IMovementState
{
    bool IsMoving { get; }
}
