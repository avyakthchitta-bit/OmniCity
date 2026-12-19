
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.Rendering;
using Unity.Mathematics;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(MeshCollider))]
public class RoadGenerator : MonoBehaviour
{
    [Header("Spline")]
    [SerializeField] private SplineContainer splineContainer;

    [Header("Road Settings")]
    [SerializeField] private float roadWidth = 8f;
    [SerializeField] private float terrainOffset = 0.15f;

    [Header("Terrain Conformity")]
    [Tooltip("Maximum approximate distance between road samples.")]
    [SerializeField, Min(0.25f)]
    private float sampleSpacing = 1.5f;

    [Tooltip("Number of vertices across the road width.")]
    [SerializeField, Min(1)]
    private int widthSegments = 8;

    [Tooltip("Accuracy of the spline length estimation.")]
    [SerializeField, Min(32)]
    private int lengthEstimationSteps = 500;

    private MeshFilter meshFilter;
    private MeshCollider meshCollider;

    private readonly List<Terrain> terrains = new();

    private int lastSplineHash = int.MinValue;
    private bool warnedMissingTerrain;

    private struct RoadSample
    {
        public float t;
        public float distance;
        public Vector3 center;
        public Vector3 right;
    }

    private void OnEnable()
    {
        GetComponents();
        lastSplineHash = int.MinValue;

        if (Application.isPlaying)
            GenerateRoad();
    }

    private void OnDisable()
    {
        // Keep generated mesh when disabling.
    }

    private void Update()
    {
        if (Application.isPlaying) return;
        if (splineContainer == null) return;

        int currentHash = CalculateSplineHash();

        if (currentHash != lastSplineHash)
            GenerateRoad();
    }

