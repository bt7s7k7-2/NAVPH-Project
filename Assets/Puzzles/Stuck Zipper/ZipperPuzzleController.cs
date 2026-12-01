using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Runs the Stuck Zipper puzzle. The player draws each stitch pattern shown on the left
/// book page onto Zip's belly. Each completed pattern zips the belly up by 1/4 and flips
/// to the next page; a wrong stroke spills stuffing that must be dragged back in before
/// drawing again, while the countdown timer keeps running.
/// </summary>
public class ZipperPuzzleController : MonoBehaviour
{
    [Serializable]
    public class PatternStage
    {
        public string Name;
        public Vector2[] Points;
        public Sprite PatternSprite;
        [Min(1)] public int RequiredStrokes = 1;
        [Range(0f, 1f)] public float PassThresholdOverride = 0f;
    }

    [Header("Core References")]
    public MouseLinePainter LinePainter;
    public LineRenderer CompletedStrokeLine;
    public DrawingComparer Comparer;
    public ZipperPuzzleFeedback Feedback;
    public CountdownTimer Timer;
    public float RestartDelay = 1.5f;

    [Header("Plushie & Stuffing Spill")]
    public PlushGutsDraggable PlushGutsPrefab;
    [Range(1, 10)] public int GutsSpillCount = 5;
    public Sprite[] GutsSprites;
    public bool EnableGutsSpillOnFail = true;
    public SpriteRenderer PlushieRenderer;
    public Sprite PlushieNormalSprite;
    public Sprite PlushieTiltedSprite;

    [Header("Pattern Book Display")]
    public SpriteRenderer PatternDisplaySprite;
    public float PageFlipDuration = 0.36f;

    [Header("Zipper Visuals")]
    public Transform ZipperPull;
    public Vector3 ZipperBottomLocalPos = new Vector3(0f, -1.35f, -0.1f);
    public Vector3 ZipperTopLocalPos = new Vector3(0f, 1.35f, -0.1f);
    public float ZipperMoveDuration = 0.45f;
    public SpriteRenderer ZipperTrackRenderer;
    public Sprite[] ZipperStageSprites;
    public bool ReverseZipperFrames = true;

    [Header("Stroke Feedback Colors")]
    public Color DrawingColor = new Color(0.88f, 0.62f, 0.72f, 1f);
    public Color SuccessColor = new Color(0.15f, 0.72f, 0.32f, 1f);
    public Color FailColor = new Color(0.85f, 0.22f, 0.22f, 1f);
    public float SuccessHoldDuration = 0.45f;
    public float FailHoldDuration = 0.35f;

    [Header("Patterns")]
    public List<PatternStage> Patterns = new List<PatternStage>();

    [Header("Events")]
    public UnityEvent<int> OnStageCompleted;
    public UnityEvent OnPuzzleSolved;
    public UnityEvent OnPuzzleFailed;

    public int CurrentStageIndex { get; private set; }
    public int CompletedStages { get; private set; }
    public bool IsSolved { get; private set; }
    public bool IsWaitingForGuts { get; private set; }

    private Coroutine _zipperRoutine;
    private Coroutine _strokeFeedbackRoutine;
    private Vector3 _patternSpriteBaseScale;
    private float _currentZipperProgress;
    private float _defaultPassThreshold;
    private int _completedStrokesInStage;
    private int _remainingGuts;
    private int _totalSpilledGuts;
    private readonly List<PlushGutsDraggable> _gutsPool = new List<PlushGutsDraggable>();

    void Awake()
    {
        _patternSpriteBaseScale = PatternDisplaySprite.transform.localScale;
        _defaultPassThreshold = Comparer.PassThreshold;
        SpawnGutsPool();
    }

    void Start()
    {
        Timer.OnTimeUp.AddListener(HandleTimeUp);
        Begin();
    }

