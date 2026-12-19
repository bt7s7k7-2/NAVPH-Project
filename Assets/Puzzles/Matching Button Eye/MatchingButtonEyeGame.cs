using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Main controller for the 4th puzzle: "Matching Button Eye".
/// Uses the custom sprites from Assets/Puzzles/Matching Button Eye/Sprites:
/// 1. Inspect phase: Shows inspect_background + plush_1_inspect / plush_2_inspect / plush_3_inspect.
///    Plush 2 is the correct match.
/// 2. Side-view cut phase: Once Plush 2 is selected, shows inspect_background + plush_2_side + eye_side + eye_lines.
///    The player cuts the button eye lines with the cursor. Cutting a non-button support line loosens the rope
///    and crushes the player.
/// </summary>
public partial class MatchingButtonEyeGame : MonoBehaviour
{
    [AutoStaticsCleanup] private static int _pendingPlushIndex = -1;
    [AutoStaticsCleanup] private static string _pendingReturnScene = null;
    [AutoStaticsCleanup] private static string _pendingReturnPoint = null;

    public static void SetPendingInspect(int plushIndex, string returnScene, string returnPoint)
    {
        _pendingPlushIndex = plushIndex;
        _pendingReturnScene = returnScene;
        _pendingReturnPoint = returnPoint;
    }

    public enum PuzzlePhase
    {
        Inspecting,
        CuttingStrings,
        Crushing,
        Crushed,
        Solved
    }

    [Serializable]
    public class InspectPlushie
    {
        public string Name = "Plush";
        public Sprite InspectSprite;
        public bool IsCorrect;
    }

    [Header("Plushie Inspect Sprites (Plush 2 is correct)")]
    public List<InspectPlushie> Plushies = new List<InspectPlushie>();

    [Header("Stage Roots")]
    public GameObject InspectRoot;
    public GameObject SideViewRoot;
    public GameObject CrushRoot;

    [Header("Inspect References")]
    public SpriteRenderer InspectPlushRenderer;

    [Header("Side-View References")]
    public ButtonEyeSideViewCutter SideViewCutter;

    [Header("Crush Animation References")]
    public Transform FallingPlushTransform;

    [Header("Feedback & Events")]
    public MatchingButtonEyeFeedback Feedback;
    public UnityEvent OnPuzzleSolved;
    public UnityEvent OnPlayerCrushed;

    [Header("Timing")]
    public float CrushFallDuration = 0.72f;
    public float CameraShakeMagnitude = 0.28f;
    public float SolvedDelay = 1.2f;
    public float CrushedDelay = 1.5f;

    public PuzzlePhase CurrentPhase { get; private set; }
    public int CurrentInspectIndex { get; private set; }

    private Vector3 _cameraRestPos;
    private Vector3 _fallingRestPos;
    private Vector3 _fallingRestScale;
    private Coroutine _activeRoutine;
    private bool _singlePlushMode;
    private int _initialPlushIndex;
    private string _activeReturnScene;
    private string _activeReturnPoint;

    void Awake()
    {
        if (_pendingPlushIndex >= 0)
        {
            _singlePlushMode = true;
            _initialPlushIndex = _pendingPlushIndex;
            _activeReturnScene = _pendingReturnScene;
            _activeReturnPoint = _pendingReturnPoint;
            _pendingPlushIndex = -1;
            _pendingReturnScene = null;
            _pendingReturnPoint = null;
        }
        else
        {
            _singlePlushMode = false;
            _initialPlushIndex = 0;
        }

        if (Camera.main != null)
        {
            _cameraRestPos = Camera.main.transform.position;
        }

        if (FallingPlushTransform != null)
        {
            _fallingRestPos = FallingPlushTransform.localPosition;
            _fallingRestScale = FallingPlushTransform.localScale;
        }

        WireCallbacks();
    }

    void Start()
    {
        ResetPuzzle();
    }

    void Update()
    {
        if (PauseMenu.IsOpen) return;

        if (CurrentPhase == PuzzlePhase.Inspecting && Keyboard.current != null)
        {
            if (!_singlePlushMode && (Feedback == null || !Feedback.IsSwitchRowButtonSelected))
            {
                if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
                {
                    StepInspect(-1);
                }
                else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
                {
                    StepInspect(1);
                }
            }

            if (!string.IsNullOrEmpty(_activeReturnScene) && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ReturnToWorld();
            }
        }
    }

