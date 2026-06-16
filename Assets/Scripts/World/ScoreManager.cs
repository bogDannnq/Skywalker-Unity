using System;
using TMPro;
using UnityEngine;

/// <summary>
/// PHASE 3 — Score Manager.
///
/// A lightweight scene singleton that owns the player's score and keeps a
/// TextMeshPro UI label in sync. Collectibles call <see cref="AddScore"/>; the
/// persistence system (Section 6) reads/writes <see cref="Score"/> via
/// <see cref="SetScore"/>.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("UI")]
    [Tooltip("Label that displays the score, e.g. 'Score: 0'.")]
    [SerializeField] private TMP_Text scoreLabel;
    [Tooltip("Prefix shown in front of the numeric score.")]
    [SerializeField] private string prefix = "Score: ";

    [Header("State")]
    [SerializeField] private int score;

    /// <summary>Raised whenever the score changes, with the new total.</summary>
    public event Action<int> OnScoreChanged;

    public int Score => score;

    private void Awake()
    {
        // Simple scene-scoped singleton (not DontDestroyOnLoad — one per scene).
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        RefreshLabel();
        OnScoreChanged?.Invoke(score);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Adds (or subtracts) points and updates the UI.</summary>
    public void AddScore(int amount)
    {
        score += amount;
        RefreshLabel();
        OnScoreChanged?.Invoke(score);
    }

    /// <summary>Directly sets the score (used by the save/load system).</summary>
    public void SetScore(int value)
    {
        score = value;
        RefreshLabel();
        OnScoreChanged?.Invoke(score);
    }

    /// <summary>Allows the UI label to be assigned at runtime after the HUD is built.</summary>
    public void BindLabel(TMP_Text label)
    {
        scoreLabel = label;
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (scoreLabel != null)
            scoreLabel.text = prefix + score;
    }
}
