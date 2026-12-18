using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Loads the target scene on demand with a smooth fade-to-black transition. Can optionally link
/// with another <c>SceneTransition</c> component in the target scene to which the player will be
/// moved, e.g. linking inside and outside of the same door.
/// </summary>
public partial class SceneTransition : MonoBehaviour
{
    public string TargetScene;
    /// <summary>
    /// <c>SceneTransition</c> component in the target scene to link to (game object name).
    /// </summary>
    public string TargetPoint;
    /// <summary>
    /// When the player arrives to this transition from a linked transition, you can use this field
    /// to offset the arrival position so they don't arrive inside a wall.
    /// </summary>
    public Vector2 ArrivalOffset;
    public UnityEvent OnArrival;

    [AutoStaticsCleanup] protected static string _receivingPoint = null;
    [AutoStaticsCleanup] private static bool _isTransitioning = false;
    [AutoStaticsCleanup] private static Action _pendingArrivalCallback = null;

    public static bool IsTransitioning => _isTransitioning;

    void Start()
    {
        if (_receivingPoint != gameObject.name) return;
        _receivingPoint = null;

        HandleArrival();
    }

    public void HandleArrival()
    {
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            player.transform.position = transform.position + (Vector3)ArrivalOffset;
        }

        var cameraFollow = FindAnyObjectByType<PlayerCameraFollow>();
        if (cameraFollow != null)
        {
            cameraFollow.SnapToTarget();
        }

        if (_isTransitioning)
        {
            _pendingArrivalCallback = () => OnArrival.Invoke();
        }
        else
        {
            OnArrival.Invoke();
        }
    }

    public void Transfer()
    {
        TransferTo(TargetScene, TargetPoint);
    }

    public static void TransferTo(string targetScene, string targetPoint = null)
    {
        if (_isTransitioning) return;
        _isTransitioning = true;
        _pendingArrivalCallback = null;
        _receivingPoint = String.IsNullOrEmpty(targetPoint) ? null : targetPoint;

        DialogueGui.Instance?.CloseForTransition();
        InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Disable();

        SceneTransitionFader.GetOrCreate().RunTransition(targetScene);
    }

    internal static void FinishTransition()
    {
        _isTransitioning = false;
        InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Enable();

        var callback = _pendingArrivalCallback;
        _pendingArrivalCallback = null;
        callback?.Invoke();
    }

    public async void TransferAfterDelay(float delay)
    {
        await Awaitable.WaitForSecondsAsync(delay);
        Transfer();
    }
}

internal sealed partial class SceneTransitionFader : MonoBehaviour
{
    private const float FadeOutDuration = 0.35f;
    private const float HoldBlackDuration = 0.08f;
    private const float FadeInDuration = 0.35f;

    [AutoStaticsCleanup] private static SceneTransitionFader _instance = null;

    private Canvas _canvas;
    private Image _overlay;

    public static SceneTransitionFader GetOrCreate()
    {
        if (_instance != null) return _instance;

        var go = new GameObject("SceneTransitionFader");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<SceneTransitionFader>();
        _instance.BuildUi();
        return _instance;
    }

    private void BuildUi()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 32767;
        gameObject.AddComponent<GraphicRaycaster>();

        var imgGo = new GameObject("FadeOverlay");
        imgGo.transform.SetParent(transform, false);
        _overlay = imgGo.AddComponent<Image>();
        _overlay.color = new Color(0f, 0f, 0f, 0f);
        _overlay.raycastTarget = false;

        var rect = _overlay.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _canvas.enabled = false;
    }

    public async void RunTransition(string targetScene)
    {
        try
        {
            _canvas.enabled = true;
            _overlay.raycastTarget = true;

            await Fade(0f, 1f, FadeOutDuration);

            var loadOp = SceneManager.LoadSceneAsync(targetScene);
            while (loadOp != null && !loadOp.isDone)
            {
                await Awaitable.NextFrameAsync();
            }

            // Let new scene Start() hooks run (player placement, camera snap, flag bindings) while black
            await Awaitable.NextFrameAsync();

            if (HoldBlackDuration > 0f)
            {
                float hold = 0f;
                while (hold < HoldBlackDuration)
                {
                    hold += Time.unscaledDeltaTime;
                    await Awaitable.NextFrameAsync();
                }
            }

            await Fade(1f, 0f, FadeInDuration);
        }
        finally
        {
            if (_overlay != null)
            {
                _overlay.color = new Color(0f, 0f, 0f, 0f);
                _overlay.raycastTarget = false;
            }
            if (_canvas != null)
            {
                _canvas.enabled = false;
            }

            SceneTransition.FinishTransition();
        }
    }

    private async Awaitable Fade(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float alpha = Mathf.SmoothStep(from, to, t);
            _overlay.color = new Color(0f, 0f, 0f, alpha);
            await Awaitable.NextFrameAsync();
        }
        _overlay.color = new Color(0f, 0f, 0f, to);
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }
}