    private void Begin()
    {
        StopAllCoroutines();
        _zipperRoutine = null;
        _strokeFeedbackRoutine = null;

        CurrentStageIndex = 0;
        CompletedStages = 0;
        _completedStrokesInStage = 0;
        IsSolved = false;
        IsWaitingForGuts = false;
        _remainingGuts = 0;
        _totalSpilledGuts = 0;

        ClearCompletedStroke();
        LinePainter.Clear();
        LinePainter.AllowDrawing = true;

        foreach (var guts in _gutsPool) guts.HideImmediate();

        Feedback.ResetState();
        PatternDisplaySprite.transform.localScale = _patternSpriteBaseScale;
        PatternDisplaySprite.color = Color.white;

        SetPlushieTilted(false);
        SetZipperProgressImmediate(0f);
        SetLineColor(LinePainter.Renderer, DrawingColor);
        LoadStage(0);
        Timer.Run();
    }

    private void HandleTimeUp()
    {
        if (IsSolved) return;

        StopAllCoroutines();
        _zipperRoutine = null;
        _strokeFeedbackRoutine = null;
        IsWaitingForGuts = false;

        LinePainter.Clear();
        LinePainter.AllowDrawing = false;
        ClearCompletedStroke();
        foreach (var guts in _gutsPool) guts.HideImmediate();

        SetPlushieTilted(false);
        Feedback.MarkTimeUp();
        OnPuzzleFailed.Invoke();
        Invoke(nameof(Begin), RestartDelay);
    }

    public void HandleDrawingStarted()
    {
        if (IsSolved) return;

        if (_strokeFeedbackRoutine != null)
        {
            StopCoroutine(_strokeFeedbackRoutine);
            _strokeFeedbackRoutine = null;
        }

        SetLineColor(LinePainter.Renderer, DrawingColor);
    }

    public void HandlePatternPassed()
    {
        if (IsSolved) return;

        if (_strokeFeedbackRoutine != null) StopCoroutine(_strokeFeedbackRoutine);

        int requiredStrokes = Mathf.Max(1, Patterns[CurrentStageIndex].RequiredStrokes);
        _completedStrokesInStage++;

        if (_completedStrokesInStage < requiredStrokes)
        {
            CopyCurrentStrokeToCompletedLine();
            LinePainter.Clear();
            SetLineColor(LinePainter.Renderer, DrawingColor);
            return;
        }

        _strokeFeedbackRoutine = StartCoroutine(AdvanceStageRoutine());
    }

    public void HandlePatternFailed()
    {
        if (IsSolved || IsWaitingForGuts) return;

        if (_strokeFeedbackRoutine != null) StopCoroutine(_strokeFeedbackRoutine);

        if (EnableGutsSpillOnFail && _gutsPool.Count > 0)
        {
            IsWaitingForGuts = true;
            _totalSpilledGuts = Mathf.Clamp(GutsSpillCount, 1, _gutsPool.Count);
            _remainingGuts = _totalSpilledGuts;

            LinePainter.AllowDrawing = false;
            Feedback.SetGutsSpilledPrompt(0, _totalSpilledGuts);
            SetPlushieTilted(true);
            SpillAllGuts(_totalSpilledGuts);
        }
        else
        {
            Feedback.MarkFailed();
        }

        _strokeFeedbackRoutine = StartCoroutine(FailFeedbackRoutine());
    }

    private void HandleGutsReturned()
    {
        if (!IsWaitingForGuts || IsSolved) return;

        _remainingGuts = Mathf.Max(0, _remainingGuts - 1);
        int returnedCount = _totalSpilledGuts - _remainingGuts;

        if (_remainingGuts > 0)
        {
            Feedback.SetGutsSpilledPrompt(returnedCount, _totalSpilledGuts);
            return;
        }

        IsWaitingForGuts = false;
        SetPlushieTilted(false);
        LinePainter.Clear();
        LinePainter.AllowDrawing = true;
        Feedback.ClearHint();
        Feedback.SetStagePrompt(CurrentStageIndex + 1, Patterns.Count, showHint: false);
    }

    private void SetPlushieTilted(bool tilted)
    {
        if (PlushieRenderer == null) return;
        Sprite target = tilted ? PlushieTiltedSprite : PlushieNormalSprite;
        if (target != null) PlushieRenderer.sprite = target;
    }

