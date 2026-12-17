using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The first screen of the game.
/// </summary>
public class MainMenu : MonoBehaviour
{
    public Button NewGameButton;
    public Button LoadGameButton;
    public Button OptionsButton;
    public SettingsMenu Settings;
    public SaveSlotsMenu Slots;
    // Scene where a new game begins, it has to be listed in the build settings
    public string FirstScene = "House";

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
    }

    void Update()
    {
        if (!_cancel.WasPressedThisFrame()) return;

        if (Slots.gameObject.activeSelf) Slots.Close();
        else if (Settings.gameObject.activeSelf) Settings.Close();
    }
}
