using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PHASE 1 — Simple Third-Person Orbit Camera.
///
/// Orbits around a target (the player) using the "Look" action from the
/// project-wide Input Actions asset (mouse delta / right stick).
///
/// Put this on your Main Camera (or a dedicated camera) and assign the
/// player as the Target. It runs in LateUpdate so it always follows the
/// player's final position for the frame.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("The transform to orbit around (usually the player).")]
    [SerializeField] private Transform target;
    [Tooltip("If the target is missing, the camera re-acquires the object with this tag (e.g. the player that spawns when hosting).")]
    [SerializeField] private string targetTag = "Player";
    [Tooltip("Vertical offset from the target's pivot so the camera looks at the chest/head, not the feet.")]
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.5f, 0f);

    [Header("Orbit")]
    [Tooltip("Distance from the target in metres (tighter = more dynamic view).")]
    [SerializeField] private float distance = 3.5f;
    [Tooltip("Look sensitivity multiplier.")]
    [SerializeField] private float sensitivity = 0.15f;
    [Tooltip("Minimum and maximum vertical angle (pitch) in degrees.")]
    [SerializeField] private float minPitch = -20f;
    [SerializeField] private float maxPitch = 70f;

    [Header("Smoothing")]
    [Tooltip("How smoothly the camera follows the target position.")]
    [SerializeField] private float followSmoothTime = 0.05f;

    [Header("Wall Collision / Occlusion")]
    [Tooltip("Layers that can block the camera (walls, geometry). The player is ignored automatically.")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [Tooltip("Radius of the sphere cast used to detect walls — keeps the near plane from poking through.")]
    [SerializeField] private float collisionRadius = 0.25f;
    [Tooltip("Gap kept between the camera and a wall it pulls up against.")]
    [SerializeField] private float collisionBuffer = 0.2f;
    [Tooltip("Closest the camera may come to the focus point when fully pinned against a wall.")]
    [SerializeField] private float minDistance = 0.6f;
    [Tooltip("How quickly the camera eases back out to full distance after a wall clears.")]
    [SerializeField] private float returnSpeed = 6f;

    private InputAction _lookAction;
    private float _yaw;
    private float _pitch = 20f;
    private Vector3 _currentVelocity;
    private float _currentDistance;

    private void Start()
    {
        _lookAction = InputSystem.actions.FindAction("Look");

        // Make sure we have a valid target (e.g. the player object that only appears
        // after hosting). Falls back to the tagged player so the camera never ends up
        // staring at a companion or nothing.
        AcquireTargetIfNeeded();

        // Initialise yaw to the current orientation so the camera doesn't snap on start.
        Vector3 angles = transform.eulerAngles;
        _yaw = angles.y;
        _pitch = angles.x;
        _currentDistance = distance;

        // Lock & hide the cursor for a typical third-person feel.
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>
    /// Ensures <see cref="target"/> points at a live player. If the serialized target
    /// was lost (destroyed/replaced) or never assigned, it looks one up by
    /// <see cref="targetTag"/>. This makes the camera follow the controllable player
    /// even when that player only spawns after clicking Host.
    /// </summary>
    private void AcquireTargetIfNeeded()
    {
        if (target != null)
            return;
        if (string.IsNullOrEmpty(targetTag))
            return;

        var playerGo = GameObject.FindGameObjectWithTag(targetTag);
        if (playerGo != null)
            target = playerGo.transform;
    }

    private void LateUpdate()
    {
        // Re-acquire if the target is missing so we never stare at the wrong character.
        if (target == null)
            AcquireTargetIfNeeded();

        if (target == null)
            return;

        // --- Read look input and update orbit angles ---
        Vector2 look = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
        _yaw += look.x * sensitivity;
        _pitch -= look.y * sensitivity;
        _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);

        // --- Compute desired camera position ---
        Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 focusPoint = target.position + targetOffset;
        Vector3 backDir = -(rotation * Vector3.forward); // from focus point out toward the camera

        // --- Wall occlusion: if geometry sits between the focus point and the camera,
        //     pull the camera forward so the view is never blocked by a wall. ---
        float wallDistance = distance;
        var hits = Physics.SphereCastAll(focusPoint, collisionRadius, backDir, distance,
            collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            // Ignore the player's own colliders (player + walls share the Default layer).
            if (hits[i].transform.IsChildOf(target) || hits[i].transform == target)
                continue;
            float d = hits[i].distance - collisionBuffer;
            if (d < wallDistance)
                wallDistance = d;
        }
        wallDistance = Mathf.Max(minDistance, wallDistance);

        // Snap inward immediately to avoid clipping through a wall; ease back out smoothly.
        if (wallDistance < _currentDistance)
            _currentDistance = wallDistance;
        else
            _currentDistance = Mathf.Lerp(_currentDistance, wallDistance,
                1f - Mathf.Exp(-returnSpeed * Time.deltaTime));

        Vector3 desiredPosition = focusPoint + backDir * _currentDistance;

        // Smoothly move and always look at the focus point.
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref _currentVelocity, followSmoothTime);
        transform.rotation = rotation;
    }
}
