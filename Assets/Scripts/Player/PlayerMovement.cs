using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour, IMovementState, IFacing, IKnockbackable
{
    static readonly int SpeedParam = Animator.StringToHash("Speed");
    // Same push scale as Enemy, so a force means the same distance for both.
    const float KnockbackSpeedPerForce = 10f; // units/s of initial push per unit of force
    const float KnockbackDecay = 8f;          // per second

    [SerializeField] InputActionReference moveAction;
    [SerializeField] float speedPxPerSecond = 100f;
    [SerializeField] float pixelsPerUnit = 32f;
    [SerializeField] float speedMultiplier = 1f; // Passive items to change speed
    [Tooltip("Sprite tint while a slow effect is active.")]
    [SerializeField] Color slowTint = new Color(0.65f, 0.8f, 1f);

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
    public bool IsSlowed => slowTimer > 0f;

    Rigidbody2D rb;
    Animator animator;
    SpriteRenderer spriteRenderer;
    InputAction move;
    PlayerInventory inventory;
    Color baseColor = Color.white;

    // Slow status effect (spider web, GDD §3.7). Kept apart from the passive multiplier,
    // which PlayerInventory overwrites whenever the modifiers change.
    float slowMultiplier = 1f;
    float slowTimer;
    Vector2 knockback; // units/s on top of the walk, fades out

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) baseColor = spriteRenderer.color;
        inventory = GetComponent<PlayerInventory>();
        ResolveMove();
    }

    // Slows do not stack: the strongest one wins, an equal one extends to the longer
    // duration and a weaker one is ignored while a stronger one is running.
    public void ApplySlow(float multiplier, float duration)
    {
        multiplier = Mathf.Clamp01(multiplier);
        if (duration <= 0f || multiplier >= 1f) return;

        if (IsSlowed && Mathf.Approximately(multiplier, slowMultiplier))
            slowTimer = Mathf.Max(slowTimer, duration);
        else if (!IsSlowed || multiplier < slowMultiplier)
        {
            slowMultiplier = multiplier;
            slowTimer = duration;
        }
        else
            return;

        if (spriteRenderer != null) spriteRenderer.color = slowTint;
    }

    // Hits such as the DJ's beat shove the player; walls still stop the push.
    public void ApplyKnockback(Vector2 direction, float force) =>
        knockback += direction * (force * KnockbackSpeedPerForce);

    void TickSlow(float dt)
    {
        if (!IsSlowed) return;
        slowTimer -= dt;
        if (slowTimer > 0f) return;
        slowTimer = 0f;
        slowMultiplier = 1f;
        if (spriteRenderer != null) spriteRenderer.color = baseColor;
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

        TickSlow(Time.deltaTime); // deltaTime is 0 while paused, so the slow waits too

        Vector2 input = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
        // A pad that dropped out without being removed keeps its last stick value and would win
        // whenever no key is held. Only the device used last steers (MenuInput.UsingGamepad).
        if (!MenuInput.UsingGamepad && move?.activeControl?.device is Gamepad) input = Vector2.zero;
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
        rb.linearVelocity = MoveDir * (speedPxPerSecond * speedMultiplier * slowMultiplier / pixelsPerUnit) + knockback;
        knockback *= Mathf.Exp(-KnockbackDecay * Time.fixedDeltaTime);
        if (knockback.sqrMagnitude < 0.0001f) knockback = Vector2.zero;
    }
}
