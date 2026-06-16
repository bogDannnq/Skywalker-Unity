using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PHASE 3 — Interactable Collectible.
///
/// Awards points to the <see cref="ScoreManager"/> and removes itself. Supports
/// two pickup styles selectable in the Inspector:
///   * Auto  — collected the instant the player touches the trigger.
///   * Manual — collected only when the player is inside the trigger AND presses
///              the "Interact" action (from the project-wide Input Actions).
///
/// Includes a gentle spin + bob so collectibles read as "pickups" at a glance.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Collectible : MonoBehaviour
{
    public enum PickupMode { AutoOnTouch, ManualInteract }

    [Header("Pickup")]
    [SerializeField] private PickupMode mode = PickupMode.AutoOnTouch;
    [Tooltip("Points awarded when collected.")]
    [SerializeField] private int scoreValue = 10;
    [Tooltip("Mana restored to the player on pickup (0 = none). Makes this a Mana Pickup.")]
    [SerializeField] private float manaRestore = 0f;
    [Tooltip("Health restored to the player on pickup (0 = none). Makes this a Health Pickup. Capped at the player's max health.")]
    [SerializeField] private float healthRestore = 0f;
    [Tooltip("Only objects with this tag can collect.")]
    [SerializeField] private string playerTag = "Player";

    [Header("Respawn")]
    [Tooltip("If true, this pickup re-appears after being collected instead of being destroyed. Use for Mana Tokens to keep the supply active.")]
    [SerializeField] private bool respawns = false;
    [Tooltip("Seconds after collection before the pickup re-appears.")]
    [SerializeField] private float respawnDelay = 8f;

    [Header("Idle Motion")]
    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobHeight = 0.2f;
    [SerializeField] private float bobSpeed = 2f;

    [Header("Optional FX")]
    [Tooltip("Optional particle/VFX prefab spawned on collection.")]
    [SerializeField] private GameObject collectEffect;
    [Tooltip("Optional sound played on collection.")]
    [SerializeField] private AudioClip collectSound;

    private Vector3 _startLocalPos;
    private bool _playerInRange;
    private InputAction _interactAction;
    private bool _collected;
    private bool _hidden;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Start()
    {
        _startLocalPos = transform.localPosition;
        var actions = InputSystem.actions;
        if (actions != null)
            _interactAction = actions.FindAction("Interact");
    }

    private void Update()
    {
        // Idle spin + bob.
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.localPosition = _startLocalPos + Vector3.up * bob;

        // Manual interaction pickup.
        if (mode == PickupMode.ManualInteract && _playerInRange && !_collected)
        {
            if (_interactAction != null && _interactAction.WasPressedThisFrame())
                Collect();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag))
            return;

        _playerInRange = true;
        if (mode == PickupMode.AutoOnTouch)
            Collect();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag))
            _playerInRange = false;
    }

    private void Collect()
    {
        if (_collected)
            return;
        _collected = true;

        if (ScoreManager.Instance != null)
            ScoreManager.Instance.AddScore(scoreValue);

        // Mana / Health Pickups restore the player's stats when collected. Both use the
        // PlayerStats API, which clamps to the max limit and raises OnHealthChanged /
        // OnManaChanged so the bound HUD bars update immediately.
        if (manaRestore > 0f || healthRestore > 0f)
        {
            var playerGo = GameObject.FindGameObjectWithTag(playerTag);
            var stats = playerGo != null ? playerGo.GetComponent<PlayerStats>() : null;
            if (stats != null)
            {
                if (manaRestore > 0f)
                    stats.RestoreMana(manaRestore);
                if (healthRestore > 0f)
                    stats.Heal(healthRestore); // capped at max health inside Heal()
            }
        }

        if (collectEffect != null)
            Instantiate(collectEffect, transform.position, Quaternion.identity);

        if (collectSound != null)
            AudioSource.PlayClipAtPoint(collectSound, transform.position);

        // Mana Tokens re-appear after a delay to keep the supply active; other
        // collectibles are consumed permanently.
        if (respawns)
            StartCoroutine(RespawnCycle());
        else
            Destroy(gameObject);
    }

    private IEnumerator RespawnCycle()
    {
        SetVisible(false);
        yield return new WaitForSeconds(respawnDelay);

        // Reset to a fresh, collectable state at the original spot.
        transform.localPosition = _startLocalPos;
        _collected = false;
        _playerInRange = false;
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        _hidden = !visible;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            r.enabled = visible;
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = visible;
    }
}
