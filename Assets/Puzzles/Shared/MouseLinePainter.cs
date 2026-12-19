using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class MouseLinePainter : MonoBehaviour
{
    public LineRenderer Renderer;
    public float MinDistance = 0.1f;
    public bool AllowDrawing = true;
    public void SetAllowDrawing(bool value) => AllowDrawing = value; // Need a method to set it from UnityEvent

    public UnityEvent OnDrawingStarted;
    public UnityEvent OnDrawingUpdate;
    public UnityEvent OnDrawingFinished;

    public Transform MousePositionOverride;
    public enum CustomMouseState
    {
        None, Released, Pressed
    }
    public CustomMouseState MouseStateOverride;

    protected Vector2? _lastPosition = null;
    protected Vector3[] _points;
    protected int _pointCount = 0;
    protected InputAction _click;

    public void DumpPositions()
    {
        Debug.Log("Positions:\n" + String.Join('\n', _points[.._pointCount].Select(v => $"  - {{ x: {v.x}, y: {v.y}, z: 0 }}")));
    }

    public void Clear()
    {
        _pointCount = 0;
        _lastPosition = null;
        if (Renderer != null)
        {
            Renderer.positionCount = 0;
        }
    }

    void Awake()
    {
        _points = new Vector3[1024];
        _click = InputSystem.actions.FindAction("Click");
    }

    void Update()
    {
        if (!AllowDrawing || PauseMenu.IsOpen)
        {
            _lastPosition = null;
            return;
        }

        bool isPressed = (_click != null && _click.IsPressed()) ||
                         (Mouse.current != null && Mouse.current.leftButton.isPressed);

        if (MouseStateOverride != CustomMouseState.None)
        {
            isPressed = MouseStateOverride == CustomMouseState.Pressed;
        }

        if (isPressed)
        {
            if (Camera.main == null || Mouse.current == null || Renderer == null)
            {
                return;
            }

            var position = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());

            if (MousePositionOverride != null)
            {
                position = MousePositionOverride.position;
            }

            position = transform.InverseTransformPoint(position);
            position = new Vector3(
                Mathf.Clamp(position.x, -0.5f, 0.5f),
                Mathf.Clamp(position.y, -0.5f, 0.5f),
                0.0f
            );

            if (_lastPosition is null && (position.x == -0.5f || position.y == -0.5f || position.x == 0.5f || position.y == 0.5f))
            {
                // Do not start drawing when the mouse is not over the drawing area
                return;
            }

            if (_lastPosition is { } lastPosition)
            {
                float dist = Vector3.Distance(lastPosition, position);
                if (dist > MinDistance)
                {
                    if (_pointCount >= _points.Length)
                    {
                        Array.Resize(ref _points, _points.Length * 2);
                    }

                    _points[_pointCount++] = position;
                    _lastPosition = position;

                    Renderer.positionCount = _pointCount;
                    Renderer.SetPositions(_points);
                    OnDrawingUpdate.Invoke();
                }
                else if (dist > 0.002f)
                {
                    // Show a live preview tip without committing duplicate vertices
                    if (_pointCount >= _points.Length)
                    {
                        Array.Resize(ref _points, _points.Length * 2);
                    }

                    _points[_pointCount] = position;
                    Renderer.positionCount = _pointCount + 1;
                    Renderer.SetPositions(_points);
                }
            }
            else
            {
                _pointCount = 1;
                _points[0] = position;
                _lastPosition = position;

                Renderer.positionCount = 1;
                Renderer.SetPositions(_points);
                OnDrawingStarted.Invoke();
                OnDrawingUpdate.Invoke();
            }
        }
        else
        {
            if (_lastPosition != null)
            {
                if (Renderer != null)
                {
                    Renderer.positionCount = _pointCount;
                    if (_pointCount > 0)
                    {
                        Renderer.SetPositions(_points);
                    }
                }
                OnDrawingFinished.Invoke();
            }

            _lastPosition = null;
        }
    }
}
