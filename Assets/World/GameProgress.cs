using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Tracks cross-scene progression for NPC tasks, puzzle launches/returns, and player reputation.
/// </summary>
public static partial class GameProgress
{
    public const int InitialReputation = 100;
    public const int SnitchPenalty = 25;

    public enum NpcStage
    {
        NotStarted,
        // The task is taken but its puzzle is played somewhere else, like Jar's buttons at home
        Accepted,
        PuzzleCompleted,
        Finished
    }

    [AutoStaticsCleanup] private static int _reputation = InitialReputation;
    [AutoStaticsCleanup] private static Dictionary<string, NpcStage> _npcStages;
    [AutoStaticsCleanup] private static Dictionary<string, bool> _snitchedOn;
    [AutoStaticsCleanup] private static string _activePuzzleNpcId;
    [AutoStaticsCleanup] private static string _returnSceneName;
    [AutoStaticsCleanup] private static Vector3 _returnPlayerPosition;
    [AutoStaticsCleanup] private static bool _hasReturnPosition;
    [AutoStaticsCleanup] private static string _pendingPostPuzzleDialogueNpc;

    public static event Action<int, int> OnReputationChanged;

    public static int Reputation => _reputation;
    public static string ActivePuzzleNpcId => _activePuzzleNpcId;

    public static void Reset()
    {
        _reputation = InitialReputation;
        _npcStages = new Dictionary<string, NpcStage>();
        _snitchedOn = new Dictionary<string, bool>();
        _activePuzzleNpcId = null;
        _returnSceneName = null;
        _returnPlayerPosition = Vector3.zero;
        _hasReturnPosition = false;
        _pendingPostPuzzleDialogueNpc = null;
        OnReputationChanged?.Invoke(_reputation, 0);
    }

    public static NpcStage GetNpcStage(string npcId)
    {
        if (_npcStages != null && _npcStages.TryGetValue(npcId, out var stage))
        {
            return stage;
        }
        return NpcStage.NotStarted;
    }

    public static void SetNpcStage(string npcId, NpcStage stage)
    {
        _npcStages ??= new Dictionary<string, NpcStage>();
        _npcStages[npcId] = stage;
    }

    public static bool DidSnitchOn(string targetNpcId)
    {
        return _snitchedOn != null && _snitchedOn.TryGetValue(targetNpcId, out var value) && value;
    }

    public static void RecordSnitchChoice(string targetNpcId, bool snitch)
    {
        _snitchedOn ??= new Dictionary<string, bool>();
        _snitchedOn[targetNpcId] = snitch;
        if (snitch)
        {
            ChangeReputation(-SnitchPenalty);
        }
    }

    public static void ChangeReputation(int delta)
    {
        int previous = _reputation;
        _reputation = Mathf.Clamp(_reputation + delta, 0, InitialReputation);
        int appliedDelta = _reputation - previous;
        if (appliedDelta != 0)
        {
            OnReputationChanged?.Invoke(_reputation, appliedDelta);
        }
    }

    public static void StartPuzzleForNpc(string npcId, string puzzleSceneName)
    {
        _activePuzzleNpcId = npcId;
        _returnSceneName = SceneManager.GetActiveScene().name;
        _pendingPostPuzzleDialogueNpc = null;

        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            _returnPlayerPosition = player.transform.position;
            _hasReturnPosition = true;
        }
        else
        {
            _hasReturnPosition = false;
        }

        var playerMap = InputSystem.actions?.FindActionMap("Player");
        playerMap?.Enable();

        SceneManager.LoadScene(puzzleSceneName);
    }

    public static void CompleteActivePuzzle()
    {
        if (string.IsNullOrEmpty(_activePuzzleNpcId))
        {
            return;
        }

        string completedNpc = _activePuzzleNpcId;
        string returnScene = string.IsNullOrEmpty(_returnSceneName) ? "Outside" : _returnSceneName;

        SetNpcStage(completedNpc, NpcStage.PuzzleCompleted);
        _pendingPostPuzzleDialogueNpc = completedNpc;
        _activePuzzleNpcId = null;

        SceneManager.LoadScene(returnScene);
    }

    public static bool TryConsumeReturnPosition(out Vector3 position)
    {
        if (_hasReturnPosition)
        {
            position = _returnPlayerPosition;
            _hasReturnPosition = false;
            return true;
        }

        position = Vector3.zero;
        return false;
    }

    public static string ConsumePendingPostPuzzleDialogue()
    {
        string npcId = _pendingPostPuzzleDialogueNpc;
        _pendingPostPuzzleDialogueNpc = null;
        return npcId;
    }
}
