using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Main controller for the CutoutShape puzzle
/// </summary>
public class CutoutShape : MonoBehaviour
{
    [Header("Items")]
    public DragDropItem FabricItem;
    public DragDropItem ScissorsItem;

    [Header("Shared")]
    public TextMeshProUGUI InstructionOutput;
    public GameObject ContinueButton;
    public bool DebugSkipCuttingStage = false;
    public bool DebugSkipEntirePuzzle = false;
    public Image StageTransitionOverlay;
    public float StageTransitionFadeDuration = 0.25f;

    [Header("Cutting Stage")]
    public GameObject CuttingStageContainer;
    public float CutSuccessThreshold = 0.9f;
    [SerializeField] public Dictionary<float, string> CutProgressMessages = new();
    public int RequiredFabricCount = 2;
    public TransitionController ActualFabricTransitions;
    public MouseLinePainter CuttingPainter;
    public TextMeshProUGUI ProgressOutput;
    public float ItemAppearDuration = 0.25f;
    public float FabricTransitionDuration = 0.25f;
    public float FabricLeaveScreenDuration = 0.25f;

    [Header("Sewing Stage")]
    public GameObject SewingStageContainer;
    public DragDropItem[] Ears;
    public DragDropItem EarDestination;
    public float EarAppearDuration = 0.25f;
    public float EarAppearStagger = 0.25f;
    public float EarDestinationSnapDuration = 0.25f;
    public GameObject EarDropArea;
    public MouseLinePainter SewingPainter;

    public UnityEvent OnComplete;
    public void Complete()
    {
        // Disable the return animation, make sure the ear stays in the item area
        EarDestination.Transitions.enabled = false;

        OnComplete.Invoke();
    }

    public enum State
    {
        Uninitialised,
        BeforeFabric,
        FabricAnimation,
        Cutting,
        FabricResult,
        CuttingToSewingTransition,
        BeforeSewing,
        Sewing,
        SewingFinished,
    }

    protected State _state = State.Uninitialised;
    private float? _cuttingPrecision = null;
    private int _cutFabricCount = 0;
    private int _earsForSewingCount = 0;
    private InputAction _sewingAction;
    private bool _sewingFailed = false;
    private string _sewingFailMessage = null;

    void Start()
    {
        _sewingAction = InputSystem.actions.FindAction("Jump", true);

        foreach (var ear in Ears)
        {
            ear.OnDropped.AddListener(async () =>
            {
                ear.enabled = false;
                _earsForSewingCount++;
                var isFirst = _earsForSewingCount == 1;

                var state = TransitionController.FlipState.Capture(ear.Visuals);
                var target = TransitionController.FlipState.Capture(EarDestination.transform);

                ear.Transitions.Execute(state.TransitionTo(target, ear.Visuals, EarDestinationSnapDuration, TransitionController.Transition.CUBIC_INTERPOLATION));

                await ear.Transitions.Execute(TransitionController.Transition.Create(
                    ear.Visuals.rotation, EarDestination.transform.rotation,
                    EarDestinationSnapDuration, Quaternion.Lerp,
                    v => ear.Visuals.rotation = v,
                    TransitionController.Transition.CUBIC_INTERPOLATION)
                ).WaitUntilFinished();

                if (isFirst)
                {
                    // This is the first ear, show the destination item, but do not make it draggable yet
                    EarDestination.Show();
                    EarDestination.enabled = false;
                }

                ear.gameObject.SetActive(false);

                if (_earsForSewingCount >= Ears.Length && _state == State.BeforeSewing)
                {
                    SetState(State.Sewing);
                }
            });

            SetState(State.Uninitialised);
            if (DebugSkipCuttingStage)
            {
                SetState(State.CuttingToSewingTransition);
            }
        }
    }

    public void UpdateProgressOutput() => ProgressOutput.text = _state switch
    {
        < State.BeforeSewing => $"{_cutFabricCount} / {RequiredFabricCount}",
        _ => $"{_earsForSewingCount} / {Ears.Length}",
    };

