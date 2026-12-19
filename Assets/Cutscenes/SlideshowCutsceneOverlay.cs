using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen fade-to-black slideshow cutscene player.
/// Pauses DialogueGui input/reveal while active so it can be triggered seamlessly
/// mid-dialogue (e.g. Pin sewing his ear, Teddy finale transformation).
/// </summary>
public partial class SlideshowCutsceneOverlay : MonoBehaviour
{
    [Header("Cutscene Frame Sequences")]
    public Sprite[] PinEarFrames;
    public Sprite[] TeddyFinaleFrames;

    [Header("Timing")]
    public float FadeDuration = 0.45f;
    public float FrameHoldDuration = 1.9f;
    public float MinHoldBeforeSkip = 0.35f;

    [AutoStaticsCleanup] public static SlideshowCutsceneOverlay Instance { get; private set; }
    [AutoStaticsCleanup] public static bool IsPlaying { get; private set; }

    private Canvas _canvas;
    private Image _backdropImage;
    private Image _frameImage;
    private Image _fadeOverlay;

    private void Awake()
    {
        Instance = this;
        BuildUi();
        _canvas.enabled = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsPlaying = false;
        }
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("SlideshowCutsceneCanvas");
        canvasGo.transform.SetParent(transform, false);

        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 600;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // Solid black backdrop behind letterboxed frames (only enabled while frames are shown)
        var bgGo = new GameObject("Backdrop");
        bgGo.transform.SetParent(canvasGo.transform, false);
        _backdropImage = bgGo.AddComponent<Image>();
        _backdropImage.color = Color.black;
        _backdropImage.raycastTarget = true;
        _backdropImage.enabled = false;
        StretchFull(_backdropImage.rectTransform);

        // Full-screen cutscene image
        var frameGo = new GameObject("CutsceneFrame");
        frameGo.transform.SetParent(canvasGo.transform, false);
        _frameImage = frameGo.AddComponent<Image>();
        _frameImage.color = Color.white;
        _frameImage.preserveAspect = true;
        _frameImage.raycastTarget = false;
        StretchFull(_frameImage.rectTransform);

        // Black fade curtain on top of the frame
        var fadeGo = new GameObject("FadeOverlay");
        fadeGo.transform.SetParent(canvasGo.transform, false);
        _fadeOverlay = fadeGo.AddComponent<Image>();
        _fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
        _fadeOverlay.raycastTarget = false;
        StretchFull(_fadeOverlay.rectTransform);
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static void PlayPinEar()
    {
        if (Instance == null || Instance.PinEarFrames == null || Instance.PinEarFrames.Length == 0)
        {
            Debug.LogWarning("SlideshowCutsceneOverlay: PinEarFrames not configured in current scene.");
            MarkPinEarSewn();
            return;
        }
        Instance.PlaySequenceAsync(Instance.PinEarFrames, stayBlackAtEnd: false, onScreenBlack: MarkPinEarSewn, onComplete: null);
    }

    private static void MarkPinEarSewn()
    {
        var state = DialogueState.GetInstance();
        state.Machine.s_pin_ear_sewn = true;
        ((DialogueMachine.DialogueImpl.IContext)state).NotifyFlagChange();
    }

    public static void PlayTeddyFinale()
    {
        if (Instance == null || Instance.TeddyFinaleFrames == null || Instance.TeddyFinaleFrames.Length == 0)
        {
            Debug.LogWarning("SlideshowCutsceneOverlay: TeddyFinaleFrames not configured in current scene.");
            return;
        }
        Instance.PlaySequenceAsync(Instance.TeddyFinaleFrames, stayBlackAtEnd: false, onScreenBlack: null, onComplete: null);
    }

    public static void FadeOutToEnding()
    {
        if (Instance == null)
        {
            SceneTransition.TransferTo("Main Menu");
            return;
        }
        Instance.FadeOutToEndingAsync();
    }

    private async void PlaySequenceAsync(Sprite[] frames, bool stayBlackAtEnd, Action onScreenBlack, Action onComplete)
    {
        IsPlaying = true;
        DialogueGui.SetSuppressedForCutscene(true);
        _canvas.enabled = true;

        var playerMap = InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false);
        bool wasPlayerEnabled = playerMap != null && playerMap.enabled;
        playerMap?.Disable();

        try
        {
            // Fade smoothly to black over the live game (dialogue stays hidden so no empty box flashes)
            _backdropImage.enabled = false;
            _frameImage.enabled = false;
            SetFadeAlpha(0f);
            await FadeAsync(0f, 1f, FadeDuration);

            onScreenBlack?.Invoke();

            _backdropImage.enabled = true;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] == null) continue;

                _frameImage.sprite = frames[i];
                _frameImage.enabled = true;

                await FadeAsync(1f, 0f, FadeDuration);
                await HoldOrAdvanceAsync(FrameHoldDuration, MinHoldBeforeSkip);
                await FadeAsync(0f, 1f, FadeDuration);
            }

            if (!stayBlackAtEnd)
            {
                // Restore dialogue while screen is still black so fade-from-black reveals it cleanly
                _frameImage.enabled = false;
                _backdropImage.enabled = false;
                DialogueGui.SetSuppressedForCutscene(false);
                await FadeAsync(1f, 0f, FadeDuration);
                _canvas.enabled = false;
            }
        }
        finally
        {
            DialogueGui.SetSuppressedForCutscene(false);
            IsPlaying = false;
            if (wasPlayerEnabled && (DialogueGui.Instance == null || !DialogueGui.Instance.gameObject.activeInHierarchy))
            {
                playerMap?.Enable();
            }
            onComplete?.Invoke();
        }
    }

    private async void FadeOutToEndingAsync()
    {
        IsPlaying = true;
        DialogueGui.Instance?.CloseForTransition();
        InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Disable();

        _canvas.enabled = true;
        _backdropImage.enabled = false;
        _frameImage.enabled = false;
        SetFadeAlpha(0f);

        try
        {
            await FadeAsync(0f, 1f, 1.25f);
            await Awaitable.WaitForSecondsAsync(1.5f);
        }
        finally
        {
            IsPlaying = false;
            SceneTransition.TransferTo("Main Menu");
        }
    }

    private async Awaitable FadeAsync(float from, float to, float duration)
    {
        float elapsed = 0f;
        SetFadeAlpha(from);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetFadeAlpha(Mathf.Lerp(from, to, t));
            await Awaitable.NextFrameAsync();
        }
        SetFadeAlpha(to);
    }

    private async Awaitable HoldOrAdvanceAsync(float holdDuration, float minHold)
    {
        float elapsed = 0f;
        while (elapsed < holdDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= minHold && AdvancePressedThisFrame())
            {
                break;
            }
            await Awaitable.NextFrameAsync();
        }
    }

    private static bool AdvancePressedThisFrame()
    {
        if (PauseMenu.IsOpen) return false;
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
            return true;
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            return true;
        return false;
    }

    private void SetFadeAlpha(float alpha)
    {
        var c = _fadeOverlay.color;
        c.a = alpha;
        _fadeOverlay.color = c;
    }
}
