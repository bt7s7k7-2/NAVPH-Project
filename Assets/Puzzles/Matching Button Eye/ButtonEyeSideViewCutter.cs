using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Side-view string-cutting phase of the Matching Button Eye puzzle.
/// Uses the layered sprites (plush_2_side, eye_lines, eye_side, cut_line_1/2/3, cut_lines_fallen).
/// The 3 small lines in the middle are the button lines to cut; cutting each one reveals its
/// cut_line sprite, and once all 3 are cut they switch to cut_lines_fallen hanging down.
/// Cutting any of the other outer lines triggers the rope-loosening crush failure.
/// </summary>
public class ButtonEyeSideViewCutter : MonoBehaviour
{
    [Serializable]
    public class CutLineZone
    {
        public string Name = "Line";
        [Tooltip("True for the 3 small middle lines that must be cut. False for outer/rope lines that crush the player if cut.")]
        public bool ConnectsToButton = true;
        [Tooltip("Optional SpriteRenderer shown while this line is intact.")]
        public SpriteRenderer UncutSpriteRenderer;
        [Tooltip("Optional SpriteRenderer (inner_line_1/2/3_cut) shown when this line is cut.")]
        public SpriteRenderer CutSpriteRenderer;
        [Tooltip("Polyline points in local space matching the drawn line on eye_lines.png (1920x1080 @ 100 PPU).")]
        public Vector2[] Points;

        [NonSerialized] public bool IsCut;
    }

    [Header("Sprite References")]
    public SpriteRenderer PlushieSideRenderer;
    public SpriteRenderer EyeLinesRenderer;
    public SpriteRenderer EyeSideRenderer;

    [Header("Individual Uncut Line Renderers")]
    public SpriteRenderer InnerLine1UncutRenderer;
    public SpriteRenderer InnerLine2UncutRenderer;
    public SpriteRenderer InnerLine3UncutRenderer;
    public SpriteRenderer OuterLine1Renderer;
    public SpriteRenderer OuterLine2Renderer;
    public SpriteRenderer OuterLine3Renderer;

    [Header("Cut-Line Sprite Overlays (3 small middle lines + fallen state)")]
    public SpriteRenderer CutLine1Renderer;
    public SpriteRenderer CutLine2Renderer;
    public SpriteRenderer CutLine3Renderer;
    public SpriteRenderer CutLinesFallenRenderer;
    [Tooltip("Delay after cutting the 3rd small line before switching to cut_lines_fallen.")]
    public float FallenLinesDelay = 0.25f;

    [Header("Cursor & Feedback Renderers")]
    public LineRenderer CutTrailRenderer;
    public LineRenderer HoverLineRenderer;
    public Material LineMaterial;

    [Header("Cuttable Line Zones (Mapped to eye_lines.png)")]
    public List<CutLineZone> CutZones = new List<CutLineZone>();

    [Header("Cutting Settings")]
    [Tooltip("Distance in world units within which a direct click cuts a line.")]
    public float ClickCutRadius = 0.20f;
    [Tooltip("Distance in world units for hover highlighting a line.")]
    public float HoverRadius = 0.20f;
    [Tooltip("Minimum drag distance before treating a press as a swipe slice.")]
    public float MinSwipeDistance = 0.04f;

    [Header("Visual Feedback")]
    public Color HoverColor = new Color(1f, 0.94f, 0.68f, 0.55f);
    public Color HazardMarkColor = new Color(0.95f, 0.16f, 0.20f, 1f);

    [Header("Sounds")]
    public AudioClip CutSound;

    [Header("Events")]
    public UnityEvent<int, int> OnButtonStringCut;
    public UnityEvent OnAllButtonStringsCut;
    public UnityEvent OnHazardStringCut;

    public bool IsActive { get; private set; }
    public int CutButtonStrings { get; private set; }
    public int TotalButtonStrings { get; private set; }

