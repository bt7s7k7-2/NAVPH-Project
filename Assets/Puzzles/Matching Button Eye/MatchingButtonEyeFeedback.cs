using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Canvas/TextMeshPro HUD and stitched UGUI controls for the Matching Button Eye puzzle,
/// matching the visual style of Button Sorting, Stuck Zipper, and the game's menus.
/// </summary>
public class MatchingButtonEyeFeedback : MonoBehaviour
{
    public static readonly Color HudTextColor = new Color(0.84f, 0.67f, 0.73f, 1f);
    private static readonly Color ButtonHighlightColor = new Color(0.96f, 0.87f, 0.91f, 1f);
    private static readonly Color SelectedTabTextColor = new Color(0.24f, 0.17f, 0.24f, 1f);
    private static readonly Color CrushTintColor = new Color(0.18f, 0.03f, 0.06f, 0.72f);

    [Header("HUD References")]
    public RectTransform HudCanvas;
    public TMP_Text ProgressLabel;
    public TMP_Text HintLabel;

    [Header("Theme Assets")]
    public TMP_FontAsset FontAsset;
    public Sprite ButtonSprite;
    public Sprite ButtonSelectedSprite;
    public float HintFadeDuration = 2.5f;

    [Header("State")]
    public string StatusText = "";
    public int CurrentInspectIndex;
    public int TotalPlushies = 3;

    public bool ShowInspectControls;
    public bool AllowPlushSwitching = true;
    public bool ShowBackButton;
    public bool ShowCutProgress;
    public int CutCount;
    public int CutTotal;
    public bool ShowCrushOverlay;

    public Action<int> OnSelectInspectIndex;
    public Action OnPrevClicked;
    public Action OnNextClicked;
    public Action OnChooseClicked;
    public Action OnBackClicked;

    private RectTransform _inspectGroup;
    private RectTransform _switchRow;
    private Button _backButton;
    private Button _chooseButton;
    private readonly List<(Button button, Image image, TMP_Text label)> _plushTabs = new();

    private RectTransform _overlayGroup;
    private Image _overlayTint;
    private TMP_Text _overlayTitle;
    private TMP_Text _overlaySubtitle;

    private bool _uiBuilt;
    private string _lastStatusText;

    void Awake()
    {
        EnsureUI();
        RefreshUI();
    }

    public void ShowHint(string text, bool fadeOut = false)
    {
        StatusText = text;
        _lastStatusText = text;
        if (HintLabel == null) return;

        HintLabel.text = text ?? "";
        HintLabel.CrossFadeAlpha(1f, 0f, true);
        HintLabel.canvasRenderer.SetAlpha(1f);
        if (fadeOut && !string.IsNullOrEmpty(text))
        {
            HintLabel.CrossFadeAlpha(0f, HintFadeDuration, false);
        }
    }

    public void RefreshUI()
    {
        EnsureUI();

        bool hasOverlay = ShowCrushOverlay;

        if (ProgressLabel != null)
        {
            ProgressLabel.gameObject.SetActive(ShowCutProgress && !hasOverlay);
            ProgressLabel.text = $"{CutCount} / {CutTotal}";
        }

        if (HintLabel != null)
        {
            HintLabel.gameObject.SetActive(!hasOverlay);
            if (_lastStatusText != StatusText)
            {
                ShowHint(StatusText, fadeOut: false);
            }

            var hintRect = HintLabel.rectTransform;
            float hintY = 60f;
            if (ShowInspectControls)
            {
                hintY = AllowPlushSwitching ? 228f : 148f;
            }
            hintRect.anchoredPosition = new Vector2(0f, hintY);
        }

        if (_inspectGroup != null)
        {
            _inspectGroup.gameObject.SetActive(ShowInspectControls && !hasOverlay);

            if (_switchRow != null)
            {
                _switchRow.gameObject.SetActive(AllowPlushSwitching);
                if (AllowPlushSwitching)
                {
                    RebuildPlushTabsIfNeeded();
                    for (int i = 0; i < _plushTabs.Count; i++)
                    {
                        bool active = i == CurrentInspectIndex;
                        var (_, img, lbl) = _plushTabs[i];
                        if (img != null && ButtonSprite != null)
                        {
                            img.sprite = (active && ButtonSelectedSprite != null) ? ButtonSelectedSprite : ButtonSprite;
                        }
                        if (lbl != null)
                        {
                            lbl.color = active ? SelectedTabTextColor : HudTextColor;
                        }
                    }
                }
            }

            if (_backButton != null)
            {
                _backButton.gameObject.SetActive(ShowBackButton);
            }
        }

        if (_overlayGroup != null)
        {
            _overlayGroup.gameObject.SetActive(hasOverlay);
            if (hasOverlay)
            {
                _overlayTint.color = CrushTintColor;
                _overlayTitle.text = "You died";
                _overlaySubtitle.text = "";
            }
        }
    }

