using UnityEngine;

/// <summary>
/// PHASE 3 — Proximity Reaction.
///
/// Continuously measures the distance to the player and smoothly drives the
/// object's scale and/or material colour based on how close the player is.
/// At/below <see cref="activateRadius"/> the object reaches its "near" state;
/// at/beyond a falloff distance it returns to its "far" state. The blend is
/// eased so the reaction feels organic rather than snapping.
///
/// Uses a per-instance material (MaterialPropertyBlock) so the shared material
/// is never modified.
/// </summary>
public class ProximityEffect : MonoBehaviour
{
    [Header("Detection")]
    [Tooltip("If empty, the object with this tag is located automatically at Start.")]
    [SerializeField] private Transform player;
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Distance at which the object is fully in its 'near' state.")]
    [SerializeField] private float activateRadius = 3f;
    [Tooltip("Extra distance beyond the activate radius over which it eases back to 'far'.")]
    [SerializeField] private float falloff = 4f;

    [Header("Scale Reaction")]
    [SerializeField] private bool affectScale = true;
    [SerializeField] private Vector3 farScale = Vector3.one;
    [SerializeField] private Vector3 nearScale = new Vector3(1.6f, 1.6f, 1.6f);

    [Header("Colour Reaction")]
    [SerializeField] private bool affectColor = true;
    [SerializeField] private Color farColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color nearColor = new Color(0.2f, 0.9f, 0.4f);

    [Header("Smoothing")]
    [SerializeField] private float responseSpeed = 6f;

    private Renderer _renderer;
    private MaterialPropertyBlock _mpb;
    private float _current; // 0 = far, 1 = near
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _renderer = GetComponentInChildren<Renderer>();
        _mpb = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (player == null)
        {
            var go = GameObject.FindGameObjectWithTag(playerTag);
            if (go != null)
                player = go.transform;
        }
    }

    private void Update()
    {
        float target = 0f;
        if (player != null)
        {
            float dist = Vector3.Distance(transform.position, player.position);
            // 1 when within activateRadius, easing to 0 at activateRadius + falloff.
            target = 1f - Mathf.Clamp01((dist - activateRadius) / Mathf.Max(0.0001f, falloff));
        }

        float t = 1f - Mathf.Exp(-responseSpeed * Time.deltaTime);
        _current = Mathf.Lerp(_current, target, t);

        if (affectScale)
            transform.localScale = Vector3.Lerp(farScale, nearScale, _current);

        if (affectColor && _renderer != null)
        {
            Color c = Color.Lerp(farColor, nearColor, _current);
            _renderer.GetPropertyBlock(_mpb);
            // Set both common colour properties so it works on URP Lit and Standard.
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(ColorId, c);
            _renderer.SetPropertyBlock(_mpb);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, activateRadius);
        Gizmos.color = new Color(0.9f, 0.6f, 0.2f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, activateRadius + falloff);
    }
}
