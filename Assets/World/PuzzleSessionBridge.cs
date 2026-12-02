using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hooks into active puzzle scenes started from NPC dialogue, returns the player to the world
/// once the puzzle is solved, restores their position, and starts the post-puzzle dialogue.
/// </summary>
public class PuzzleSessionBridge : MonoBehaviour
{
    private bool _completionScheduled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var root = new GameObject("PuzzleSessionBridge");
        DontDestroyOnLoad(root);
        root.AddComponent<PuzzleSessionBridge>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StopAllCoroutines();
        _completionScheduled = false;

        if (!string.IsNullOrEmpty(GameProgress.ActivePuzzleNpcId))
        {
            HookActivePuzzle();
            return;
        }

        if (GameProgress.TryConsumeReturnPosition(out var returnPosition))
        {
            var player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                player.transform.position = returnPosition;
            }
        }

        string pendingNpc = GameProgress.ConsumePendingPostPuzzleDialogue();
        if (!string.IsNullOrEmpty(pendingNpc))
        {
            StartCoroutine(TriggerPostPuzzleDialogueNextFrame(pendingNpc));
        }
    }

    private void HookActivePuzzle()
    {
        var buttonSorting = FindAnyObjectByType<ButtonSortingGame>();
        if (buttonSorting != null)
        {
            buttonSorting.OnSolved.AddListener(() => SchedulePuzzleReturn(1.5f));
            return;
        }

        var zipper = FindAnyObjectByType<ZipperPuzzleController>();
        if (zipper != null)
        {
            zipper.OnPuzzleSolved.AddListener(() => SchedulePuzzleReturn(1.5f));
            return;
        }

        var comparer = FindAnyObjectByType<DrawingComparer>();
        var painter = FindAnyObjectByType<MouseLinePainter>();
        if (comparer != null && painter != null)
        {
            painter.OnDrawingFinished.AddListener(comparer.EvaluateFinal);
            comparer.OnPassed.AddListener(() =>
            {
                painter.AllowDrawing = false;
                SchedulePuzzleReturn(1.2f);
            });
        }
    }

    private void SchedulePuzzleReturn(float delaySeconds)
    {
        if (_completionScheduled) return;
        _completionScheduled = true;
        StartCoroutine(ReturnAfterDelay(delaySeconds));
    }

    private IEnumerator ReturnAfterDelay(float delaySeconds)
    {
        yield return new WaitForSecondsRealtime(delaySeconds);
        GameProgress.CompleteActivePuzzle();
    }

    private IEnumerator TriggerPostPuzzleDialogueNextFrame(string npcId)
    {
        yield return null;

        string targetLabel = $"npc_{npcId}";
        var triggers = FindObjectsByType<DialogueTrigger>();
        foreach (var trigger in triggers)
        {
            if (trigger.Label == targetLabel)
            {
                trigger.Trigger();
                yield break;
            }
        }

        if (DialogueGui.Instance != null)
        {
            DialogueGui.Instance.StartDialogue(targetLabel);
        }
    }
}