    private void EnsureUI()
    {
        if (_uiBuilt || HudCanvas == null) return;
        _uiBuilt = true;

        var font = FontAsset != null ? FontAsset : (HintLabel != null ? HintLabel.font : null);

        // Inspect controls container (anchored bottom-center)
        _inspectGroup = CreateContainer("InspectControls", HudCanvas,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(1400f, 220f));

        // Optional switcher row for standalone editor testing
        _switchRow = CreateHorizontalRow("PlushSwitchRow", _inspectGroup, 134f, 16f);
        var prevBtn = CreateStitchedButton("PrevButton", _switchRow, "< Prev", 170f, 64f, 36f, font, () => OnPrevClicked?.Invoke());
        prevBtn.transform.SetAsFirstSibling();
        RebuildPlushTabsIfNeeded();
        CreateStitchedButton("NextButton", _switchRow, "Next >", 170f, 64f, 36f, font, () => OnNextClicked?.Invoke());

        // Primary action row (Back + Select)
        var actionRow = CreateHorizontalRow("ActionRow", _inspectGroup, 56f, 24f);
        _backButton = CreateStitchedButton("BackButton", actionRow, "Back", 220f, 74f, 40f, font, () => OnBackClicked?.Invoke());
        _chooseButton = CreateStitchedButton("SelectPlushButton", actionRow, "Select", 260f, 74f, 40f, font, () => OnChooseClicked?.Invoke());

        // End overlay (Crushed / Solved)
        _overlayGroup = CreateContainer("EndOverlay", HudCanvas,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);

        _overlayTint = _overlayGroup.gameObject.AddComponent<Image>();
        _overlayTint.color = CrushTintColor;
        _overlayTint.raycastTarget = true;

        _overlayTitle = CreateLabel("OverlayTitle", _overlayGroup, "", 76f, HudTextColor, font,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1400f, 110f));

        _overlaySubtitle = CreateLabel("OverlaySubtitle", _overlayGroup, "", 46f, HudTextColor, font,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(1300f, 120f));

        _overlayGroup.gameObject.SetActive(false);
    }

    private void RebuildPlushTabsIfNeeded()
    {
        if (_switchRow == null || _plushTabs.Count == TotalPlushies) return;

        foreach (var tab in _plushTabs)
        {
            if (tab.button != null) Destroy(tab.button.gameObject);
        }
        _plushTabs.Clear();

        var font = FontAsset != null ? FontAsset : (HintLabel != null ? HintLabel.font : null);
        for (int i = 0; i < TotalPlushies; i++)
        {
            int idx = i;
            var btn = CreateStitchedButton($"PlushTab_{i + 1}", _switchRow, $"Plush {i + 1}", 210f, 64f, 36f, font, () => OnSelectInspectIndex?.Invoke(idx));
            btn.transform.SetSiblingIndex(i + 1);
            _plushTabs.Add((btn, btn.GetComponent<Image>(), btn.GetComponentInChildren<TMP_Text>()));
        }
    }

    private RectTransform CreateContainer(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;
        return rect;
    }

    private RectTransform CreateHorizontalRow(string name, RectTransform parent, float yPos, float spacing)
    {
        var row = CreateContainer(name, parent,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, yPos), new Vector2(1400f, 84f));

        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return row;
    }

    private Button CreateStitchedButton(string name, RectTransform parent, string text, float width, float height, float fontSize, TMP_FontAsset font, Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = 5;

        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);

        var img = go.GetComponent<Image>();
        img.sprite = ButtonSprite;
        img.type = ButtonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = ButtonSprite != null ? Color.white : new Color(0.28f, 0.21f, 0.28f, 0.94f);

        var button = go.GetComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = ButtonHighlightColor;
        colors.pressedColor = new Color(0.82f, 0.68f, 0.75f, 1f);
        colors.selectedColor = ButtonHighlightColor;
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());

        var label = CreateLabel("Label", rect, text, fontSize, HudTextColor, font,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width - 24f, height - 10f));
        label.raycastTarget = false;

        return button;
    }

    private TMP_Text CreateLabel(string name, RectTransform parent, string text, float fontSize, Color color, TMP_FontAsset font, Vector2 anchor, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = 5;

        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        return tmp;
    }
}