    public void ResetPuzzle()
    {
        if (_activeRoutine != null)
        {
            StopCoroutine(_activeRoutine);
            _activeRoutine = null;
        }

        if (Camera.main != null)
        {
            Camera.main.transform.position = _cameraRestPos;
        }

        if (FallingPlushTransform != null)
        {
            FallingPlushTransform.localPosition = _fallingRestPos;
            FallingPlushTransform.localScale = _fallingRestScale;
            FallingPlushTransform.localRotation = Quaternion.identity;
        }

        if (SideViewCutter != null)
        {
            SideViewCutter.StopCutting();
            SideViewCutter.ClearMarks();
        }

        CurrentInspectIndex = _initialPlushIndex;
        EnterInspectPhase(_initialPlushIndex);
        Feedback?.SelectDefaultInspectButton();
    }

    private void EnterInspectPhase(int index)
    {
        if (Plushies == null || Plushies.Count == 0) return;

        CurrentPhase = PuzzlePhase.Inspecting;
        CurrentInspectIndex = ((index % Plushies.Count) + Plushies.Count) % Plushies.Count;

        SetStageActive(inspect: true, sideView: false, crush: false);

        var current = Plushies[CurrentInspectIndex];
        if (InspectPlushRenderer != null && current.InspectSprite != null)
        {
            InspectPlushRenderer.sprite = current.InspectSprite;
        }

        if (Feedback != null)
        {
            Feedback.CurrentInspectIndex = CurrentInspectIndex;
            Feedback.TotalPlushies = Plushies.Count;
            Feedback.StatusText = "";
            Feedback.ShowInspectControls = true;
            Feedback.AllowPlushSwitching = !_singlePlushMode;
            Feedback.ShowBackButton = !string.IsNullOrEmpty(_activeReturnScene);
            Feedback.ShowCutProgress = false;
            Feedback.ShowCrushOverlay = false;
            Feedback.RefreshUI();
            Feedback.ShowHint("", fadeOut: false);
        }
    }

    private void StepInspect(int delta)
    {
        EnterInspectPhase(CurrentInspectIndex + delta);
    }

    private void HandleChooseCurrentPlush()
    {
        if (CurrentPhase != PuzzlePhase.Inspecting || Plushies == null || CurrentInspectIndex >= Plushies.Count)
        {
            return;
        }

        var chosen = Plushies[CurrentInspectIndex];
        if (!chosen.IsCorrect)
        {
            TriggerCrush(chosen.InspectSprite);
            return;
        }

        EnterCutPhase();
    }

    private void EnterCutPhase()
    {
        CurrentPhase = PuzzlePhase.CuttingStrings;
        SetStageActive(inspect: false, sideView: true, crush: false);

        if (SideViewCutter != null)
        {
            SideViewCutter.BeginCutting();
        }

        if (Feedback != null)
        {
            Feedback.ShowInspectControls = false;
            Feedback.ShowBackButton = false;
            Feedback.ShowCutProgress = true;
            Feedback.CutCount = 0;
            Feedback.CutTotal = SideViewCutter != null ? SideViewCutter.TotalButtonStrings : 3;
            Feedback.ShowCrushOverlay = false;
            Feedback.RefreshUI();
            Feedback.ShowHint("Cut the threads holding the eye", fadeOut: true);
        }
    }

    private void HandleButtonStringCut(int cutCount, int totalCount)
    {
        if (Feedback != null)
        {
            Feedback.CutCount = cutCount;
            Feedback.CutTotal = totalCount;
            Feedback.RefreshUI();
        }
    }

    private void HandleAllButtonStringsCut()
    {
        if (CurrentPhase != PuzzlePhase.CuttingStrings) return;

        CurrentPhase = PuzzlePhase.Solved;
        if (Feedback != null)
        {
            Feedback.CutCount = Feedback.CutTotal;
            Feedback.ShowCutProgress = true;
            Feedback.ShowCrushOverlay = false;
            Feedback.RefreshUI();
            Feedback.ShowHint("", fadeOut: false);
        }

        _activeRoutine = StartCoroutine(FinishSolvedRoutine());
    }