    private readonly List<Vector3> _trailPoints = new List<Vector3>();
    private readonly List<GameObject> _spawnedMarks = new List<GameObject>();
    private bool _isSwiping;
    private Vector3 _lastMouseWorld;
    private Vector3 _eyeRestLocalPos;
    private Quaternion _eyeRestLocalRot;
    private bool _capturedEyeRest;
    private Coroutine _fallenRoutine;

    void Awake()
    {
        EnsureDefaultCutZones();
    }

    void OnDestroy()
    {
        ClearMarks();
    }

    public void BeginCutting()
    {
        if (_fallenRoutine != null)
        {
            StopCoroutine(_fallenRoutine);
            _fallenRoutine = null;
        }

        EnsureDefaultCutZones();
        ClearMarks();

        bool useIndividualLines = InnerLine1UncutRenderer != null
            || InnerLine2UncutRenderer != null
            || InnerLine3UncutRenderer != null;

        if (EyeLinesRenderer != null)
        {
            EyeLinesRenderer.enabled = !useIndividualLines;
            EyeLinesRenderer.color = Color.white;
        }

        if (InnerLine1UncutRenderer != null) InnerLine1UncutRenderer.enabled = true;
        if (InnerLine2UncutRenderer != null) InnerLine2UncutRenderer.enabled = true;
        if (InnerLine3UncutRenderer != null) InnerLine3UncutRenderer.enabled = true;
        if (OuterLine1Renderer != null) OuterLine1Renderer.enabled = true;
        if (OuterLine2Renderer != null) OuterLine2Renderer.enabled = true;
        if (OuterLine3Renderer != null) OuterLine3Renderer.enabled = true;

        if (CutLine1Renderer != null) CutLine1Renderer.enabled = false;
        if (CutLine2Renderer != null) CutLine2Renderer.enabled = false;
        if (CutLine3Renderer != null) CutLine3Renderer.enabled = false;
        if (CutLinesFallenRenderer != null) CutLinesFallenRenderer.enabled = false;

        if (EyeSideRenderer != null)
        {
            EyeSideRenderer.enabled = true;
            if (!_capturedEyeRest)
            {
                _eyeRestLocalPos = EyeSideRenderer.transform.localPosition;
                _eyeRestLocalRot = EyeSideRenderer.transform.localRotation;
                _capturedEyeRest = true;
            }
            else
            {
                EyeSideRenderer.transform.localPosition = _eyeRestLocalPos;
                EyeSideRenderer.transform.localRotation = _eyeRestLocalRot;
            }
        }

        CutButtonStrings = 0;
        TotalButtonStrings = 0;

        foreach (var zone in CutZones)
        {
            zone.IsCut = false;
            if (zone.UncutSpriteRenderer != null)
            {
                zone.UncutSpriteRenderer.enabled = true;
            }
            if (zone.CutSpriteRenderer != null)
            {
                zone.CutSpriteRenderer.enabled = false;
            }
            if (zone.ConnectsToButton)
            {
                TotalButtonStrings++;
            }
        }

        _isSwiping = false;
        _trailPoints.Clear();
        UpdateCutTrail();
        SetHoverLine(null);
        IsActive = true;
    }

    public void StopCutting()
    {
        if (_fallenRoutine != null)
        {
            StopCoroutine(_fallenRoutine);
            _fallenRoutine = null;
        }

        IsActive = false;
        _isSwiping = false;
        _trailPoints.Clear();
        UpdateCutTrail();
        SetHoverLine(null);
    }

    public void ClearMarks()
    {
        foreach (var go in _spawnedMarks)
        {
            if (go != null) Destroy(go);
        }
        _spawnedMarks.Clear();
    }

