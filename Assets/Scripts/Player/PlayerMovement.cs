using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour, IMovementState, IFacing
{
    static readonly int SpeedParam = Animator.StringToHash("Speed");

    [SerializeField] InputActionReference moveAction;
    [SerializeField] float speedPxPerSecond = 100f;
    [SerializeField] float pixelsPerUnit = 32f;
    [SerializeField] float speedMultiplier = 1f; // Passive items to change speed

    public float SpeedMultiplier
    {
        get => speedMultiplier;
        set => speedMultiplier = Mathf.Max(0f, value);
    }

    public Vector2 MoveDir { get; private set; }
    public Vector2 LastMovedVector { get; private set; } = Vector2.right;
    // Unsnapped last move direction, diagonals included. Aims the Broom.
    public Vector2 Facing { get; private set; } = Vector2.right;
    public bool IsMoving => MoveDir != Vector2.zero;

    Rigidbody2D rb;
    Animator animator;
    SpriteRenderer spriteRenderer;
    InputAction move;
    PlayerInventory inventory;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        inventory = GetComponent<PlayerInventory>();
        ResolveMove();
    }

    void ResolveMove()
    {
        // Fall back to the project-wide actions asset if no reference is assigned.
        if (moveAction != null)
            move = moveAction.action;
        else if (InputSystem.actions != null)
            move = InputSystem.actions.FindAction("Player/Move");
        if (move == null)
            Debug.LogError("PlayerMovement: Player/Move action not found.", this);
    }

    void OnEnable()
    {
        move?.Enable();
        if (inventory != null) inventory.ModifiersChanged += ApplyPassives;
    }

    void OnDisable()
    {
        if (inventory != null) inventory.ModifiersChanged -= ApplyPassives;
    }

    void ApplyPassives() => SpeedMultiplier = inventory.PlayerModifiers.moveSpeedMult;

    void Update()
    {
        // In the first play session after opening the editor the Input System can replace the
        // project-wide actions after Awake. The old action then has no map and never fires.
        if (move != null && move.actionMap == null)
        {
            ResolveMove();
            move?.Enable();
        }

        Vector2 input = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
        MoveDir = Vector2.ClampMagnitude(input, 1f);

        if (IsMoving)
        {
            Facing = MoveDir.normalized;
            LastMovedVector = Mathf.Abs(MoveDir.x) >= Mathf.Abs(MoveDir.y)
                ? new Vector2(Mathf.Sign(MoveDir.x), 0f)
                : new Vector2(0f, Mathf.Sign(MoveDir.y));

            if (spriteRenderer != null && MoveDir.x != 0f)
                spriteRenderer.flipX = MoveDir.x > 0f;
        }

        if (animator != null)
            animator.SetFloat(SpeedParam, MoveDir.magnitude);
    }

    // Velocity is in units per second and the physics step integrates it, so no Time.deltaTime needed
    // Player cannot move when paused
    void FixedUpdate()
    {
        rb.linearVelocity = MoveDir * (speedPxPerSecond * speedMultiplier / pixelsPerUnit);
    }
}
