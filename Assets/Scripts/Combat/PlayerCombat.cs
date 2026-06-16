using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// SECTION 5 — Player Melee Combat (Combat, VFX &amp; Audio).
///
/// Reads the "Attack" action from the project-wide Input Actions asset
/// (<see cref="InputSystem"/>.actions, same source the controller uses for
/// Move/Jump/Sprint) and performs a short-range melee swing on a cooldown.
///
/// On each swing it sweeps a forward cone (<see cref="attackRange"/> +
/// <see cref="attackAngle"/>) around <see cref="attackOrigin"/>, finds every
/// <see cref="EnemyAI"/> inside it, and calls <see cref="EnemyAI.TakeDamage"/>.
/// For every enemy struck it spawns a one-shot hit particle effect and plays an
/// impact sound at the contact point. A swing "whoosh" is played on every press.
///
/// Combat is suppressed while the player is dead (<see cref="PlayerStats.IsDead"/>)
/// or while movement is frozen by the dialogue/pause system
/// (<see cref="ThirdPersonController.MovementFrozen"/>).
/// </summary>
[RequireComponent(typeof(PlayerStats))]
public class PlayerCombat : MonoBehaviour
{
    [Header("Attack")]
    [Tooltip("Damage dealt to each enemy hit by a swing.")]
    [SerializeField] private float attackDamage = 20f;
    [Tooltip("How far in front of the player the swing reaches, in metres.")]
    [SerializeField] private float attackRange = 2.6f;
    [Tooltip("Full width of the swing cone in degrees (enemies outside it are missed).")]
    [Range(10f, 360f)][SerializeField] private float attackAngle = 130f;
    [Tooltip("Minimum seconds between swings.")]
    [SerializeField] private float attackCooldown = 0.5f;
    [Tooltip("Origin/forward used for the hitbox. Defaults to this transform if empty.")]
    [SerializeField] private Transform attackOrigin;
    [Tooltip("Layers tested for melee hits. Default = Everything.")]
    [SerializeField] private LayerMask hitMask = ~0;

    [Header("VFX")]
    [Tooltip("One-shot particle burst spawned at each contact point.")]
    [SerializeField] private ParticleSystem hitVfxPrefab;
    [Tooltip("Lightsaber visual; swung in sync with the swing audio. Auto-found in children.")]
    [SerializeField] private LightsaberWeapon saber;

    [Header("Audio")]
    [Tooltip("AudioSource used for the swing whoosh. Auto-found on this object if empty.")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("Played on every swing, even on a miss.")]
    [SerializeField] private AudioClip swingClip;
    [Tooltip("Played at the contact point for each enemy hit.")]
    [SerializeField] private AudioClip impactClip;
    [Range(0f, 1f)][SerializeField] private float swingVolume = 0.6f;
    [Range(0f, 1f)][SerializeField] private float impactVolume = 0.9f;

    // --- Cached references ---
    private InputAction _attackAction;
    private PlayerStats _stats;
    private ThirdPersonController _controller;
    private PlayerNetworkSync _netSync; // optional; present only when networking is wired

    // --- Runtime ---
    private float _cooldownTimer;
    private readonly Collider[] _overlap = new Collider[24];
    private readonly HashSet<EnemyAI> _struck = new HashSet<EnemyAI>();

    private void Awake()
    {
        _stats = GetComponent<PlayerStats>();
        _controller = GetComponent<ThirdPersonController>();
        _netSync = GetComponent<PlayerNetworkSync>();
        if (attackOrigin == null)
            attackOrigin = transform;
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        if (saber == null)
            saber = GetComponentInChildren<LightsaberWeapon>();
    }

    private void Start()
    {
        // Same action asset the ThirdPersonController reads from.
        var actions = InputSystem.actions;
        if (actions != null)
            _attackAction = actions.FindAction("Attack");

        if (_attackAction == null)
            Debug.LogWarning("[PlayerCombat] No 'Attack' action found in InputSystem.actions.", this);
    }