    void Update()
    {
        if (!IsActive || Camera.main == null || Mouse.current == null)
        {
            return;
        }

        Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mouseWorld.z = -0.5f;

        bool pressedThisFrame = Mouse.current.leftButton.wasPressedThisFrame;
        bool isPressed = Mouse.current.leftButton.isPressed;
        bool releasedThisFrame = Mouse.current.leftButton.wasReleasedThisFrame;

        Vector2 localMouse = transform.InverseTransformPoint(mouseWorld);

        if (!_isSwiping && !isPressed)
        {
            var hovered = FindClosestUncutZone(localMouse, HoverRadius, out _);
            SetHoverLine(hovered);
        }

        if (pressedThisFrame)
        {
            _isSwiping = true;
            _lastMouseWorld = mouseWorld;
            _trailPoints.Clear();
            _trailPoints.Add(mouseWorld);
            UpdateCutTrail();
        }
        else if (_isSwiping && isPressed)
        {
            float moved = Vector2.Distance(_lastMouseWorld, mouseWorld);
            if (moved >= MinSwipeDistance)
            {
                TrySwipeCut(_lastMouseWorld, mouseWorld);
                _lastMouseWorld = mouseWorld;
                _trailPoints.Add(mouseWorld);
                if (_trailPoints.Count > 14)
                {
                    _trailPoints.RemoveAt(0);
                }
                UpdateCutTrail();
            }
        }

        if (_isSwiping && (releasedThisFrame || !isPressed))
        {
            if (_trailPoints.Count <= 2)
            {
                TryClickCut(localMouse);
            }

            _isSwiping = false;
            _trailPoints.Clear();
            UpdateCutTrail();
        }
    }

    private void TryClickCut(Vector2 localMouse)
    {
        CutLineZone target = FindClosestUncutZone(localMouse, ClickCutRadius, out Vector2 hitPoint);
        if (target != null)
        {
            CutZone(target, hitPoint);
        }
    }

    private void TrySwipeCut(Vector3 prevWorld, Vector3 currWorld)
    {
        Vector2 a = transform.InverseTransformPoint(prevWorld);
        Vector2 b = transform.InverseTransformPoint(currWorld);

        // Prioritize checking the 3 small middle button lines first when lines sit close together
        CutLineZone hitZone = null;
        Vector2 hitPoint = Vector2.zero;

        foreach (var zone in CutZones)
        {
            if (zone.IsCut || zone.Points == null || zone.Points.Length < 2) continue;

            for (int i = 0; i < zone.Points.Length - 1; i++)
            {
                if (SegmentsIntersect(a, b, zone.Points[i], zone.Points[i + 1], out Vector2 intersection))
                {
                    if (hitZone == null || (zone.ConnectsToButton && !hitZone.ConnectsToButton))
                    {
                        hitZone = zone;
                        hitPoint = intersection;
                    }
                    break;
                }
            }
        }

        if (hitZone != null)
        {
            CutZone(hitZone, hitPoint);
        }
    }

    private void CutZone(CutLineZone zone, Vector2 cutPoint)
    {
        if (zone.IsCut || !IsActive) return;

        zone.IsCut = true;
        SetHoverLine(null);
        GameAudio.PlaySound(CutSound);

        if (!zone.ConnectsToButton)
        {
            SpawnHazardMark(zone, cutPoint);
            IsActive = false;
            _isSwiping = false;
            _trailPoints.Clear();
            UpdateCutTrail();
            OnHazardStringCut?.Invoke();
            return;
        }

        // Swap this inner line from intact to cut
        if (zone.UncutSpriteRenderer != null)
        {
            zone.UncutSpriteRenderer.enabled = false;
        }
        if (zone.CutSpriteRenderer != null)
        {
            zone.CutSpriteRenderer.enabled = true;
        }

        CutButtonStrings++;
        OnButtonStringCut?.Invoke(CutButtonStrings, TotalButtonStrings);

        if (CutButtonStrings >= TotalButtonStrings)
        {
            IsActive = false;
            _isSwiping = false;
            _trailPoints.Clear();
            UpdateCutTrail();

            _fallenRoutine = StartCoroutine(ShowFallenLinesAndSolveRoutine());
        }
    }

