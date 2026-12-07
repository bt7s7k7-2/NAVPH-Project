using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DialogueMachine;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Handles all NPC interactions via dialogue
/// </summary>
public partial class DialogueGui : MonoBehaviour, IDialogueHost
{
    public TextMeshProUGUI CharacterNameElement;
    public TextMeshProUGUI DialogueTextElement;
    public Button ContinueButton;
    public Button ChoiceOptionButtonTemplate;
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
        WaitingForUser
    }

    private State _state = State.Inactive;

    void Awake()
    {
        Instance = this;
        EnsureInitialized();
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

        _dialogue = new DialogueManager<DialogueImpl>(DialogueState.GetInstance().Machine, this);
        ContinueButton.gameObject.SetActive(false);
        ChoiceOptionButtonTemplate.gameObject.SetActive(false);
        CharacterNameElement.text = "";
        DialogueTextElement.text = "";

        // Ensure ContinueButton has a raycastable graphic so mouse clicks on the dialogue box work
        if (ContinueButton.targetGraphic == null)
        {
            var hitArea = ContinueButton.GetComponent<Image>();
            if (hitArea == null)
            {
                hitArea = ContinueButton.gameObject.AddComponent<Image>();
                hitArea.color = Color.clear;
            }
            hitArea.raycastTarget = true;
            ContinueButton.targetGraphic = hitArea;
        }

        ContinueButton.onClick.AddListener(Continue);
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

        if (_usingSimpleDialogue)
        {
            var finishedNode = _currentSimpleNode;
            if (finishedNode?.OnContinue != null)
            {
                var action = finishedNode.OnContinue;
                if (finishedNode.Next == null)
                {
                    _currentSimpleNode = null;
                    _usingSimpleDialogue = false;
                    SetState(State.Inactive);
                }
                action.Invoke();
                if (finishedNode.Next != null)
                {
                    ShowSimpleNode(finishedNode.Next);
                }
                return;
            }

            if (finishedNode?.Next != null)
            {
                ShowSimpleNode(finishedNode.Next);
            }
            else
            {
                _currentSimpleNode = null;
                _usingSimpleDialogue = false;
                SetState(State.Inactive);
            }
            return;
        }

        // Otherwise go to the next line of DialogueMachine dialogue
        if (_dialogue.IsAborted) SetState(State.Inactive);
        else _dialogue.Update(null);
    }

    private static readonly Regex _spriteNameInDialogue = new Regex(@"^(.*)#(\w+)$");

    void IDialogueHost.EmitDialogue(string subject, string text)
    {
        Debug.Log($"{subject} \\ {text}");

        if (_spriteNameInDialogue.Match(text) is { Success: true } match)
        {
            text = match.Groups[1].Value;
            var spriteName = match.Groups[2].Value;
            ShowSprite(subject[2..], spriteName);
        }

        if (subject == "c_player")
        {
            // Do not display the lines said by the player character, the player has already read them when choosing an options
            // TODO: Handle cases where there are player character lines not chosen by the player
            return;
        }

        CharacterNameElement.text = Characters[subject[2..]].Name;
        _textToReveal = text.Trim();
        SetState(State.RevealingText);
    }

    protected void ShowSprite(string character, string spriteName, Sprite fallbackSprite = null)
    {
        Debug.Log($"Dialogue sprite: {character}::{spriteName ?? "<null>"}");
        if (Characters != null && Characters.TryGetValue(character, out var info))
        {
            try
            {
                var sprite = spriteName == null ? info.DefaultSprite : info.Sprites[spriteName];
                var target = info.DisplayPosition == CharacterInfo.DisplayPositionType.Left ? LeftSprite : RightSprite;
                target.sprite = sprite;
                target.enabled = sprite != null;
            }
            catch (KeyNotFoundException)
            {
                Debug.LogWarning($"Invalid sprite name {character}::{spriteName}");
            }
            return;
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
        EnsureInitialized();

        if (NpcDialogueBuilder.TryBuild(label, out var characterKey, out var displayName, out var rootNode))
        {
            StartSimpleDialogue(characterKey, displayName, fallbackSprite, rootNode);
            return;
        }

        _usingSimpleDialogue = false;
        _currentSimpleNode = null;

        if (_characterNameInLabel.Match(label) is { Success: true } match)
        {
            ShowSprite(match.Groups[1].Value, null, fallbackSprite);
        }

        ShowSprite("player", null);

        SetState(State.Uninitialised);
        _dialogue.Jump(label);
    }

    public void StartSimpleDialogue(string characterKey, string displayName, Sprite fallbackSprite, SimpleDialogueNode rootNode)
    {
        EnsureInitialized();

        _usingSimpleDialogue = true;
        _currentSimpleNode = rootNode;

        ShowSprite(characterKey, null, fallbackSprite);
        ShowSprite("player", null);

        CharacterNameElement.text = displayName;
        SetState(State.Uninitialised);
        ShowSimpleNode(rootNode);
    }

    private void ShowSimpleNode(SimpleDialogueNode node)
    {
        _currentSimpleNode = node;
        if (node == null)
        {
            _usingSimpleDialogue = false;
            SetState(State.Inactive);
            return;
        }

        _textToReveal = (node.Text ?? "").Trim();
        _state = State.Uninitialised;
        SetState(State.RevealingText);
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
                SetState(State.RevealingText);
                // Disable player character control so they can't move while the talking
                InputSystem.actions.FindActionMap("Player", throwIfNotFound: true).Disable();
                break;

            case State.RevealingText:
                ContinueButton.gameObject.SetActive(value: true);
                ContinueButton.Select();
                ChoiceOptionButtonTemplate.transform.parent.gameObject.SetActive(false);
                _revealIndex = 0;
                DialogueTextElement.text = "";
                break;

            case State.WaitingForUser:
                if (_usingSimpleDialogue)
                {
                    if (_currentSimpleNode?.Choices is { Count: > 0 } simpleChoices)
                    {
                        ShowSimpleChoiceButtons(simpleChoices);
                    }
                    else
                    {
                        ContinueButton.Select();
                    }
                }
                else if (_dialogue.Options is { } options)
                {
                    // Display multiple options if specified
                    ContinueButton.gameObject.SetActive(value: false);
                    var optionsContainer = ChoiceOptionButtonTemplate.transform.parent;
                    optionsContainer.gameObject.SetActive(true);

                    ClearOptionButtons(optionsContainer);

                    // Create a button for each option
                    var isFirst = true;
                    foreach (var option in options)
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

                        button.onClick.AddListener(() =>
                        {
                            _dialogue.Update(option);
                        });

                        if (isFirst)
                        {
                            isFirst = false;
                            button.Select();
                        }
                    }
                }
                else
                {
                    ContinueButton.Select();
                }
                break;
        }
    }

    private void ShowSimpleChoiceButtons(List<SimpleDialogueChoice> choices)
    {
        ContinueButton.gameObject.SetActive(value: false);
        var optionsContainer = ChoiceOptionButtonTemplate.transform.parent;
        optionsContainer.gameObject.SetActive(true);

        ClearOptionButtons(optionsContainer);

        var isFirst = true;
        foreach (var choice in choices)
        {
            var capturedChoice = choice;
            var button = Instantiate(ChoiceOptionButtonTemplate);
            button.transform.SetParent(optionsContainer, worldPositionStays: false);
            button.gameObject.SetActive(true);

            button.transform.GetChild(0).GetComponent<TextMeshProUGUI>().text = capturedChoice.Text;

            button.onClick.AddListener(() =>
            {
                capturedChoice.OnSelected?.Invoke();
                if (capturedChoice.Next != null)
                {
                    ShowSimpleNode(capturedChoice.Next);
                }
                else
                {
                    _currentSimpleNode = null;
                    _usingSimpleDialogue = false;
                    SetState(State.Inactive);
                }
            });

            if (isFirst)
            {
                isFirst = false;
                button.Select();
            }
        }
    }

    private void ClearOptionButtons(Transform optionsContainer)
    {
        foreach (var child in Enumerable.Range(0, optionsContainer.childCount)
            .Select(optionsContainer.GetChild)
            .Where(v => v != ChoiceOptionButtonTemplate.transform).ToList())
        {
            Destroy(child.gameObject);
        }
    }

    void Update()
    {
        if (PauseMenu.IsOpen) return;

        // Keep ContinueButton focused when waiting to advance without choices, so background clicks can't softlock keyboard Submit
        if ((_state == State.RevealingText || _state == State.WaitingForUser)
            && ContinueButton.gameObject.activeInHierarchy
            && EventSystem.current != null
            && EventSystem.current.currentSelectedGameObject == null)
        {
            ContinueButton.Select();
        }

        // Allow selecting the focused dialogue choice with E alongside the standard UI Submit keys
        var optionsContainer = ChoiceOptionButtonTemplate.transform.parent;
        if (_state == State.WaitingForUser
            && optionsContainer.gameObject.activeInHierarchy
            && Keyboard.current != null
            && Keyboard.current.eKey.wasPressedThisFrame
            && EventSystem.current != null
            && EventSystem.current.currentSelectedGameObject is { } selected
            && selected.transform.IsChildOf(optionsContainer)
            && selected.TryGetComponent<Button>(out var selectedButton)
            && selectedButton.interactable)
        {
            ExecuteEvents.Execute(selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            return;
        }

        if (_state != State.RevealingText) return;
        // Animate revealing text
        var revealBorderIndex = Mathf.FloorToInt(_revealIndex);
        DialogueTextElement.text = revealBorderIndex >= _textToReveal.Length ? _textToReveal : _textToReveal[..revealBorderIndex] + "<alpha=#00>" + _textToReveal[revealBorderIndex..];

        if (_revealIndex >= _textToReveal.Length)
        {
            SetState(State.WaitingForUser);
            return;
        }

        _revealIndex += Time.unscaledDeltaTime * TextRevealSpeed;
        ContinueButton.gameObject.SetActive(true);
    }
}
