using Unity.Netcode;
using UnityEngine;

/// <summary>
/// PHASE 6 (deep integration) — Enemy Network Health companion.
///
/// Adds server-authoritative, replicated health to the existing single-player
/// <see cref="EnemyAI"/> without modifying its core logic. The server remains the
/// single source of truth: when damage arrives it runs the normal
/// <see cref="EnemyAI.TakeDamage"/> (so chase/flash/death behaviour still fires)
/// and mirrors the resulting health into a <see cref="NetworkVariable{T}"/> so all
/// clients see the same value.
///
/// Requires a <see cref="NetworkObject"/> on the same GameObject.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class EnemyNetworkHealth : NetworkBehaviour
{
    public readonly NetworkVariable<float> Health = new(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Networked Impact Feedback")]
    [Tooltip("Spawned on every peer when this enemy is hit. Mirrors PlayerCombat's VFX.")]
    [SerializeField] private ParticleSystem hitVfxPrefab;
    [Tooltip("Played on every peer at the hit point. Mirrors PlayerCombat's impact clip.")]
    [SerializeField] private AudioClip impactClip;
    [Range(0f, 1f)][SerializeField] private float impactVolume = 0.9f;

    [Header("Visuals")]
    [Tooltip("This enemy's (Sith) lightsaber; swung when it attacks.")]
    [SerializeField] private LightsaberWeapon saber;

    private EnemyAI _enemy;

    private void Awake()
    {
        _enemy = GetComponent<EnemyAI>();
        if (saber == null)
            saber = GetComponentInChildren<LightsaberWeapon>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer && _enemy != null)
            Health.Value = _enemy.Health;
    }

    /// <summary>Server-only: apply damage to the enemy and replicate the new health.</summary>
    public void ApplyServerDamage(float damage)
    {
        if (!IsServer || _enemy == null)
            return;

        _enemy.TakeDamage(damage);
        Health.Value = _enemy.Health;

        // Replicate the impact (VFX + sound) to every peer at the enemy's position.
        BroadcastImpactRpc(transform.position);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastImpactRpc(Vector3 point)
    {
        SpawnImpact(point);
    }

    private void SpawnImpact(Vector3 point)
    {
        if (hitVfxPrefab != null)
        {
            ParticleSystem fx = Instantiate(hitVfxPrefab, point, Quaternion.identity);
            fx.Play();
            Destroy(fx.gameObject, 3f);
        }
        if (impactClip != null)
            AudioSource.PlayClipAtPoint(impactClip, point, impactVolume);
    }

    /// <summary>
    /// Called by <see cref="EnemyAI"/> when the Sith swings. Offline it just plays the
    /// local saber arc; in a session the server broadcasts it to every peer so all
    /// clients see the enemy swing in time with its attack.
    /// </summary>
    public void TriggerSwing()
    {
        bool sessionActive =
            IsSpawned &&
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening;

        if (sessionActive)
        {
            if (IsServer)
                BroadcastSwingRpc();
        }
        else if (saber != null)
        {
            saber.Swing(true);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastSwingRpc()
    {
        if (saber != null)
            saber.Swing(true);
    }
}