    private IEnumerator ShowFallenLinesAndSolveRoutine()
    {
        if (FallenLinesDelay > 0f)
        {
            yield return new WaitForSeconds(FallenLinesDelay);
        }

        // Hide individual cut_line_1/2/3 sprites and show cut_lines_fallen hanging down
        foreach (var zone in CutZones)
        {
            if (zone.CutSpriteRenderer != null)
            {
                zone.CutSpriteRenderer.enabled = false;
            }
        }
        if (CutLine1Renderer != null) CutLine1Renderer.enabled = false;
        if (CutLine2Renderer != null) CutLine2Renderer.enabled = false;
        if (CutLine3Renderer != null) CutLine3Renderer.enabled = false;

        if (CutLinesFallenRenderer != null)
        {
            CutLinesFallenRenderer.enabled = true;
        }

        if (EyeLinesRenderer != null && EyeLinesRenderer.enabled)
        {
            EyeLinesRenderer.color = new Color(1f, 1f, 1f, 0.35f);
        }

        OnAllButtonStringsCut?.Invoke();
        _fallenRoutine = null;
    }

    private void SpawnHazardMark(CutLineZone zone, Vector2 cutPoint)
    {
        var go = new GameObject($"HazardCut_{zone.Name}");
        go.transform.SetParent(transform, false);
        _spawnedMarks.Add(go);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.positionCount = 2;
        lr.startWidth = 0.16f;
        lr.endWidth = 0.16f;
        lr.numCapVertices = 4;
        lr.sortingLayerName = "Objects";
        lr.sortingOrder = 14;
        lr.startColor = HazardMarkColor;
        lr.endColor = HazardMarkColor;

        if (LineMaterial != null)
        {
            lr.sharedMaterial = LineMaterial;
        }
        else
        {
            lr.material = new Material(Shader.Find("Sprites/Default"));
        }

        Vector2 dir = new Vector2(0.18f, 0.18f);
        if (zone.Points != null && zone.Points.Length >= 2)
        {
            Vector2 tangent = (zone.Points[zone.Points.Length - 1] - zone.Points[0]).normalized;
            dir = new Vector2(-tangent.y, tangent.x) * 0.22f;
        }

        lr.SetPosition(0, new Vector3(cutPoint.x - dir.x, cutPoint.y - dir.y, -0.35f));
        lr.SetPosition(1, new Vector3(cutPoint.x + dir.x, cutPoint.y + dir.y, -0.35f));
    }

    private void SetHoverLine(CutLineZone zone)
    {
        if (HoverLineRenderer == null) return;

        if (zone == null || zone.Points == null || zone.Points.Length < 2)
        {
            HoverLineRenderer.positionCount = 0;
            return;
        }

        HoverLineRenderer.positionCount = zone.Points.Length;
        HoverLineRenderer.startColor = HoverColor;
        HoverLineRenderer.endColor = HoverColor;
        for (int i = 0; i < zone.Points.Length; i++)
        {
            HoverLineRenderer.SetPosition(i, new Vector3(zone.Points[i].x, zone.Points[i].y, -0.32f));
        }
    }

    private CutLineZone FindClosestUncutZone(Vector2 localPoint, float maxRadius, out Vector2 bestPoint)
    {
        CutLineZone best = null;
        bestPoint = localPoint;
        float bestDist = maxRadius;

        foreach (var zone in CutZones)
        {
            if (zone.IsCut || zone.Points == null || zone.Points.Length < 2) continue;
            for (int i = 0; i < zone.Points.Length - 1; i++)
            {
                Vector2 closest = ClosestPointOnSegment(localPoint, zone.Points[i], zone.Points[i + 1]);
                float d = Vector2.Distance(localPoint, closest);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = zone;
                    bestPoint = closest;
                }
            }
        }

