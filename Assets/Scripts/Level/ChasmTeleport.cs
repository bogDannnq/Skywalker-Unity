using UnityEngine;

/// <summary>
/// PHASE 1 — Chasm Teleport Trigger.
///
/// Place this on a trigger volume at the bottom of a pit / chasm. When the
/// player falls into it, the player is instantly and safely returned to a
/// designated spawn point.
///
/// Works with a <see cref="CharacterController"/>-based player (the controller
/// is briefly disabled while repositioning so it does not fight the teleport)
/// and with a <see cref="Rigidbody"/>-based player (velocities are zeroed).
/// </summary>
[RequireComponent(typeof(Collider))]
public class ChasmTeleport : MonoBehaviour
{
    [Header("Detection")]
    [Tooltip("Only objects with this tag are teleported.")]
    [SerializeField] private string playerTag = "Player";

    [Header("Respawn")]
    [Tooltip("Where the player is sent when they fall in. If empty, the fallback position is used.")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("Used only when no Spawn Point transform is assigned.")]
    [SerializeField] private Vector3 fallbackSpawnPosition = new Vector3(0f, 1.5f, 0f);

    /// <summary>Ensures the collider behaves as a trigger when the component is added.</summary>
    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag))
            return;

        TeleportToSpawn(other.transform);
    }

    /// <summary>
    /// Repositions the player root to the spawn point, handling both
    /// CharacterController and Rigidbody driven players cleanly.
    /// </summary>
    private void TeleportToSpawn(Transform playerTransform)
    {
        Transform root = playerTransform.root;

        Vector3 targetPosition = spawnPoint != null ? spawnPoint.position : fallbackSpawnPosition;
        Quaternion targetRotation = spawnPoint != null ? spawnPoint.rotation : root.rotation;

        var controller = root.GetComponent<CharacterController>();
        var body = root.GetComponent<Rigidbody>();

        // Disable the CharacterController so it doesn't immediately overwrite the new position.
        if (controller != null)
            controller.enabled = false;

        root.SetPositionAndRotation(targetPosition, targetRotation);

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        if (controller != null)
            controller.enabled = true;

        Debug.Log($"[ChasmTeleport] Player fell into the chasm and was returned to {targetPosition}.", this);
    }
}
