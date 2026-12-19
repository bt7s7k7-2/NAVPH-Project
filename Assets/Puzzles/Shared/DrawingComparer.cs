using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

public class DrawingComparer : MonoBehaviour
{
    public LineRenderer Work;
    public LineRenderer Template;
    public float Deviation0;
    public float Deviation100;
    public int ResamplingResolution = 64;
    [Range(0f, 1f)]
    public float PassThreshold = 0.7f;

    [Header("Shape Normalization")]
    [Tooltip("When enabled, compares shapes regardless of drawn size (uniform RMS scale normalization).")]
    public bool NormalizeScale = false;
    [Tooltip("Maximum rotation tolerance in degrees when NormalizeScale is enabled (0 = exact orientation).")]
    [Range(0f, 180f)]
    public float MaxRotationDegrees = 0f;
    [Tooltip("Minimum stroke length required before a drawing can match when NormalizeScale is enabled.")]
    public float MinWorkLength = 0.08f;

    public UnityEvent<string> OnDebugOutput;
    public UnityEvent<float> OnComparison;
    public UnityEvent OnPassed;
    public UnityEvent OnFailed;

    public float LastPrecision { get; private set; }
    public float LastDeviation { get; private set; }

    public readonly struct NormalizedDrawing
    {
        public readonly List<Vector2> Points;
        public readonly float Length;
        public readonly float Scale;

        public NormalizedDrawing(List<Vector2> points, float length, float scale = 1f)
        {
            Points = points;
            Length = length;
            Scale = scale;
        }

        public static NormalizedDrawing From(LineRenderer source, int resamplingResolution, bool normalizeScale = false)
        {
            var pointCount = source.positionCount;
            var points = new Vector3[pointCount];
            source.GetPositions(points);
            return From(points, resamplingResolution, normalizeScale);
        }

        public static float GetPathLength(Vector3[] points)
        {
            float length = 0.0f;

            for (int i = 0; i < points.Length - 1; i++)
            {
                length += Vector2.Distance(points[i], points[i + 1]);
            }

            return length;
        }

        public static NormalizedDrawing From(Vector3[] points, int resamplingResolution, bool normalizeScale = false)
        {
            var samples = new List<Vector2>(Mathf.Max(0, resamplingResolution));
            if (points == null || points.Length < 2 || resamplingResolution < 2)
            {
                return new NormalizedDrawing(samples, 0.0f, 0.0f);
            }

            var length = GetPathLength(points);

            if (length <= 1e-5f)
            {
                return new NormalizedDrawing(samples, 0.0f, 0.0f);
            }

            float distancePerSample = length / (resamplingResolution - 1);
            float accumulated = 0.0f;
            int currentSegment = 0;

            samples.Add(new Vector2(points[0].x, points[0].y));

            for (int sampleIndex = 1; sampleIndex < resamplingResolution - 1; sampleIndex++)
            {
                float targetDistance = sampleIndex * distancePerSample;

                while (currentSegment < points.Length - 1)
                {
                    var segStart = new Vector2(points[currentSegment].x, points[currentSegment].y);
                    var segEnd = new Vector2(points[currentSegment + 1].x, points[currentSegment + 1].y);
                    float segLen = Vector2.Distance(segStart, segEnd);

                    if (accumulated + segLen >= targetDistance && segLen > 1e-6f)
                    {
                        float t = (targetDistance - accumulated) / segLen;
                        samples.Add(Vector2.Lerp(segStart, segEnd, t));
                        break;
                    }

                    accumulated += segLen;
                    currentSegment++;
                }

                if (samples.Count <= sampleIndex)
                {
                    var last = points[^1];
                    samples.Add(new Vector2(last.x, last.y));
                }
            }

            var endPoint = points[^1];
            samples.Add(new Vector2(endPoint.x, endPoint.y));

            // Center around centroid
            Vector2 center = Vector2.zero;
            for (int i = 0; i < samples.Count; i++)
            {
                center += samples[i];
            }
            center /= samples.Count;

            float sumSq = 0.0f;
            for (int i = 0; i < samples.Count; i++)
            {
                samples[i] -= center;
                sumSq += samples[i].sqrMagnitude;
            }

            float rmsRadius = Mathf.Sqrt(sumSq / samples.Count);
            if (normalizeScale)
            {
                if (rmsRadius <= 1e-5f)
                {
                    return new NormalizedDrawing(new List<Vector2>(), length, 0.0f);
                }

                float invScale = 1.0f / rmsRadius;
                for (int i = 0; i < samples.Count; i++)
                {
                    samples[i] *= invScale;
                }
            }

            return new NormalizedDrawing(samples, length, rmsRadius);
        }
    }

