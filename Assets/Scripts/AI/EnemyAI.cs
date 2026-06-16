using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// PHASE 4 — NavMesh Enemy AI.
///
/// A NavMeshAgent-driven enemy that:
///   * Idles near its spawn until the player enters <see cref="detectionRange"/>.
///   * Pursues the player while in range, repathing toward them.
///   * Deals periodic damage to the player's <see cref="PlayerStats"/> when within
///     <see cref="attackRange"/>.
///   * Can take damage (from the combat system in Section 5) and die.
///
/// Requires a baked NavMesh in the scene and a <see cref="NavMeshAgent"/> on the
/// same GameObject.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    public enum State { Idle, Chase, Dead }

    [Header("Targeting")]
    [Tooltip("If empty, the object tagged with Player Tag is found at Start.")]
    [SerializeField] private Transform target;
    [SerializeField] private string playerTag = "Player";

    [Header("Ranges")]
    [Tooltip("Distance at which the enemy notices and starts chasing the player.")]
    [SerializeField] private float detectionRange = 12f;
    [Tooltip("Distance at which the enemy gives up the chase (should be >= detection).")]
    [SerializeField] private float loseRange = 16f;
    [Tooltip("Distance within which the enemy can deal damage.")]
    [SerializeField] private float attackRange = 2.2f;

    [Header("Combat")]
    [Tooltip("Damage dealt to the player per attack tick.")]
    [SerializeField] private float damagePerHit = 8f;
    [Tooltip("Seconds between attack ticks.")]
    [SerializeField] private float attackInterval = 1.2f;

    [Header("Stats")]
    [SerializeField] private float maxHealth = 50f;

    [Header("Visuals (optional)")]
    [Tooltip("Renderer flashed when the enemy takes damage.")]
    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private Color idleColor = new Color(0.7f, 0.2f, 0.2f);
    [SerializeField] private Color chaseColor = new Color(1f, 0.35f, 0.1f);

    [Header("Lightsaber (optional)")]
    [Tooltip("Sith saber swung on each attack. Auto-found in children.")]
    [SerializeField] private LightsaberWeapon saber;

    private NavMeshAgent _agent;
    private PlayerStats _playerStats;
    private EnemyNetworkHealth _netHealth;
    private float _health;
    private float _attackTimer;
    private State _state = State.Idle;
    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public State CurrentState => _state;
    public float Health => _health;
    public float MaxHealth => maxHealth;

    /// <summary>Raised when this enemy dies. Used by the spawner to schedule a respawn.</summary>
    public event System.Action<EnemyAI> Died;

    // Knockback (force push) runtime state.
    private bool _isKnockedBack;
    private Coroutine _flashRoutine;

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _netHealth = GetComponent<EnemyNetworkHealth>();
        _health = maxHealth;
        if (bodyRenderer == null)
            bodyRenderer = GetComponentInChildren<Renderer>();
        if (saber == null)
            saber = GetComponentInChildren<LightsaberWeapon>();
        _mpb = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (target == null)
        {
            var go = GameObject.FindGameObjectWithTag(playerTag);
            if (go != null)
            {
                target = go.transform;
                _playerStats = go.GetComponent<PlayerStats>();
            }
        }
        else
        {
            _playerStats = target.GetComponent<PlayerStats>();
        }

        ApplyColor(idleColor);
    }

    private void Update()
    {
        if (_state == State.Dead || target == null)
            return;

        float dist = Vector3.Distance(transform.position, target.position);

        switch (_state)
        {
            case State.Idle:
                if (dist <= detectionRange)
                    EnterChase();
                break;

            case State.Chase:
                if (dist > loseRange)
                {
                    EnterIdle();
                    break;
                }

                // Pursue: keep updating destination toward the player
                // (suppressed briefly while being knocked back by a Force Push).
                if (!_isKnockedBack && _agent.isOnNavMesh)
                    _agent.SetDestination(target.position);

                // Attack when close enough.
                _attackTimer -= Time.deltaTime;
                if (dist <= attackRange)
                {
                    FaceTarget();
                    if (_attackTimer <= 0f)
                    {
                        _attackTimer = attackInterval;
                        DealDamage();
                    }
                }
                break;
        }
    }

    private void EnterChase()
    {
        _state = State.Chase;
        _attackTimer = 0f;
        ApplyColor(chaseColor);
    }

    private void EnterIdle()
    {
        _state = State.Idle;
        if (_agent.isOnNavMesh)
            _agent.ResetPath();
        ApplyColor(idleColor);
    }

    private void FaceTarget()
    {
        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
        }
    }

    private void DealDamage()
    {
        // Swing the Sith blade in sync with the attack — replicated when networked.
        if (_netHealth != null)
            _netHealth.TriggerSwing();
        else if (saber != null)
            saber.Swing(true);

        if (_playerStats != null && !_playerStats.IsDead)
            _playerStats.TakeDamage(damagePerHit);
    }

    /// <summary>Called by the combat system when the player hits this enemy.</summary>
    public void TakeDamage(float amount)
    {
        if (_state == State.Dead)
            return;

        // Clamp so health never goes negative — the Sith reaches exactly 0 and only
        // then dies (overkill damage is absorbed down to 0).
        _health = Mathf.Max(0f, _health - amount);
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(DamageFlash());

        if (_health <= 0f)
            Die();
        else if (_state == State.Idle)
            EnterChase(); // aggro when hit
    }

    private System.Collections.IEnumerator DamageFlash()
    {
        ApplyColor(Color.white);
        yield return new WaitForSeconds(0.08f);
        ApplyColor(_state == State.Chase ? chaseColor : idleColor);
        _flashRoutine = null;
    }

    /// <summary>
    /// Pushes this enemy radially away from <paramref name="sourcePos"/> (the player's
    /// position) for a short, decaying burst. Used by the Force Push ability. Moves via
    /// the NavMeshAgent so the enemy stays on the mesh, and suppresses normal pathing
    /// for the duration of the push.
    /// </summary>
    public void ApplyKnockback(Vector3 sourcePos, float force, float duration = 0.35f)
    {
        if (_state == State.Dead)
            return;

        Vector3 dir = transform.position - sourcePos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            dir = -transform.forward;
        dir.Normalize();

        if (_state == State.Idle)
            EnterChase(); // being shoved aggros the enemy

        StartCoroutine(KnockbackRoutine(dir, force, duration));
    }

    private System.Collections.IEnumerator KnockbackRoutine(Vector3 dir, float force, float duration)
    {
        _isKnockedBack = true;
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.ResetPath();

        float t = 0f;
        while (t < duration && _state != State.Dead)
        {
            float damp = 1f - (t / duration);              // ease-out so the shove decays
            Vector3 disp = dir * (force * damp) * Time.deltaTime;
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.Move(disp);
            else
                transform.position += disp;

            t += Time.deltaTime;
            yield return null;
        }
        _isKnockedBack = false;
    }

    private void Die()
    {
        _state = State.Dead;
        if (_agent != null && _agent.isOnNavMesh)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
        }
        if (_agent != null) _agent.enabled = false;

        // Collapse and remove after a moment.
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        Died?.Invoke(this); // notify the spawner so it can schedule a respawn
        Destroy(gameObject, 2f);
        Debug.Log("[EnemyAI] Enemy died.", this);
    }

    private void ApplyColor(Color c)
    {
        if (bodyRenderer == null)
            return;
        bodyRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor(BaseColorId, c);
        _mpb.SetColor(ColorId, c);
        bodyRenderer.SetPropertyBlock(_mpb);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