    private void GetComponents()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshCollider = GetComponent<MeshCollider>();
    }

    private void FindTerrains()
    {
        terrains.Clear();
        terrains.AddRange(FindObjectsByType<Terrain>());
    }

    private Vector3 EvaluateWorldPosition(float t)
    {
        float3 position =
            splineContainer.EvaluatePosition(t);

        return new Vector3(
            position.x,
            position.y,
            position.z
        );
    }

    private Vector3 EvaluateWorldTangent(float t)
    {
        float3 tangent =
            splineContainer.EvaluateTangent(t);

        return new Vector3(
            tangent.x,
            tangent.y,
            tangent.z
        );
    }

    private int CalculateSplineHash()
    {
        unchecked
        {
            int hash = 17;

            hash = hash * 31 + roadWidth.GetHashCode();
            hash = hash * 31 + terrainOffset.GetHashCode();
            hash = hash * 31 + sampleSpacing.GetHashCode();
            hash = hash * 31 + widthSegments.GetHashCode();
            hash = hash * 31 + lengthEstimationSteps.GetHashCode();

            if (splineContainer == null)
                return hash;

            int samples = Mathf.Max(32, lengthEstimationSteps);

            for (int i = 0; i <= samples; i++)
            {
                float t = (float)i / samples;

                hash = hash * 31 +
                    EvaluateWorldPosition(t).GetHashCode();

                hash = hash * 31 +
                    EvaluateWorldTangent(t).GetHashCode();
            }

            return hash;
        }
    }

    private List<float> BuildDistanceSamples()
    {
        int lookupSteps = Mathf.Max(32, lengthEstimationSteps);

        List<float> lookupT = new();
        List<float> cumulativeDistance = new();

        Vector3 previousPosition = EvaluateWorldPosition(0f);

        lookupT.Add(0f);
        cumulativeDistance.Add(0f);

        float totalLength = 0f;

        for (int i = 1; i <= lookupSteps; i++)
        {
            float t = (float)i / lookupSteps;

            Vector3 position = EvaluateWorldPosition(t);

            totalLength += Vector3.Distance(
                previousPosition,
                position
            );

            lookupT.Add(t);
            cumulativeDistance.Add(totalLength);

            previousPosition = position;
        }

        List<float> sampleTs = new();

        if (totalLength <= 0.001f)
        {
            sampleTs.Add(0f);
            sampleTs.Add(1f);
            return sampleTs;
        }

        float spacing = Mathf.Max(0.25f, sampleSpacing);

        int segmentCount = Mathf.Max(
            1,
            Mathf.CeilToInt(totalLength / spacing)
        );

        for (int i = 0; i <= segmentCount; i++)
        {
            float targetDistance =
                totalLength * i / segmentCount;

            int lookupIndex = 0;

            while (
                lookupIndex < cumulativeDistance.Count - 2 &&
                cumulativeDistance[lookupIndex + 1] < targetDistance
            )
            {
                lookupIndex++;
            }

            float startDistance =
                cumulativeDistance[lookupIndex];

            float endDistance =
                cumulativeDistance[lookupIndex + 1];

            float range = endDistance - startDistance;

            float interpolation = range > 0.0001f
                ? (targetDistance - startDistance) / range
                : 0f;

            float t = Mathf.Lerp(
                lookupT[lookupIndex],
                lookupT[lookupIndex + 1],
                interpolation
            );

            sampleTs.Add(t);
        }

        return sampleTs;
    }

    private List<RoadSample> BuildRoadSamples(
        List<float> sampleTs
    )
    {
        List<RoadSample> samples = new();

        float distance = 0f;
        Vector3 previousCenter = Vector3.zero;

        for (int i = 0; i < sampleTs.Count; i++)
        {
            float t = sampleTs[i];

            Vector3 center = EvaluateWorldPosition(t);

            if (i > 0)
            {
                distance += Vector3.Distance(
                    previousCenter,
                    center
                );
            }

            Vector3 tangent = EvaluateWorldTangent(t);

            tangent = Vector3.ProjectOnPlane(
                tangent,
                Vector3.up
            ).normalized;

            if (tangent.sqrMagnitude < 0.001f)
                tangent = Vector3.forward;

            Vector3 right =
                Vector3.Cross(Vector3.up, tangent).normalized;

            samples.Add(new RoadSample
            {
                t = t,
                distance = distance,
                center = center,
                right = right
            });

            previousCenter = center;
        }

        return samples;
    }

    [ContextMenu("Generate Road")]
    public void GenerateRoad()
    {
        if (meshFilter == null || meshCollider == null)
            GetComponents();

        if (splineContainer == null) return;
        if (roadWidth <= 0f) return;

        FindTerrains();
        warnedMissingTerrain = false;

        List<float> sampleTs = BuildDistanceSamples();

        List<RoadSample> roadSamples =
            BuildRoadSamples(sampleTs);

        int segments = roadSamples.Count - 1;
        int columns = Mathf.Max(1, widthSegments);
        int verticesPerRow = columns + 1;

        if (segments < 1) return;

        List<Vector3> vertices = new();
        List<int> triangles = new();
        List<Vector2> uvs = new();

        vertices.Capacity =
            roadSamples.Count * verticesPerRow;

        triangles.Capacity =
            segments * columns * 6;

        uvs.Capacity =
            roadSamples.Count * verticesPerRow;

        // Generate vertices across the entire road width.
        for (int i = 0; i < roadSamples.Count; i++)
        {
            RoadSample sample = roadSamples[i];

            for (int j = 0; j <= columns; j++)
            {
                float widthT = (float)j / columns;

                Vector3 worldPosition =
                    sample.center +
                    sample.right *
                    ((widthT - 0.5f) * roadWidth);

                worldPosition.y =
                    GetTerrainHeight(worldPosition) +
                    terrainOffset;

                vertices.Add(
                    transform.InverseTransformPoint(worldPosition)
                );

                float uvY = sample.distance / 8f;

                uvs.Add(new Vector2(widthT, uvY));
            }
        }

        // Connect adjacent rows of vertices.
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                int a = i * verticesPerRow + j;
                int b = a + 1;
                int c = a + verticesPerRow;
                int d = c + 1;

                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);

                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }

        Mesh roadMesh = new Mesh
        {
            name = "Generated Road (Auto)",
            indexFormat = vertices.Count > 65535
                ? IndexFormat.UInt32
                : IndexFormat.UInt16,
            hideFlags = HideFlags.DontSave
        };

        roadMesh.SetVertices(vertices);
        roadMesh.SetTriangles(triangles, 0);
        roadMesh.SetUVs(0, uvs);
        roadMesh.RecalculateNormals();
        roadMesh.RecalculateBounds();

        Mesh oldMesh = meshFilter.sharedMesh;

        meshCollider.sharedMesh = null;
        meshFilter.sharedMesh = roadMesh;
        meshCollider.sharedMesh = roadMesh;

        if (oldMesh != null &&
            oldMesh != roadMesh &&
            oldMesh.name == "Generated Road (Auto)" &&
            (oldMesh.hideFlags & HideFlags.DontSave) != 0)
        {
            if (Application.isPlaying)
                Destroy(oldMesh);
            else
                DestroyImmediate(oldMesh);
        }

        lastSplineHash = CalculateSplineHash();

        Debug.Log(
            $"[RoadGenerator] Road generated: " +
            $"{segments} longitudinal segments, " +
            $"{columns} width segments, " +
            $"{vertices.Count} vertices."
        );
    }

    private float GetTerrainHeight(Vector3 worldPosition)
    {
        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
                continue;

            Vector3 terrainPosition =
                terrain.transform.position;

            Vector3 terrainSize =
                terrain.terrainData.size;

            bool inside =
                worldPosition.x >= terrainPosition.x &&
                worldPosition.x <= terrainPosition.x + terrainSize.x &&
                worldPosition.z >= terrainPosition.z &&
                worldPosition.z <= terrainPosition.z + terrainSize.z;

            if (inside)
                return terrain.SampleHeight(worldPosition);
        }

        if (!warnedMissingTerrain)
        {
            Debug.LogWarning(
                "[RoadGenerator] Some road points are outside all terrain tiles."
            );

            warnedMissingTerrain = true;
        }

        return worldPosition.y;
    }
}
