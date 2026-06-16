using System.Collections;
using UnityEngine;

/// <summary>
/// SECTION 6 (Star Wars theme) — Lightsaber Visual Controller.
///
/// Drives the procedurally-built lightsaber rig:
///   * <see cref="Swing"/> animates the <see cref="swingPivot"/> through a quick
///     wind-up → slash → recover arc and enables the blade <see cref="TrailRenderer"/>
///     for the duration, producing a motion-blur swing streak.
///   * On enable the blade "ignites": <see cref="bladeScaler"/> grows from zero to
///     full length so the blade extends out of the hilt.
///
/// It is purely cosmetic and fully null-safe, so the offline single-player scene and
/// the networked sessions both work whether or not the rig is present. Combat scripts
/// call <see cref="Swing"/> at the exact same point they play the swing audio, so the
/// blade arc stays frame-aligned with the MeleeSwing sound.
/// </summary>
public class LightsaberWeapon : MonoBehaviour
{
    [Header("Rig")]
    [Tooltip("Transform rotated during a swing. Defaults to this transform.")]
    [SerializeField] private Transform swingPivot;
    [Tooltip("Trail drawn along the blade while swinging.")]
    [SerializeField] private TrailRenderer bladeTrail;
    [Tooltip("Transform scaled on Y to ignite/extend the blade from the hilt.")]
    [SerializeField] private Transform bladeScaler;

    [Header("Swing Arc (local euler, degrees)")]
    [SerializeField] private Vector3 restEuler = new Vector3(12f, 0f, 8f);
    [SerializeField] private Vector3 windupEuler = new Vector3(-45f, 35f, -55f);
    [SerializeField] private Vector3 followEuler = new Vector3(70f, -45f, 75f);
    [Tooltip("Total seconds for one full swing (wind-up + slash + recover).")]
    [SerializeField] private float swingDuration = 0.34f;

    [Header("Ignition")]
    [SerializeField] private bool igniteOnEnable = true;
    [SerializeField] private float igniteDuration = 0.28f;

    [Header("Audio (optional — used for networked/remote swings)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip swingClip;
    [Range(0f, 1f)][SerializeField] private float swingVolume = 0.6f;

    private Coroutine _swingRoutine;
    private Coroutine _igniteRoutine;
    private float _bladeFullScaleY = 1f;

    private void Reset()
    {
        swingPivot = transform;
    }

    private void Awake()
    {
        if (swingPivot == null) swingPivot = transform;
        if (bladeTrail != null) bladeTrail.emitting = false;
        if (bladeScaler != null) _bladeFullScaleY = bladeScaler.localScale.y;
    }

    private void OnEnable()
    {
        if (swingPivot != null)
            swingPivot.localRotation = Quaternion.Euler(restEuler);

        if (igniteOnEnable && bladeScaler != null)
        {
            if (_igniteRoutine != null) StopCoroutine(_igniteRoutine);
            _igniteRoutine = StartCoroutine(IgniteRoutine());
        }
    }

    private void OnDisable()
    {
        if (bladeTrail != null) bladeTrail.emitting = false;
        _swingRoutine = null;
        _igniteRoutine = null;
    }

    /// <summary>
    /// Plays one swing arc and draws the blade trail. Pass <paramref name="playAudio"/>
    /// = true on remote/networked peers (where the combat script's local audio did not
    /// run) so the swing whoosh stays paired with the visual.
    /// </summary>
    public void Swing(bool playAudio = false)
    {
        if (!isActiveAndEnabled) return;

        if (_swingRoutine != null) StopCoroutine(_swingRoutine);
        _swingRoutine = StartCoroutine(SwingRoutine());

        if (playAudio && audioSource != null && swingClip != null)
            audioSource.PlayOneShot(swingClip, swingVolume);

        // Notify listeners (e.g. CharacterAnimatorDriver) so the body attack animation
        // fires in sync with the blade swing + whoosh, for every caller (player combat,
        // companion, enemy, networked peers).
        Swung?.Invoke();
    }

    /// <summary>Raised each time the saber performs a swing. Used to sync body animation.</summary>
    public event System.Action Swung;

    private IEnumerator SwingRoutine()
    {
        if (bladeTrail != null)
        {
            bladeTrail.Clear();
            bladeTrail.emitting = true;
        }

        Quaternion rest = Quaternion.Euler(restEuler);
        Quaternion windup = Quaternion.Euler(windupEuler);
        Quaternion follow = Quaternion.Euler(followEuler);

        float windTime = Mathf.Max(0.0001f, swingDuration * 0.25f);
        float slashTime = Mathf.Max(0.0001f, swingDuration * 0.45f);
        float recoverTime = Mathf.Max(0.0001f, swingDuration * 0.30f);

        // Wind-up
        float t = 0f;
        while (t < windTime)
        {
            t += Time.deltaTime;
            swingPivot.localRotation = Quaternion.Slerp(rest, windup, t / windTime);
            yield return null;
        }

        // Fast slash (eased)
        t = 0f;
        while (t < slashTime)
        {
            t += Time.deltaTime;
            swingPivot.localRotation = Quaternion.Slerp(windup, follow, Mathf.SmoothStep(0f, 1f, t / slashTime));
            yield return null;
        }

        // Recover to rest
        t = 0f;
        while (t < recoverTime)
        {
            t += Time.deltaTime;
            swingPivot.localRotation = Quaternion.Slerp(follow, rest, t / recoverTime);
            yield return null;
        }

        swingPivot.localRotation = rest;
        if (bladeTrail != null) bladeTrail.emitting = false;
        _swingRoutine = null;
    }

    private IEnumerator IgniteRoutine()
    {
        Vector3 scale = bladeScaler.localScale;
        Vector3 from = new Vector3(scale.x, 0.001f, scale.z);
        Vector3 to = new Vector3(scale.x, _bladeFullScaleY, scale.z);
        bladeScaler.localScale = from;

        float t = 0f;
        while (t < igniteDuration)
        {
            t += Time.deltaTime;
            bladeScaler.localScale = Vector3.Lerp(from, to, t / igniteDuration);
            yield return null;
        }
        bladeScaler.localScale = to;
        _igniteRoutine = null;
    }
}
