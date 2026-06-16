using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// PHASE 1 — Obstacle Course Trigger (Falling Hazard Cubes).
///
/// Put this on a trigger volume covering the obstacle-course area. The hazard
/// spawn region is defined by two marker transforms, Point A and Point B, which
/// form the opposite corners of a rectangle on the XZ plane. While the player is
/// inside the trigger, hazard cubes rain down from above that rectangle at a
/// configurable rate.
///
/// If no hazard prefab is supplied, solid physics cubes are generated at runtime,
/// so the system works out-of-the-box with zero asset setup.
/// </summary>
[RequireComponent(typeof(Collider))]
public class FallingCubesTrigger : MonoBehaviour
{
    [Header("Detection")]
    [Tooltip("Only objects with this tag start the hazard spawning.")]
    [SerializeField] private string playerTag = "Player";

    [Header("Spawn Area (corners A and B)")]
    [Tooltip("First corner of the spawn rectangle (Point A).")]
    [SerializeField] private Transform pointA;
    [Tooltip("Opposite corner of the spawn rectangle (Point B).")]
    [SerializeField] private Transform pointB;
    [Tooltip("How high above the corners the cubes spawn.")]
    [SerializeField] private float spawnHeight = 8f;

    [Header("Hazard Cubes")]
    [Tooltip("Optional prefab to spawn. If empty, primitive cubes are created at runtime.")]
    [SerializeField] private GameObject hazardPrefab;
    [Tooltip("Seconds between cube spawns while the player is inside.")]
    [SerializeField] private float spawnInterval = 0.5f;
    [Tooltip("Maximum number of live cubes at once.")]
    [SerializeField] private int maxLiveCubes = 25;
    [Tooltip("How long each cube survives before being destroyed.")]
    [SerializeField] private float cubeLifetime = 6f;
    [Tooltip("Scale of generated primitive cubes (ignored when a prefab is used).")]
    [SerializeField] private Vector3 cubeSize = Vector3.one;
    [Tooltip("Physics mass of generated primitive cubes (ignored when a prefab supplies its own Rigidbody).")]
    [SerializeField] private float cubeMass = 2f;

    private Coroutine _spawnRoutine;
    private readonly List<GameObject> _liveCubes = new List<GameObject>();
    private Material _hazardMaterial;

    /// <summary>Creates (once) a dedicated material for generated hazard cubes so the
    /// shared/default material is never mutated.</summary>
    private Material GetHazardMaterial()
    {
        if (_hazardMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _hazardMaterial = new Material(shader) { name = "M_HazardCube" };
            var c = new Color(0.85f, 0.2f, 0.15f);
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

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag))
            return;

        if (_spawnRoutine == null)
            _spawnRoutine = StartCoroutine(SpawnLoop());
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag))
            return;

        if (_spawnRoutine != null)
        {
            StopCoroutine(_spawnRoutine);
            _spawnRoutine = null;
        }
    }

    private IEnumerator SpawnLoop()
    {
        var wait = new WaitForSeconds(spawnInterval);
        while (true)
        {
            PruneDestroyedCubes();

            if (_liveCubes.Count < maxLiveCubes)
                SpawnCube();

            yield return wait;
        }
    }

    private void SpawnCube()
    {
        Vector3 position = GetRandomSpawnPosition();

        GameObject cube;
        if (hazardPrefab != null)
        {
            cube = Instantiate(hazardPrefab, position, Random.rotation);
        }
        else
        {
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "HazardCube";
            cube.transform.position = position;
            cube.transform.rotation = Random.rotation;
            cube.transform.localScale = cubeSize;

            var renderer = cube.GetComponent<Renderer>();
            if (renderer != null)
                renderer.material = GetHazardMaterial();
        }

        var body = cube.GetComponent<Rigidbody>();
        if (body == null)
            body = cube.AddComponent<Rigidbody>();
        body.mass = cubeMass;

        _liveCubes.Add(cube);
        Destroy(cube, cubeLifetime);
    }

    private Vector3 GetRandomSpawnPosition()
    {
        Vector3 a = pointA != null ? pointA.position : transform.position - Vector3.one;
        Vector3 b = pointB != null ? pointB.position : transform.position + Vector3.one;

        float x = Random.Range(Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x));
        float z = Random.Range(Mathf.Min(a.z, b.z), Mathf.Max(a.z, b.z));
        float y = Mathf.Max(a.y, b.y) + spawnHeight;

        return new Vector3(x, y, z);
    }

    private void PruneDestroyedCubes()
    {
        _liveCubes.RemoveAll(c => c == null);
    }

    private void OnDrawGizmosSelected()
    {
        if (pointA == null || pointB == null)
            return;

        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Vector3 center = (pointA.position + pointB.position) * 0.5f + Vector3.up * spawnHeight;
        Vector3 size = new Vector3(
            Mathf.Abs(pointA.position.x - pointB.position.x),
            0.2f,
            Mathf.Abs(pointA.position.z - pointB.position.z));
        Gizmos.DrawWireCube(center, size);
    }
}
