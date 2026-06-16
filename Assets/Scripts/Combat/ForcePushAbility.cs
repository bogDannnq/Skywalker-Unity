using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Star Wars theme — Force Push ability (Right Mouse Button).
///
/// Reads the "ForcePush" action (bound to RMB / gamepad shoulder) from the
/// project-wide Input Actions. On activation it spends mana from
/// <see cref="PlayerStats"/> and applies a strong, decaying radial knockback to
/// every <see cref="EnemyAI"/> within <see cref="radius"/>, shoving them away from
/// the player. When a network session is active the knockback is routed through the
/// server (via <see cref="PlayerNetworkSync"/>); offline it is applied directly.
///
/// Lives on the player alongside <see cref="PlayerCombat"/>.
/// </summary>
[RequireComponent(typeof(PlayerStats))]
public class ForcePushAbility : MonoBehaviour
{
    [Header("Cost & Cooldown")]
    [Tooltip("Mana consumed each time Force Push is used.")]
    [SerializeField] private float manaCost = 25f;
    [Tooltip("Minimum seconds between uses.")]
    [SerializeField] private float cooldown = 1.2f;

    [Header("Knockback")]
    [Tooltip("Radius of the push around the player, in metres.")]
    [SerializeField] private float radius = 6f;
    [Tooltip("Strength of the shove applied to each enemy.")]
    [SerializeField] private float knockbackForce = 18f;
    [Tooltip("Layers searched for enemies.")]
    [SerializeField] private LayerMask enemyMask = ~0;

    [Header("Feedback")]
    [Tooltip("Optional one-shot VFX spawned at the player on activation.")]
    [SerializeField] private ParticleSystem pushVfxPrefab;
    [Tooltip("Optional sound played on activation.")]
    [SerializeField] private AudioClip pushClip;
    [Range(0f, 1f)][SerializeField] private float pushVolume = 0.8f;
    [SerializeField] private AudioSource audioSource;

    // Cached references.
    private PlayerStats _stats;
    private PlayerNetworkSync _netSync;
    private ThirdPersonController _controller;
    private InputAction _pushAction;

    private float _cooldownTimer;
    private readonly Collider[] _overlap = new Collider[32];
    private readonly HashSet<EnemyAI> _struck = new HashSet<EnemyAI>();

    private void Awake()
    {
        _stats = GetComponent<PlayerStats>();
        _netSync = GetComponent<PlayerNetworkSync>();
        _controller = GetComponent<ThirdPersonController>();
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    private void Start()
    {
        var actions = InputSystem.actions;
        if (actions != null)
            _pushAction = actions.FindAction("ForcePush");
        if (_pushAction == null)
            Debug.LogWarning("[ForcePushAbility] No 'ForcePush' action found in InputSystem.actions.", this);
    }

    private void Update()
    {
        if (_cooldownTimer > 0f)
            _cooldownTimer -= Time.deltaTime;

        if (_stats != null && _stats.IsDead) return;
        if (_controller != null && _controller.MovementFrozen) return;
        if (NetworkUI.IsChatTyping) return;
        if (_pushAction == null) return;

        if (_pushAction.WasPressedThisFrame() && _cooldownTimer <= 0f)
            TryForcePush();
    }

    private void TryForcePush()
    {
        // Must have enough mana — UseMana returns false (and spends nothing) otherwise.
        if (_stats == null || !_stats.UseMana(manaCost))
            return;

        _cooldownTimer = cooldown;

        // Feedback.
        if (pushVfxPrefab != null)
        {
            ParticleSystem fx = Instantiate(pushVfxPrefab, transform.position, Quaternion.identity);
            fx.Play();
            Destroy(fx.gameObject, 3f);
        }
        if (audioSource != null && pushClip != null)
            audioSource.PlayOneShot(pushClip, pushVolume);

        // Apply the knockback: server-authoritative when networked, direct when offline.
        if (_netSync != null && _netSync.IsSessionActive)
            _netSync.RequestForcePush(radius, knockbackForce);
        else
            ApplyLocalKnockback();
    }

    private void ApplyLocalKnockback()
    {
        Vector3 origin = transform.position;
        int count = Physics.OverlapSphereNonAlloc(
            origin, radius, _overlap, enemyMask, QueryTriggerInteraction.Ignore);

        _struck.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider col = _overlap[i];
            if (col == null) continue;

            EnemyAI enemy = col.GetComponentInParent<EnemyAI>();
            if (enemy == null || !_struck.Add(enemy)) continue;

            enemy.ApplyKnockback(origin, knockbackForce);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
