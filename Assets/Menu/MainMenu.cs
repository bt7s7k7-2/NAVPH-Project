using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The first screen of the game. Saving and options are not done yet, so for now only New Game
/// does something.
/// </summary>
public class MainMenu : MonoBehaviour
{
    public Button NewGameButton;
    // Scene where a new game begins, it has to be listed in the build settings
    public string FirstScene = "Test";

    void Start()
    {
        NewGameButton.onClick.AddListener(() => SceneManager.LoadScene(FirstScene));
    }
}