        return best;
    }

    private void UpdateCutTrail()
    {
        if (CutTrailRenderer == null) return;
        CutTrailRenderer.positionCount = _trailPoints.Count;
        if (_trailPoints.Count > 0)
        {
            CutTrailRenderer.SetPositions(_trailPoints.ToArray());
        }
    }

    private void EnsureDefaultCutZones()
    {
        if (CutZones != null && CutZones.Count > 0)
        {
            return;
        }

        // Exact local-space coordinates measured from the 1920x1080 @ 100 PPU line sprites positioned at (0, 0).
        // The 3 inner lines connect to the button eye; the 3 outer lines are rope hazard lines.
        CutZones = new List<CutLineZone>
        {
            new CutLineZone
            {
                Name = "Inner Line 1 (Mid)",
                ConnectsToButton = true,
                UncutSpriteRenderer = InnerLine1UncutRenderer,
                CutSpriteRenderer = CutLine1Renderer,
                Points = new[]
                {
                    new Vector2(-1.68f, -0.21f),
                    new Vector2(-1.48f, -0.23f),
                    new Vector2(-1.29f, -0.30f)
                }
            },
            new CutLineZone
            {
                Name = "Inner Line 2 (Upper)",
                ConnectsToButton = true,
                UncutSpriteRenderer = InnerLine2UncutRenderer,
                CutSpriteRenderer = CutLine2Renderer,
                Points = new[]
                {
                    new Vector2(-1.66f, 0.65f),
                    new Vector2(-1.56f, 0.26f),
                    new Vector2(-1.58f, -0.13f)
                }
            },
            new CutLineZone
            {
                Name = "Inner Line 3 (Lower)",
                ConnectsToButton = true,
                UncutSpriteRenderer = InnerLine3UncutRenderer,
                CutSpriteRenderer = CutLine3Renderer,
                Points = new[]
                {
                    new Vector2(-1.63f, -0.21f),
                    new Vector2(-1.69f, -0.71f),
                    new Vector2(-1.66f, -1.21f)
                }
            },
            new CutLineZone
            {
                Name = "Outer Line 1 (Top)",
                ConnectsToButton = false,
                UncutSpriteRenderer = OuterLine1Renderer,
                Points = new[]
                {
                    new Vector2(-2.19f, 1.40f),
                    new Vector2(-2.14f, 1.04f),
                    new Vector2(-1.92f, 0.67f),
                    new Vector2(-1.87f, 0.31f)
                }
            },
            new CutLineZone
            {
                Name = "Outer Line 2 (Mid)",
                ConnectsToButton = false,
                UncutSpriteRenderer = OuterLine2Renderer,
                Points = new[]
                {
                    new Vector2(-1.79f, 0.19f),
                    new Vector2(-1.43f, 0.04f),
                    new Vector2(-1.07f, 0.11f),
                    new Vector2(-0.71f, 0.24f)
                }
            },
            new CutLineZone
            {
                Name = "Outer Line 3 (Bottom)",
                ConnectsToButton = false,
                UncutSpriteRenderer = OuterLine3Renderer,
                Points = new[]
                {
                    new Vector2(-1.83f, -0.53f),
                    new Vector2(-1.31f, -0.81f),
                    new Vector2(-0.80f, -1.33f),
                    new Vector2(-0.28f, -1.35f)
                }
            }
        };
    }

    void OnDrawGizmosSelected()
    {
        if (CutZones == null) return;
        foreach (var zone in CutZones)
        {
            if (zone.Points == null || zone.Points.Length < 2) continue;
            Gizmos.color = zone.ConnectsToButton ? Color.green : Color.red;
            for (int i = 0; i < zone.Points.Length - 1; i++)
            {
                Vector3 a = transform.TransformPoint(zone.Points[i]);
                Vector3 b = transform.TransformPoint(zone.Points[i + 1]);
                Gizmos.DrawLine(a, b);
            }
        }
    }

    private static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.00001f) return a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return a + ab * t;
    }

    private static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2, out Vector2 intersection)
    {
        intersection = (q1 + q2) * 0.5f;
        Vector2 r = p2 - p1;
        Vector2 s = q2 - q1;
        float rxs = Cross(r, s);
        if (Mathf.Abs(rxs) < 0.00001f) return false;

        Vector2 qp = q1 - p1;
        float t = Cross(qp, s) / rxs;
        float u = Cross(qp, r) / rxs;

        if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
        {
            intersection = p1 + t * r;
            return true;
        }

        return false;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}