    private void Update()
    {
        if (_cooldownTimer > 0f)
            _cooldownTimer -= Time.deltaTime;

        if (_stats != null && _stats.IsDead)
            return;
        if (_controller != null && _controller.MovementFrozen)
            return;
        if (_attackAction == null)
            return;
        // Don't swing when the player is typing in chat (Enter also maps to Attack).
        if (NetworkUI.IsChatTyping)
            return;

        if (_attackAction.WasPressedThisFrame() && _cooldownTimer <= 0f)
            Attack();
    }

    private void Attack()
    {
        _cooldownTimer = attackCooldown;

        if (audioSource != null && swingClip != null)
            audioSource.PlayOneShot(swingClip, swingVolume);

        // Swing the blade in the exact frame the whoosh plays (local audio already done).
        if (saber != null)
            saber.Swing(false);

        // Replicate the swing visual + whoosh to every other peer when networked.
        if (_netSync != null)
            _netSync.NotifySwing();

        Vector3 origin = attackOrigin.position;
        Vector3 forward = attackOrigin.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = transform.forward;
        forward.Normalize();

        int count = Physics.OverlapSphereNonAlloc(
            origin, attackRange, _overlap, hitMask, QueryTriggerInteraction.Ignore);

        _struck.Clear();
        float halfAngle = attackAngle * 0.5f;

        for (int i = 0; i < count; i++)
        {
            Collider col = _overlap[i];
            if (col == null)
                continue;

            EnemyAI enemy = col.GetComponentInParent<EnemyAI>();
            if (enemy == null || _struck.Contains(enemy))
                continue;

            // Reject enemies outside the forward cone.
            Vector3 to = enemy.transform.position - origin;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f && Vector3.Angle(forward, to) > halfAngle)
                continue;

            _struck.Add(enemy);

            // Server-authoritative when networked, direct call when offline.
            bool handledOverNetwork = false;
            if (_netSync != null && _netSync.IsSessionActive)
            {
                var netHealth = enemy.GetComponent<EnemyNetworkHealth>();
                handledOverNetwork = _netSync.TryDealEnemyDamage(netHealth, attackDamage);
            }
            if (!handledOverNetwork)
                enemy.TakeDamage(attackDamage);

            // Contact point: closest point on the enemy collider to the swing reach.
            Vector3 reach = origin + forward * attackRange;
            Vector3 contact = col.ClosestPoint(reach);

            // Offline: show the impact locally. Networked: the server-authoritative
            // EnemyNetworkHealth broadcasts the impact to every peer (including us),
            // so we avoid a double hit-effect on the attacker.
            if (!handledOverNetwork)
                SpawnHitFeedback(contact);
        }
    }

    private void SpawnHitFeedback(Vector3 point)
    {
        if (hitVfxPrefab != null)
        {
            ParticleSystem fx = Instantiate(hitVfxPrefab, point, Quaternion.identity);
            fx.Play();
            // Safety cleanup in case the prefab's Stop Action isn't set to Destroy.
            Destroy(fx.gameObject, 3f);
        }

        if (impactClip != null)
            AudioSource.PlayClipAtPoint(impactClip, point, impactVolume);
    }

    private void OnDrawGizmosSelected()
    {
        Transform o = attackOrigin != null ? attackOrigin : transform;
        Vector3 forward = o.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = transform.forward;
        forward.Normalize();

        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.6f);
        Gizmos.DrawWireSphere(o.position, attackRange);

        Quaternion left = Quaternion.Euler(0f, -attackAngle * 0.5f, 0f);
        Quaternion right = Quaternion.Euler(0f, attackAngle * 0.5f, 0f);
        Gizmos.DrawLine(o.position, o.position + left * forward * attackRange);
        Gizmos.DrawLine(o.position, o.position + right * forward * attackRange);
    }
}