    private void SpawnGutsPool()
    {
        if (PlushGutsPrefab == null) return;

        int count = Mathf.Max(1, GutsSpillCount);
        for (int i = 0; i < count; i++)
        {
            var piece = Instantiate(PlushGutsPrefab);
            piece.name = $"PlushGuts_{i + 1}";
            piece.SetBaseSortingOrder(15 + i);
            piece.OnReturnedToPlush.AddListener(HandleGutsReturned);

            if (GutsSprites != null && GutsSprites.Length > 0)
            {
                var sprite = GutsSprites[i % GutsSprites.Length];
                if (sprite != null) piece.SetCustomSprite(sprite);
            }

            _gutsPool.Add(piece);
        }
    }

    private void SpillAllGuts(int count)
    {
        Vector3[] spots =
        {
            new Vector3(5.9f, -2.9f, -0.8f),
            new Vector3(0.6f, -2.9f, -0.8f),
            new Vector3(6.3f, -0.8f, -0.8f),
            new Vector3(0.2f, -0.8f, -0.8f),
            new Vector3(3.25f, -3.55f, -0.8f),
            new Vector3(5.6f,  1.2f, -0.8f),
            new Vector3(0.9f,  1.2f, -0.8f)
        };

        for (int i = 0; i < count && i < _gutsPool.Count; i++)
        {
            var piece = _gutsPool[i];
            Vector3 baseTarget = spots[i % spots.Length];
            Vector3 target = new Vector3(
                Mathf.Clamp(baseTarget.x + UnityEngine.Random.Range(-0.35f, 0.35f), piece.ClampMin.x, piece.ClampMax.x),
                Mathf.Clamp(baseTarget.y + UnityEngine.Random.Range(-0.25f, 0.25f), piece.ClampMin.y, piece.ClampMax.y),
                piece.BellyCenter.z
            );

            piece.SetBaseScale(Vector3.one * UnityEngine.Random.Range(0.78f, 1.05f));
            piece.SpillOut(target, i * 0.055f);
        }
    }

    private IEnumerator AdvanceStageRoutine()
    {
        LinePainter.AllowDrawing = false;
        SetLineColor(LinePainter.Renderer, SuccessColor);

        CompletedStages++;
        int totalStages = Mathf.Max(1, Patterns.Count);
        float progress = Mathf.Clamp01((float)CompletedStages / totalStages);

        OnStageCompleted.Invoke(CompletedStages);

        if (_zipperRoutine != null) StopCoroutine(_zipperRoutine);
        _zipperRoutine = StartCoroutine(AnimateZipperTo(progress));

        if (CompletedStages >= totalStages)
        {
            Timer.Stop();
            Feedback.MarkSolved(totalStages);
        }
        else
        {
            Feedback.SetStageCleared(CompletedStages, totalStages);
        }

        yield return new WaitForSeconds(SuccessHoldDuration);

        LinePainter.Clear();
        ClearCompletedStroke();
        _completedStrokesInStage = 0;
        SetLineColor(LinePainter.Renderer, DrawingColor);

        if (CompletedStages >= totalStages)
        {
            IsSolved = true;
            yield return StartCoroutine(FlipPatternPageRoutine(-1));
            OnPuzzleSolved.Invoke();
        }
        else
        {
            CurrentStageIndex = CompletedStages;
            yield return StartCoroutine(FlipPatternPageRoutine(CurrentStageIndex));
            LinePainter.AllowDrawing = true;
        }

        _strokeFeedbackRoutine = null;
    }

    private IEnumerator FailFeedbackRoutine()
    {
        SetLineColor(LinePainter.Renderer, FailColor);
        if (CompletedStrokeLine != null && CompletedStrokeLine.positionCount > 0)
            SetLineColor(CompletedStrokeLine, FailColor);

        yield return new WaitForSeconds(FailHoldDuration);

        LinePainter.Clear();
        ClearCompletedStroke();
        _completedStrokesInStage = 0;
        SetLineColor(LinePainter.Renderer, DrawingColor);
        _strokeFeedbackRoutine = null;
    }

    private void CopyCurrentStrokeToCompletedLine()
    {
        if (CompletedStrokeLine == null || LinePainter.Renderer.positionCount < 2) return;

        var src = LinePainter.Renderer;
        var pts = new Vector3[src.positionCount];
        src.GetPositions(pts);
        CompletedStrokeLine.positionCount = pts.Length;
        CompletedStrokeLine.SetPositions(pts);
        SetLineColor(CompletedStrokeLine, SuccessColor);
    }

