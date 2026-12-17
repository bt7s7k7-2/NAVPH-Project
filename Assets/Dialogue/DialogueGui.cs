using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DialogueMachine;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Handles all NPC interactions via dialogue
/// </summary>
public partial class DialogueGui : MonoBehaviour, IDialogueHost
{
    public TextMeshProUGUI CharacterNameElement;
    public TextMeshProUGUI DialogueTextElement;
    public Button ChoiceOptionButtonTemplate;
    public GameObject CharacterSpeakingContainer;
    public float TextRevealSpeed = 10.0f;
    public Image LeftSprite;
    public Image RightSprite;

    [Serializable]
    public class CharacterInfo
    {
        public enum DisplayPositionType
        {
            Left, Right,
        }

        public string Name;
        public Sprite DefaultSprite;
        public DisplayPositionType DisplayPosition;
        [SerializeField] public Dictionary<string, Sprite> Sprites;
    }
    [SerializeField] public Dictionary<string, CharacterInfo> Characters;
    private readonly Dictionary<string, string> _lastSpritePerCharacter = new();

    private InputAction _continueAction;

    private DialogueManager<DialogueImpl> _dialogue;
    private string _textToReveal = "";
    private float _revealIndex = 0;

    [AutoStaticsCleanup] public static DialogueGui Instance { get; private set; } = null;
    // Lets the music change with the character being talked to
    public static event Action<string> OnDialogueStarted;

    private enum State
    {
        Inactive,
        Uninitialised,
        RevealingText,
        ShowingText,
        WaitingForChoice,
    }

