using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Plays the opening House cutscene where a giant hand reaches in from the right,
/// rips Teddy's voicebox and core out (swapping Teddy to his torn sprite), retreats,
/// and fades in the doorway light as the door unlocks.
/// </summary>
public partial class HouseIntroCutscene : MonoBehaviour
{
    [Header("References")]
    public SpriteRenderer ArmRenderer;
    public Sprite ArmOpenSprite;
    public Sprite ArmClosedSprite;
    public Transform TeddyTransform;
    public SpriteRenderer DoorLightRenderer;

    [Header("Arm Positions (World Space)")]
    public Vector3 OffscreenPosition = new Vector3(7.6f, -0.45f, 0f);
    public Vector3 ReachPosition = new Vector3(2.35f, -0.45f, 0f);
    public Vector3 GrabPosition = new Vector3(0.35f, -0.95f, 0f);

    [Header("Door Light")]
    public float DoorLightTargetAlpha = 0.4f;

    [Header("Audio")]
    public AudioClip TearSound;

    [AutoStaticsCleanup] public static HouseIntroCutscene Instance { get; private set; }
    [AutoStaticsCleanup] public static bool IsPlaying { get; private set; }

    private Vector3 _teddyBasePos;
    private bool _hasTeddyBasePos;
    private Canvas _rightCoverCanvas;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (TeddyTransform != null)
        {
            _teddyBasePos = TeddyTransform.localPosition;
            _hasTeddyBasePos = true;

            var triggerCollider = TeddyTransform.GetComponentInChildren<CircleCollider2D>();
            if (triggerCollider != null)
            {
                triggerCollider.radius = 1.1f;
            }
        }

        if (ArmRenderer != null)
        {
            ArmRenderer.transform.localPosition = OffscreenPosition;
            ArmRenderer.gameObject.SetActive(false);

            // Screen-space black bar over the right border during the intro cutscene so the arm never peeks out even while the camera shakes
            var canvasGo = new GameObject("IntroArmRightCoverCanvas");
            canvasGo.transform.SetParent(transform, false);
            _rightCoverCanvas = canvasGo.AddComponent<Canvas>();
            _rightCoverCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _rightCoverCanvas.sortingOrder = -1;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var barGo = new GameObject("RightBlackBar");
            barGo.transform.SetParent(canvasGo.transform, false);
            var barImg = barGo.AddComponent<Image>();
            barImg.color = Color.black;
            barImg.raycastTarget = false;
            var rt = barImg.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(92f, 0f);
            rt.anchoredPosition = Vector2.zero;
            _rightCoverCanvas.enabled = false;
        }

