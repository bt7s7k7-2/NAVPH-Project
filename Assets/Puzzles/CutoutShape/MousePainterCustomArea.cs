using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Instead of copying a drawing like with <c>DrawingComparer</c>, this component ensures that the
/// path goes through an area defined in world. The player can start anywhere along the edge band
/// between the inside and outside limits and complete by sewing around the ear.
/// </summary>
public class MousePainterCustomArea : MonoBehaviour
{
    public Collider2D InnerLimit;
    public Collider2D OuterLimit;
    public Transform StartPoint;
    public Transform EndPoint;
    public float MaxPointDistance;
    public float MinPathLength;
    public LineRenderer Path;
    public Transform DebugIndicator;

    [Header("Forgiveness")]
    [Tooltip("Scales OuterLimit slightly outward to widen the allowed sewing band.")]
    public float OuterLimitScale = 1.08f;
    [Tooltip("Scales InnerLimit slightly inward to widen the allowed sewing band.")]
    public float InnerLimitScale = 0.90f;
    [Tooltip("Fraction of the ear's 360-degree perimeter that must be covered when starting anywhere (0.94 = 23 of 24 sectors, leaving only the bottom gap).")]
    [Range(0.5f, 1.0f)]
    public float RequiredPerimeterCoverage = 0.94f;

    public UnityEvent OnInvalidPath;
    public UnityEvent OnCompletedPath;

    public string BottomGapFailMessage = "Leave the bottom open! Pin needs it to fill the ear.";

    private CutoutShape _cutoutShape;

    private void Awake()
    {
        _cutoutShape = FindAnyObjectByType<CutoutShape>();
        if (OuterLimit != null && !Mathf.Approximately(OuterLimitScale, 1f))
        {
            OuterLimit.transform.localScale *= OuterLimitScale;
        }
        if (InnerLimit != null && !Mathf.Approximately(InnerLimitScale, 1f))
        {
            InnerLimit.transform.localScale *= InnerLimitScale;
        }
    }

    public void TestPath()
    {
        bool isTouchingPoint(Vector2 query, out Vector2 closestPoint, params Vector2[] possiblePoints)
        {
            foreach (var point in possiblePoints)
            {
                if (Vector2.Distance(query, point) <= MaxPointDistance)
                {
                    closestPoint = point;
                    return true;
                }
            }

            closestPoint = default;
            return false;
        }

        Vector2? invalidPoint = null;
        var pointCount = Path.positionCount;
        if (pointCount == 0) goto invalid;

        var points = new Vector3[pointCount];
        Path.GetPositions(points);

        var pathLength = DrawingComparer.NormalizedDrawing.GetPathLength(points);

        for (int i = 0; i < points.Length; i++)
        {
            points[i] = Path.transform.TransformPoint(points[i]);
        }

        if (DebugIndicator != null) DebugIndicator.position = points[^1];

        foreach (var point in points)
        {
            // Point must be inside the outer limit
            if (!OuterLimit.OverlapPoint(point)) { invalidPoint = point; goto invalid; }
            // Point must be outside the inner limit
            if (InnerLimit.OverlapPoint(point)) { invalidPoint = point; goto invalid; }
        }

        if (pathLength >= MinPathLength)
        {
            // 1. Original corner-to-corner completion (if started near StartPoint/EndPoint)
            if (StartPoint != null && EndPoint != null)
            {
                var referenceStartPoint = (Vector2)StartPoint.position;
                var referenceEndPoint = (Vector2)EndPoint.position;
                if (isTouchingPoint(points[0], out var startedAt, referenceStartPoint, referenceEndPoint))
                {
                    var expectedEnd = startedAt == referenceStartPoint ? referenceEndPoint : referenceStartPoint;
                    if (isTouchingPoint(points[^1], out _, expectedEnd))
                    {
                        OnCompletedPath.Invoke();
                        return;
                    }
                }
            }

            // 2. Start-anywhere completion: cover enough of the ear's perimeter around its center
            const int sectorCount = 24;
            int visitedMask = 0;
            Vector2 center = InnerLimit != null ? (Vector2)InnerLimit.bounds.center : (Vector2)OuterLimit.bounds.center;
            foreach (var point in points)
            {
                Vector2 dir = (Vector2)point - center;
                if (dir.sqrMagnitude < 0.0001f) continue;
                float angle = Mathf.Atan2(dir.y, dir.x); // -pi .. pi
                float norm = (angle + Mathf.PI) / (2f * Mathf.PI);
                int sector = Mathf.Clamp(Mathf.FloorToInt(norm * sectorCount), 0, sectorCount - 1);
                visitedMask |= 1 << sector;
            }

            int visitedCount = 0;
            for (int s = 0; s < sectorCount; s++)
            {
                if ((visitedMask & (1 << s)) != 0) visitedCount++;
            }

            int requiredSectors = Mathf.Clamp(Mathf.CeilToInt(sectorCount * RequiredPerimeterCoverage), 1, sectorCount);
            if (visitedCount >= requiredSectors)
            {
                OnCompletedPath.Invoke();
                return;
            }
        }

        // Path is valid so far
        return;

    invalid:
        OnInvalidPath.Invoke();
        if (invalidPoint.HasValue && IsInBottomGap(invalidPoint.Value) && _cutoutShape != null)
        {
            _cutoutShape.SetSewingFailedReason(BottomGapFailMessage);
        }
    }

    private bool IsInBottomGap(Vector2 point)
    {
        if (StartPoint == null || EndPoint == null) return false;
        Vector2 a = StartPoint.position;
        Vector2 b = EndPoint.position;
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lenSq) : 0.5f;
        Vector2 closest = a + ab * t;
        return Vector2.Distance(point, closest) <= 0.35f;
    }
}
