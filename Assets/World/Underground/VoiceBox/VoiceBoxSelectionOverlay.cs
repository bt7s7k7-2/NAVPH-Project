using System;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen 3-item selection popup reused for both Pin's voicebox box (Outside, near Zip)
/// and Shopkeeper's plush core selection (Underground). Hovering an item enlarges and shakes it;
/// clicking asks for confirmation once before committing the target dialogue flag and resuming dialogue.
/// </summary>
public partial class VoiceBoxSelectionOverlay : MonoBehaviour
{
    private static readonly Color TextColor = new Color(0.92f, 0.80f, 0.85f, 1f);
    private static readonly Color ButtonTextNormal = new Color(0.94f, 0.84f, 0.89f, 1f);
    private static readonly Color ButtonTextHover = new Color(0.20f, 0.14f, 0.21f, 1f);
    private static readonly Color DimmedColor = new Color(0.65f, 0.60f, 0.65f, 0.45f);
    private static readonly Color ConfirmBarBg = new Color(0.06f, 0.03f, 0.07f, 0.88f);

    [Header("Sprites")]
    public Sprite BackgroundSprite;
    public Sprite LeftVoiceBoxSprite;
    public Sprite CenterVoiceBoxSprite;
    public Sprite RightVoiceBoxSprite;

    [Header("Layout (Normalized 16:9 Stage)")]
    public Vector2 LeftAnchor = new Vector2(0.2295f, 0.525f);
    public Vector2 LeftRelSize = new Vector2(0.2010f, 0.5935f);
    public Vector2 CenterAnchor = new Vector2(0.5059f, 0.515f);
    public Vector2 CenterRelSize = new Vector2(0.1875f, 0.6213f);
    public Vector2 RightAnchor = new Vector2(0.7573f, 0.512f);
    public Vector2 RightRelSize = new Vector2(0.1594f, 0.6074f);

    [Header("Theme")]
    public TMP_FontAsset FontAsset;
    public Sprite ButtonSprite;
    public Sprite ButtonSelectedSprite;

    [Header("Selection Settings")]
    public string HintPromptText = "Choose a voicebox for Teddy";
    public string ConfirmPromptText = "Are you sure? Once you commit, you can’t go back.";
    [Tooltip("0 = Left, 1 = Center, 2 = Right")]
    public int RightVoiceBoxIndex = 1;
    [Tooltip("Dialogue bool flag set to true if player picks RightVoiceBoxIndex, false otherwise.")]
    public string ResultFlagName = "s_teddy_right_voice_box";
    [Tooltip("Optional dialogue bool flag set to true once an item is committed (e.g. s_voicebox_picked).")]
    public string PickedFlagName = "";
    public string PostSelectionDialogueLabel = "npc_shopkeeper_after_core";
    [Tooltip("When true, pressing Esc/Right-Click before picking closes the overlay without committing.")]
    public bool AllowExitWithoutPicking = false;

    [Header("Hover Animation")]
    public float HoverScale = 1.12f;
    public float ScaleLerpSpeed = 12f;
    public float InitialShakeAmplitude = 6.5f;
    public float ContinuousShakeAmplitude = 2.0f;
    public float InitialRotationShake = 2.6f;
    public float ContinuousRotationShake = 0.85f;
    public float ShakeDecayDuration = 0.28f;
    public float ShakeFrequency = 48f;

    [AutoStaticsCleanup] public static VoiceBoxSelectionOverlay Instance { get; private set; }

    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private VoiceBoxHoverItem[] _items;
    private GameObject _confirmPanel;
    private TMP_Text _hintText;

    private bool _isOpen;
    private bool _isFading;
    private int _pendingIndex = -1;

    void Awake()
    {
        Instance = this;
        BuildUi();
        _canvas.enabled = false;
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!_isOpen || _isFading || PauseMenu.IsOpen) return;

