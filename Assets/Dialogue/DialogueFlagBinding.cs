using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Activates or deactivates an object based on flag state to
/// </summary>
public class DialogueFlagBinding : MonoBehaviour
{
    public string Flag;
    public enum ActiveStateType { Ignore, ActiveWhenTrue, ActiveWhenFalse };
    public ActiveStateType ActiveState;

    [Serializable]
    public class AdditionalCondition
    {
        public string Flag;
        public bool ActiveState;
    }

    public List<AdditionalCondition> AdditionalConditions;

    private static bool GetRequiredBooleanState(ActiveStateType state) => state switch
    {
        ActiveStateType.ActiveWhenTrue => true,
        ActiveStateType.ActiveWhenFalse => false,
        _ => throw new ArgumentException("No expected boolean for state: " + state, nameof(state)),
    };

    private DialogueState.FlagReference FlagState => DialogueState.GetInstance().GetFlag(Flag);

    private void UpdateActiveState()
    {
        if (ActiveState == ActiveStateType.Ignore) return;

        if (FlagState.Value != GetRequiredBooleanState(ActiveState))
        {
            gameObject.SetActive(false);
            return;
        }

        foreach (var condition in AdditionalConditions)
        {
            var flag = DialogueState.GetInstance().GetFlag(condition.Flag);
            if (flag.Value != condition.ActiveState)
            {
                gameObject.SetActive(false);
                return;
            }
        }

        gameObject.SetActive(true);
    }

    void Start()
    {
        DialogueState.GetInstance().OnFlagChange += UpdateActiveState;
        UpdateActiveState();
    }

    void OnDestroy()
    {
        DialogueState.GetInstance().OnFlagChange -= UpdateActiveState;
    }

    public void SetFlag(bool state)
    {
        FlagState.Value = state;
        UpdateActiveState();
    }
}
