using UnityEngine;

/// <summary>
/// Bridges the gap for imported character rigs whose bind pose is authored on a
/// different up-axis (e.g. Source/ValveBiped models authored Z-up, like Anakin).
///
/// Such a model needs two different local transforms:
///   * In the Editor (not playing) the Animator does not run, so the mesh shows its
///     raw bind pose. A compensating <see cref="editPreviewRotation"/> is baked into
///     the saved scene so the character previews upright while editing.
///   * At runtime the Humanoid Avatar (rebuilt to a correct Y-up T-pose) stands the
///     character up itself, so the model must sit at its neutral
///     <see cref="runtimeLocalPosition"/> / <see cref="runtimeLocalRotation"/>.
///
/// This component simply applies the runtime transform in <see cref="Awake"/> (before
/// the Animator's first update, so there is no visible pop). It is a no-op cosmetic
/// helper and never touches gameplay state.
/// </summary>
[DefaultExecutionOrder(-100)]
public class StandUprightAtRuntime : MonoBehaviour
{
    [Tooltip("Local position to apply at runtime (when the Avatar drives the standing pose).")]
    [SerializeField] private Vector3 runtimeLocalPosition = Vector3.zero;
    [Tooltip("Local rotation (euler) to apply at runtime.")]
    [SerializeField] private Vector3 runtimeLocalEuler = Vector3.zero;

    private void Awake()
    {
        transform.localPosition = runtimeLocalPosition;
        transform.localRotation = Quaternion.Euler(runtimeLocalEuler);
    }
}
