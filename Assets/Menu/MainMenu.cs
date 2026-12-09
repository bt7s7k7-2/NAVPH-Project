using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The first screen of the game. Loading saved games is not done yet, so Load Game does nothing
/// for now.
/// </summary>
public class MainMenu : MonoBehaviour
{
    public Button NewGameButton;
    public Button OptionsButton;
    public SettingsMenu Settings;
    // Scene where a new game begins, it has to be listed in the build settings
    public string FirstScene = "House";

    private InputAction _cancel;

    void Start()
    {
        _cancel = InputSystem.actions.FindAction("UI/Cancel", throwIfNotFound: true);
        NewGameButton.onClick.AddListener(() =>
        {
            DialogueState.GetInstance().Reset();
            SceneManager.LoadScene(FirstScene);
        });
        OptionsButton.onClick.AddListener(() => Settings.gameObject.SetActive(true));
    }

    void Update()
    {
        if (_cancel.WasPressedThisFrame() && Settings.gameObject.activeSelf) Settings.Close();
    }
}