    public async void Continue()
    {
        ContinueButton.SetActive(false);

        if (_state == State.FabricResult)
        {
            var state = TransitionController.FlipState.CaptureUnscaled(ActualFabricTransitions.transform);

            await ActualFabricTransitions.Execute(
                state.TransitionTo(state.WithOffset(Vector3.left * 10.0f),
                ActualFabricTransitions.transform, FabricLeaveScreenDuration, TransitionController.Transition.CUBIC_INTERPOLATION)
            ).WaitUntilFinished();

            ActualFabricTransitions.gameObject.SetActive(false);
            state.ApplyTo(ActualFabricTransitions.transform);
            CuttingPainter.Clear();

            if (_cutFabricCount >= RequiredFabricCount)
            {
                SetState(State.CuttingToSewingTransition);
            }
            else
            {
                SetState(State.BeforeFabric);
            }
        }
    }

    public void SetSewingFailed()
    {
        _sewingFailed = true;
        _sewingFailMessage = null;
    }

    public void SetSewingFailedReason(string message)
    {
        _sewingFailed = true;
        _sewingFailMessage = message;
    }

    void Update()
    {
        if (DebugSkipEntirePuzzle)
        {
            DebugSkipEntirePuzzle = false;
            Complete();
        }

        if (_state == State.Sewing)
        {
            SewingPainter.MouseStateOverride = EarDestination.IsBeingDragged && _sewingAction.IsPressed() && !_sewingFailed
                ? MouseLinePainter.CustomMouseState.Pressed
                : MouseLinePainter.CustomMouseState.Released;

            if (!_sewingAction.IsPressed())
            {
                _sewingFailed = false;
                _sewingFailMessage = null;
            }

            InstructionOutput.text = 0 switch
            {
                _ when _sewingFailed => string.IsNullOrEmpty(_sewingFailMessage)
                    ? "Oops! Try to keep the thread on the edge."
                    : _sewingFailMessage,
                _ when EarDestination.IsBeingDragged => "Sew the ears together at their edges. Press Space to start the sewing machine.",
                _ => "Grab the ear with your mouse",
            };
        }
    }

    // Indirection to be called from an UnityEvent; setting enum arguments doesn't seem to work
    public void SetState_FabricAnimation() => SetState(State.FabricAnimation);
    public void SetState_FabricResult() => SetState(State.FabricResult);
    public void SetState_SewingFinished() => SetState(State.SewingFinished);

    public void SubmitCuttingPrecision(float precision)
    {
        _cuttingPrecision = precision;

        var result = (string)null;
        foreach (var (threshold, message) in CutProgressMessages)
        {
            if (precision < threshold)
            {
                result = message;
                break;
            }
        }
        result ??= CutProgressMessages.Values.Last();


        InstructionOutput.text = result;
    }

    public void SubmitSewingPrecision(float precision)
    {

    }

