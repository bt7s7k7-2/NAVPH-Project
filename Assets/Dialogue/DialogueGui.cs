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

    [Header("Dialogue Fonts")]
    public Font NormalDialogueFont;
    public Font CorruptedVoiceDialogueFont;

    private TMP_FontAsset _normalFontAsset;
    private TMP_FontAsset _corruptedFontAsset;
    private TMP_FontAsset _fallbackFontAsset;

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
    private bool _currentLineIsPlayer;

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
    private bool _suppressedForCutscene;
    private bool _pendingReactivateAfterCutscene;
#if UNITY_EDITOR
    private float _editorFastAdvanceTimer = 0f;
#endif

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
            if (!SceneTransition.IsTransitioning)
            {
                InputSystem.actions.FindActionMap("Player", throwIfNotFound: true).Enable();
            }
        }
    }

    public void CloseForTransition()
    {
        _state = State.Inactive;
        _suppressedForCutscene = false;
        _pendingReactivateAfterCutscene = false;
        gameObject.SetActive(false);
    }

    public static void SetSuppressedForCutscene(bool suppressed)
    {
        if (Instance == null) return;
        Instance._suppressedForCutscene = suppressed;
        if (suppressed)
        {
            if (Instance.gameObject.activeSelf)
            {
                Instance._pendingReactivateAfterCutscene = true;
                Instance.gameObject.SetActive(false);
            }
        }
        else if (Instance._pendingReactivateAfterCutscene)
        {
            Instance._pendingReactivateAfterCutscene = false;
            if (Instance._state != State.Inactive)
            {
                Instance.gameObject.SetActive(true);
            }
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
        InitDialogueFonts();
        ApplySpriteLayout();
        HideSprites();
    }

    private void InitDialogueFonts()
    {
        _fallbackFontAsset = DialogueTextElement != null ? DialogueTextElement.font : null;
        _normalFontAsset = CreateDynamicFontAsset(NormalDialogueFont, _fallbackFontAsset);
        _corruptedFontAsset = CreateDynamicFontAsset(CorruptedVoiceDialogueFont, _fallbackFontAsset);
        ApplyActiveDialogueFont(DialogueTextElement, isPlayerLine: false);
    }

    private static TMP_FontAsset CreateDynamicFontAsset(Font sourceFont, TMP_FontAsset fallback)
    {
        if (sourceFont == null) return null;
        var asset = TMP_FontAsset.CreateFontAsset(sourceFont);
        if (asset != null && fallback != null)
        {
            asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!asset.fallbackFontAssetTable.Contains(fallback))
            {
                asset.fallbackFontAssetTable.Add(fallback);
            }
        }
        return asset;
    }

    private TMP_FontAsset GetActiveDialogueFont(bool isPlayerLine)
    {
        bool hasCorruptedVoice = isPlayerLine &&
            DialogueState.GetInstance().Machine.s_player_voice == DialogueImpl.VoiceBoxState.Replaced;
        if (hasCorruptedVoice && _corruptedFontAsset != null) return _corruptedFontAsset;
        if (_normalFontAsset != null) return _normalFontAsset;
        return _fallbackFontAsset;
    }

    private void ApplyActiveDialogueFont(TextMeshProUGUI textElement, bool isPlayerLine)
    {
        if (textElement == null) return;
        var font = GetActiveDialogueFont(isPlayerLine);
        if (font != null && textElement.font != font)
        {
            textElement.font = font;
        }
    }

    private void ApplySpriteLayout()
    {
        if (LeftSprite != null && LeftSprite.rectTransform.parent is RectTransform container)
        {
            container.anchorMin = Vector2.zero;
            container.anchorMax = Vector2.one;
            container.pivot = new Vector2(0.5f, 0.5f);
            container.anchoredPosition = Vector2.zero;
            container.sizeDelta = Vector2.zero;
        }

        if (LeftSprite != null)
        {
            var rt = LeftSprite.rectTransform;
            rt.anchorMin = new Vector2(-0.06f, 0f);
            rt.anchorMax = new Vector2(0.40f, 0.82f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }

        if (RightSprite != null)
        {
            var rt = RightSprite.rectTransform;
            rt.anchorMin = new Vector2(0.60f, 0f);
            rt.anchorMax = new Vector2(1.09f, 0.86f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_normalFontAsset != null) Destroy(_normalFontAsset);
        if (_corruptedFontAsset != null) Destroy(_corruptedFontAsset);
    }

    private void Continue()
    {
        if (_state == State.RevealingText)
        {
            // If we are currently revealing text, the continue button skips the animation
            DialogueTextElement.maxVisibleCharacters = int.MaxValue;
            SetState(State.ShowingText);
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

        var characterKey = subject[2..];
        _currentLineIsPlayer = characterKey == "player";
        var displayName = Characters[characterKey].Name;
        CharacterNameElement.text = displayName;
        CharacterNameElement.transform.parent.gameObject.SetActive(displayName != "");
        _textToReveal = text.Trim();
        SetState(State.RevealingText);
    }

    private void HideSprites()
    {
        if (LeftSprite != null) LeftSprite.gameObject.SetActive(false);
        if (RightSprite != null) RightSprite.gameObject.SetActive(false);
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
            HideSprites();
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
            HideSprites();
            return;
        }

        if (sprite == null)
        {
            HideSprites();
            return;
        }

        bool isLeft = info.DisplayPosition == CharacterInfo.DisplayPositionType.Left;
        var activeImage = isLeft ? LeftSprite : RightSprite;
        var inactiveImage = isLeft ? RightSprite : LeftSprite;

        if (activeImage != null)
        {
            activeImage.sprite = sprite;
            activeImage.gameObject.SetActive(true);
        }

        if (inactiveImage != null)
        {
            inactiveImage.gameObject.SetActive(false);
        }
    }

    public void StartDialogue(string label)
    {
        EnsureInitialized();
        _lastSpritePerCharacter.Clear();
        HideSprites();

        _dialogue.Jump(label);
        if (_state == State.Inactive && _dialogue.IsAborted && _dialogue.Options is null)
        {
            return;
        }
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
                if (_suppressedForCutscene)
                {
                    _pendingReactivateAfterCutscene = true;
                    gameObject.SetActive(false);
                }
                else
                {
                    gameObject.SetActive(true);
                }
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
                ApplyActiveDialogueFont(DialogueTextElement, _currentLineIsPlayer);
                DialogueTextElement.text = _textToReveal;
                DialogueTextElement.maxVisibleCharacters = 0;
                if (DialogueTextElement.gameObject.activeInHierarchy)
                {
                    DialogueTextElement.ForceMeshUpdate();
                }
                break;

            case State.ShowingText:
                DialogueTextElement.maxVisibleCharacters = int.MaxValue;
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

                    var choiceLabel = button.transform.GetChild(0).GetComponent<TextMeshProUGUI>();
                    ApplyActiveDialogueFont(choiceLabel, isPlayerLine: true);
                    choiceLabel.text = text;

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

                if (!choiceSpriteApplied)
                {
                    ShowSprite("player", null);
                }
                break;
        }

    }

    void Update()
    {
        if (SlideshowCutsceneOverlay.IsPlaying) return;

        if (_state == State.WaitingForChoice && _dialogue.IsAborted)
        {
            SetState(State.Inactive);
        }

        if (_state == State.RevealingText)
        {
            // Animate revealing text using TMP maxVisibleCharacters so rich-text tags (e.g. <i>...</i>) never split/glitch
            int totalVisible = DialogueTextElement.textInfo.characterCount;
            if (totalVisible == 0 && !string.IsNullOrEmpty(_textToReveal))
            {
                DialogueTextElement.ForceMeshUpdate();
                totalVisible = DialogueTextElement.textInfo.characterCount;
            }

            var revealBorderIndex = Mathf.FloorToInt(_revealIndex);
            DialogueTextElement.maxVisibleCharacters = revealBorderIndex;

            if (revealBorderIndex >= totalVisible)
            {
                SetState(State.ShowingText);
                return;
            }

            float revealSpeed = TextRevealSpeed;
#if UNITY_EDITOR
            if (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed))
            {
                revealSpeed *= 8.0f;
            }
#endif
            _revealIndex += Time.unscaledDeltaTime * revealSpeed;
        }

#if UNITY_EDITOR
        bool editorFastForward = Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        if (editorFastForward && _state == State.ShowingText && !PauseMenu.IsOpen)
        {
            _editorFastAdvanceTimer += Time.unscaledDeltaTime;
            if (_editorFastAdvanceTimer >= 0.07f)
            {
                _editorFastAdvanceTimer = 0f;
                Continue();
                return;
            }
        }
        else
        {
            _editorFastAdvanceTimer = 0f;
        }
#endif

        if (_continueAction.WasPressedThisFrame())
        {
            Continue();
        }
    }
}
