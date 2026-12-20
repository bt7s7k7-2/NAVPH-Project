using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The first screen of the game.
/// </summary>
public partial class MainMenu : MonoBehaviour
{
    public Button NewGameButton;
    public Button LoadGameButton;
    public Button OptionsButton;
    public SettingsMenu Settings;
    public SaveSlotsMenu Slots;
    // Scene where a new game begins, it has to be listed in the build settings
    public string FirstScene = "House";
    public float LaunchHoldBlackDuration = 0.25f;
    public float LaunchFadeInDuration = 0.9f;

    [AutoStaticsCleanup] private static bool _hasFadedInOnce;

    private InputAction _cancel;

    void Start()
    {
        _cancel = InputSystem.actions.FindAction("UI/Cancel", throwIfNotFound: true);
        NewGameButton.onClick.AddListener(() =>
        {
            DialogueState.GetInstance().Reset();
            SceneTransition.TransferTo(FirstScene);
        });
        LoadGameButton.onClick.AddListener(() => Slots.Open(saving: false));
        OptionsButton.onClick.AddListener(() => Settings.gameObject.SetActive(true));

        if (!_hasFadedInOnce)
        {
            _hasFadedInOnce = true;
            _ = FadeInOnLaunchAsync();
        }
    }

    private async Awaitable FadeInOnLaunchAsync()
    {
        var canvasGo = new GameObject("LaunchFadeCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        var imgGo = new GameObject("BlackOverlay");
        imgGo.transform.SetParent(canvasGo.transform, false);
        var img = imgGo.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = true;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        try
        {
            float hold = 0f;
            while (hold < LaunchHoldBlackDuration)
            {
                hold += Time.unscaledDeltaTime;
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }

            img.raycastTarget = false;
            float elapsed = 0f;
            float dur = Mathf.Max(0.01f, LaunchFadeInDuration);
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                img.color = new Color(0f, 0f, 0f, 1f - t);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Scene unloaded before fade finished
        }
        finally
        {
            if (canvasGo != null) Destroy(canvasGo);
        }
    }

    void Update()
    {
        if (!_cancel.WasPressedThisFrame()) return;

        if (Slots.gameObject.activeSelf) Slots.Close();
        else if (Settings.gameObject.activeSelf) Settings.Close();
    }
}