        bool cancelPressed =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);

        if (!cancelPressed) return;

        if (_pendingIndex >= 0)
        {
            CancelPendingSelection();
        }
        else if (AllowExitWithoutPicking)
        {
            CloseWithoutSelection();
        }
    }

    public static bool OpenIfPresent()
    {
        if (Instance == null)
        {
            Debug.LogWarning("VoiceBoxSelectionOverlay.Instance not found in current scene.");
            return false;
        }

        Instance.Open();
        return true;
    }

    public async void Open()
    {
        if (_isOpen || _isFading) return;

        _isOpen = true;
        _isFading = true;
        _pendingIndex = -1;

        DialogueGui.Instance?.CloseForTransition();
        InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Disable();
        Cursor.visible = true;

        ResetItemsVisuals();
        _confirmPanel.SetActive(false);
        _hintText.gameObject.SetActive(true);

        _canvas.enabled = true;
        _canvasGroup.blocksRaycasts = true;
        _canvasGroup.interactable = false;

        await FadeCanvas(0f, 1f, 0.22f);

        _canvasGroup.interactable = true;
        _isFading = false;
    }

    internal bool CanHoverItems => _isOpen && !_isFading && _pendingIndex < 0 && !PauseMenu.IsOpen;

    internal void HandleItemClicked(int index)
    {
        if (!CanHoverItems) return;

        _pendingIndex = index;
        _hintText.gameObject.SetActive(false);
        _confirmPanel.SetActive(true);

        for (int i = 0; i < _items.Length; i++)
        {
            _items[i].SetLockedState(selected: i == index, dimmed: i != index);
        }
    }

    private void CancelPendingSelection()
    {
        if (_pendingIndex < 0 || _isFading) return;

        _pendingIndex = -1;
        _confirmPanel.SetActive(false);
        _hintText.gameObject.SetActive(true);
        ResetItemsVisuals();
    }

    private async void CloseWithoutSelection()
    {
        if (!_isOpen || _isFading) return;

        _isFading = true;
        _canvasGroup.interactable = false;

        await FadeCanvas(1f, 0f, 0.18f);

        _canvas.enabled = false;
        _canvasGroup.blocksRaycasts = false;
        _isOpen = false;
        _isFading = false;
        _pendingIndex = -1;

        InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Enable();
    }

    private async void ConfirmPendingSelection()
    {
        if (_pendingIndex < 0 || _isFading) return;

        _isFading = true;
        _canvasGroup.interactable = false;

        bool pickedRight = _pendingIndex == RightVoiceBoxIndex;
        var state = DialogueState.GetInstance();
        if (!string.IsNullOrEmpty(ResultFlagName))
        {
            state.GetFlag(ResultFlagName).Value = pickedRight;
            if (ResultFlagName == "s_teddy_right_voice_box")
            {
                state.Machine.s_chosen_voicebox_index = _pendingIndex;
            }
            else if (ResultFlagName == "s_teddy_right_core")
            {
                state.Machine.s_chosen_core_index = _pendingIndex;
            }
        }
        if (!string.IsNullOrEmpty(PickedFlagName))
        {
            state.GetFlag(PickedFlagName).Value = true;
        }

        await FadeCanvas(1f, 0f, 0.22f);

        _canvas.enabled = false;
        _canvasGroup.blocksRaycasts = false;
        _isOpen = false;
        _isFading = false;
        _pendingIndex = -1;

        if (DialogueGui.Instance != null && !string.IsNullOrEmpty(PostSelectionDialogueLabel))
        {
            DialogueGui.Instance.StartDialogue(PostSelectionDialogueLabel);
        }
        else
        {
            InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Enable();
        }
    }

    private void ResetItemsVisuals()
    {
        if (_items == null) return;
        foreach (var item in _items)
        {
            item.ResetVisual();
        }
    }

    private async Awaitable FadeCanvas(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            _canvasGroup.alpha = Mathf.SmoothStep(from, to, t);
            await Awaitable.NextFrameAsync();
        }
        _canvasGroup.alpha = to;
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("VoiceBoxCanvas");
        canvasGo.transform.SetParent(transform, false);

        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 500;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasGroup = canvasGo.AddComponent<CanvasGroup>();

        // Solid black letterbox backdrop
        var backdropGo = new GameObject("Backdrop");
        backdropGo.transform.SetParent(canvasGo.transform, false);
        var backdropImg = backdropGo.AddComponent<Image>();
        backdropImg.color = Color.black;
        var backdropRect = backdropImg.rectTransform;
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;

        // 16:9 stage matching the 1920x1080 artwork proportions
        var stageGo = new GameObject("Stage16x9");
        stageGo.transform.SetParent(canvasGo.transform, false);
        var stageRect = stageGo.AddComponent<RectTransform>();
        stageRect.anchorMin = Vector2.zero;
        stageRect.anchorMax = Vector2.one;
        stageRect.offsetMin = Vector2.zero;
        stageRect.offsetMax = Vector2.zero;
        var fitter = stageGo.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;

        // Background stitched box image
        var bgGo = new GameObject("Background");
        bgGo.transform.SetParent(stageGo.transform, false);
        var bgImg = bgGo.AddComponent<Image>();
        bgImg.sprite = BackgroundSprite;
        bgImg.preserveAspect = true;
        bgImg.raycastTarget = false;
        var bgRect = bgImg.rectTransform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var specs = new (string name, Sprite sprite, Vector2 anchor, Vector2 relSize)[]
        {
            ("Item_Left",   LeftVoiceBoxSprite,   LeftAnchor,   LeftRelSize),
            ("Item_Center", CenterVoiceBoxSprite, CenterAnchor, CenterRelSize),
            ("Item_Right",  RightVoiceBoxSprite,  RightAnchor,  RightRelSize),
        };

        _items = new VoiceBoxHoverItem[specs.Length];
        for (int i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            var slotGo = new GameObject(spec.name + "_Slot");
            slotGo.transform.SetParent(stageGo.transform, false);
            var slotRect = slotGo.AddComponent<RectTransform>();
            var half = spec.relSize * 0.5f;
            slotRect.anchorMin = spec.anchor - half;
            slotRect.anchorMax = spec.anchor + half;
            slotRect.offsetMin = Vector2.zero;
            slotRect.offsetMax = Vector2.zero;

            var imgGo = new GameObject(spec.name);
            imgGo.transform.SetParent(slotGo.transform, false);
            var img = imgGo.AddComponent<Image>();
            img.sprite = spec.sprite;
            img.preserveAspect = true;
            img.raycastTarget = true;
            var imgRect = img.rectTransform;
            imgRect.anchorMin = Vector2.zero;
            imgRect.anchorMax = Vector2.one;
            imgRect.offsetMin = Vector2.zero;
            imgRect.offsetMax = Vector2.zero;
            imgRect.pivot = new Vector2(0.5f, 0.5f);

            var item = imgGo.AddComponent<VoiceBoxHoverItem>();
            item.Init(this, i, img, DimmedColor);
            _items[i] = item;
        }

        // Instruction hint at bottom inside the stitched frame
        var hintGo = new GameObject("HintLabel");
        hintGo.transform.SetParent(stageGo.transform, false);
        _hintText = hintGo.AddComponent<TextMeshProUGUI>();
        _hintText.text = HintPromptText;
        if (FontAsset != null) _hintText.font = FontAsset;
        _hintText.fontSize = 30f;
        _hintText.color = TextColor;
        _hintText.alignment = TextAlignmentOptions.Center;
        _hintText.raycastTarget = false;
        var hintRect = _hintText.rectTransform;
        hintRect.anchorMin = new Vector2(0.15f, 0.085f);
        hintRect.anchorMax = new Vector2(0.85f, 0.165f);
        hintRect.offsetMin = Vector2.zero;
        hintRect.offsetMax = Vector2.zero;

        // Confirmation bar ("Are you sure?")
        _confirmPanel = new GameObject("ConfirmPanel");
        _confirmPanel.transform.SetParent(stageGo.transform, false);
        var panelImg = _confirmPanel.AddComponent<Image>();
        panelImg.color = ConfirmBarBg;
        var panelRect = panelImg.rectTransform;
        panelRect.anchorMin = new Vector2(0.14f, 0.095f);
        panelRect.anchorMax = new Vector2(0.86f, 0.255f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        var promptGo = new GameObject("ConfirmPrompt");
        promptGo.transform.SetParent(_confirmPanel.transform, false);
        var promptText = promptGo.AddComponent<TextMeshProUGUI>();
        promptText.text = ConfirmPromptText;
        if (FontAsset != null) promptText.font = FontAsset;
        promptText.fontSize = 28f;
        promptText.color = TextColor;
        promptText.alignment = TextAlignmentOptions.Center;
        promptText.raycastTarget = false;
        var promptRect = promptText.rectTransform;
        promptRect.anchorMin = new Vector2(0.05f, 0.52f);
        promptRect.anchorMax = new Vector2(0.95f, 0.94f);
        promptRect.offsetMin = Vector2.zero;
        promptRect.offsetMax = Vector2.zero;

        CreateStyledButton(_confirmPanel.transform, "ConfirmButton", "Yes, take this one",
            new Vector2(0.22f, 0.10f), new Vector2(0.48f, 0.50f), ConfirmPendingSelection);

        CreateStyledButton(_confirmPanel.transform, "CancelButton", "Cancel",
            new Vector2(0.52f, 0.10f), new Vector2(0.78f, 0.50f), CancelPendingSelection);

        _confirmPanel.SetActive(false);
    }

    private void CreateStyledButton(
        Transform parent,
        string name,
        string label,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Action onClick)
    {
        var btnGo = new GameObject(name);
        btnGo.transform.SetParent(parent, false);

        var img = btnGo.AddComponent<Image>();
        img.sprite = ButtonSprite;
        img.type = ButtonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = ButtonSprite != null ? Color.white : new Color(0.28f, 0.18f, 0.28f, 1f);

        var rect = img.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var btn = btnGo.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var textGo = new GameObject("Label");
        textGo.transform.SetParent(btnGo.transform, false);
        var tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        if (FontAsset != null) tmp.font = FontAsset;
        tmp.fontSize = 24f;
        tmp.color = ButtonTextNormal;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        var textRect = tmp.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        var hover = btnGo.AddComponent<VoiceBoxChoiceButtonHover>();
        hover.Init(img, tmp, ButtonSprite, ButtonSelectedSprite, ButtonTextNormal, ButtonTextHover);
    }
}

