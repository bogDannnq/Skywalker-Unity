using UnityEngine;

/// <summary>
/// Star Wars theme — drives a Humanoid Animator from gameplay state so the imported
/// character meshes (Anakin, Obi-Wan, Vader) have real body motion instead of resting
/// in their bind pose.
///
/// It works for every character regardless of how it moves (CharacterController-driven
/// player, NavMeshAgent-driven enemy/companion) by measuring the world-space velocity
/// of its own transform each frame and feeding it into the controller's "Speed" float
/// (which blends Idle &lt;-&gt; Run). It also listens to <see cref="LightsaberWeapon.Swung"/>
/// and fires the "Attack" trigger so the body slash stays in sync with the existing
/// blade swing, whoosh, and trail — for the player, companion, enemy, and networked peers.
///
/// Lives on the model GameObject that holds the <see cref="Animator"/>. Root motion must
/// stay disabled so the animation never fights the CharacterController / NavMeshAgent.
/// </summary>
[RequireComponent(typeof(Animator))]
public class CharacterAnimatorDriver : MonoBehaviour
{
    [Tooltip("Animator to drive. Defaults to the one on this GameObject.")]
    [SerializeField] private Animator animator;
    [Tooltip("Saber whose swings trigger the attack animation. Auto-found in parent hierarchy.")]
    [SerializeField] private LightsaberWeapon saber;
    [Tooltip("How quickly the Speed value eases toward the measured velocity.")]
    [SerializeField] private float speedSmoothing = 12f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int AttackId = Animator.StringToHash("Attack");

    private Vector3 _lastPos;
    private float _speed;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        // Saber lives under a hand bone; search the whole character hierarchy.
        if (saber == null)
        {
            Transform root = transform.parent != null ? transform.parent : transform;
            saber = root.GetComponentInChildren<LightsaberWeapon>(true);
        }
        // Ensure root motion never fights physics/navmesh movement.
        if (animator != null) animator.applyRootMotion = false;
    }

    private void OnEnable()
    {
        _lastPos = transform.position;
        if (saber != null) saber.Swung += OnSwung;
    }

    private void OnDisable()
    {
        if (saber != null) saber.Swung -= OnSwung;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || animator == null) return;

        Vector3 delta = transform.position - _lastPos;
        delta.y = 0f; // ignore vertical (gravity/steps) so Speed reflects locomotion
        float instantaneous = delta.magnitude / dt;
        _lastPos = transform.position;

        float t = 1f - Mathf.Exp(-speedSmoothing * dt); // frame-rate independent easing
        _speed = Mathf.Lerp(_speed, instantaneous, t);
        if (_speed < 0.02f) _speed = 0f; // snap tiny jitter to a clean idle

        animator.SetFloat(SpeedId, _speed);
    }

    private void OnSwung()
    {
        if (animator != null)
            animator.SetTrigger(AttackId);
    }
}
