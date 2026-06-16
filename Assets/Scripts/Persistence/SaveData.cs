using System;

/// <summary>
/// PHASE 6 — Serializable save payload.
///
/// Plain data container written to / read from JSON via <see cref="UnityEngine.JsonUtility"/>.
/// Only public fields are serialized by JsonUtility, so every persisted value is a
/// public field here.
/// </summary>
[Serializable]
public class SaveData
{
    // Player position
    public float posX;
    public float posY;
    public float posZ;

    // Player orientation (yaw only — the character rotates about Y).
    public float rotY;

    // Player stats
    public float health = 100f;
    public float maxHealth = 100f;
    public float mana = 100f;
    public float maxMana = 100f;

    // Progression
    public int score;

    // Metadata
    public string savedAtUtc;
}
