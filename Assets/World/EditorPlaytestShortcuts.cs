#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Editor-only playtest shortcuts (completely stripped from game builds via #if UNITY_EDITOR).
/// - Press F9 inside any puzzle scene to complete the puzzle as if the player solved it normally.
/// - Hold Shift (handled in PlayerController / DialogueGui) to sprint and fast-forward dialogue.
/// </summary>
public sealed class EditorPlaytestShortcuts : MonoBehaviour
{
    private static EditorPlaytestShortcuts _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("EditorPlaytestShortcuts");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<EditorPlaytestShortcuts>();
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    void Update()
    {
        if (PauseMenu.IsOpen || SceneTransition.IsTransitioning) return;
        if (Keyboard.current == null || !Keyboard.current.f9Key.wasPressedThisFrame) return;

        TryCompleteActivePuzzle();
    }

    private static void TryCompleteActivePuzzle()
    {
        // Puzzle 1: Button Sorting
        var buttonSorting = FindAnyObjectByType<ButtonSortingGame>();
        if (buttonSorting != null)
        {
            buttonSorting.StopAllCoroutines();
            if (buttonSorting.Timer != null) buttonSorting.Timer.Stop();
            if (buttonSorting.Dragger != null) buttonSorting.Dragger.enabled = false;
            Debug.Log("[EditorPlaytest] Auto-completing Button Sorting (F9)");
            buttonSorting.OnSolved?.Invoke();
            return;
        }

        // Puzzle 2: Cutout Shape
        var cutoutShape = FindAnyObjectByType<CutoutShape>();
        if (cutoutShape != null)
        {
            Debug.Log("[EditorPlaytest] Auto-completing CutoutShape (F9)");
            DialogueState.GetInstance().GetFlag("s_pin_ear_retrieved").Value = true;
            SceneTransition.TransferTo("House");
            return;
        }

        // Puzzle 3: Stuck Zipper
        var zipper = FindAnyObjectByType<ZipperPuzzleController>();
        if (zipper != null && !zipper.IsSolved)
        {
            zipper.StopAllCoroutines();
            if (zipper.LinePainter != null) zipper.LinePainter.AllowDrawing = false;
            Debug.Log("[EditorPlaytest] Auto-completing Stuck Zipper (F9)");
            zipper.OnPuzzleSolved?.Invoke();
            return;
        }

        // Puzzle 4: Matching Button Eye
        var buttonEye = FindAnyObjectByType<MatchingButtonEyeGame>();
        if (buttonEye != null && buttonEye.CurrentPhase != MatchingButtonEyeGame.PuzzlePhase.Solved)
        {
            buttonEye.StopAllCoroutines();
            Debug.Log("[EditorPlaytest] Auto-completing Matching Button Eye (F9)");
            buttonEye.OnPuzzleSolved?.Invoke();
            return;
        }
    }
}
#endif
