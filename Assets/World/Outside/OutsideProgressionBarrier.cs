using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Soft progression barrier for the Outside scene.
/// When the player walks past an unfinished NPC toward the next one, a dark gradient and animated
/// scribbles creep over the screen; before reaching the next NPC, the screen fades completely to
/// black and returns the player to where the gradient began.
/// </summary>
public class OutsideProgressionBarrier : MonoBehaviour
{
    [Serializable]
    public struct BarrierGate
    {
        [Tooltip("Dialogue flag that must become true before the player can pass this gate.")]
        public string RequiredFlag;
        [Tooltip("World X where the gradient and scribbles start appearing, and where the player is returned.")]
        public float StartX;
        [Tooltip("World X where the screen hits complete black and teleports the player back to StartX.")]
        public float BlockX;
    }

    [Header("Assets")]
    public Sprite GradientSprite;
    public VideoClip ScribblesClip;
    public Material ScribblesMaterial;

    [Header("Gates (Ordered Left to Right)")]
    public List<BarrierGate> Gates = new()
    {
        new BarrierGate { RequiredFlag = "s_jar_story_finished", StartX = 2.5f, BlockX = 9.0f },
        new BarrierGate { RequiredFlag = "s_pin_story_finished", StartX = 19.6f, BlockX = 23.8f },
        new BarrierGate { RequiredFlag = "s_zip_story_finished", StartX = 28.0f, BlockX = 35.5f },
        new BarrierGate { RequiredFlag = "s_loom_quest_given", StartX = 41.0f, BlockX = 49.5f },
    };

    [Header("World Gradient Wall")]
    public string WorldSortingLayer = "Overlay";
    public int WorldSortingOrder = 5;
    public float WorldGradientHeight = 14.0f;
    public float WorldGradientExtraRight = 3.0f;

    [Header("Transition Timing")]
    public float ReturnOffset = 0.5f;
    public float FadeToBlackDuration = 0.2f;
    public float HoldBlackDuration = 0.25f;
    public float FadeFromBlackDuration = 0.5f;
    public int OverlayCanvasSortingOrder = 500;

    private Transform _playerTransform;
    private Rigidbody2D _playerBody;
    private PlayerCameraFollow _cameraFollow;

    private SpriteRenderer _worldGradientRenderer;
    private SpriteRenderer _worldBlackExtensionRenderer;
    private Sprite _solidPixelSprite;
    private Texture2D _solidPixelTexture;
    private Canvas _overlayCanvas;
    private RawImage _scribblesImage;
    private Image _blackCurtainImage;
    private VideoPlayer _videoPlayer;
    private RenderTexture _scribblesRT;

    private int _activeGateIndex = -1;
    private bool _isResetting;
    private float _currentIntensity;

    private void Start()
    {
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            _playerTransform = player.transform;
            _playerBody = player.GetComponent<Rigidbody2D>();
        }

        _cameraFollow = FindAnyObjectByType<PlayerCameraFollow>();

        BuildWorldGradient();
        BuildOverlayUI();

