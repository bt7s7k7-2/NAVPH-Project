using System;
using System.Collections.Generic;
using System.Reflection;
using DialogueMachine;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Global game state. This class provides an easy access to the current dialogue and, as state is
/// stored and defined in the dialogue definition, also provides wrappers for boolean flags. These
/// can be accessed via string, and therefore configurable in editor.
/// </summary>
public sealed partial class DialogueState : DialogueImpl.IContext
{
    public DialogueImpl Machine { get; private set; }
    public class FlagReference
    {
        protected DialogueState _owner;
        public readonly string Name;
        protected Func<bool> _getter;
        protected Action<bool> _setter;

        public FlagReference(DialogueState owner, string name, Func<bool> getter, Action<bool> setter)
        {
            _owner = owner;
            Name = name;
            _getter = getter;
            _setter = setter;
        }

        public bool Value
        {
            get => _getter();
            set
            {
                if (value == _getter()) return;
                _setter(value);
                ((DialogueImpl.IContext)_owner).NotifyFlagChange();
            }
        }
    }
    private Dictionary<string, FlagReference> _flags = null;

    public FlagReference GetFlag(string name)
    {
        GetAllFlags();
        return _flags[name];
    }

    public IEnumerable<FlagReference> GetAllFlags()
    {
        if (_flags == null)
        {
            _flags = new();

            foreach (var field in typeof(DialogueImpl).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.FieldType != typeof(bool)) continue;

                _flags[field.Name] = new FlagReference(
                    this, field.Name,
                    () => (bool)field.GetValue(Machine),
                    value => field.SetValue(Machine, value)
                );
            }
        }

        return _flags.Values;
    }

    public delegate void ReputationChangeEventHandler(int newValue, int delta);
    public event ReputationChangeEventHandler OnReputationChanged;
    public event Action OnFlagChange;

    public void Reset()
    {
        Machine = new DialogueImpl(this);
        OnFlagChange?.Invoke();
        OnReputationChanged?.Invoke(Machine.s_reputation, 0);
    }

    private DialogueState()
    {
        Machine = new DialogueImpl(this);
    }

    [AutoStaticsCleanup] private static DialogueState _instance = null;
    public static DialogueState GetInstance() => _instance ??= new DialogueState();

    void DialogueImpl.IContext.ChangeReputation(ref int reputation, int delta)
    {
        reputation += delta;
        OnReputationChanged?.Invoke(reputation, delta);
    }

    void DialogueImpl.IContext.NotifyFlagChange()
    {
        OnFlagChange?.Invoke();
    }

    void DialogueImpl.IContext.StartPuzzle(string name)
    {
        SceneManager.LoadScene(name);
    }
}
