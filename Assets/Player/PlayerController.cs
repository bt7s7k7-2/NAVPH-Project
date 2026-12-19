using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    public float Speed = 1.0f;
    public InputActionAsset InputActions;
    public SpriteRenderer Renderer;
    [SerializeField] public Dictionary<MoveDirection, Sprite> MovementSprites;

    [Header("Walk Animation")]
    public float AnimationFps = 6.5f;
    public bool InsertIdleBetweenSteps = true;
    public Sprite[] WalkDownFrames;
    public Sprite[] WalkUpFrames;
    public Sprite[] WalkLeftFrames;
    public Sprite[] WalkRightFrames;

    private Rigidbody2D _rigidbody;
    private InputAction _moveAction;
    private MoveDirection _currentDirection = MoveDirection.Down;
    private float _animTimer = 0.0f;
    private bool _wasMoving = false;

    void Start()
    {
        _rigidbody = GetComponent<Rigidbody2D>();
        _moveAction = InputSystem.actions.FindAction("Move", throwIfNotFound: true);
    }

    void FixedUpdate()
    {
        var vector = _moveAction.ReadValue<Vector2>();
        float speedMultiplier = 1.0f;
        float animMultiplier = 1.0f;
#if UNITY_EDITOR
        if (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed))
        {
            speedMultiplier = 3.0f;
            animMultiplier = 2.0f;
        }
#endif
        _rigidbody.linearVelocity = vector * (Speed * speedMultiplier);

        if (vector.sqrMagnitude < Mathf.Epsilon)
        {
            if (_wasMoving)
            {
                _wasMoving = false;
                _animTimer = 0.0f;
                if (MovementSprites != null && MovementSprites.TryGetValue(_currentDirection, out var idleSprite))
                {
                    Renderer.sprite = idleSprite;
                }
            }
            return;
        }

        var direction = Mathf.Abs(vector.x) >= Mathf.Abs(vector.y) ? (
            vector.x > 0 ? MoveDirection.Right : MoveDirection.Left
        ) : (
            vector.y > 0 ? MoveDirection.Up : MoveDirection.Down
        );

        if (!_wasMoving || direction != _currentDirection)
        {
            _currentDirection = direction;
            _animTimer = 0.0f;
            _wasMoving = true;
        }
        else
        {
            _animTimer += Time.fixedDeltaTime * Mathf.Max(0.1f, AnimationFps) * animMultiplier;
        }

        var frames = GetWalkFrames(direction);
        if (frames != null && frames.Length > 0)
        {
            Sprite idleSprite = null;
            bool hasIdle = InsertIdleBetweenSteps
                && MovementSprites != null
                && MovementSprites.TryGetValue(direction, out idleSprite)
                && idleSprite != null;

            Sprite nextSprite;
            if (hasIdle && frames.Length == 2)
            {
                // Classic 4-step RPG cycle: Step 1 -> Idle -> Step 2 -> Idle
                int step = Mathf.FloorToInt(_animTimer) % 4;
                nextSprite = step switch
                {
                    0 => frames[0],
                    1 => idleSprite,
                    2 => frames[1],
                    _ => idleSprite
                };
            }
            else
            {
                int frameIndex = Mathf.FloorToInt(_animTimer) % frames.Length;
                nextSprite = frames[frameIndex];
            }

            if (nextSprite != null)
            {
                Renderer.sprite = nextSprite;
                return;
            }
        }

        if (MovementSprites != null && MovementSprites.TryGetValue(direction, out var sprite))
        {
            Renderer.sprite = sprite;
        }
    }

    private Sprite[] GetWalkFrames(MoveDirection direction)
    {
        return direction switch
        {
            MoveDirection.Down => WalkDownFrames,
            MoveDirection.Up => WalkUpFrames,
            MoveDirection.Left => WalkLeftFrames,
            MoveDirection.Right => WalkRightFrames,
            _ => null
        };
    }
}