    private void ClearCompletedStroke()
    {
        if (CompletedStrokeLine != null) CompletedStrokeLine.positionCount = 0;
    }

    private void LoadStage(int index)
    {
        var stage = Patterns[index];
        _completedStrokesInStage = 0;
        ClearCompletedStroke();

        var pts3D = new Vector3[stage.Points.Length];
        for (int i = 0; i < stage.Points.Length; i++)
            pts3D[i] = new Vector3(stage.Points[i].x, stage.Points[i].y, 0f);

        Comparer.PassThreshold = stage.PassThresholdOverride > 0f
            ? stage.PassThresholdOverride
            : _defaultPassThreshold;
        Comparer.Template.positionCount = pts3D.Length;
        Comparer.Template.SetPositions(pts3D);

        PatternDisplaySprite.sprite = stage.PatternSprite;
        PatternDisplaySprite.enabled = stage.PatternSprite != null;
        Feedback.SetStagePrompt(index + 1, Patterns.Count, showHint: index == 0);
    }

    private IEnumerator FlipPatternPageRoutine(int nextStageIndex)
    {
        Transform target = PatternDisplaySprite.transform;
        float half = PageFlipDuration * 0.5f;
        Color flipShade = new Color(0.84f, 0.82f, 0.86f, 0.85f);

        // First half: squash horizontally to simulate turning the page away
        float elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            float ease = Mathf.Pow(Mathf.Clamp01(elapsed / half), 2f);
            target.localScale = new Vector3(Mathf.Lerp(_patternSpriteBaseScale.x, 0f, ease), _patternSpriteBaseScale.y, _patternSpriteBaseScale.z);
            PatternDisplaySprite.color = Color.Lerp(Color.white, flipShade, ease);
            yield return null;
        }

        if (nextStageIndex < 0)
        {
            PatternDisplaySprite.enabled = false;
            target.localScale = _patternSpriteBaseScale;
            PatternDisplaySprite.color = Color.white;
            yield break;
        }

        LoadStage(nextStageIndex);

        // Second half: expand the new page into place
        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / half);
            float ease = 1f - (1f - t) * (1f - t);
            target.localScale = new Vector3(Mathf.Lerp(0f, _patternSpriteBaseScale.x, ease), _patternSpriteBaseScale.y, _patternSpriteBaseScale.z);
            PatternDisplaySprite.color = Color.Lerp(flipShade, Color.white, ease);
            yield return null;
        }

        target.localScale = _patternSpriteBaseScale;
        PatternDisplaySprite.color = Color.white;
    }

    private void SetZipperProgressImmediate(float normalizedProgress)
    {
        _currentZipperProgress = Mathf.Clamp01(normalizedProgress);
        ZipperPull.localPosition = Vector3.Lerp(ZipperBottomLocalPos, ZipperTopLocalPos, _currentZipperProgress);
        UpdateZipperSpriteForProgress(_currentZipperProgress);
    }

    private IEnumerator AnimateZipperTo(float targetProgress)
    {
        float start = _currentZipperProgress;
        float end = Mathf.Clamp01(targetProgress);
        float duration = Mathf.Max(0.05f, ZipperMoveDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Lerp(start, end, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            SetZipperProgressImmediate(p);
            yield return null;
        }

        SetZipperProgressImmediate(end);
        _zipperRoutine = null;
    }

    private void UpdateZipperSpriteForProgress(float normalizedProgress)
    {
        if (ZipperTrackRenderer == null || ZipperStageSprites == null || ZipperStageSprites.Length == 0)
            return;

        float mapped = ReverseZipperFrames ? (1f - Mathf.Clamp01(normalizedProgress)) : Mathf.Clamp01(normalizedProgress);
        int frameIndex = Mathf.Clamp(Mathf.RoundToInt(mapped * (ZipperStageSprites.Length - 1)), 0, ZipperStageSprites.Length - 1);
        ZipperTrackRenderer.sprite = ZipperStageSprites[frameIndex];
    }

    private static void SetLineColor(LineRenderer lr, Color color)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a, 1f) }
        );
        lr.colorGradient = gradient;
        lr.startColor = color;
        lr.endColor = color;
    }
}
