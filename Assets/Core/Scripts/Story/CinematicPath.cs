
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;

[ExecuteAlways]
[RequireComponent(typeof(SplineContainer))]
public class CinematicPath : MonoBehaviour
{
    [Header("Spline")]
    [SerializeField] private SplineContainer splineContainer;

    [Header("Terrain Conformity")]
    [SerializeField] private bool followTerrain = true;
    [SerializeField] private float heightOffset = 0.15f;
    [SerializeField, Min(0.1f)] private float sampleSpacing = 0.5f;
    [SerializeField] private LayerMask terrainLayers = ~0;
    [SerializeField] private float raycastHeight = 500f;
    [SerializeField] private float raycastDistance = 1000f;

    [Header("Path Preview")]
    [SerializeField] private bool showPath = true;
    [SerializeField] private Color pathColor = Color.cyan;

    private readonly List<Vector3> sampledPoints = new();

    public IReadOnlyList<Vector3> Points => sampledPoints;

    public float PathLength { get; private set; }

    private void OnEnable()
    {
        GetSplineContainer();
        GeneratePath();
    }

    private void OnValidate()
    {
        GetSplineContainer();
        GeneratePath();
    }

    private void GetSplineContainer()
    {
        if (splineContainer == null)
            splineContainer = GetComponent<SplineContainer>();
    }

    [ContextMenu("Generate Path")]
    public void GeneratePath()
    {
        GetSplineContainer();

        sampledPoints.Clear();
        PathLength = 0f;

        if (splineContainer == null)
            return;

        float estimatedLength = EstimateLength();

        if (estimatedLength <= 0.001f)
            return;

        int sampleCount = Mathf.Max(
            1,
            Mathf.CeilToInt(estimatedLength / sampleSpacing)
        );

        for (int i = 0; i <= sampleCount; i++)
        {
            float t = (float)i / sampleCount;

            float3 splinePosition =
                splineContainer.EvaluatePosition(t);

            Vector3 worldPosition = new Vector3(
                splinePosition.x,
                splinePosition.y,
                splinePosition.z
            );

            if (followTerrain)
                worldPosition = ConformToTerrain(worldPosition);

            if (sampledPoints.Count > 0)
            {
                PathLength += Vector3.Distance(
                    sampledPoints[^1],
                    worldPosition
                );
            }

            sampledPoints.Add(worldPosition);
        }
    }

    private float EstimateLength()
    {
        const int steps = 200;

        float length = 0f;

        Vector3 previous = GetSplinePosition(0f);

        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            Vector3 current = GetSplinePosition(t);

            length += Vector3.Distance(previous, current);
            previous = current;
        }

        return length;
    }

    private Vector3 GetSplinePosition(float t)
    {
        float3 position =
            splineContainer.EvaluatePosition(t);

        return new Vector3(
            position.x,
            position.y,
            position.z
        );
    }

    private Vector3 ConformToTerrain(Vector3 position)
    {
        Vector3 rayOrigin =
            position + Vector3.up * raycastHeight;

        if (Physics.Raycast(
            rayOrigin,
            Vector3.down,
            out RaycastHit hit,
            raycastDistance,
            terrainLayers,
            QueryTriggerInteraction.Ignore))
        {
            position.y = hit.point.y + heightOffset;
        }

        return position;
    }

    public Vector3 GetPointAtDistance(float distance)
    {
        if (sampledPoints.Count == 0)
            return transform.position;

        if (sampledPoints.Count == 1)
            return sampledPoints[0];

        distance = Mathf.Clamp(distance, 0f, PathLength);

        float travelled = 0f;

        for (int i = 1; i < sampledPoints.Count; i++)
        {
            Vector3 start = sampledPoints[i - 1];
            Vector3 end = sampledPoints[i];

            float segmentLength =
                Vector3.Distance(start, end);

            if (travelled + segmentLength >= distance)
            {
                float t = segmentLength > 0.001f
                    ? (distance - travelled) / segmentLength
                    : 0f;

                return Vector3.Lerp(start, end, t);
            }

            travelled += segmentLength;
        }

        return sampledPoints[^1];
    }

    public Vector3 GetDirectionAtDistance(float distance)
    {
        float sampleAhead = Mathf.Min(
            distance + 0.2f,
            PathLength
        );

        float sampleBehind = Mathf.Max(
            distance - 0.2f,
            0f
        );

        return (
            GetPointAtDistance(sampleAhead) -
            GetPointAtDistance(sampleBehind)
        ).normalized;
    }

    private void OnDrawGizmos()
    {
        if (!showPath)
            return;

        if (sampledPoints.Count < 2)
            GeneratePath();

        if (sampledPoints.Count < 2)
            return;

        Gizmos.color = pathColor;

        for (int i = 1; i < sampledPoints.Count; i++)
        {
            Gizmos.DrawLine(
                sampledPoints[i - 1],
                sampledPoints[i]
            );
        }

        Gizmos.DrawSphere(sampledPoints[0], 0.2f);
        Gizmos.DrawSphere(sampledPoints[^1], 0.2f);
    }
}
