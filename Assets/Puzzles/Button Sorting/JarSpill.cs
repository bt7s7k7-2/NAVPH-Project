using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// The full jar at the start of the puzzle. The player takes the lid off and carries the jar over
/// the cloth, where it tips over and the buttons pour out. Once empty it goes back on the table.
/// </summary>
[RequireComponent(typeof(SortingGroup))]
public class JarSpill : MonoBehaviour
{
    public ButtonJar Jar;
    public Collider2D Table;
    public Collider2D Lid;
    public Transform LidOnTable;
    public SpriteRenderer FullJar;
    // The empty jar is drawn in two parts so the sorted buttons can lie between them
    public SpriteRenderer Glass;
    public SpriteRenderer Front;
    public float PourAngle = 110.0f;
    public float TiltSpeed = 300.0f;
    public float PourInterval = 0.06f;
    public float MoveDuration = 0.3f;
    public AudioClip LidOffSound;
    public AudioClip LidOnSound;

    public UnityEvent OnLidOff;
    public UnityEvent<Vector3> OnPour;
    public UnityEvent OnEmpty;

    private InputAction _click;
    private InputAction _point;
    // Draws the whole jar above the buttons while it is carried
    private SortingGroup _carried;
    private Vector3 _restPosition;
    private Vector3 _lidPosition;
    private Quaternion _lidRotation;
    private bool _wasPressed;
    private bool _isLidOn;
    private bool _isHeld;
    private Vector3 _grabOffset;
    private float _tilt;
    private float _nextPour;
    private int _left;
    private Coroutine _return;

    void Awake()
    {
        _click = InputSystem.actions.FindAction("UI/Click", throwIfNotFound: true);
        _point = InputSystem.actions.FindAction("UI/Point", throwIfNotFound: true);
        _carried = GetComponent<SortingGroup>();
        _restPosition = transform.position;
        _lidPosition = Lid.transform.position;
        _lidRotation = Lid.transform.rotation;
    }

    void Update()
    {
        var pointer = Camera.main.ScreenToWorldPoint(_point.ReadValue<Vector2>());
        pointer.z = 0.0f;

        var isPressed = _click.IsPressed() && !PauseMenu.IsOpen;
        if (isPressed && !_wasPressed) Press(pointer);
        if (!isPressed && _isHeld) PutBack();
        _wasPressed = isPressed;

        if (_isHeld) Carry(pointer);
    }

    /// <summary>
    /// Puts the jar back on the table, closed and full of buttons.
    /// </summary>
    public void Fill(int buttons)
    {
        StopAllCoroutines();
        _return = null;
        _left = buttons;
        _isLidOn = true;
        _isHeld = false;
        _tilt = 0.0f;
        _carried.enabled = false;
        transform.SetPositionAndRotation(_restPosition, Quaternion.identity);
        Lid.transform.SetPositionAndRotation(_lidPosition, _lidRotation);
        ShowFull(true);
        enabled = true;
    }

    public void CloseLid()
    {
        GameAudio.PlaySound(LidOnSound);
        StartCoroutine(Move(Lid.transform, _lidPosition, _lidRotation));
    }

    private void Press(Vector3 pointer)
    {
        if (_isLidOn)
        {
            if (!Lid.OverlapPoint(pointer)) return;

            _isLidOn = false;
            StartCoroutine(Move(Lid.transform, LidOnTable.position, LidOnTable.rotation));
            GameAudio.PlaySound(LidOffSound);
            OnLidOff.Invoke();
            return;
        }

        if (_return != null || !Jar.Contains(pointer)) return;

        _isHeld = true;
        _grabOffset = transform.position - pointer;
        _carried.enabled = true;
    }

    private void Carry(Vector3 pointer)
    {
        transform.position = pointer + _grabOffset;

        // Over the cloth the jar tips over, upright again anywhere else
        var targetTilt = Table.OverlapPoint(transform.position) ? PourAngle : 0.0f;
        _tilt = Mathf.MoveTowards(_tilt, targetTilt, TiltSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0.0f, 0.0f, _tilt);

        if (_tilt < PourAngle * 0.75f || Time.time < _nextPour) return;

        _nextPour = Time.time + PourInterval;
        _left--;
        OnPour.Invoke(Jar.Mouth.position);
        if (_left > 0) return;

        ShowFull(false);
        PutBack();
    }

    private void PutBack()
    {
        _isHeld = false;
        _tilt = 0.0f;
        _return = StartCoroutine(Return());
    }

    private IEnumerator Return()
    {
        yield return Move(transform, _restPosition, Quaternion.identity);
        _carried.enabled = false;
        _return = null;
        if (_left > 0) yield break;

        enabled = false;
        OnEmpty.Invoke();
    }

    private IEnumerator Move(Transform target, Vector3 position, Quaternion rotation)
    {
        var startPosition = target.position;
        var startRotation = target.rotation;

        for (var time = 0.0f; time < MoveDuration; time += Time.deltaTime)
        {
            var t = Mathf.SmoothStep(0.0f, 1.0f, time / MoveDuration);
            target.SetPositionAndRotation(Vector3.Lerp(startPosition, position, t), Quaternion.Slerp(startRotation, rotation, t));
            yield return null;
        }

        target.SetPositionAndRotation(position, rotation);
    }

    private void ShowFull(bool full)
    {
        FullJar.enabled = full;
        Glass.enabled = !full;
        Front.enabled = !full;
    }
}
