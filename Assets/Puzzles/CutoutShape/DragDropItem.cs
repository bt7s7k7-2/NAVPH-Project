using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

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

    public TransitionController Transitions { get; protected set; }
    public CanvasGroup CanvasGroup { get; protected set; }

    private TransitionController.FlipState? _dragStart = null;

    void Awake()
    {
        Transitions = GetComponent<TransitionController>();
        CanvasGroup = GetComponent<CanvasGroup>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        var state = TransitionController.FlipState.Capture(Visuals);
        var original = TransitionController.FlipState.CaptureUnscaled(Visuals);
        Transitions.Execute(
            state.TransitionTo(original.WithScale(MouseoverAnimationScale),
            Visuals, 0.1f, TransitionController.Transition.CUBIC_INTERPOLATION)
        );
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_dragStart is { }) return;

        var state = TransitionController.FlipState.Capture(Visuals);
        var original = TransitionController.FlipState.CaptureUnscaled(Visuals);
        Transitions.Execute(
            state.TransitionTo(original,
            Visuals, 0.1f, TransitionController.Transition.CUBIC_INTERPOLATION)
        );
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Transitions.SkipTransitions();
        CanvasGroup.blocksRaycasts = false;
        _dragStart = TransitionController.FlipState.CaptureUnscaled(Visuals);

        OnDragStart.Invoke();
    }

    public void OnDrag(PointerEventData eventData)
    {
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
            Visuals.anchoredPosition += eventData.delta;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        CanvasGroup.blocksRaycasts = true;
        OnPointerExit(eventData);

        if (_dragStart is { } startState)
        {
            _dragStart = null;
            Transitions.Execute(
                TransitionController.FlipState.Capture(Visuals).TransitionTo(startState,
                Visuals, 0.25f, TransitionController.Transition.CUBIC_INTERPOLATION)
            );
        }

        OnDragEnd.Invoke();
    }
}