    public async void SetState(State newState)
    {
        _state = newState;
        Debug.Log($"State: {newState}");

        static async void executeItemAppearAnimation(DragDropItem item, float duration)
        {
            Debug.Log($"[BEGIN] executeItemAppearAnimation({item}, {duration:F2})");
            var state = TransitionController.FlipState.Capture(item.Visuals);
            state.ApplyTo(item.Visuals);
            await Awaitable.NextFrameAsync();

            item.Show();

            await item.Transitions.Execute(
                state.WithOffset(Vector3.down * 2.0f).TransitionTo(state,
                item.Visuals, duration, TransitionController.Transition.CUBIC_OUT_INTERPOLATION)
            ).WaitUntilFinished();

            Debug.Log($"[FINISH] executeItemAppearAnimation({item}, {duration:F2})");
            item.enabled = true;
        }

        switch (newState)
        {
            case State.Uninitialised:
                CuttingStageContainer.SetActive(true);
                SewingStageContainer.SetActive(false);

                InstructionOutput.text = "Drop a piece of fabric onto the workspace";

                FabricItem.Hide();
                ScissorsItem.Hide();

                ActualFabricTransitions.gameObject.SetActive(false);
                ContinueButton.SetActive(false);
                UpdateProgressOutput();

                foreach (var ear in Ears) ear.gameObject.SetActive(false);
                EarDestination.Hide();
                SewingPainter.gameObject.SetActive(false);

                if (!DebugSkipCuttingStage)
                {
                    await Awaitable.NextFrameAsync();
                    SetState(State.BeforeFabric);
                }
                break;

            case State.BeforeFabric:
                executeItemAppearAnimation(FabricItem, ItemAppearDuration);
                break;

            case State.FabricAnimation:
                {
                    FabricItem.Hide();

                    ActualFabricTransitions.gameObject.SetActive(true);
                    var state = TransitionController.FlipState.CaptureUnscaled(ActualFabricTransitions.transform);
                    var fabricItemState = TransitionController.FlipState.Capture(FabricItem.Visuals);

                    await ActualFabricTransitions
                        .Execute(
                            fabricItemState.TransitionTo(state,
                            ActualFabricTransitions.transform, FabricTransitionDuration, TransitionController.Transition.CUBIC_INTERPOLATION)
                        )
                        .WaitUntilFinished();

                    SetState(State.Cutting);
                    break;
                }

            case State.Cutting:
                InstructionOutput.text = "Cut out an ear shape according to the picture";
                _cuttingPrecision = null;
                executeItemAppearAnimation(ScissorsItem, ItemAppearDuration);
                break;

            case State.FabricResult:
                {
                    if (_cuttingPrecision is not { } precision)
                    {
                        _state = State.Cutting;
                        break;
                    }

                    ScissorsItem.Hide();

                    if (precision >= CutSuccessThreshold)
                    {
                        InstructionOutput.text = "Good work";
                        _cutFabricCount++;
                        UpdateProgressOutput();
                    }
                    else
                    {
                        InstructionOutput.text = "That won't do, you'll need to try again";
                    }

                    ContinueButton.SetActive(true);

                    break;
                }
            case State.CuttingToSewingTransition:
                {
                    var transparent = new Color(0.0f, 0.0f, 0.0f, 0.0f);

                    // Hack: there is no way in unity to have an inspector field for an object with multiple components, so just get a reference manually here
                    var transitions = StageTransitionOverlay.GetComponent<TransitionController>();
                    await transitions.Execute(TransitionController.Transition.Create(
                        transparent, Color.black,
                        StageTransitionFadeDuration * 0.5f, Color.Lerp,
                        v => StageTransitionOverlay.color = v,
                        TransitionController.Transition.CUBIC_IN_INTERPOLATION
                    )).WaitUntilFinished();

                    CuttingStageContainer.SetActive(false);
                    SewingStageContainer.SetActive(true);

                    await transitions.Execute(TransitionController.Transition.Create(
                        Color.black, transparent,
                        StageTransitionFadeDuration * 0.5f, Color.Lerp,
                        v => StageTransitionOverlay.color = v,
                        TransitionController.Transition.CUBIC_IN_INTERPOLATION
                    )).WaitUntilFinished();

                    SetState(State.BeforeSewing);
                    break;
                }

            case State.BeforeSewing:
                {
                    CuttingStageContainer.SetActive(false);
                    SewingStageContainer.SetActive(true);
                    EarDropArea.SetActive(true);

                    InstructionOutput.text = "Place both parts of the ear under the sewing machine";

                    await Awaitable.NextFrameAsync();

                    var staggerIndex = 0;
                    foreach (var ear in Ears)
                    {
                        var state = TransitionController.FlipState.Capture(ear.Visuals);

                        Awaitable.WaitForSecondsAsync(staggerIndex++ * EarAppearStagger).GetAwaiter().OnCompleted(async () =>
                        {
                            ear.gameObject.SetActive(true);

                            await ear.Transitions.Execute(state.WithOffset(Vector3.left * 10.0f).TransitionTo(state,
                                ear.Visuals, EarAppearDuration, TransitionController.Transition.CUBIC_OUT_INTERPOLATION
                            )).WaitUntilFinished();

                            ear.enabled = true;
                        });
                    }

                    break;
                }
            case State.Sewing:
                EarDropArea.SetActive(false);
                EarDestination.enabled = true;
                SewingPainter.gameObject.SetActive(true);
                break;
            case State.SewingFinished:
                InstructionOutput.text = "Good work! Drop the completed ear back.";
                EarDestination.Payload = "SewedEar";
                SewingPainter.AllowDrawing = false;
                break;
        }
    }
}
