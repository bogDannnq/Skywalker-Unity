using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// PHASE 3 — Endless Obstacle Spawner.
///
/// Repeatedly instantiates hazard prefabs at random positions within a circular
/// radius around this spawner (optionally raining them down from a height). A
/// live-count cap and per-object lifetime keep the scene from filling up.
///
/// If no prefab is assigned, primitive sphere hazards are generated at runtime,
/// so it works with zero setup.
/// </summary>
public class EndlessObstacleSpawner : MonoBehaviour
{
    [Header("Spawn Timing")]
    [Tooltip("Seconds between spawns.")]
    [SerializeField] private float spawnInterval = 1f;
    [Tooltip("Start spawning automatically on Start().")]
    [SerializeField] private bool autoStart = true;

    [Header("Spawn Area")]
    [Tooltip("Radius of the circular spawn area (XZ plane) around this object.")]
    [SerializeField] private float radius = 6f;
    [Tooltip("Height above the spawner that hazards appear at.")]
    [SerializeField] private float spawnHeight = 7f;

    [Header("Hazard")]
    [Tooltip("Optional prefab. If empty, primitive spheres are generated.")]
    [SerializeField] private GameObject hazardPrefab;
    [Tooltip("Max number of live hazards at once.")]
    [SerializeField] private int maxLive = 20;
    [Tooltip("Seconds each hazard survives before being destroyed.")]
    [SerializeField] private float lifetime = 6f;
    [Tooltip("Scale of generated primitive hazards.")]
    [SerializeField] private float generatedSize = 0.8f;
    [Tooltip("Mass for generated primitive hazards.")]
    [SerializeField] private float generatedMass = 1.5f;

    private Coroutine _routine;
    private readonly List<GameObject> _live = new List<GameObject>();
    private Material _hazardMaterial;

    private void Start()
    {
        if (autoStart)
            StartSpawning();
    }

    public void StartSpawning()
    {
        if (_routine == null)
            _routine = StartCoroutine(SpawnLoop());
    }

    public void StopSpawning()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
    }

    private IEnumerator SpawnLoop()
    {
        var wait = new WaitForSeconds(spawnInterval);
        while (true)
        {
            _live.RemoveAll(o => o == null);
            if (_live.Count < maxLive)
                Spawn();
            yield return wait;
        }
    }

    private void Spawn()
    {
        Vector2 circle = Random.insideUnitCircle * radius;
        Vector3 pos = transform.position + new Vector3(circle.x, spawnHeight, circle.y);

        GameObject obj;
        if (hazardPrefab != null)
        {
            obj = Instantiate(hazardPrefab, pos, Random.rotation);
        }
        else
        {
            obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = "Hazard";
            obj.transform.position = pos;
            obj.transform.localScale = Vector3.one * generatedSize;
            var rend = obj.GetComponent<Renderer>();
            if (rend != null)
                rend.material = GetHazardMaterial();
        }

        var body = obj.GetComponent<Rigidbody>();
        if (body == null)
            body = obj.AddComponent<Rigidbody>();
        body.mass = generatedMass;

        _live.Add(obj);
        Destroy(obj, lifetime);
    }

    private Material GetHazardMaterial()
    {
        if (_hazardMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _hazardMaterial = new Material(shader) { name = "M_SpawnerHazard" };
            var c = new Color(0.95f, 0.6f, 0.1f);
            _hazardMaterial.color = c;
            if (_hazardMaterial.HasProperty("_BaseColor"))
                _hazardMaterial.SetColor("_BaseColor", c);
        }
        return _hazardMaterial;
    }

    private void OnDestroy()
    {
        if (_hazardMaterial != null)
            Destroy(_hazardMaterial);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.95f, 0.6f, 0.1f, 0.5f);
        Vector3 center = transform.position + Vector3.up * spawnHeight;
        const int seg = 32;
        Vector3 prev = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= seg; i++)
        {
            float a = (i / (float)seg) * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