internal sealed class VoiceBoxHoverItem : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, IPointerClickHandler
{
    private VoiceBoxSelectionOverlay _owner;
    private int _index;
    private Image _image;
    private RectTransform _rect;
    private Color _dimmedColor;

    private bool _isHovered;
    private bool _isLockedSelected;
    private float _currentScale = 1f;
    private float _hoverElapsed;
    private float _phaseOffset;

    public void Init(VoiceBoxSelectionOverlay owner, int index, Image image, Color dimmedColor)
    {
        _owner = owner;
        _index = index;
        _image = image;
        _rect = image.rectTransform;
        _dimmedColor = dimmedColor;
        _phaseOffset = index * 2.17f;
    }

    public void ResetVisual()
    {
        _isHovered = false;
        _isLockedSelected = false;
        _hoverElapsed = 0f;
        _currentScale = 1f;
        if (_image != null) _image.color = Color.white;
        if (_rect != null)
        {
            _rect.localScale = Vector3.one;
            _rect.anchoredPosition = Vector2.zero;
            _rect.localRotation = Quaternion.identity;
        }
    }

    public void SetLockedState(bool selected, bool dimmed)
    {
        _isHovered = false;
        _isLockedSelected = selected;
        if (_image != null)
        {
            _image.color = dimmed ? _dimmedColor : Color.white;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_owner == null || !_owner.CanHoverItems) return;
        _isHovered = true;
        _hoverElapsed = 0f;
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (_isHovered || _owner == null || !_owner.CanHoverItems) return;
        _isHovered = true;
        _hoverElapsed = 0f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isHovered = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        _owner?.HandleItemClicked(_index);
    }