    private IEnumerator FinishSolvedRoutine()
    {
        yield return new WaitForSeconds(SolvedDelay);
        _activeRoutine = null;
        OnPuzzleSolved?.Invoke();
    }

    private void HandleHazardStringCut()
    {
        if (CurrentPhase != PuzzlePhase.CuttingStrings) return;

        Sprite fallingSprite = (Plushies != null && CurrentInspectIndex >= 0 && CurrentInspectIndex < Plushies.Count)
            ? Plushies[CurrentInspectIndex].InspectSprite
            : null;
        TriggerCrush(fallingSprite);
    }

    private void TriggerCrush(Sprite fallingSprite)
    {
        CurrentPhase = PuzzlePhase.Crushing;

        if (FallingPlushTransform != null && fallingSprite != null)
        {
            var fallingRenderer = FallingPlushTransform.GetComponent<SpriteRenderer>();
            if (fallingRenderer != null)
            {
                fallingRenderer.sprite = fallingSprite;
            }
        }

        if (Feedback != null)
        {
            Feedback.StatusText = "";
            Feedback.ShowInspectControls = false;
            Feedback.ShowBackButton = false;
            Feedback.ShowCutProgress = false;
            Feedback.RefreshUI();
            Feedback.ShowHint("", fadeOut: false);
        }

        _activeRoutine = StartCoroutine(CrushPlayerRoutine());
    }

    private IEnumerator CrushPlayerRoutine()
    {
        yield return new WaitForSeconds(0.28f);

        SetStageActive(inspect: false, sideView: false, crush: true);

        float duration = Mathf.Max(0.2f, CrushFallDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = t * t * t;

            if (FallingPlushTransform != null)
            {
                FallingPlushTransform.localPosition = Vector3.Lerp(_fallingRestPos, new Vector3(0f, -0.8f, -1f), ease);
                FallingPlushTransform.localScale = Vector3.Lerp(_fallingRestScale, _fallingRestScale * 3.4f, ease);
                FallingPlushTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 16f, ease));
            }

            if (Camera.main != null && t > 0.55f)
            {
                float shakeT = (t - 0.55f) / 0.45f;
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * (CameraShakeMagnitude * shakeT);
                Camera.main.transform.position = _cameraRestPos + new Vector3(jitter.x, jitter.y, 0f);
            }

            yield return null;
        }

        if (Camera.main != null)
        {
            Camera.main.transform.position = _cameraRestPos;
        }

        CurrentPhase = PuzzlePhase.Crushed;
        if (Feedback != null)
        {
            Feedback.StatusText = "";
            Feedback.ShowCrushOverlay = true;
            Feedback.RefreshUI();
        }

        OnPlayerCrushed?.Invoke();
        yield return new WaitForSeconds(CrushedDelay);
        _activeRoutine = null;

        if (!string.IsNullOrEmpty(_activeReturnScene))
        {
            ReturnToWorld();
        }
        else
        {
            ResetPuzzle();
        }
    }

    private void SetStageActive(bool inspect, bool sideView, bool crush)
    {
        if (InspectRoot != null) InspectRoot.SetActive(inspect);
        if (SideViewRoot != null) SideViewRoot.SetActive(sideView);
        if (CrushRoot != null) CrushRoot.SetActive(crush);
    }

    private void WireCallbacks()
    {
        if (Feedback != null)
        {
            Feedback.OnSelectInspectIndex = idx => EnterInspectPhase(idx);
            Feedback.OnPrevClicked = () => StepInspect(-1);
            Feedback.OnNextClicked = () => StepInspect(1);
            Feedback.OnChooseClicked = HandleChooseCurrentPlush;
            Feedback.OnBackClicked = ReturnToWorld;
        }

        if (SideViewCutter != null)
        {
            SideViewCutter.OnButtonStringCut.AddListener(HandleButtonStringCut);
            SideViewCutter.OnAllButtonStringsCut.AddListener(HandleAllButtonStringsCut);
            SideViewCutter.OnHazardStringCut.AddListener(HandleHazardStringCut);
        }
    }

    private void ReturnToWorld()
    {
        if (!string.IsNullOrEmpty(_activeReturnScene))
        {
            SceneTransition.TransferTo(_activeReturnScene, _activeReturnPoint);
        }
    }
}
