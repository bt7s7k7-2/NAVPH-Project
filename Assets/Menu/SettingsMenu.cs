using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Volume and fullscreen settings, shared by the main menu and the pause menu. Changes apply right away
/// and are remembered between runs.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    public Slider VolumeSlider;
    public Toggle FullscreenToggle;
    public Button BackButton;

    public UnityEvent OnClose;

    private const string VolumeKey = "Volume";

    [RuntimeInitializeOnLoadMethod]
    static void ApplySavedVolume()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1.0f);
    }

    void Awake()
    {
        VolumeSlider.onValueChanged.AddListener(SetVolume);
        FullscreenToggle.onValueChanged.AddListener(value => Screen.fullScreen = value);
        BackButton.onClick.AddListener(Close);
    }

    void OnEnable()
    {
        VolumeSlider.SetValueWithoutNotify(AudioListener.volume);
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
}
