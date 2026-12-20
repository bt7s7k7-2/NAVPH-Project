using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// A drawer on the side of a puzzle with the items the player brought along. Clicking the arrow
/// slides it out from under the frame and the items can be dragged out onto their place.
/// </summary>
public class PuzzleInventory : MonoBehaviour
{
    [System.Serializable]
    public class Item
    {
        // Lies in one of the slots and needs a collider so it can be picked up
        public SpriteRenderer Icon;
        public Collider2D Target;
        public UnityEvent OnUsed;
    }

    public Transform Drawer;
    public GameObject Strip;
    public SpriteRenderer Arrow;
    public Sprite OpenArrow;
    public Sprite CloseArrow;
    public float OpenDistance = 2.76f;
    public float SlideSpeed = 15.0f;
    public bool StartOpen = false;
    // A carried item is drawn above the puzzle frame
    public int CarriedSortingOrder = 100;
    public List<Item> Items;

    private InputAction _click;
    private InputAction _point;
    private Collider2D _arrowArea;
    private Vector3 _closedPosition;
    private bool _isOpen;
    private bool _wasPressed;
    private Item _held;
    private Transform _slot;
    private int _slotSortingOrder;
    private Vector3 _grabOffset;

    void Awake()
    {
        _click = InputSystem.actions.FindAction("UI/Click", throwIfNotFound: true);
        _point = InputSystem.actions.FindAction("UI/Point", throwIfNotFound: true);
        _arrowArea = Arrow.GetComponent<Collider2D>();
        _closedPosition = Drawer.localPosition;
        if (StartOpen)
        {
            _isOpen = true;
            Drawer.localPosition = _closedPosition + Vector3.right * OpenDistance;
            Arrow.sprite = CloseArrow;
            Strip.SetActive(true);
        }
    }

    void Update()
    {
        var pointer = Camera.main.ScreenToWorldPoint(_point.ReadValue<Vector2>());
        pointer.z = 0.0f;

        var isPressed = _click.IsPressed() && !PauseMenu.IsOpen;
        if (isPressed && !_wasPressed) Press(pointer);
        if (!isPressed && _held != null) Drop();
        _wasPressed = isPressed;

        if (_held != null) _held.Icon.transform.position = pointer + _grabOffset;

        var target = _isOpen ? _closedPosition + Vector3.right * OpenDistance : _closedPosition;
        Drawer.localPosition = Vector3.MoveTowards(Drawer.localPosition, target, SlideSpeed * Time.deltaTime);
        // Hidden when closed, on a wide screen it would show past the edge of the picture
        Strip.SetActive(Drawer.localPosition != _closedPosition);
    }

    private void Press(Vector3 pointer)
    {
        if (_arrowArea.OverlapPoint(pointer))
        {
            _isOpen = !_isOpen;
            Arrow.sprite = _isOpen ? CloseArrow : OpenArrow;
            return;
        }

        _held = Items.Find(v => v.Icon != null && v.Icon.gameObject.activeInHierarchy && v.Icon.transform.IsChildOf(Strip.transform) && v.Icon.GetComponent<Collider2D>().OverlapPoint(pointer));
        if (_held == null) return;

        var icon = _held.Icon;
        _slot = icon.transform.parent;
        _slotSortingOrder = icon.sortingOrder;
        _grabOffset = icon.transform.position - pointer;
        icon.transform.SetParent(transform, true);
        icon.sortingOrder = CarriedSortingOrder;
    }

    private void Drop()
    {
        var item = _held;
        _held = null;

        if (item.Target != null && item.Target.OverlapPoint(item.Icon.transform.position))
        {
            // The item stays where it was put
            item.Icon.transform.SetParent(item.Target.transform, true);
            item.OnUsed.Invoke();
            return;
        }

        item.Icon.transform.SetParent(_slot, true);
        item.Icon.transform.localPosition = Vector3.zero;
        item.Icon.sortingOrder = _slotSortingOrder;
    }
}
