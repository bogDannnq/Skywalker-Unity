using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Star Wars theme — Friendly Companion AI (Jedi ally).
///
/// A NavMeshAgent-driven ally that brings the friendly character "to life":
///   * Follows the player, keeping a comfortable <see cref="followDistance"/>.
///   * Detects the nearest <see cref="EnemyAI"/> within <see cref="engageRange"/>,
///     closes in, and strikes with its lightsaber on a cooldown.
///   * Returns to escorting the player when no enemies are near.
///
/// Requires a baked NavMesh and a <see cref="NavMeshAgent"/> on the same GameObject.
/// Damage is routed server-authoritatively when a network session is active, matching
/// the rest of the combat system; otherwise it is applied directly.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class CompanionAI : MonoBehaviour
{
    [Header("Targeting")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Desired distance to keep from the player while escorting.")]
    [SerializeField] private float followDistance = 3.5f;
    [Tooltip("How far the companion will look for enemies to engage.")]
    [SerializeField] private float engageRange = 12f;

    [Header("Combat")]
    [Tooltip("Distance within which the companion can strike an enemy.")]
    [SerializeField] private float attackRange = 2.4f;
    [Tooltip("Damage dealt per strike.")]
    [SerializeField] private float attackDamage = 15f;
    [Tooltip("Seconds between strikes.")]
    [SerializeField] private float attackInterval = 0.8f;

    [Header("Visuals")]
    [Tooltip("Companion lightsaber, swung on each strike. Auto-found in children.")]
    [SerializeField] private LightsaberWeapon saber;

    private NavMeshAgent _agent;
    private Transform _player;
    private float _attackTimer;
    private float _retargetTimer;
    private EnemyAI _currentEnemy;

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        if (saber == null)
            saber = GetComponentInChildren<LightsaberWeapon>();
    }

    private void Start()
    {
        var go = GameObject.FindGameObjectWithTag(playerTag);
        if (go != null)
            _player = go.transform;
    }

    private void Update()
    {
        if (_attackTimer > 0f) _attackTimer -= Time.deltaTime;

        if (_player == null)
        {
            var go = GameObject.FindGameObjectWithTag(playerTag);
            if (go != null) _player = go.transform;
            else return;
        }

        // Re-scan for the nearest live enemy a few times a second.
        _retargetTimer -= Time.deltaTime;
        if (_retargetTimer <= 0f)
        {
            _retargetTimer = 0.25f;
            _currentEnemy = FindNearestEnemy();
        }

        if (_currentEnemy != null && _currentEnemy.CurrentState != EnemyAI.State.Dead)
            EngageEnemy(_currentEnemy);
        else
            FollowPlayer();
    }

    private void FollowPlayer()
    {
        if (!_agent.isOnNavMesh) return;

        float dist = Vector3.Distance(transform.position, _player.position);
        if (dist > followDistance)
            _agent.SetDestination(_player.position);
        else
            _agent.ResetPath(); // close enough; idle near the player
    }

    private void EngageEnemy(EnemyAI enemy)
    {
        if (!_agent.isOnNavMesh) return;

        Vector3 enemyPos = enemy.transform.position;
        float dist = Vector3.Distance(transform.position, enemyPos);

        if (dist > attackRange)
        {
            _agent.SetDestination(enemyPos);
            return;
        }

        // In range: stop, face the enemy, and strike on cooldown.
        _agent.ResetPath();
        FaceTarget(enemyPos);

        if (_attackTimer <= 0f)
        {
            _attackTimer = attackInterval;
            Strike(enemy);
        }
    }

    private void Strike(EnemyAI enemy)
    {
        if (saber != null)
            saber.Swing(true);

        // Server-authoritative when networked, direct otherwise (mirrors PlayerCombat).
        var nm = NetworkManager.Singleton;
        bool sessionActive = nm != null && nm.IsListening;
        var netHealth = enemy.GetComponent<EnemyNetworkHealth>();

        if (sessionActive && nm.IsServer && netHealth != null)
            netHealth.ApplyServerDamage(attackDamage);
        else if (!sessionActive)
            enemy.TakeDamage(attackDamage);
        // (Pure clients leave damage to the server.)
    }

    private EnemyAI FindNearestEnemy()
    {
        EnemyAI nearest = null;
        float best = engageRange * engageRange;
        var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude);
        foreach (var e in enemies)
        {
            if (e == null || e.CurrentState == EnemyAI.State.Dead) continue;
            float sqr = (e.transform.position - transform.position).sqrMagnitude;
            if (sqr < best)
            {
                best = sqr;
                nearest = e;
            }
        }
        return nearest;
    }

    private void FaceTarget(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, engageRange);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
