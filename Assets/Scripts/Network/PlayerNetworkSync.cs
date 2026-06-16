using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// PHASE 6 (deep integration) — Player Network Sync companion.
///
/// Sits alongside the existing single-player <see cref="PlayerStats"/> /
/// <see cref="PlayerCombat"/> on the gameplay player. It is a <em>companion</em>:
/// the gameplay scripts stay plain MonoBehaviours so the offline scene keeps
/// working untouched. When a network session is active, this component:
///
///   * Mirrors the server's authoritative HP/MP into <see cref="NetworkVariable{T}"/>s
///     so every connected peer sees the same stats.
///   * Applies replicated stat changes back into the local <see cref="PlayerStats"/>
///     on non-server peers, so their HUD reflects the networked values.
///   * Routes melee combat damage to the server (server-authoritative), where it is
///     applied to the target enemy's <see cref="EnemyNetworkHealth"/>.
///
/// Requires a <see cref="NetworkObject"/> on the same GameObject.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class PlayerNetworkSync : NetworkBehaviour
{
    // Server is authoritative for stats; everyone can read them.
    public readonly NetworkVariable<float> NetHealth = new(
        100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<float> NetMana = new(
        100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private PlayerStats _stats;

    [Header("Visuals")]
    [Tooltip("Lightsaber on this player; swung on remote peers when this player attacks.")]
    [SerializeField] private LightsaberWeapon saber;

    /// <summary>True when a live network session exists and this object is spawned.</summary>
    public bool IsSessionActive =>
        IsSpawned &&
        NetworkManager.Singleton != null &&
        NetworkManager.Singleton.IsListening;

    private void Awake()
    {
        _stats = GetComponent<PlayerStats>();
        if (saber == null)
            saber = GetComponentInChildren<LightsaberWeapon>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer && _stats != null)
        {
            // Seed the networked stats from the server's local state.
            NetHealth.Value = _stats.CurrentHealth;
            NetMana.Value = _stats.CurrentMana;
        }

        if (!IsServer)
        {
            // Remote peers display whatever the server replicates.
            NetHealth.OnValueChanged += OnNetHealthChanged;
            NetMana.OnValueChanged += OnNetManaChanged;
            ApplyNetToLocal();
        }
    }

    public override void OnNetworkDespawn()
    {
        NetHealth.OnValueChanged -= OnNetHealthChanged;
        NetMana.OnValueChanged -= OnNetManaChanged;
    }

    private void Update()
    {
        // The server continuously mirrors the authoritative local stats into the
        // NetworkVariables. The setter only marks them dirty when the value
        // actually changes, so this is cheap.
        if (IsServer && IsSpawned && _stats != null)
        {
            NetHealth.Value = _stats.CurrentHealth;
            NetMana.Value = _stats.CurrentMana;
        }
    }

    private void OnNetHealthChanged(float previous, float current) => ApplyNetToLocal();
    private void OnNetManaChanged(float previous, float current) => ApplyNetToLocal();

    private void ApplyNetToLocal()
    {
        if (_stats != null)
            _stats.SetStats(NetHealth.Value, NetMana.Value);
    }

    // -------------------------------------------------------------- Swing replication

    /// <summary>
    /// Called by <see cref="PlayerCombat"/> when this player swings. When a session is
    /// active it asks the server to broadcast the swing visual + whoosh to every other
    /// peer (the local attacker already played its own audio/visual). Offline this is a
    /// no-op because the local swing was already shown.
    /// </summary>
    public void NotifySwing()
    {
        if (!IsSessionActive)
            return;

        if (IsServer)
            BroadcastSwingRpc(NetworkManager.Singleton.LocalClientId);
        else
            RequestSwingRpc();
    }

    [Rpc(SendTo.Server)]
    private void RequestSwingRpc(RpcParams rpcParams = default)
    {
        BroadcastSwingRpc(rpcParams.Receive.SenderClientId);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastSwingRpc(ulong originatorClientId)
    {
        // The originator already played its own swing locally; skip to avoid a double.
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClientId == originatorClientId)
            return;

        if (saber != null)
            saber.Swing(true); // play the whoosh too, since combat audio didn't run here
    }

    // --------------------------------------------------------- Force Push routing

    /// <summary>
    /// Routes a radial Force Push knockback through the server (server is authoritative
    /// for enemy state). On the host/server it applies immediately; on a client it asks
    /// the server to apply it. Offline callers should apply the knockback locally
    /// instead (this is a no-op when no session is active).
    /// </summary>
    public void RequestForcePush(float radius, float force)
    {
        if (!IsSessionActive)
            return;

        if (IsServer)
            ApplyForcePushServer(transform.position, radius, force);
        else
            ForcePushRpc(transform.position, radius, force);
    }

    [Rpc(SendTo.Server)]
    private void ForcePushRpc(Vector3 origin, float radius, float force)
        => ApplyForcePushServer(origin, radius, force);

    private void ApplyForcePushServer(Vector3 origin, float radius, float force)
    {
        var hits = Physics.OverlapSphere(origin, radius, ~0, QueryTriggerInteraction.Ignore);
        var done = new HashSet<EnemyAI>();
        foreach (var h in hits)
        {
            var enemy = h.GetComponentInParent<EnemyAI>();
            if (enemy != null && done.Add(enemy))
                enemy.ApplyKnockback(origin, force);
        }
    }

    // ------------------------------------------------------------- Combat routing

    /// <summary>
    /// Attempts to apply melee damage to an enemy over the network.
    /// Returns true if it was handled (server applied it, or an RPC was sent),
    /// or false when offline so the caller can apply damage directly.
    /// </summary>
    public bool TryDealEnemyDamage(EnemyNetworkHealth target, float damage)
    {
        if (!IsSessionActive || target == null || target.NetworkObject == null)
            return false;

        if (IsServer)
        {
            // Host/server applies authoritatively right away.
            target.ApplyServerDamage(damage);
        }
        else
        {
            // Client asks the server to apply the damage.
            DealEnemyDamageRpc(target.NetworkObject, damage);
        }
        return true;
    }

    [Rpc(SendTo.Server)]
    private void DealEnemyDamageRpc(NetworkObjectReference enemyRef, float damage)
    {
        if (enemyRef.TryGet(out NetworkObject enemyObj))
        {
            var health = enemyObj.GetComponent<EnemyNetworkHealth>();
            if (health != null)
                health.ApplyServerDamage(damage);
        }
    }

    /// <summary>
    /// Routes incoming damage to the player through the server (used to network
    /// enemy-dealt damage). On the server it applies immediately; on a client it
    /// requests the server to apply it.
    /// </summary>
    public void RequestSelfDamage(float damage)
    {
        if (!IsSessionActive)
        {
            if (_stats != null) _stats.TakeDamage(damage);
            return;
        }

        if (IsServer)
            ApplySelfDamageServer(damage);
        else
            SelfDamageRpc(damage);
    }

    [Rpc(SendTo.Server)]
    private void SelfDamageRpc(float damage) => ApplySelfDamageServer(damage);

    private void ApplySelfDamageServer(float damage)
    {
        if (_stats != null)
            _stats.TakeDamage(damage); // mirrored out to peers next Update().
    }
}
