using System.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Enemy Respawner.
///
/// Tracks the current live enemy and, when it dies, waits <see cref="respawnDelay"/>
/// seconds before spawning a fresh one at <see cref="spawnPoint"/>. The spawner owns
/// the spawn authority: when a network session is active only the server spawns (and
/// calls <see cref="NetworkObject.Spawn"/> so clients receive the new enemy); offline
/// it simply instantiates the prefab. An optional pre-placed scene enemy can be tracked
/// as the first one via <see cref="initialEnemy"/>.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [Header("Spawn")]
    [Tooltip("Enemy prefab to spawn. Must contain EnemyAI (and NetworkObject for sessions).")]
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("Where new enemies appear. Defaults to this spawner's transform.")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("Seconds to wait after an enemy dies before respawning.")]
    [SerializeField] private float respawnDelay = 10f;

    [Header("Initial")]
    [Tooltip("Optional enemy already placed in the scene to track as the first enemy.")]
    [SerializeField] private EnemyAI initialEnemy;
    [Tooltip("If true and no initial enemy is set, spawn one immediately on Start.")]
    [SerializeField] private bool spawnOnStart = true;

    private EnemyAI _current;

    /// <summary>Only the authority (offline, host, or dedicated server) spawns enemies.</summary>
    private bool HasSpawnAuthority
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm == null || !nm.IsListening || nm.IsServer;
        }
    }

    private void Start()
    {
        if (spawnPoint == null)
            spawnPoint = transform;

        if (initialEnemy != null)
        {
            Track(initialEnemy);
        }
        else if (spawnOnStart && HasSpawnAuthority)
        {
            SpawnEnemy();
        }
    }

    private void Track(EnemyAI enemy)
    {
        _current = enemy;
        enemy.Died += OnEnemyDied;
    }

    private void OnEnemyDied(EnemyAI enemy)
    {
        enemy.Died -= OnEnemyDied;
        if (_current == enemy)
            _current = null;

        // Only the authority schedules and performs the respawn.
        if (HasSpawnAuthority)
            StartCoroutine(RespawnAfterDelay());
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);
        if (HasSpawnAuthority)
            SpawnEnemy();
    }

    private void SpawnEnemy()
    {
        if (enemyPrefab == null)
        {
            Debug.LogWarning("[EnemySpawner] No enemy prefab assigned.", this);
            return;
        }

        Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position;
        Quaternion rot = spawnPoint != null ? spawnPoint.rotation : transform.rotation;

        GameObject go = Instantiate(enemyPrefab, pos, rot);

        // Spawn across the network when a session is live (server only).
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening && nm.IsServer)
        {
            var no = go.GetComponent<NetworkObject>();
            if (no != null && !no.IsSpawned)
                no.Spawn();
        }

        var ai = go.GetComponent<EnemyAI>();
        if (ai != null)
            Track(ai);
        else
            Debug.LogWarning("[EnemySpawner] Spawned prefab has no EnemyAI.", go);
    }
}
