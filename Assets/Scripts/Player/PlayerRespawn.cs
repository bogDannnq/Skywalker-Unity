using System.Collections;
using UnityEngine;

/// <summary>
/// Star Wars theme — Player Death &amp; Respawn.
///
/// Listens for <see cref="PlayerStats.OnDied"/> (raised when Anakin's health hits
/// exactly 0). When the player dies it runs a short respawn sequence that:
///   * waits <see cref="respawnDelay"/> seconds (a brief "death" beat),
///   * repositions the player at the starting spawn point,
///   * fully restores health (back to max, i.e. 100) and mana, clearing the dead state,
///   * clears any active damage effects / leftover momentum so the player resumes clean.
///
/// The spawn point defaults to wherever the player started the scene, but an explicit
/// <see cref="spawnPoint"/> transform can be assigned to override it.
/// </summary>
[RequireComponent(typeof(PlayerStats))]
public class PlayerRespawn : MonoBehaviour
{
    [Header("Respawn")]
    [Tooltip("Optional explicit spawn point. If left empty, the player's start position is used.")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("Seconds to wait after death before respawning.")]
    [SerializeField] private float respawnDelay = 2f;

    [Header("Optional FX")]
    [Tooltip("Optional one-shot VFX spawned at the respawn point when the player reappears.")]
    [SerializeField] private ParticleSystem respawnVfx;
    [Tooltip("Optional sound played on respawn.")]
    [SerializeField] private AudioClip respawnSound;

    /// <summary>Raised right after the player has been fully respawned.</summary>
    public event System.Action Respawned;

    private PlayerStats _stats;
    private ThirdPersonController _controller;
    private CharacterController _charController;
    private AudioSource _audio;

    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;
    private Coroutine _respawnRoutine;

    private void Awake()
    {
        _stats = GetComponent<PlayerStats>();
        _controller = GetComponent<ThirdPersonController>();
        _charController = GetComponent<CharacterController>();
        _audio = GetComponent<AudioSource>();

        // Capture the starting transform as the fallback spawn point.
        if (spawnPoint != null)
        {
            _spawnPosition = spawnPoint.position;
            _spawnRotation = spawnPoint.rotation;
        }
        else
        {
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }
    }

    private void OnEnable()
    {
        if (_stats != null)
            _stats.OnDied += HandleDeath;
    }

    private void OnDisable()
    {
        if (_stats != null)
            _stats.OnDied -= HandleDeath;
    }

    private void HandleDeath()
    {
        if (_respawnRoutine != null)
            StopCoroutine(_respawnRoutine);
        _respawnRoutine = StartCoroutine(RespawnSequence());
    }

    private IEnumerator RespawnSequence()
    {
        // While dead, movement input is naturally suppressed because combat/abilities
        // check PlayerStats.IsDead; freeze movement too so the body doesn't drift.
        if (_controller != null)
            _controller.SetMovementFrozen(true);

        // Use realtime so a paused/zero timescale death screen would still progress.
        yield return new WaitForSecondsRealtime(respawnDelay);

        // 1) Reposition at the spawn point (safely, around the CharacterController).
        if (_controller != null)
            _controller.Teleport(_spawnPosition, _spawnRotation);
        else
        {
            bool ccWas = _charController != null && _charController.enabled;
            if (_charController != null) _charController.enabled = false;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            if (_charController != null) _charController.enabled = ccWas;
        }

        // 2) Fully restore health (to 100) + mana and clear the dead state.
        if (_stats != null)
            _stats.FullRestore();

        // 3) Clear any active damage effects / leftover momentum and resume control.
        if (_controller != null)
        {
            _controller.ResetMotion();
            _controller.SetMovementFrozen(false);
        }

        // 4) Optional respawn feedback.
        if (respawnVfx != null)
        {
            ParticleSystem fx = Instantiate(respawnVfx, _spawnPosition, Quaternion.identity);
            fx.Play();
            Destroy(fx.gameObject, 3f);
        }
        if (respawnSound != null)
        {
            if (_audio != null) _audio.PlayOneShot(respawnSound);
            else AudioSource.PlayClipAtPoint(respawnSound, _spawnPosition);
        }

        _respawnRoutine = null;
        Respawned?.Invoke();
        Debug.Log("[PlayerRespawn] Player respawned at " + _spawnPosition + " with full health.", this);
    }
}
