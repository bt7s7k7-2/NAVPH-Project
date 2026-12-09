using System;
using System.Collections.Generic;
using System.ComponentModel;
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
    private bool _initialized = false;

    private SimpleDialogueNode _currentSimpleNode = null;
    private bool _usingSimpleDialogue = false;

    [AutoStaticsCleanup] public static DialogueGui Instance { get; private set; } = null;

    private enum State
    {
        Inactive,
        Uninitialised,
        RevealingText,
        ShowingText,
        WaitingForChoice,
    }

    private State _state = State.Inactive;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        _continueAction = InputSystem.actions.FindAction("Submit", throwIfNotFound: true);

        _dialogue = new DialogueManager<DialogueImpl>(DialogueState.GetInstance().Machine, this);
        ChoiceOptionButtonTemplate.gameObject.SetActive(false);
        CharacterNameElement.text = "";
        DialogueTextElement.text = "";

        gameObject.SetActive(false);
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
            return;
        }
        else if (_state == State.ShowingText)
        {
            // Otherwise go to the next line of dialogue
            if (_dialogue.IsAborted) SetState(State.Inactive);
            if (_dialogue.Options is { }) SetState(State.WaitingForChoice);
            else _dialogue.Update(null);
        }

        // Otherwise go to the next line of DialogueMachine dialogue
        if (_dialogue.IsAborted) SetState(State.Inactive);
        else _dialogue.Update(null);
    }

    private static readonly Regex _spriteNameInDialogue = new Regex(@"^(.*)\/(\w+)\/$");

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

    protected void ShowSprite(string character, string spriteName, Sprite fallbackSprite = null)
    {
        if (spriteName == null && _lastSpritePerCharacter.TryGetValue(character, out var prevSprite))
        {
            spriteName = prevSprite;
        }

        Debug.Log($"Dialogue sprite: {character}::{spriteName ?? "<null>"}");
        var sprite = (Sprite)null;
        var spriteHost = LeftSprite;
        if (Characters is { } && Characters.TryGetValue(character, out var info))
        {
            sprite = spriteName == null ? info.DefaultSprite : info.Sprites[spriteName];
            spriteHost = info.DisplayPosition switch
            {
                CharacterInfo.DisplayPositionType.Left => LeftSprite,
                CharacterInfo.DisplayPositionType.Right => RightSprite,
                _ => throw new InvalidEnumArgumentException(nameof(info.DisplayPosition), (int)info.DisplayPosition, typeof(CharacterInfo.DisplayPositionType)),
            };
        }

        if (sprite == null && fallbackSprite != null) sprite = fallbackSprite;

        if (sprite != null)
        {
            if (spriteName is { }) _lastSpritePerCharacter[character] = spriteName;

            spriteHost.sprite = sprite;
        }

        if (LeftSprite != null)
        {
            LeftSprite.sprite = fallbackSprite;
            LeftSprite.enabled = fallbackSprite != null;
        }
    }

    private static readonly Regex _characterNameInLabel = new Regex(@"^npc_(\w+)");

    public void StartDialogue(string label, Sprite fallbackSprite = null)
    {
        _lastSpritePerCharacter.Clear();

        if (_characterNameInLabel.Match(label) is { Success: true } match)
        {
            ShowSprite(match.Groups[1].Value, null, fallbackSprite);
        }

        ShowSprite("player", null);

        _dialogue.Jump(label);
        SetState(State.Uninitialised);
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
                foreach (var option in _dialogue.Options)
                {
                    var button = Instantiate(ChoiceOptionButtonTemplate);
                    button.transform.SetParent(optionsContainer, worldPositionStays: false);
                    button.gameObject.SetActive(true);

                    var text = option.Text;
                    if (_spriteNameInDialogue.Match(text) is { Success: true } match)
                    {
                        text = match.Groups[1].Value;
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
        if (PauseMenu.IsOpen) return;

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
