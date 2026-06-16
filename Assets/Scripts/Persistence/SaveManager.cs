using System;
using System.IO;
using UnityEngine;

/// <summary>
/// PHASE 6 — JSON Save / Load System.
///
/// Persists the player's position, orientation, HP/MP and score to a JSON file in
/// <see cref="Application.persistentDataPath"/> using <see cref="JsonUtility"/>.
///
/// Public API:
///   * <see cref="Save"/>  — gather live state and write the JSON file.
///   * <see cref="Load"/>  — read the JSON file and apply it to the live scene.
///   * <see cref="HasSave"/> — whether a save file currently exists.
///   * <see cref="DeleteSave"/> — remove the save file.
///
/// The Pause Menu binds its Save / Load buttons to this component.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    [Header("File")]
    [Tooltip("File name written under Application.persistentDataPath.")]
    [SerializeField] private string fileName = "savegame.json";

    [Header("References (auto-found if empty)")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private Transform player;
    [SerializeField] private PlayerStats playerStats;

    public event Action OnSaved;
    public event Action OnLoaded;

    private string FilePath => Path.Combine(Application.persistentDataPath, fileName);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        ResolveReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void ResolveReferences()
    {
        if (player == null || playerStats == null)
        {
            var go = GameObject.FindGameObjectWithTag(playerTag);
            if (go != null)
            {
                if (player == null) player = go.transform;
                if (playerStats == null) playerStats = go.GetComponent<PlayerStats>();
            }
        }
    }

    /// <summary>Returns true if a save file exists on disk.</summary>
    public bool HasSave() => File.Exists(FilePath);

    /// <summary>Gathers the current state and writes it to the JSON file.</summary>
    public bool Save()
    {
        ResolveReferences();

        var data = new SaveData();

        if (player != null)
        {
            data.posX = player.position.x;
            data.posY = player.position.y;
            data.posZ = player.position.z;
            data.rotY = player.eulerAngles.y;
        }

        if (playerStats != null)
        {
            data.health = playerStats.CurrentHealth;
            data.maxHealth = playerStats.MaxHealth;
            data.mana = playerStats.CurrentMana;
            data.maxMana = playerStats.MaxMana;
        }

        if (ScoreManager.Instance != null)
            data.score = ScoreManager.Instance.Score;

        data.savedAtUtc = DateTime.UtcNow.ToString("o");

        try
        {
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(FilePath, json);
            Debug.Log($"[SaveManager] Saved to {FilePath}\n{json}", this);
            OnSaved?.Invoke();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Save failed: {e.Message}", this);
            return false;
        }
    }

    /// <summary>Reads the JSON file (if present) and applies it to the live scene.</summary>
    public bool Load()
    {
        if (!HasSave())
        {
            Debug.LogWarning("[SaveManager] No save file to load.", this);
            return false;
        }

        ResolveReferences();

        SaveData data;
        try
        {
            string json = File.ReadAllText(FilePath);
            data = JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Load failed: {e.Message}", this);
            return false;
        }

        if (data == null)
        {
            Debug.LogError("[SaveManager] Save file was empty or corrupt.", this);
            return false;
        }

        ApplyToScene(data);
        Debug.Log($"[SaveManager] Loaded from {FilePath}", this);
        OnLoaded?.Invoke();
        return true;
    }

    private void ApplyToScene(SaveData data)
    {
        // --- Position / rotation (disable CharacterController during the move) ---
        if (player != null)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            player.SetPositionAndRotation(
                new Vector3(data.posX, data.posY, data.posZ),
                Quaternion.Euler(0f, data.rotY, 0f));

            if (cc != null) cc.enabled = true;
        }

        // --- Stats ---
        if (playerStats != null)
            playerStats.SetStats(data.health, data.mana);

        // --- Score ---
        if (ScoreManager.Instance != null)
            ScoreManager.Instance.SetScore(data.score);
    }

    /// <summary>Deletes the save file if present.</summary>
    public void DeleteSave()
    {
        if (HasSave())
        {
            File.Delete(FilePath);
            Debug.Log("[SaveManager] Save file deleted.", this);
        }
    }
}
