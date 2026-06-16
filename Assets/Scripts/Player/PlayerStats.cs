using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PHASE 2 — Player Stats (Health / Mana) with smooth UI feedback.
///
/// Owns the player's HP and MP values and the public API for changing them
/// (<see cref="TakeDamage"/>, <see cref="Heal"/>, <see cref="UseMana"/>,
/// <see cref="RestoreMana"/>). The bound UI <see cref="Slider"/>s are eased
/// toward the real values each frame so bars glide instead of snapping, and the
/// optional TextMeshPro labels show the numeric "current / max" readout.
///
/// Other systems (enemy AI, combat, persistence) talk to this component rather
/// than touching the UI directly. C# events are raised on every change so any
/// listener can react.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;

    [Header("Mana")]
    [SerializeField] private float maxMana = 100f;
    [SerializeField] private float currentMana = 100f;

    [Header("UI References")]
    [Tooltip("Slider that visualises Health. Its value is driven 0..1.")]
    [SerializeField] private Slider healthSlider;
    [Tooltip("Slider that visualises Mana. Its value is driven 0..1.")]
    [SerializeField] private Slider manaSlider;
    [Tooltip("Optional numeric readout for Health, e.g. '80 / 100'.")]
    [SerializeField] private TMP_Text healthLabel;
    [Tooltip("Optional numeric readout for Mana, e.g. '50 / 100'.")]
    [SerializeField] private TMP_Text manaLabel;

    [Header("UI Feedback")]
    [Tooltip("How quickly the bars catch up to the real value (higher = snappier).")]
    [SerializeField] private float barLerpSpeed = 6f;

    // --- Events (current, max) ---
    public event Action<float, float> OnHealthChanged;
    public event Action<float, float> OnManaChanged;
    public event Action OnDied;

    private bool _isDead;

    // --- Public read-only accessors ---
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public float CurrentMana => currentMana;
    public float MaxMana => maxMana;
    public bool IsDead => _isDead;
    public float HealthNormalized => maxHealth > 0f ? currentHealth / maxHealth : 0f;
    public float ManaNormalized => maxMana > 0f ? currentMana / maxMana : 0f;

    private void Start()
    {
        currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
        currentMana = Mathf.Clamp(currentMana, 0f, maxMana);

        // Snap sliders to the starting state so they don't animate up from zero.
        if (healthSlider != null) healthSlider.value = HealthNormalized;
        if (manaSlider != null) manaSlider.value = ManaNormalized;

        RefreshLabels();

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    private void Update()
    {
        float t = 1f - Mathf.Exp(-barLerpSpeed * Time.deltaTime); // frame-rate independent easing

        if (healthSlider != null)
            healthSlider.value = Mathf.Lerp(healthSlider.value, HealthNormalized, t);

        if (manaSlider != null)
            manaSlider.value = Mathf.Lerp(manaSlider.value, ManaNormalized, t);
    }

    // ---------------------------------------------------------------- Health
    public void TakeDamage(float amount)
    {
        if (_isDead || amount <= 0f)
            return;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);
        RefreshLabels();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0f)
            Die();
    }

    public void Heal(float amount)
    {
        if (_isDead || amount <= 0f)
            return;

        currentHealth = Mathf.Clamp(currentHealth + amount, 0f, maxHealth);
        RefreshLabels();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    // ------------------------------------------------------------------ Mana
    /// <summary>Spends mana if enough is available. Returns true on success.</summary>
    public bool UseMana(float amount)
    {
        if (amount <= 0f || currentMana < amount)
            return false;

        currentMana = Mathf.Clamp(currentMana - amount, 0f, maxMana);
        RefreshLabels();
        OnManaChanged?.Invoke(currentMana, maxMana);
        return true;
    }

    public void RestoreMana(float amount)
    {
        if (amount <= 0f)
            return;

        currentMana = Mathf.Clamp(currentMana + amount, 0f, maxMana);
        RefreshLabels();
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    // ----------------------------------------------------- Persistence hooks
    /// <summary>Directly sets HP/MP (used by the save/load system). Clamps and refreshes UI.</summary>
    public void SetStats(float health, float mana)
    {
        currentHealth = Mathf.Clamp(health, 0f, maxHealth);
        currentMana = Mathf.Clamp(mana, 0f, maxMana);
        _isDead = currentHealth <= 0f;
        RefreshLabels();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    public void FullRestore()
    {
        _isDead = false;
        SetStats(maxHealth, maxMana);
    }

    // ----------------------------------------------------------------- Death
    private void Die()
    {
        if (_isDead)
            return;

        _isDead = true;
        OnDied?.Invoke();
        Debug.Log("[PlayerStats] Player has died.", this);
    }

    // ------------------------------------------------------------------- UI
    private void RefreshLabels()
    {
        if (healthLabel != null)
            healthLabel.text = $"{Mathf.CeilToInt(currentHealth)} / {Mathf.CeilToInt(maxHealth)}";
        if (manaLabel != null)
            manaLabel.text = $"{Mathf.CeilToInt(currentMana)} / {Mathf.CeilToInt(maxMana)}";
    }

    // Allow UI references to be injected at runtime (e.g. after the HUD is built).
    public void BindUI(Slider health, Slider mana, TMP_Text healthText, TMP_Text manaText)
    {
        healthSlider = health;
        manaSlider = mana;
        healthLabel = healthText;
        manaLabel = manaText;

        if (healthSlider != null) healthSlider.value = HealthNormalized;
        if (manaSlider != null) manaSlider.value = ManaNormalized;
        RefreshLabels();
    }
}
