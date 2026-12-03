using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Volume, brightness and fullscreen settings, shared by the main menu and the pause menu. Changes
/// apply right away and are remembered between runs.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    public Slider VolumeSlider;
    public Slider BrightnessSlider;
    public Toggle FullscreenToggle;
    public Button BackButton;

    public UnityEvent OnClose;

    private const string VolumeKey = "Volume";
    private const string BrightnessKey = "Brightness";
    // Read by the ScreenBrightness shader on the pause menu's top layer
    private static readonly int BrightnessId = Shader.PropertyToID("_ScreenBrightness");

    [RuntimeInitializeOnLoadMethod]
    static void ApplySaved()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1.0f);
        Shader.SetGlobalFloat(BrightnessId, PlayerPrefs.GetFloat(BrightnessKey, 1.0f));
    }

    void Awake()
    {
        VolumeSlider.onValueChanged.AddListener(SetVolume);
        BrightnessSlider.onValueChanged.AddListener(SetBrightness);
        FullscreenToggle.onValueChanged.AddListener(value => Screen.fullScreen = value);
        BackButton.onClick.AddListener(Close);
    }

    void OnEnable()
    {
        VolumeSlider.SetValueWithoutNotify(AudioListener.volume);
        BrightnessSlider.SetValueWithoutNotify(Shader.GetGlobalFloat(BrightnessId));
        FullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
    }

    public void Close()
    {
        gameObject.SetActive(false);
        OnClose.Invoke();
    }

    private void SetVolume(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
    }

    private void SetBrightness(float value)
    {
        Shader.SetGlobalFloat(BrightnessId, value);
        PlayerPrefs.SetFloat(BrightnessKey, value);
    }
}