        bool alreadyBroken = DialogueState.GetInstance().Machine.s_teddy_broken;
        if (DoorLightRenderer != null)
        {
            var c = DoorLightRenderer.color;
            c.a = alreadyBroken ? DoorLightTargetAlpha : 0f;
            DoorLightRenderer.color = c;
            DoorLightRenderer.gameObject.SetActive(alreadyBroken);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsPlaying = false;
        }
    }

    public static void PlayReachBeat()
    {
        if (Instance != null)
        {
            Instance.RunReachBeatAsync();
        }
        else
        {
            DialogueGui.Instance?.StartDialogue("npc_teddy_after_reach");
        }
    }

    public static void PlayTearBeat()
    {
        if (Instance != null)
        {
            Instance.RunTearBeatAsync();
        }
        else
        {
            var state = DialogueState.GetInstance();
            state.Machine.s_teddy_broken = true;
            ((DialogueMachine.DialogueImpl.IContext)state).NotifyFlagChange();
        }
    }

    private async void RunReachBeatAsync()
    {
        IsPlaying = true;
        if (_rightCoverCanvas != null) _rightCoverCanvas.enabled = true;
        DialogueGui.Instance?.CloseForTransition();
        var playerMap = InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false);
        playerMap?.Disable();

        var cam = Camera.main;
        Vector3 camBasePos = cam != null ? cam.transform.position : Vector3.zero;

        try
        {
            // Room starts trembling before the hand appears
            await ShakeCameraAndTeddy(cam, camBasePos, 0.75f, 0.045f, 0.03f);

            // Giant open hand creeps in from the right toward Teddy as room music fades to silence
            GameAudio.FadeMusic(0f, 2.1f);
            if (ArmRenderer != null)
            {
                if (ArmOpenSprite != null) ArmRenderer.sprite = ArmOpenSprite;
                ArmRenderer.transform.localPosition = OffscreenPosition;
                ArmRenderer.gameObject.SetActive(true);

                await MoveArm(OffscreenPosition, ReachPosition, 2.1f, cam, camBasePos, 0.025f);
            }

            await Awaitable.WaitForSecondsAsync(0.25f);
        }
        finally
        {
            IsPlaying = false;
            if (cam != null) cam.transform.position = camBasePos;
            if (_hasTeddyBasePos && TeddyTransform != null) TeddyTransform.localPosition = _teddyBasePos;
        }

        // Resume Teddy's final warning line while the hand hovers menacingly
        DialogueGui.Instance?.StartDialogue("npc_teddy_after_reach");
    }

    private async void RunTearBeatAsync()
    {
        IsPlaying = true;
        if (_rightCoverCanvas != null) _rightCoverCanvas.enabled = true;
        DialogueGui.Instance?.CloseForTransition();
        var playerMap = InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false);
        playerMap?.Disable();

        var cam = Camera.main;
        Vector3 camBasePos = cam != null ? cam.transform.position : Vector3.zero;

        try
        {
            if (ArmRenderer != null)
            {
                if (ArmOpenSprite != null) ArmRenderer.sprite = ArmOpenSprite;
                ArmRenderer.gameObject.SetActive(true);

                // Hand lunges down onto Teddy
                await MoveArm(ArmRenderer.transform.localPosition, GrabPosition, 0.32f, cam, camBasePos, 0.04f);

                // Hand clamps shut and tears Teddy apart in silence
                if (ArmClosedSprite != null) ArmRenderer.sprite = ArmClosedSprite;
                GameAudio.PlaySound(TearSound);
                await ShakeCameraAndTeddy(cam, camBasePos, 0.55f, 0.11f, 0.08f);

                // Mark Teddy broken so sprite swaps to torn right as the hand pulls away
                var state = DialogueState.GetInstance();
                state.Machine.s_teddy_broken = true;
                ((DialogueMachine.DialogueImpl.IContext)state).NotifyFlagChange();

                // Pull the closed fist back out of the room while music slowly fades back in
                GameAudio.FadeMusic(1f, 2.2f);
                await MoveArm(GrabPosition, OffscreenPosition, 0.95f, cam, camBasePos, 0.03f);
                ArmRenderer.gameObject.SetActive(false);
            }
            else
            {
                GameAudio.PlaySound(TearSound);
                var state = DialogueState.GetInstance();
                state.Machine.s_teddy_broken = true;
                ((DialogueMachine.DialogueImpl.IContext)state).NotifyFlagChange();
                GameAudio.FadeMusic(1f, 2.0f);
            }

            // Brief pause, then doors creak open and yellow light shines in
            await Awaitable.WaitForSecondsAsync(0.35f);

            if (DoorLightRenderer != null)
            {
                DoorLightRenderer.gameObject.SetActive(true);
                float elapsed = 0f;
                const float fadeDuration = 1.0f;
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration));
                    var c = DoorLightRenderer.color;
                    c.a = Mathf.Lerp(0f, DoorLightTargetAlpha, t);
                    DoorLightRenderer.color = c;
                    await Awaitable.NextFrameAsync();
                }
            }
        }
        finally
        {
            IsPlaying = false;
            if (_rightCoverCanvas != null) _rightCoverCanvas.enabled = false;
            if (cam != null) cam.transform.position = camBasePos;
            if (_hasTeddyBasePos && TeddyTransform != null) TeddyTransform.localPosition = _teddyBasePos;
            if (!SceneTransition.IsTransitioning)
            {
                playerMap?.Enable();
            }
        }
    }

    private async Awaitable MoveArm(Vector3 from, Vector3 to, float duration, Camera cam, Vector3 camBasePos, float camShake)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (ArmRenderer != null)
            {
                ArmRenderer.transform.localPosition = Vector3.Lerp(from, to, t);
            }
            if (cam != null && camShake > 0f)
            {
                cam.transform.position = camBasePos + new Vector3(
                    Random.Range(-camShake, camShake),
                    Random.Range(-camShake, camShake),
                    0f);
            }
            await Awaitable.NextFrameAsync();
        }

        if (ArmRenderer != null) ArmRenderer.transform.localPosition = to;
        if (cam != null) cam.transform.position = camBasePos;
    }

    private async Awaitable ShakeCameraAndTeddy(Camera cam, Vector3 camBasePos, float duration, float camAmp, float teddyAmp)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            if (cam != null && camAmp > 0f)
            {
                cam.transform.position = camBasePos + new Vector3(
                    Random.Range(-camAmp, camAmp),
                    Random.Range(-camAmp, camAmp),
                    0f);
            }
            if (_hasTeddyBasePos && TeddyTransform != null && teddyAmp > 0f)
            {
                TeddyTransform.localPosition = _teddyBasePos + new Vector3(
                    Random.Range(-teddyAmp, teddyAmp),
                    Random.Range(-teddyAmp, teddyAmp),
                    0f);
            }
            await Awaitable.NextFrameAsync();
        }

        if (cam != null) cam.transform.position = camBasePos;
        if (_hasTeddyBasePos && TeddyTransform != null) TeddyTransform.localPosition = _teddyBasePos;
    }
}
