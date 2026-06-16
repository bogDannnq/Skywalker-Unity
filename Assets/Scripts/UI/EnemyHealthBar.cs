using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Star Wars theme — World-Space Enemy Health Bar.
///
/// Drives a floating world-space <see cref="Slider"/> that hovers above the Sith
/// enemy's head so the player can see how much damage they deal. Each frame it:
///   * Re-positions the bar above the enemy (<see cref="worldOffset"/>).
///   * Billboards the canvas to face the main camera.
///   * Sets the slider to the enemy's normalised health.
///
/// Health is read from <see cref="EnemyNetworkHealth"/>'s replicated NetworkVariable
/// when a network session is live (so every peer sees the correct value); otherwise it
/// reads the local <see cref="EnemyAI"/>. The bar hides itself when the enemy dies.
/// </summary>
public class EnemyHealthBar : MonoBehaviour
{
    [Header("References (auto-found in parent if empty)")]
    [SerializeField] private EnemyAI enemy;
    [SerializeField] private EnemyNetworkHealth netHealth;
    [SerializeField] private Slider slider;
    [SerializeField] private Image fillImage;
    [SerializeField] private Canvas canvas;

    [Header("Placement")]
    [Tooltip("World offset from the enemy's pivot where the bar floats.")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.7f, 0f);
    [Tooltip("Hide the bar when the enemy is at full health.")]
    [SerializeField] private bool hideWhenFull = false;

    [Header("Fill Colours")]
    [SerializeField] private Color highColor = new Color(1.0f, 0.20f, 0.15f);
    [SerializeField] private Color lowColor = new Color(0.6f, 0.05f, 0.05f);

    private Transform _cam;
    private Transform _root;

    private void Awake()
    {
        if (enemy == null) enemy = GetComponentInParent<EnemyAI>();
        if (netHealth == null) netHealth = GetComponentInParent<EnemyNetworkHealth>();
        if (canvas == null) canvas = GetComponentInChildren<Canvas>(true);
        if (slider == null) slider = GetComponentInChildren<Slider>(true);
        _root = enemy != null ? enemy.transform : (transform.parent != null ? transform.parent : transform);
    }

    private void Start()
    {
        if (Camera.main != null) _cam = Camera.main.transform;
        if (slider != null) { slider.minValue = 0f; slider.maxValue = 1f; slider.value = 1f; }
    }

    private void LateUpdate()
    {
        if (_root == null) return;

        // Hide the bar once the enemy is dead (or destroyed shortly after).
        bool dead = enemy != null && enemy.CurrentState == EnemyAI.State.Dead;
        float norm = GetNormalizedHealth();

        bool visible = !dead && (!hideWhenFull || norm < 0.999f);
        if (canvas != null && canvas.enabled != visible) canvas.enabled = visible;
        if (!visible) return;

        // Position above the head and billboard toward the camera.
        transform.position = _root.position + worldOffset;
        if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
        if (_cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - _cam.position);

        if (slider != null) slider.value = norm;
        if (fillImage != null) fillImage.color = Color.Lerp(lowColor, highColor, norm);
    }

    private float GetNormalizedHealth()
    {
        float max = enemy != null ? enemy.MaxHealth : 1f;
        if (max <= 0f) return 0f;

        float current;
        var nm = NetworkManager.Singleton;
        if (netHealth != null && nm != null && nm.IsListening && netHealth.IsSpawned)
            current = netHealth.Health.Value;
        else
            current = enemy != null ? enemy.Health : 0f;

        return Mathf.Clamp01(current / max);
    }
}