        DialogueState.GetInstance().OnFlagChange += RefreshActiveGate;
        RefreshActiveGate();
    }

    private void OnDestroy()
    {
        if (DialogueState.GetInstance() != null)
        {
            DialogueState.GetInstance().OnFlagChange -= RefreshActiveGate;
        }

        if (_videoPlayer != null)
        {
            _videoPlayer.Stop();
            _videoPlayer.targetTexture = null;
        }

        if (_scribblesRT != null)
        {
            _scribblesRT.Release();
            Destroy(_scribblesRT);
            _scribblesRT = null;
        }

        if (_solidPixelSprite != null)
        {
            Destroy(_solidPixelSprite);
            _solidPixelSprite = null;
        }

        if (_solidPixelTexture != null)
        {
            Destroy(_solidPixelTexture);
            _solidPixelTexture = null;
        }
    }

    private void BuildWorldGradient()
    {
        if (GradientSprite == null) return;

        var go = new GameObject("ProgressionBarrier_WorldGradient");
        go.transform.SetParent(transform, false);
        _worldGradientRenderer = go.AddComponent<SpriteRenderer>();
        _worldGradientRenderer.sprite = GradientSprite;
        _worldGradientRenderer.sortingLayerName = WorldSortingLayer;
        _worldGradientRenderer.sortingOrder = WorldSortingOrder;
        _worldGradientRenderer.color = Color.white;
        go.SetActive(false);

        // Seamless dark extension to the right of the gradient so the barrier never visibly cuts off before the next NPC
        _solidPixelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        _solidPixelTexture.SetPixel(0, 0, Color.white);
        _solidPixelTexture.Apply();
        _solidPixelSprite = Sprite.Create(_solidPixelTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        var extGo = new GameObject("ProgressionBarrier_WorldBlackExtension");
        extGo.transform.SetParent(transform, false);
        _worldBlackExtensionRenderer = extGo.AddComponent<SpriteRenderer>();
        _worldBlackExtensionRenderer.sprite = _solidPixelSprite;
        _worldBlackExtensionRenderer.sortingLayerName = WorldSortingLayer;
        _worldBlackExtensionRenderer.sortingOrder = WorldSortingOrder;
        _worldBlackExtensionRenderer.color = new Color(0f, 0f, 0f, 239f / 255f);
        extGo.SetActive(false);
    }

    private void BuildOverlayUI()
    {
        var canvasGo = new GameObject("ProgressionBarrier_Canvas");
        canvasGo.transform.SetParent(transform, false);
        _overlayCanvas = canvasGo.AddComponent<Canvas>();
        _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _overlayCanvas.sortingOrder = OverlayCanvasSortingOrder;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 1. Looping scribbles video overlaid as crisp black ink
        if (ScribblesClip != null)
        {
            int width = ScribblesClip.width > 0 ? (int)ScribblesClip.width : 854;
            int height = ScribblesClip.height > 0 ? (int)ScribblesClip.height : 480;
            _scribblesRT = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "ProgressionBarrier_ScribblesRT",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _scribblesRT.Create();

            // Clear to white so before the first video frame arrives the cutout shader renders fully transparent.
            var prevRT = RenderTexture.active;
            RenderTexture.active = _scribblesRT;
            GL.Clear(true, true, Color.white);
            RenderTexture.active = prevRT;

            var videoGo = new GameObject("ScribblesOverlay");
            videoGo.transform.SetParent(canvasGo.transform, false);
            var videoRect = videoGo.AddComponent<RectTransform>();
            StretchFull(videoRect);

            _scribblesImage = videoGo.AddComponent<RawImage>();
            _scribblesImage.texture = _scribblesRT;
            _scribblesImage.raycastTarget = false;
            if (ScribblesMaterial != null)
            {
                _scribblesImage.material = ScribblesMaterial;
            }
            _scribblesImage.color = new Color(1f, 1f, 1f, 0f);
            _scribblesImage.enabled = false;

            _videoPlayer = videoGo.AddComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.waitForFirstFrame = false;
            _videoPlayer.isLooping = true;
            _videoPlayer.skipOnDrop = true;
            _videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _scribblesRT;
            _videoPlayer.clip = ScribblesClip;
            _videoPlayer.Play();
        }

        // 3. Solid black blackout curtain for final fade & teleport
        var blackGo = new GameObject("BlackoutCurtain");
        blackGo.transform.SetParent(canvasGo.transform, false);
        var blackRect = blackGo.AddComponent<RectTransform>();
        StretchFull(blackRect);
        _blackCurtainImage = blackGo.AddComponent<Image>();
        _blackCurtainImage.color = new Color(0f, 0f, 0f, 0f);
        _blackCurtainImage.raycastTarget = false;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void RefreshActiveGate()
    {
        _activeGateIndex = -1;
        var state = DialogueState.GetInstance();

        for (int i = 0; i < Gates.Count; i++)
        {
            var gate = Gates[i];
            if (string.IsNullOrWhiteSpace(gate.RequiredFlag)) continue;

            bool cleared = false;
            try
            {
                cleared = state.GetFlag(gate.RequiredFlag).Value;
            }
            catch (Exception)
            {
                cleared = false;
            }

            if (!cleared)
            {
                _activeGateIndex = i;
                break;
            }
        }

        UpdateWorldGradientTransform();
    }

    private void UpdateWorldGradientTransform()
    {
        if (_worldGradientRenderer == null || GradientSprite == null) return;

        if (_activeGateIndex < 0 || _activeGateIndex >= Gates.Count)
        {
            _worldGradientRenderer.gameObject.SetActive(false);
            if (_worldBlackExtensionRenderer != null) _worldBlackExtensionRenderer.gameObject.SetActive(false);
            return;
        }

        var gate = Gates[_activeGateIndex];
        float startX = gate.StartX;
        float endX = gate.BlockX + Mathf.Max(0f, WorldGradientExtraRight);
        float desiredWidth = Mathf.Max(0.5f, endX - startX);
        Vector2 spriteSize = GradientSprite.bounds.size;

        float scaleX = spriteSize.x > 0.0001f ? desiredWidth / spriteSize.x : 1f;
        float scaleY = spriteSize.y > 0.0001f ? WorldGradientHeight / spriteSize.y : 1f;

        _worldGradientRenderer.transform.position = new Vector3((startX + endX) * 0.5f, 0f, 0f);
        _worldGradientRenderer.transform.localScale = new Vector3(scaleX, scaleY, 1f);
        _worldGradientRenderer.gameObject.SetActive(true);

        if (_worldBlackExtensionRenderer != null)
        {
            const float extensionWidth = 60f;
            _worldBlackExtensionRenderer.transform.position = new Vector3(endX + extensionWidth * 0.5f, 0f, 0f);
            _worldBlackExtensionRenderer.transform.localScale = new Vector3(extensionWidth, WorldGradientHeight, 1f);
            _worldBlackExtensionRenderer.gameObject.SetActive(true);
        }
    }

    private void Update()
    {
        if (_isResetting || _playerTransform == null) return;

        if (_activeGateIndex < 0 || _activeGateIndex >= Gates.Count)
        {
            ApplyVisualIntensity(0f);
            return;
        }

        var gate = Gates[_activeGateIndex];
        float playerX = _playerTransform.position.x;

        if (playerX >= gate.BlockX)
        {
            _ = ResetPlayerToGateStartAsync(gate);
            return;
        }

        float targetT = Mathf.InverseLerp(gate.StartX, gate.BlockX, playerX);
        float smoothSpeed = targetT > _currentIntensity ? 8f : 5f;
        _currentIntensity = Mathf.MoveTowards(_currentIntensity, targetT, Time.unscaledDeltaTime * smoothSpeed);
        ApplyVisualIntensity(_currentIntensity);
    }

    private void ApplyVisualIntensity(float t)
    {
        float clamped = Mathf.Clamp01(t);

        if (_scribblesImage != null)
        {
            // Fade smoothly from 0% right at StartX up to 100% at BlockX with no sudden jump
            float scribbleAlpha = Mathf.Pow(clamped, 0.75f);
            _scribblesImage.color = new Color(1f, 1f, 1f, scribbleAlpha);
            _scribblesImage.enabled = scribbleAlpha > 0.001f;
        }

        if (_blackCurtainImage != null)
        {
            float blackout = Mathf.InverseLerp(0.80f, 1.0f, clamped);
            blackout = blackout * blackout;
            _blackCurtainImage.color = new Color(0f, 0f, 0f, blackout);
        }
    }

    private async Awaitable ResetPlayerToGateStartAsync(BarrierGate gate)
    {
        _isResetting = true;

        var playerMap = InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false);
        bool disabledPlayerInput = playerMap != null && playerMap.enabled;
        if (disabledPlayerInput)
        {
            playerMap.Disable();
        }

        if (_playerBody != null)
        {
            _playerBody.linearVelocity = Vector2.zero;
        }

        try
        {
            // 1. Finish fading completely to black
            float startBlack = _blackCurtainImage != null ? _blackCurtainImage.color.a : 0f;
            float elapsed = 0f;
            float fadeOutDur = Mathf.Max(0.01f, FadeToBlackDuration);
            while (elapsed < fadeOutDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(startBlack, 1f, Mathf.Clamp01(elapsed / fadeOutDur));
                if (_blackCurtainImage != null)
                {
                    _blackCurtainImage.color = new Color(0f, 0f, 0f, a);
                }
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }

            if (_blackCurtainImage != null)
            {
                _blackCurtainImage.color = Color.black;
            }

            // 2. Teleport player back to where the gradient began while screen is solid black
            if (_playerTransform != null)
            {
                var pos = _playerTransform.position;
                pos.x = gate.StartX - Mathf.Max(0f, ReturnOffset);
                _playerTransform.position = pos;
                if (_playerBody != null)
                {
                    _playerBody.position = new Vector2(pos.x, pos.y);
                    _playerBody.linearVelocity = Vector2.zero;
                }
            }

            _currentIntensity = 0f;
            if (_scribblesImage != null)
            {
                _scribblesImage.color = new Color(1f, 1f, 1f, 0f);
                _scribblesImage.enabled = false;
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.SnapToTarget();
            }

            // 3. Brief beat in black
            float holdElapsed = 0f;
            while (holdElapsed < HoldBlackDuration)
            {
                holdElapsed += Time.unscaledDeltaTime;
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }

            // 4. Fade back in cleanly
            elapsed = 0f;
            float fadeInDur = Mathf.Max(0.01f, FadeFromBlackDuration);
            while (elapsed < fadeInDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / fadeInDur));
                if (_blackCurtainImage != null)
                {
                    _blackCurtainImage.color = new Color(0f, 0f, 0f, a);
                }
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }

            if (_blackCurtainImage != null)
            {
                _blackCurtainImage.color = new Color(0f, 0f, 0f, 0f);
            }
        }
        catch (OperationCanceledException)
        {
            // Scene unloaded during reset
        }
        finally
        {
            if (disabledPlayerInput && playerMap != null)
            {
                playerMap.Enable();
            }
            _isResetting = false;
        }
    }
}