    private State _state = State.Inactive;
    private bool _initialized;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        EnsureInitialized();
        if (_state == State.Inactive)
        {
            gameObject.SetActive(false);
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _continueAction = InputSystem.actions.FindAction("Submit", throwIfNotFound: true);
        _dialogue = new DialogueManager<DialogueImpl>(DialogueState.GetInstance().Machine, this);
        ChoiceOptionButtonTemplate.gameObject.SetActive(false);
        CharacterNameElement.text = "";
        DialogueTextElement.text = "";
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Continue()
    {
        if (_state == State.RevealingText)
        {
            // If we are currently revealing text, the continue button skips the animation
            _revealIndex = _textToReveal.Length;
        }
        else if (_state == State.ShowingText)
        {
            // Otherwise go to the next line of dialogue
            if (_dialogue.IsAborted) SetState(State.Inactive);
            if (_dialogue.Options is { }) SetState(State.WaitingForChoice);
            else _dialogue.Update(null);
        }
    }

    private static readonly Regex _spriteNameInDialogue = new Regex(@"^(.*)\/([\w.]+)\/$");
    private static readonly Regex _v2SpriteFallback = new Regex(@"^([A-Z]+)V2\.(\d+)$");

    void IDialogueHost.EmitDialogue(string subject, string text, bool isPlayerChoice)
    {
        Debug.Log($"{subject} \\ {text}");

        if (_spriteNameInDialogue.Match(text) is { Success: true } match)
        {
            text = match.Groups[1].Value;
            var spriteName = match.Groups[2].Value;
            ShowSprite(subject[2..], spriteName);
        }
        else
        {
            ShowSprite(subject[2..], null);
        }

        if (isPlayerChoice)
        {
            // No need to show again what the player has chosen and already read
            return;
        }

        var displayName = Characters[subject[2..]].Name;
        CharacterNameElement.text = displayName;
        CharacterNameElement.transform.parent.gameObject.SetActive(displayName != "");
        _textToReveal = text.Trim();
        SetState(State.RevealingText);
    }

    protected void ShowSprite(string character, string spriteName)
    {
        if (spriteName == null && _lastSpritePerCharacter.TryGetValue(character, out var prevSprite))
        {
            spriteName = prevSprite;
        }

        Debug.Log($"Dialogue sprite: {character}::{spriteName ?? "<null>"}");
        if (!Characters.TryGetValue(character, out var info))
        {
            Debug.LogWarning($"Invalid character name {character}");
            return;
        }

        Sprite sprite;
        if (spriteName == null)
        {
            sprite = info.DefaultSprite;
        }
        else if (info.Sprites.TryGetValue(spriteName, out sprite))
        {
            _lastSpritePerCharacter[character] = spriteName;
        }
        else if (_v2SpriteFallback.Match(spriteName) is { Success: true } v2Match
                 && info.Sprites.TryGetValue(v2Match.Groups[1].Value + v2Match.Groups[2].Value, out sprite))
        {
            Debug.LogWarning($"Missing V2 sprite {character}::{spriteName}, falling back to {v2Match.Groups[1].Value + v2Match.Groups[2].Value}");
            _lastSpritePerCharacter[character] = spriteName;
        }
        else
        {
            Debug.LogWarning($"Invalid sprite name {character}::{spriteName}");
            return;
        }

        (info.DisplayPosition == CharacterInfo.DisplayPositionType.Left ? LeftSprite : RightSprite).sprite = sprite;
    }

    private static readonly Regex _characterNameInLabel = new Regex(@"^npc_(\w+)");

    public void StartDialogue(string label)
    {
        EnsureInitialized();
        _lastSpritePerCharacter.Clear();

        if (_characterNameInLabel.Match(label) is { Success: true } match)
        {
            ShowSprite(match.Groups[1].Value, null);
        }

        ShowSprite("player", null);

        _dialogue.Jump(label);
        SetState(State.Uninitialised);
        OnDialogueStarted?.Invoke(label);
    }

    void SetState(State newState)
    {
        if (_state == newState) return;
        _state = newState;

        switch (_state)
        {
            case State.Inactive:
                gameObject.SetActive(false);
                // The dialogue has ended, resume player character control
                InputSystem.actions.FindActionMap("Player", throwIfNotFound: true).Enable();
                break;

            case State.Uninitialised:
                gameObject.SetActive(true);
                // Disable player character control so they can't move while the talking
                InputSystem.actions.FindActionMap("Player", throwIfNotFound: true).Disable();

                if (_dialogue.Options is null)
                {
                    SetState(State.RevealingText);
                }
                else
                {
                    SetState(State.WaitingForChoice);
                }
                break;

            case State.RevealingText:
                ChoiceOptionButtonTemplate.transform.parent.gameObject.SetActive(false);
                CharacterSpeakingContainer.SetActive(true);
                _revealIndex = 0;
                DialogueTextElement.text = "";
                break;

            case State.ShowingText:
                break;

            case State.WaitingForChoice:
                // Display multiple options if specified
                var optionsContainer = ChoiceOptionButtonTemplate.transform.parent;
                optionsContainer.gameObject.SetActive(true);
                CharacterSpeakingContainer.SetActive(false);

                // Clear stale option buttons
                foreach (var child in Enumerable.Range(0, optionsContainer.childCount)
                    .Select(optionsContainer.GetChild)
                    .Where(v => v != ChoiceOptionButtonTemplate.transform).ToList())
                {
                    Destroy(child.gameObject);
                }

                // Create a button for each option
                var isFirst = true;
                var inputDisabled = false;
                var choiceSpriteApplied = false;
                foreach (var option in _dialogue.Options)
                {
                    var button = Instantiate(ChoiceOptionButtonTemplate);
                    button.transform.SetParent(optionsContainer, worldPositionStays: false);
                    button.gameObject.SetActive(true);

                    var text = option.Text;
                    if (_spriteNameInDialogue.Match(text) is { Success: true } match)
                    {
                        text = match.Groups[1].Value.Trim();
                        if (!choiceSpriteApplied)
                        {
                            ShowSprite("player", match.Groups[2].Value);
                            choiceSpriteApplied = true;
                        }
                    }

                    button.transform.GetChild(0).GetComponent<TextMeshProUGUI>().text = text;

                    button.onClick.AddListener(async () =>
                    {
                        if (inputDisabled) return;
                        inputDisabled = true;
                        await Awaitable.NextFrameAsync();
                        _dialogue.Update(option);
                    });

                    if (isFirst)
                    {
                        isFirst = false;
                        button.Select();
                    }
                }
                break;
        }

    }

    void Update()
    {
        if (_state == State.WaitingForChoice && _dialogue.IsAborted)
        {
            SetState(State.Inactive);
        }

        if (_state == State.RevealingText)
        {
            // Animate revealing text
            var revealBorderIndex = Mathf.FloorToInt(_revealIndex);
            DialogueTextElement.text = revealBorderIndex >= _textToReveal.Length ? _textToReveal : _textToReveal[..revealBorderIndex] + "<alpha=#00>" + _textToReveal[revealBorderIndex..];

            if (_revealIndex >= _textToReveal.Length)
            {
                SetState(State.ShowingText);
                return;
            }

            _revealIndex += Time.unscaledDeltaTime * TextRevealSpeed;
        }

        if (_continueAction.WasPressedThisFrame())
        {
            Continue();
        }
    }
}
