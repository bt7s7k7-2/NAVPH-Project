using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// Implements drag and drop behaviour for UI objects.
/// </summary>
[RequireComponent(typeof(TransitionController))]
[RequireComponent(typeof(CanvasGroup))]
public class DragDropItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IEndDragHandler, IDragHandler
{
    public RectTransform Visuals;
    public float MouseoverAnimationScale = 1.2f;
    public bool AbsolutePosition = false;
    public string Payload;
    public UnityEvent OnDropped;
    public UnityEvent OnDragStart;
    public UnityEvent OnDragEnd;
    public bool EnableReturnAnimation = true;

    public TransitionController Transitions { get; protected set; }
    public CanvasGroup CanvasGroup { get; protected set; }

    private TransitionController.FlipState? _dragStart = null;
    public bool IsBeingDragged => _dragStart != null;
    private Canvas _canvas;

    void Awake()
    {
        Transitions = GetComponent<TransitionController>();
        CanvasGroup = GetComponent<CanvasGroup>();
        _canvas = GetComponentInParent<Canvas>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // Indicate interactivity by growing on mouse over
        Transitions.FinishTransitionsNow();
        var state = TransitionController.FlipState.Capture(Visuals);
        var original = TransitionController.FlipState.CaptureUnscaled(Visuals);
        Transitions.Execute(
            state.TransitionTo(original.WithScale(MouseoverAnimationScale),
            Visuals, 0.1f, TransitionController.Transition.CUBIC_INTERPOLATION)
        );
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_dragStart is { }) return; // Do not shrink when dragging

        // Revert growing on mouse exit
        var state = TransitionController.FlipState.Capture(Visuals);
        var original = TransitionController.FlipState.CaptureUnscaled(Visuals);
        Transitions.Execute(
            state.TransitionTo(original,
            Visuals, 0.1f, TransitionController.Transition.CUBIC_INTERPOLATION)
        );
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Transitions.FinishTransitionsNow();
        // Make sure the destination object receives the drop event
        CanvasGroup.blocksRaycasts = false;
        _dragStart = TransitionController.FlipState.CaptureUnscaled(Visuals);

        OnDragStart.Invoke();
    }

    public void OnDrag(PointerEventData eventData)
    {
        // When dragging, we might want the mouse to be over a specific part of the visuals or it
        // should just maintain its relative position.
        if (AbsolutePosition)
        {
            var worldPosition = eventData.pointerCurrentRaycast.worldPosition;
            Visuals.position = new Vector3(
                worldPosition.x,
                worldPosition.y,
                Visuals.position.z
            );
        }
        else
        {
            Visuals.anchoredPosition += eventData.delta / _canvas.scaleFactor;
        }
    }

    public async void OnEndDrag(PointerEventData eventData)
    {
        if (!enabled) return;

        if (EnableReturnAnimation && _dragStart is { } startState)
        {
            _dragStart = null;
            // When dropped animate the visuals returning to their original position. When the drop
            // was accepted by the destinations, preventing this animation by destroying or
            // disabling this object is its responsibility, see the enabled check at the top.
            await Transitions.Execute(
                TransitionController.FlipState.Capture(Visuals).TransitionTo(startState,
                Visuals, 0.25f, TransitionController.Transition.CUBIC_INTERPOLATION)
            ).WaitUntilFinished();

            CanvasGroup.blocksRaycasts = true;
        }
        else
        {
            CanvasGroup.blocksRaycasts = true;
            OnPointerExit(eventData);
        }

        OnDragEnd.Invoke();
    }

    public void Show()
    {
        CanvasGroup.alpha = 1.0f;
        CanvasGroup.blocksRaycasts = true;
    }

    public void Hide()
    {
        CanvasGroup.blocksRaycasts = false;
        CanvasGroup.alpha = 0.0f;
    }
}
