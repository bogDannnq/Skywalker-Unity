using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PHASE 1 — Custom Third-Person Controller (CharacterController based).
///
/// Reads input from the project-wide Input Actions asset (InputSystem.actions),
/// which already contains Move / Jump / Sprint in the "Player" action map.
///
/// Responsibilities:
///   * Camera-relative movement (you move where the camera is looking).
///   * Smooth rotation of the character toward the movement direction.
///   * Gravity + jumping driven through Unity's CharacterController.
///   * Optional sprint.
///
/// Requires a <see cref="CharacterController"/> on the same GameObject.
/// Assign a camera transform in the Inspector (the orbit camera from
/// ThirdPersonCamera, or simply the Main Camera) so movement is relative to it.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Walk speed in metres/second.")]
    [SerializeField] private float moveSpeed = 4f;
    [Tooltip("Speed while the Sprint action is held.")]
    [SerializeField] private float sprintSpeed = 7f;
    [Tooltip("How quickly the character rotates to face the movement direction (smaller = snappier).")]
    [SerializeField] private float rotationSmoothTime = 0.08f;

    [Header("Jump & Gravity")]
    [Tooltip("Peak height of a jump in metres.")]
    [SerializeField] private float jumpHeight = 1.4f;
    [Tooltip("Gravity applied to the character. Negative pulls down.")]
    [SerializeField] private float gravity = -20f;
    [Tooltip("Small downward force kept while grounded so isGrounded stays reliable.")]
    [SerializeField] private float groundedStickForce = -2f;

    [Header("References")]
    [Tooltip("Camera used as the reference frame for movement. Defaults to Camera.main if left empty.")]
    [SerializeField] private Transform cameraTransform;

    // --- Cached components ---
    private CharacterController _controller;

    // --- Cached input actions (looked up once, never per-frame) ---
    private InputAction _moveAction;
    private InputAction _jumpAction;
    private InputAction _sprintAction;

    // --- Runtime state ---
    private Vector3 _verticalVelocity;   // y-only velocity for gravity & jump
    private float _rotationVelocity;     // used by SmoothDampAngle
    private bool _movementFrozen;        // when true, input is ignored (e.g. dialogue/pause)

    /// <summary>True while movement input is being ignored.</summary>
    public bool MovementFrozen => _movementFrozen;

    /// <summary>
    /// Enables/disables player movement input. Used by the dialogue system and
    /// pause menu to lock the player in place without disabling the component.
    /// </summary>
    public void SetMovementFrozen(bool frozen)
    {
        _movementFrozen = frozen;
    }

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    /// <summary>
    /// Clears accumulated gravity/jump velocity. Called by the respawn system after
    /// teleporting so the player doesn't keep any downward momentum from the fall/death.
    /// </summary>
    public void ResetMotion()
    {
        _verticalVelocity = Vector3.zero;
        _rotationVelocity = 0f;
    }

    /// <summary>
    /// Safely teleports the player to a position/rotation. Disables the
    /// <see cref="CharacterController"/> around the move (otherwise it overrides direct
    /// transform writes) and clears momentum so the player lands cleanly at the spawn.
    /// </summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = _controller.enabled;
        _controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        _controller.enabled = wasEnabled;
        ResetMotion();
    }

    private void Start()
    {
        // Cache action references from the project-wide actions asset.
        // These names match the default Unity 6 "Player" action map.
        var actions = InputSystem.actions;
        _moveAction   = actions.FindAction("Move");
        _jumpAction   = actions.FindAction("Jump");
        _sprintAction = actions.FindAction("Sprint");
    }

    private void Update()
    {
        if (_movementFrozen)
        {
            // Still apply gravity so the player rests on the ground, but ignore input.
            ApplyGravityWhileFrozen();
            return;
        }

        ApplyGravityAndJump();
        Move();
    }

    /// <summary>Keeps the player grounded while frozen, without reading input.</summary>
    private void ApplyGravityWhileFrozen()
    {
        if (_controller.isGrounded)
        {
            if (_verticalVelocity.y < 0f)
                _verticalVelocity.y = groundedStickForce;
        }
        else
        {
            _verticalVelocity.y += gravity * Time.deltaTime;
        }
        _controller.Move(_verticalVelocity * Time.deltaTime);
    }

    /// <summary>
    /// Handles horizontal movement and rotation, relative to the camera's yaw.
    /// </summary>
    private void Move()
    {
        Vector2 input = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;

        // Build a flattened camera basis (ignore pitch so we don't move into the ground/sky).
        Vector3 camForward = Vector3.forward;
        Vector3 camRight = Vector3.right;
        if (cameraTransform != null)
        {
            camForward = cameraTransform.forward;
            camRight = cameraTransform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();
        }

        // Desired horizontal direction in world space.
        Vector3 moveDir = camForward * input.y + camRight * input.x;

        if (moveDir.sqrMagnitude > 0.0001f)
        {
            // Rotate the character smoothly toward the movement direction.
            float targetAngle = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
            float smoothedAngle = Mathf.SmoothDampAngle(
                transform.eulerAngles.y, targetAngle, ref _rotationVelocity, rotationSmoothTime);
            transform.rotation = Quaternion.Euler(0f, smoothedAngle, 0f);
        }

        // Choose speed based on sprint state.
        bool sprinting = _sprintAction != null && _sprintAction.IsPressed();
        float speed = sprinting ? sprintSpeed : moveSpeed;

        // Combine horizontal movement with vertical (gravity/jump) velocity.
        Vector3 horizontal = moveDir.normalized * speed;
        Vector3 velocity = horizontal + _verticalVelocity;
        _controller.Move(velocity * Time.deltaTime);
    }

    /// <summary>
    /// Applies gravity each frame and handles jump input.
    /// </summary>
    private void ApplyGravityAndJump()
    {
        if (_controller.isGrounded)
        {
            // Keep a small downward force so the controller stays "stuck" to the ground.
            if (_verticalVelocity.y < 0f)
                _verticalVelocity.y = groundedStickForce;

            // Jump: v = sqrt(2 * g * h)  (g is positive magnitude here).
            if (_jumpAction != null && _jumpAction.WasPressedThisFrame())
                _verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        else
        {
            // Accumulate gravity while airborne.
            _verticalVelocity.y += gravity * Time.deltaTime;
        }
    }
}
