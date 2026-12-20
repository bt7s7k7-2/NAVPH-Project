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

    public event Action OnFlagChange;

    public void Reset()
    {
        Machine = new DialogueImpl(this);
        OnFlagChange?.Invoke();
    }

    private DialogueState()
    {
        Machine = new DialogueImpl(this);
    }

    [AutoStaticsCleanup] private static DialogueState _instance = null;
    public static DialogueState GetInstance() => _instance ??= new DialogueState();

    void DialogueImpl.IContext.NotifyFlagChange()
    {
        OnFlagChange?.Invoke();
    }

    void DialogueImpl.IContext.StartPuzzle(string name)
    {
        SceneTransition.TransferTo(name);
    }

    void DialogueImpl.IContext.TransferToScene(string sceneName, string targetPoint)
    {
        SceneTransition.TransferTo(sceneName, targetPoint);
    }

    void DialogueImpl.IContext.OpenVoiceBoxSelection()
    {
        VoiceBoxSelectionOverlay.OpenIfPresent();
    }

    void DialogueImpl.IContext.OpenCoreSelection()
    {
        VoiceBoxSelectionOverlay.OpenIfPresent();
    }

    void DialogueImpl.IContext.PlayTeddyIntroHandReach()
    {
        HouseIntroCutscene.PlayReachBeat();
    }

    void DialogueImpl.IContext.PlayTeddyIntroHandTear()
    {
        HouseIntroCutscene.PlayTearBeat();
    }

    void DialogueImpl.IContext.PlayPinEarCutscene()
    {
        SlideshowCutsceneOverlay.PlayPinEar();
    }

    void DialogueImpl.IContext.OpenTeddyRepairMinigame()
    {
        TeddyRepairOverlay.OpenIfPresent();
    }

    void DialogueImpl.IContext.PlayTeddyFinaleCutscene()
    {
        SlideshowCutsceneOverlay.PlayTeddyFinale();
    }

    void DialogueImpl.IContext.FadeOutToEnding()
    {
        SlideshowCutsceneOverlay.FadeOutToEnding();
    }
}
