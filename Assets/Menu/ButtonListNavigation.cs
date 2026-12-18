using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ButtonListNavigation : MonoBehaviour
{
    private InputAction _continueAction;
    private Selectable _firstElement;
    private int _lastChildCount = -1;
    private Vector2 _lastMousePos;
    private bool _hasMousePos;
    private float _lastMouseMoveTime = -10f;

    internal bool MouseMovedRecently => Time.unscaledTime - _lastMouseMoveTime <= 0.15f;

    void Awake()
    {
        _continueAction = InputSystem.actions.FindAction("Submit", throwIfNotFound: true);
    }

    void OnEnable()
    {
        _hasMousePos = false;
        _lastChildCount = -1;
    }

    void Update()
    {
        TrackMouseMovement();
        SyncChildButtons();

        if (_firstElement == null || !_firstElement.gameObject.activeInHierarchy)
        {
            _firstElement = GetComponentsInChildren<Selectable>().FirstOrDefault(v => v.enabled && v.gameObject.activeInHierarchy);
        }

        if (EventSystem.current is not { } eventSystem) return;

        if (eventSystem.currentSelectedGameObject == null && _firstElement != null)
        {
            _firstElement.Select();
        }

        if (_continueAction.WasPerformedThisFrame() && eventSystem.currentSelectedGameObject is { } selected)
        {
            ExecuteEvents.Execute(selected, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
        }
    }

    private void TrackMouseMovement()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        var pos = mouse.position.ReadValue();
        if (!_hasMousePos)
        {
            _lastMousePos = pos;
            _hasMousePos = true;
            return;
        }

        if ((pos - _lastMousePos).sqrMagnitude > 4f)
        {
            _lastMousePos = pos;
            _lastMouseMoveTime = Time.unscaledTime;
        }
    }

    private void SyncChildButtons()
    {
        if (transform.childCount == _lastChildCount) return;
        _lastChildCount = transform.childCount;

        foreach (var selectable in GetComponentsInChildren<Selectable>(includeInactive: true))
        {
            // Only the single EventSystem-selected option should light up, never a separate hover highlight
            if (selectable.transition == Selectable.Transition.SpriteSwap)
            {
                var ss = selectable.spriteState;
                if (ss.highlightedSprite != null)
                {
                    ss.highlightedSprite = null;
                    selectable.spriteState = ss;
                }
            }
            else if (selectable.transition == Selectable.Transition.ColorTint)
            {
                var cb = selectable.colors;
                if (cb.highlightedColor != cb.normalColor)
                {
                    cb.highlightedColor = cb.normalColor;
                    selectable.colors = cb;
                }
            }

            if (!selectable.TryGetComponent<HoverSelectProxy>(out var proxy))
            {
                proxy = selectable.gameObject.AddComponent<HoverSelectProxy>();
            }
            proxy.Init(this, selectable);
        }
    }

    private class HoverSelectProxy : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler
    {
        private ButtonListNavigation _owner;
        private Selectable _selectable;

        public void Init(ButtonListNavigation owner, Selectable selectable)
        {
            _owner = owner;
            _selectable = selectable;
        }

        public void OnPointerEnter(PointerEventData eventData) => TrySelect();
        public void OnPointerMove(PointerEventData eventData) => TrySelect();

        private void TrySelect()
        {
            if (_owner == null || _selectable == null || !_selectable.IsInteractable()) return;
            if (!_owner.MouseMovedRecently) return;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _selectable.gameObject) return;
            _selectable.Select();
        }
    }
}
