using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// A single piece of plushie stuffing that arcs out of the belly on a failed stroke
/// and must be dragged back into the belly before the player can draw again.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PlushGutsDraggable : MonoBehaviour
{
    [Header("Positions (World Space)")]
    public Vector3 BellyCenter = new Vector3(3.25f, -0.8f, -0.8f);

    [Header("Drag & Drop Settings")]
    public float GrabRadius = 1.25f;
    public float DropRadius = 1.65f;
    public Vector2 ClampMin = new Vector2(-1.2f, -4.2f);
    public Vector2 ClampMax = new Vector2(7.8f, 4.2f);

    [Header("Animation")]
    public float SpillDuration = 0.4f;
    public float SpillArcHeight = 1.1f;
    public float ReturnDuration = 0.25f;
    public float DragScaleMultiplier = 1.08f;

    [Header("Visual Feedback")]
    public Color NormalTint = Color.white;
    public Color OverBellyTint = new Color(0.82f, 1f, 0.85f, 1f);

    [Header("Events")]
    public UnityEvent OnReturnedToPlush;

    public bool IsSpilledOut { get; private set; }
    public bool IsDragging { get; private set; }

    private static PlushGutsDraggable _currentlyDragged;

    private SpriteRenderer _renderer;
    private Vector3 _baseScale;
    private Vector3 _dragOffset;
    private Coroutine _animRoutine;
    private int _baseSortingOrder;

    void Awake()
    {
        _renderer = GetComponent<SpriteRenderer>();
        _baseScale = transform.localScale;
        _baseSortingOrder = _renderer.sortingOrder;
        HideImmediate();
    }

    void OnDisable()
    {
        if (_currentlyDragged == this) _currentlyDragged = null;
    }

    public void SetCustomSprite(Sprite sprite)
    {
        if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
        if (sprite != null) _renderer.sprite = sprite;
    }

    public void SetBaseScale(Vector3 scale)
    {
        _baseScale = scale;
        transform.localScale = scale;
    }

    public void SetBaseSortingOrder(int order)
    {
        _baseSortingOrder = order;
        if (_renderer != null && !IsDragging) _renderer.sortingOrder = order;
    }

    public void HideImmediate()
    {
        StopAnim();
        if (_currentlyDragged == this) _currentlyDragged = null;

        IsSpilledOut = false;
        IsDragging = false;
        transform.position = BellyCenter;
        transform.localScale = _baseScale;
        transform.rotation = Quaternion.identity;

        _renderer.color = NormalTint;
        _renderer.sortingOrder = _baseSortingOrder;
        _renderer.enabled = false;
    }

    public void SpillOut(Vector3 targetPos, float delaySeconds)
    {
        StopAnim();
        if (_currentlyDragged == this) _currentlyDragged = null;

        IsDragging = false;
        IsSpilledOut = false;
        _animRoutine = StartCoroutine(SpillRoutine(targetPos, delaySeconds));
    }

    void Update()
    {
        if (!IsSpilledOut || _animRoutine != null || Camera.main == null || Mouse.current == null)
            return;

        if (PauseMenu.IsOpen)
        {
            if (IsDragging) EndDrag();
            return;
        }

        Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mouseWorld.z = BellyCenter.z;

        bool pressedThisFrame = Mouse.current.leftButton.wasPressedThisFrame;
        bool isPressed = Mouse.current.leftButton.isPressed;
        bool releasedThisFrame = Mouse.current.leftButton.wasReleasedThisFrame;

        if (!IsDragging && _currentlyDragged == null && pressedThisFrame && IsCursorOverGuts(mouseWorld))
        {
            IsDragging = true;
            _currentlyDragged = this;
            _dragOffset = transform.position - mouseWorld;
            transform.localScale = _baseScale * DragScaleMultiplier;
            _renderer.sortingOrder = _baseSortingOrder + 50;
        }

        if (IsDragging && isPressed)
        {
            Vector3 desired = mouseWorld + _dragOffset;
            desired.x = Mathf.Clamp(desired.x, ClampMin.x, ClampMax.x);
            desired.y = Mathf.Clamp(desired.y, ClampMin.y, ClampMax.y);
            desired.z = BellyCenter.z;
            transform.position = desired;

            bool overBelly = Vector2.Distance(transform.position, BellyCenter) <= DropRadius;
            _renderer.color = overBelly ? OverBellyTint : NormalTint;
        }

        if (IsDragging && (releasedThisFrame || !isPressed))
        {
            EndDrag();
            if (Vector2.Distance(transform.position, BellyCenter) <= DropRadius)
            {
                _animRoutine = StartCoroutine(ReturnRoutine());
            }
        }
    }

    private void EndDrag()
    {
        IsDragging = false;
        if (_currentlyDragged == this) _currentlyDragged = null;
        transform.localScale = _baseScale;
        _renderer.color = NormalTint;
        _renderer.sortingOrder = _baseSortingOrder;
    }

    private bool IsCursorOverGuts(Vector3 mouseWorld)
    {
        if (_renderer.sprite != null)
        {
            Bounds b = _renderer.bounds;
            b.Expand(0.25f);
            if (b.Contains(new Vector3(mouseWorld.x, mouseWorld.y, b.center.z))) return true;
        }

        return Vector2.Distance(mouseWorld, transform.position) <= GrabRadius;
    }

    private IEnumerator SpillRoutine(Vector3 targetPos, float delaySeconds)
    {
        if (delaySeconds > 0f) yield return new WaitForSeconds(delaySeconds);

        _renderer.enabled = true;
        _renderer.color = NormalTint;
        _renderer.sortingOrder = _baseSortingOrder;

        transform.position = BellyCenter;
        transform.localScale = _baseScale * 0.25f;
        transform.rotation = Quaternion.identity;

        float duration = Mathf.Max(0.05f, SpillDuration);
        float elapsed = 0f;
        float targetAngle = Random.Range(-32f, 32f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);

            Vector3 pos = Vector3.Lerp(BellyCenter, targetPos, ease);
            pos.y += Mathf.Sin(t * Mathf.PI) * SpillArcHeight;
            transform.position = pos;

            transform.localScale = _baseScale * Mathf.Lerp(0.25f, 1f, ease);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, targetAngle, ease));
            yield return null;
        }

        transform.position = targetPos;
        transform.localScale = _baseScale;
        transform.rotation = Quaternion.Euler(0f, 0f, targetAngle);
        IsSpilledOut = true;
        _animRoutine = null;
    }

    private IEnumerator ReturnRoutine()
    {
        IsSpilledOut = false;
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float duration = Mathf.Max(0.05f, ReturnDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            transform.position = Vector3.Lerp(startPos, BellyCenter, t);
            transform.localScale = Vector3.Lerp(_baseScale, _baseScale * 0.2f, t);
            transform.rotation = Quaternion.Lerp(startRot, Quaternion.identity, t);
            yield return null;
        }

        HideImmediate();
        _animRoutine = null;
        OnReturnedToPlush.Invoke();
    }

    private void StopAnim()
    {
        if (_animRoutine == null) return;
        StopCoroutine(_animRoutine);
        _animRoutine = null;
    }
}
