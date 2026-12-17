using TMPro;
using UnityEngine;

public class CutoutShape : MonoBehaviour
{
    [Header("Items")]
    public DragDropItem FabricItem;
    public DragDropItem ScissorsItem;

    [Header("Shared")]
    public TextMeshProUGUI InstructionOutput;
    public GameObject ContinueButton;

    [Header("Cutting Stage")]
    public float CutSuccessThreshold = 0.9f;
    public int RequiredFabricCount = 2;
    public TransitionController ActualFabricTransitions;
    public MouseLinePainter CuttingPainter;
    public TextMeshProUGUI ProgressOutput;

    public enum State
    {
        Uninitialised,
        BeforeFabric,
        FabricAnimation,
        Cutting,
        FabricResult,
        BeforeSewing,
    }

    protected State _state = State.Uninitialised;
    private float? _cuttingPrecision = null;
    private int _cutFabricCount = 0;

    void Start()
    {
        SetState(State.Uninitialised);
    }

    public void UpdateProgressOutput()
    {
        ProgressOutput.text = $"{_cutFabricCount} / {RequiredFabricCount}";
    }

    public async void Continue()
    {
        ContinueButton.SetActive(false);

        if (_state == State.FabricResult)
        {
            var state = TransitionController.FlipState.CaptureUnscaled(ActualFabricTransitions.transform);

            await ActualFabricTransitions.Execute(
                state.TransitionTo(state.WithOffset(Vector3.left * 10.0f),
                ActualFabricTransitions.transform, 0.25f, TransitionController.Transition.CUBIC_INTERPOLATION)
            ).WaitUntilFinished();

            ActualFabricTransitions.gameObject.SetActive(false);
            state.ApplyTo(ActualFabricTransitions.transform);
            CuttingPainter.Clear();

            if (_cutFabricCount >= RequiredFabricCount)
            {
                SetState(State.BeforeSewing);
            }
            else
            {
                SetState(State.BeforeFabric);
            }
        }
    }

    // Indirection to be called from an UnityEvent; setting enum arguments doesn't seem to work
    public void SetState_FabricAnimation() => SetState(State.FabricAnimation);
    public void SetState_FabricResult() => SetState(State.FabricResult);

    public void SubmitCuttingPrecision(float precision)
    {
        _cuttingPrecision = precision;
        InstructionOutput.text = precision switch
        {
            < 0.1f => "Good start...",
            < 0.7f => "Getting there...",
            < 0.9f => "Almost...",
            _ => "Great!"
        };
    }

    public void SetState(State newState)
    {
        _state = newState;
        Debug.Log($"State: {newState}");

        static async void executeItemAppearAnimation(DragDropItem item)
        {
            var state = TransitionController.FlipState.Capture(item.Visuals);

            item.CanvasGroup.alpha = 1.0f;
            item.CanvasGroup.blocksRaycasts = true;

            await item.Transitions.Execute(
                state.WithOffset(Vector3.down * 2.0f).TransitionTo(state,
                item.Visuals, 0.25f, TransitionController.Transition.CUBIC_OUT_INTERPOLATION)
            ).WaitUntilFinished();

            item.enabled = true;
        }

        static void disableItem(DragDropItem item)
        {
            item.CanvasGroup.blocksRaycasts = false;
            item.CanvasGroup.alpha = 0.0f;
            item.enabled = false;
        }

        switch (newState)
        {
            case State.Uninitialised:
                InstructionOutput.text = "<- Drop a piece of fabric onto the workspace";

                disableItem(FabricItem);
                disableItem(ScissorsItem);

                ActualFabricTransitions.gameObject.SetActive(false);
                ContinueButton.SetActive(false);
                UpdateProgressOutput();

                Awaitable.NextFrameAsync().GetAwaiter().OnCompleted(() => SetState(State.BeforeFabric));
                break;

            case State.BeforeFabric:
                executeItemAppearAnimation(FabricItem);
                break;

            case State.FabricAnimation:
                {
                    disableItem(FabricItem);

                    ActualFabricTransitions.gameObject.SetActive(true);
                    var state = TransitionController.FlipState.CaptureUnscaled(ActualFabricTransitions.transform);
                    var fabricItemState = TransitionController.FlipState.Capture(FabricItem.Visuals);
                    ActualFabricTransitions
                        .Execute(
                            fabricItemState.TransitionTo(state,
                            ActualFabricTransitions.transform, 0.25f, TransitionController.Transition.CUBIC_INTERPOLATION)
                        )
                        .WaitUntilFinished().GetAwaiter().OnCompleted(() => SetState(State.Cutting));

                    break;
                }

            case State.Cutting:
                InstructionOutput.text = "<- Cut out an ear shape according to the picture";
                _cuttingPrecision = null;
                executeItemAppearAnimation(ScissorsItem);
                break;

            case State.FabricResult:
                {
                    if (_cuttingPrecision is not { } precision)
                    {
                        _state = State.Cutting;
                        break;
                    }

                    disableItem(ScissorsItem);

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

            case State.BeforeSewing:

                break;
        }
    }
}
