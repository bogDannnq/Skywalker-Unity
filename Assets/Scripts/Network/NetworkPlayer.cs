using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PHASE 6 — Networked Player.
///
/// Spawned by <see cref="NetworkManager"/> for each connected client. The owning
/// client drives movement locally (replicated by <see cref="ClientNetworkTransform"/>),
/// while HP and MP are kept in <see cref="NetworkVariable{T}"/>s so every peer sees
/// the same stats. Orientation is part of the transform sync.
///
/// To keep this self-contained it uses simple transform translation rather than the
/// single-player CharacterController controller, so it can run independently of the
/// offline scene player.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class NetworkPlayer : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Visuals")]
    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private Color ownerColor = new Color(0.2f, 0.85f, 0.4f);
    [SerializeField] private Color remoteColor = new Color(0.85f, 0.4f, 0.2f);
    [Tooltip("This avatar's lightsaber; swung on attack and replicated to all peers.")]
    [SerializeField] private LightsaberWeapon saber;

    [Header("Stats")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float maxMana = 100f;
    [SerializeField] private float manaRegenPerSecond = 5f;
    [SerializeField] private float attackManaCost = 15f;

    // Stats synced to all peers; only the owner may write them.
    public readonly NetworkVariable<float> Health = new(
        100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    public readonly NetworkVariable<float> Mana = new(
        100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private InputAction _moveAction;
    private InputAction _attackAction;

    public override void OnNetworkSpawn()
    {
        if (bodyRenderer == null)
            bodyRenderer = GetComponentInChildren<Renderer>();
        if (saber == null)
            saber = GetComponentInChildren<LightsaberWeapon>();
        ApplyColor(IsOwner ? ownerColor : remoteColor);

        if (IsOwner)
        {
            var actions = InputSystem.actions;
            if (actions != null)
            {
                _moveAction = actions.FindAction("Move");
                _attackAction = actions.FindAction("Attack");
            }

            // Initialise stats (owner has write permission).
            Health.Value = maxHealth;
            Mana.Value = maxMana;
        }

        Health.OnValueChanged += OnHealthChanged;
        Mana.OnValueChanged += OnManaChanged;
    }

    public override void OnNetworkDespawn()
    {
        Health.OnValueChanged -= OnHealthChanged;
        Mana.OnValueChanged -= OnManaChanged;
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned)
            return;

        // --- Movement (owner-authoritative; replicated by ClientNetworkTransform) ---
        Vector2 input = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        Vector3 move = new Vector3(input.x, 0f, input.y);
        if (move.sqrMagnitude > 0.0001f)
        {
            Vector3 world = move.normalized * moveSpeed * Time.deltaTime;
            transform.position += world;

            // Face the movement direction.
            Quaternion look = Quaternion.LookRotation(move.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        // --- Stats demo: regen mana, spend on attack — synced via NetworkVariable ---
        if (Mana.Value < maxMana)
            Mana.Value = Mathf.Min(maxMana, Mana.Value + manaRegenPerSecond * Time.deltaTime);

        if (_attackAction != null && _attackAction.WasPressedThisFrame() && !NetworkUI.IsChatTyping)
        {
            // Immediate local feedback, then tell every other peer to swing too.
            if (saber != null)
                saber.Swing(true);
            SubmitSwingRpc();

            if (Mana.Value >= attackManaCost)
                Mana.Value -= attackManaCost;
        }
    }

    [Rpc(SendTo.Server)]
    private void SubmitSwingRpc(RpcParams rpcParams = default)
    {
        BroadcastSwingRpc(rpcParams.Receive.SenderClientId);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastSwingRpc(ulong originatorClientId)
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClientId == originatorClientId)
            return; // originator already swung locally

        if (saber != null)
            saber.Swing(true);
    }

    /// <summary>Server/host entry point to damage this player (owner applies the change).</summary>
    [Rpc(SendTo.Owner)]
    public void ApplyDamageRpc(float amount)
    {
        Health.Value = Mathf.Max(0f, Health.Value - amount);
    }

    private void OnHealthChanged(float previous, float current) { }
    private void OnManaChanged(float previous, float current) { }

    private void ApplyColor(Color c)
    {
        if (bodyRenderer == null)
            return;
        var mpb = new MaterialPropertyBlock();
        bodyRenderer.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", c);
        mpb.SetColor("_Color", c);
        bodyRenderer.SetPropertyBlock(mpb);
    }
}
