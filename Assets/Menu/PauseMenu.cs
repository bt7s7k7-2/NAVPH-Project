using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Opens with Escape anywhere but the main menu and pauses the game. A running puzzle clock is not
/// stopped, so pausing can't buy extra time, the menu only warns about it. Saving is not done yet,
/// so the Save button does nothing for now.
/// </summary>
public partial class PauseMenu : MonoBehaviour
{
    public GameObject Panel;
    public GameObject ClockWarning;
    public SettingsMenu Settings;
    // Used only when the current scene has no event system of its own
    public GameObject FallbackEventSystem;
    public Button MainMenuButton;
    public Button ReturnButton;
    public Button SettingsButton;
    public Button QuitButton;
    public string MainMenuScene = "Main Menu";

    [AutoStaticsCleanup] public static bool IsOpen { get; private set; }

    private InputAction _cancel;
    private InputActionMap _playerControls;
    private bool _playerControlsWereOn;
    private GameObject _selectedBefore;

    // A single pause menu lives through the whole game, so no scene has to include it
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        DontDestroyOnLoad(Instantiate(Resources.Load<PauseMenu>("PauseMenu")));
    }

    void Awake()
    {
        _cancel = InputSystem.actions.FindAction("UI/Cancel", throwIfNotFound: true);
        _playerControls = InputSystem.actions.FindActionMap("Player", throwIfNotFound: true);

        MainMenuButton.onClick.AddListener(GoToMainMenu);
        ReturnButton.onClick.AddListener(Close);
        SettingsButton.onClick.AddListener(OpenSettings);
        QuitButton.onClick.AddListener(Quit);
        Settings.OnClose.AddListener(() => Panel.SetActive(true));
    }

    void Update()
    {
        if (!_cancel.WasPressedThisFrame()) return;

        if (Settings.gameObject.activeSelf) Settings.Close();
        else if (IsOpen) Close();
        else if (FindAnyObjectByType<MainMenu>() == null) Open();
    }

    private void Open()
    {
        IsOpen = true;
        Panel.SetActive(true);

        var clock = FindAnyObjectByType<CountdownTimer>();
        var clockRunning = clock != null && clock.IsRunning;
        ClockWarning.SetActive(clockRunning);
        if (!clockRunning) Time.timeScale = 0.0f;

        _playerControlsWereOn = _playerControls.enabled;
        _playerControls.Disable();

        FallbackEventSystem.SetActive(EventSystem.current == null);
        // Nothing stays selected, so Enter or Space can't reach the game behind the menu
        _selectedBefore = EventSystem.current.currentSelectedGameObject;
        EventSystem.current.SetSelectedGameObject(null);
    }

    private void Close()
    {
        IsOpen = false;
        Panel.SetActive(false);
        Settings.gameObject.SetActive(false);
        Time.timeScale = 1.0f;

        if (_playerControlsWereOn) _playerControls.Enable();
        EventSystem.current.SetSelectedGameObject(_selectedBefore);
        FallbackEventSystem.SetActive(false);
    }

    private void OpenSettings()
    {
        Panel.SetActive(false);
        Settings.gameObject.SetActive(true);
    }

    private void GoToMainMenu()
    {
        Close();
        SceneManager.LoadScene(MainMenuScene);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
