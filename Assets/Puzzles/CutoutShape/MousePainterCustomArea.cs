using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Instead of copying a drawing like with <c>DrawingComparer</c>, this component ensures that the
/// path goes through an area defined in world. The line must go from the start to the end point (or
/// in reverse), and stay between the inside and outside limits.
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

    public UnityEvent OnInvalidPath;
    public UnityEvent OnCompletedPath;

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

        var pathStart = points[0];
        var referenceStartPoint = (Vector2)StartPoint.position;
        var referenceEndPoint = (Vector2)EndPoint.position;
        if (!isTouchingPoint(pathStart, out var referencePointThatStartsPath, referenceStartPoint, referenceEndPoint)) goto invalid;

        foreach (var point in points)
        {
            // Point must be inside the outer limit
            if (!OuterLimit.OverlapPoint(point)) goto invalid;
            // Point must be outside the inner limit
            if (InnerLimit.OverlapPoint(point)) goto invalid;
        }

        var pathEnd = points[^1];
        var expectedPathEndPoint = referencePointThatStartsPath == referenceStartPoint ? referenceEndPoint : referenceStartPoint;
        if (pathLength >= MinPathLength && isTouchingPoint(pathEnd, out _, expectedPathEndPoint))
        {
            OnCompletedPath.Invoke();
            return;
        }

        // Path is valid
        return;

    invalid:
        OnInvalidPath.Invoke();
    }
}