    void Update()
    {
        if (_owner == null || _rect == null) return;

        bool activeHover = _isHovered && _owner.CanHoverItems;
        float targetScale = (activeHover || _isLockedSelected) ? _owner.HoverScale : 1f;
        _currentScale = Mathf.Lerp(_currentScale, targetScale, 1f - Mathf.Exp(-_owner.ScaleLerpSpeed * Time.unscaledDeltaTime));
        _rect.localScale = new Vector3(_currentScale, _currentScale, 1f);

        if (activeHover)
        {
            _hoverElapsed += Time.unscaledDeltaTime;
            float decay = _owner.ShakeDecayDuration > 0f
                ? Mathf.Clamp01(1f - (_hoverElapsed / _owner.ShakeDecayDuration))
                : 0f;

            float amp = _owner.ContinuousShakeAmplitude + (_owner.InitialShakeAmplitude - _owner.ContinuousShakeAmplitude) * decay;
            float rotAmp = _owner.ContinuousRotationShake + (_owner.InitialRotationShake - _owner.ContinuousRotationShake) * decay;

            float t = _hoverElapsed * _owner.ShakeFrequency + _phaseOffset;
            float ox = Mathf.Sin(t * 1.13f) * amp;
            float oy = Mathf.Cos(t * 1.47f) * (amp * 0.65f);
            float rz = Mathf.Sin(t * 0.91f) * rotAmp;

            _rect.anchoredPosition = new Vector2(ox, oy);
            _rect.localRotation = Quaternion.Euler(0f, 0f, rz);
        }
        else
        {
            _rect.anchoredPosition = Vector2.Lerp(_rect.anchoredPosition, Vector2.zero, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            _rect.localRotation = Quaternion.Slerp(_rect.localRotation, Quaternion.identity, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
    }
}

internal sealed class VoiceBoxChoiceButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Image _image;
    private TMP_Text _label;
    private Sprite _normalSprite;
    private Sprite _selectedSprite;
    private Color _normalTextColor;
    private Color _hoverTextColor;

    public void Init(Image image, TMP_Text label, Sprite normalSprite, Sprite selectedSprite, Color normalTextColor, Color hoverTextColor)
    {
        _image = image;
        _label = label;
        _normalSprite = normalSprite;
        _selectedSprite = selectedSprite;
        _normalTextColor = normalTextColor;
        _hoverTextColor = hoverTextColor;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_image != null && _selectedSprite != null) _image.sprite = _selectedSprite;
        if (_label != null) _label.color = _hoverTextColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_image != null && _normalSprite != null) _image.sprite = _normalSprite;
        if (_label != null) _label.color = _normalTextColor;
    }

    void OnDisable()
    {
        if (_image != null && _normalSprite != null) _image.sprite = _normalSprite;
        if (_label != null) _label.color = _normalTextColor;
    }
}