    public void PerformComparison()
    {
        if (Work == null || Template == null || Work.positionCount < 2 || Template.positionCount < 2)
        {
            LastPrecision = 0.0f;
            LastDeviation = float.MaxValue;
            return;
        }

        var work = NormalizedDrawing.From(Work, ResamplingResolution, NormalizeScale);
        var template = NormalizedDrawing.From(Template, ResamplingResolution, NormalizeScale);

        if (work.Points.Count == 0 || template.Points.Count == 0 ||
            (NormalizeScale && work.Length < MinWorkLength))
        {
            LastPrecision = 0.0f;
            LastDeviation = float.MaxValue;
            return;
        }

        float deviation;
        if (NormalizeScale)
        {
            float maxRad = MaxRotationDegrees * Mathf.Deg2Rad;
            bool isClosedLoop = template.Points.Count > 4 &&
                                Vector2.Distance(template.Points[0], template.Points[^1]) < 0.35f;

            if (isClosedLoop)
            {
                // For closed loops (like a circle), allow starting anywhere along the loop
                deviation = float.MaxValue;
                int step = Mathf.Max(1, template.Points.Count / 16);
                for (int shift = 0; shift < template.Points.Count; shift += step)
                {
                    float fwd = ComputeAlignedRmse(work.Points, template.Points, false, maxRad, shift);
                    float rev = ComputeAlignedRmse(work.Points, template.Points, true, maxRad, shift);
                    deviation = Mathf.Min(deviation, Mathf.Min(fwd, rev));
                }
            }
            else
            {
                float forward = ComputeAlignedRmse(work.Points, template.Points, false, maxRad, 0);
                float reverse = ComputeAlignedRmse(work.Points, template.Points, true, maxRad, 0);
                deviation = Mathf.Min(forward, reverse);
            }
        }
        else
        {
            float forward = Mathf.Sqrt(work.Points.Zip(template.Points, (a, b) => (a - b).sqrMagnitude).Sum());
            float reverse = Mathf.Sqrt(work.Points.AsEnumerable().Reverse().Zip(template.Points, (a, b) => (a - b).sqrMagnitude).Sum());
            deviation = Mathf.Min(forward, reverse);
        }

        LastDeviation = deviation;
        float precision = Mathf.InverseLerp(Deviation0, Deviation100, deviation);
        LastPrecision = precision;
        OnComparison.Invoke(precision);

        if (NormalizeScale)
        {
            OnDebugOutput.Invoke($"Match: {precision * 100.0f:F0}% (RMSE: {deviation:F2})");
        }
        else
        {
            OnDebugOutput.Invoke($"Deviation: {deviation * (Math.Abs(work.Length - template.Length) + 1.0f)}, Precision: {precision * 100.0f:F2}%");
        }
    }

    private static float ComputeAlignedRmse(List<Vector2> work, List<Vector2> template, bool reverseWork, float maxRotationRad, int templateShift = 0)
    {
        int count = Mathf.Min(work.Count, template.Count);
        if (count == 0)
        {
            return float.MaxValue;
        }

        float angle = 0.0f;
        if (maxRotationRad > 1e-5f)
        {
            // Closed-form 2D Procrustes optimal rotation angle maximizing dot(R(theta)*a, b)
            float sumDot = 0.0f;
            float sumCross = 0.0f;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = reverseWork ? work[count - 1 - i] : work[i];
                Vector2 b = template[(i + templateShift) % count];
                sumDot += a.x * b.x + a.y * b.y;
                sumCross += a.x * b.y - a.y * b.x;
            }

            if (Mathf.Abs(sumDot) > 1e-6f || Mathf.Abs(sumCross) > 1e-6f)
            {
                angle = Mathf.Clamp(Mathf.Atan2(sumCross, sumDot), -maxRotationRad, maxRotationRad);
            }
        }

        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        float sumSqDist = 0.0f;

        for (int i = 0; i < count; i++)
        {
            Vector2 a = reverseWork ? work[count - 1 - i] : work[i];
            Vector2 b = template[(i + templateShift) % count];

            float rx = a.x * cos - a.y * sin;
            float ry = a.x * sin + a.y * cos;
            float dx = rx - b.x;
            float dy = ry - b.y;
            sumSqDist += dx * dx + dy * dy;
        }

        return Mathf.Sqrt(sumSqDist / count);
    }

    public void EvaluateFinal()
    {
        PerformComparison();
        if (LastPrecision >= PassThreshold)
        {
            OnPassed.Invoke();
        }
        else
        {
            OnFailed.Invoke();
        }
    }
}
