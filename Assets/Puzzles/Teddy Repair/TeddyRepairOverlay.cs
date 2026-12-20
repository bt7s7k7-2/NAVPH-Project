using System;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen minigame triggered when repairing Teddy in the House before the final cutscene.
/// Displays teddy_open + teddy_overlay with the inventory drawer open containing the exact Core
/// and VoiceBox the player chose. Once both items are stuffed into Teddy, switches to teddy_closed
/// (keeping teddy_overlay) and transitions seamlessly into the final cutscene.
/// </summary>
public partial class TeddyRepairOverlay : MonoBehaviour
{
    [Header("Teddy Sprites")]
    public Sprite TeddyOpenSprite;
    public Sprite TeddyClosedSprite;
    public Sprite TeddyOverlaySprite;

    [Header("Inventory Sprites")]
    public Sprite InventoryStripSprite;
    public Sprite OpenArrowSprite;
    public Sprite CloseArrowSprite;

    [Header("Chosen Item Sprites (0 = Left, 1 = Center, 2 = Right)")]
    public Sprite[] CoreSprites;
    public Sprite[] VoiceBoxSprites;

    [Header("Audio & Theme")]
    public AudioClip StuffingSound;
    public TMP_FontAsset FontAsset;

    [Header("Drop Target (Normalized 16:9 Stage, Origin Bottom-Left)")]
    public Vector2 DropCenterNormalized = new Vector2(0.50f, 0.34f);
    public Vector2 DropSizeNormalized = new Vector2(0.24f, 0.30f);

    [Header("Timing")]
    public float OpenFadeDuration = 0.35f;
    public float ClosedHoldDuration = 1.3f;
    public int CanvasSortingOrder = 550;

    [AutoStaticsCleanup] public static TeddyRepairOverlay Instance { get; private set; }
    [AutoStaticsCleanup] public static bool IsOpen { get; private set; }

    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private RectTransform _stageRect;
    private Image _teddyImage;
    private Image _overlayImage;
    private RectTransform _drawerRect;
    private Image _arrowImage;
    private TMP_Text _hintLabel;

    private RectTransform[] _slotRects;
    private DraggableRepairItem[] _items;

    private bool _isDrawerOpen = true;
    private bool _isFinishing;
    private int _stuffedCount;
    private float _drawerClosedX;
    private float _drawerOpenX;

    private void Awake()
    {
        Instance = this;
        BuildUi();
        _canvas.enabled = false;
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsOpen = false;
        }
    }

    public static bool OpenIfPresent()
    {
        if (Instance == null)
        {
            Debug.LogWarning("TeddyRepairOverlay: Instance not found in scene — jumping straight to finale.");
            DialogueGui.Instance?.StartDialogue("after_teddy_repaired");
            return false;
        }

        Instance.Open();
        return true;
    }

    public static void CloseImmediate()
    {
        if (Instance == null) return;
        Instance._canvas.enabled = false;
        Instance._canvasGroup.alpha = 0f;
        Instance._canvasGroup.blocksRaycasts = false;
        Instance._canvasGroup.interactable = false;
        Instance._isFinishing = false;
        IsOpen = false;
    }

    private async void Open()
    {
        if (IsOpen) return;

        IsOpen = true;
        _isFinishing = false;
        _stuffedCount = 0;

        DialogueGui.Instance?.CloseForTransition();
        InputSystem.actions?.FindActionMap("Player", throwIfNotFound: false)?.Disable();
        Cursor.visible = true;

        if (_teddyImage != null && TeddyOpenSprite != null)
        {
            _teddyImage.sprite = TeddyOpenSprite;
            _teddyImage.rectTransform.anchoredPosition = Vector2.zero;
        }

        if (_overlayImage != null && TeddyOverlaySprite != null)
        {
            _overlayImage.sprite = TeddyOverlaySprite;
            _overlayImage.enabled = true;
        }

        // Open inventory drawer by default
        _isDrawerOpen = true;
        if (_drawerRect != null)
        {
            _drawerRect.anchoredPosition = new Vector2(_drawerOpenX, 0f);
        }
        if (_arrowImage != null && CloseArrowSprite != null)
        {
            _arrowImage.sprite = CloseArrowSprite;
        }

        PopulateChosenItems();

        if (_hintLabel != null)
        {
            _hintLabel.text = "Put the core and voicebox inside Teddy";
            _hintLabel.enabled = true;
        }

        _canvas.enabled = true;
        _canvasGroup.blocksRaycasts = true;
        _canvasGroup.interactable = false;

        await FadeCanvasAsync(0f, 1f, OpenFadeDuration);

        _canvasGroup.interactable = true;
    }

    private void PopulateChosenItems()
    {
        var machine = DialogueState.GetInstance().Machine;
        int coreIdx = ClampIndex(machine.s_chosen_core_index, CoreSprites);
        int voiceIdx = ClampIndex(machine.s_chosen_voicebox_index, VoiceBoxSprites);

        Sprite coreSprite = (CoreSprites != null && CoreSprites.Length > 0) ? CoreSprites[coreIdx] : null;
        Sprite voiceSprite = (VoiceBoxSprites != null && VoiceBoxSprites.Length > 0) ? VoiceBoxSprites[voiceIdx] : null;

        _items[0].ResetToSlot(_slotRects[0], coreSprite);
        _items[1].ResetToSlot(_slotRects[1], voiceSprite);
    }

    private static int ClampIndex(int index, Sprite[] array)
    {
        if (array == null || array.Length == 0) return 0;
        return Mathf.Clamp(index, 0, array.Length - 1);
    }

    private void Update()
    {
        if (!IsOpen || _drawerRect == null) return;

        float targetX = _isDrawerOpen ? _drawerOpenX : _drawerClosedX;
        var pos = _drawerRect.anchoredPosition;
        pos.x = Mathf.MoveTowards(pos.x, targetX, Time.unscaledDeltaTime * 1600f);
        _drawerRect.anchoredPosition = pos;
    }

    private void ToggleDrawer()
    {
        if (_isFinishing || PauseMenu.IsOpen) return;
        _isDrawerOpen = !_isDrawerOpen;
        if (_arrowImage != null)
        {
            _arrowImage.sprite = _isDrawerOpen ? CloseArrowSprite : OpenArrowSprite;
        }
    }

    private bool CanDrag => IsOpen && !_isFinishing && !PauseMenu.IsOpen;
    private RectTransform StageRect => _stageRect;

    private void HandleItemDropped(DraggableRepairItem item, Vector2 screenPos)
    {
        if (!CanDrag)
        {
            item.SnapBackToSlot();
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_stageRect, screenPos, null, out var localPoint))
        {
            var rect = _stageRect.rect;
            float normX = (localPoint.x - rect.xMin) / Mathf.Max(1f, rect.width);
            float normY = (localPoint.y - rect.yMin) / Mathf.Max(1f, rect.height);

            float halfW = DropSizeNormalized.x * 0.5f;
            float halfH = DropSizeNormalized.y * 0.5f;
            bool insideHole =
                Mathf.Abs(normX - DropCenterNormalized.x) <= halfW &&
                Mathf.Abs(normY - DropCenterNormalized.y) <= halfH;

            if (insideHole)
            {
                _ = StuffItemAsync(item);
                return;
            }
        }

        item.SnapBackToSlot();
    }

    private async Awaitable StuffItemAsync(DraggableRepairItem item)
    {
        item.MarkStuffed();
        _stuffedCount++;

        if (StuffingSound != null)
        {
            GameAudio.PlaySound(StuffingSound);
        }

        // Animate item sinking into Teddy's chest opening
        var rect = _stageRect.rect;
        Vector2 holeLocal = new Vector2(
            rect.xMin + DropCenterNormalized.x * rect.width,
            rect.yMin + DropCenterNormalized.y * rect.height);

        Vector2 startPos = item.RectTransform.anchoredPosition;
        Vector3 startScale = item.RectTransform.localScale;
        const float sinkDur = 0.24f;
        float elapsed = 0f;
        while (elapsed < sinkDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / sinkDur));
            item.RectTransform.anchoredPosition = Vector2.Lerp(startPos, holeLocal, t);
            item.RectTransform.localScale = Vector3.Lerp(startScale, startScale * 0.15f, t);
            item.SetAlpha(1f - t);

            // Subtle tactile bump on Teddy
            if (_teddyImage != null)
            {
                float bump = Mathf.Sin(t * Mathf.PI) * 10f;
                _teddyImage.rectTransform.anchoredPosition = new Vector2(0f, -bump);
            }
            await Awaitable.NextFrameAsync(destroyCancellationToken);
        }

        if (_teddyImage != null) _teddyImage.rectTransform.anchoredPosition = Vector2.zero;
        item.gameObject.SetActive(false);

        if (_stuffedCount >= 2 && !_isFinishing)
        {
            await CompleteRepairAsync();
        }
    }

    private async Awaitable CompleteRepairAsync()
    {
        _isFinishing = true;
        _canvasGroup.interactable = false;

        if (_hintLabel != null) _hintLabel.enabled = false;

        // Slide inventory drawer out of view
        _isDrawerOpen = false;
        if (_arrowImage != null && OpenArrowSprite != null) _arrowImage.sprite = OpenArrowSprite;

        await WaitUnscaledAsync(0.35f);

        // Switch to closed Teddy while keeping teddy_overlay intact
        if (_teddyImage != null && TeddyClosedSprite != null)
        {
            _teddyImage.sprite = TeddyClosedSprite;
        }
        if (StuffingSound != null)
        {
            GameAudio.PlaySound(StuffingSound);
        }

        await WaitUnscaledAsync(ClosedHoldDuration);

        // Trigger the final cutscene & ending dialogue (SlideshowCutsceneOverlay fades to black on top and calls CloseImmediate)
        if (DialogueGui.Instance != null)
        {
            DialogueGui.Instance.StartDialogue("after_teddy_repaired");
        }
        else
        {
            CloseImmediate();
            SlideshowCutsceneOverlay.PlayTeddyFinale();
        }
    }

    private async Awaitable WaitUnscaledAsync(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            await Awaitable.NextFrameAsync(destroyCancellationToken);
        }
    }

    private async Awaitable FadeCanvasAsync(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            _canvasGroup.alpha = Mathf.SmoothStep(from, to, t);
            await Awaitable.NextFrameAsync(destroyCancellationToken);
        }
        _canvasGroup.alpha = to;
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("TeddyRepairCanvas");
        canvasGo.transform.SetParent(transform, false);

        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = CanvasSortingOrder;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasGroup = canvasGo.AddComponent<CanvasGroup>();

        // Full-screen black letterbox backdrop
        var bgGo = new GameObject("Backdrop");
        bgGo.transform.SetParent(canvasGo.transform, false);
        var bgImg = bgGo.AddComponent<Image>();
        bgImg.color = Color.black;
        bgImg.raycastTarget = true;
        StretchFull(bgImg.rectTransform);

        // 16:9 Stage Container
        var stageGo = new GameObject("Stage");
        stageGo.transform.SetParent(canvasGo.transform, false);
        _stageRect = stageGo.AddComponent<RectTransform>();
        StretchFull(_stageRect);
        var fitter = stageGo.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;

        // 1. Teddy (open -> closed)
        var teddyGo = new GameObject("Teddy");
        teddyGo.transform.SetParent(_stageRect, false);
        _teddyImage = teddyGo.AddComponent<Image>();
        _teddyImage.sprite = TeddyOpenSprite;
        _teddyImage.preserveAspect = true;
        _teddyImage.raycastTarget = false;
        StretchFull(_teddyImage.rectTransform);

        // 2. Inventory Drawer clipped inside the inner border of teddy_overlay.png (rendered beneath the border frame)
        var drawerMaskGo = new GameObject("InventoryMask");
        drawerMaskGo.transform.SetParent(_stageRect, false);
        var maskRt = drawerMaskGo.AddComponent<RectTransform>();
        maskRt.anchorMin = Vector2.zero;
        maskRt.anchorMax = Vector2.one;
        maskRt.offsetMin = new Vector2(167f, 120f);
        maskRt.offsetMax = new Vector2(-164f, -120f);
        drawerMaskGo.AddComponent<RectMask2D>();

        var drawerGo = new GameObject("InventoryDrawer");
        drawerGo.transform.SetParent(maskRt, false);
        _drawerRect = drawerGo.AddComponent<RectTransform>();
        _drawerRect.anchorMin = new Vector2(0f, 0.5f);
        _drawerRect.anchorMax = new Vector2(0f, 0.5f);
        _drawerRect.pivot = new Vector2(0f, 0.5f);
        const float stripWidth = 250f;
        const float stripHeight = 840f;
        _drawerRect.sizeDelta = new Vector2(stripWidth, stripHeight);
        _drawerClosedX = -stripWidth;
        _drawerOpenX = 0f;
        _drawerRect.anchoredPosition = new Vector2(_drawerOpenX, 0f);

        // Inventory Strip Background
        var stripGo = new GameObject("Strip");
        stripGo.transform.SetParent(_drawerRect, false);
        var stripImg = stripGo.AddComponent<Image>();
        stripImg.sprite = InventoryStripSprite;
        stripImg.preserveAspect = false;
        stripImg.raycastTarget = true;
        StretchFull(stripImg.rectTransform);

        // Toggle Arrow Button on right edge of Strip
        var arrowGo = new GameObject("ArrowButton");
        arrowGo.transform.SetParent(_drawerRect, false);
        var arrowRt = arrowGo.AddComponent<RectTransform>();
        arrowRt.anchorMin = new Vector2(1f, 0.5f);
        arrowRt.anchorMax = new Vector2(1f, 0.5f);
        arrowRt.pivot = new Vector2(0f, 0.5f);
        arrowRt.sizeDelta = new Vector2(60f, 63f);
        arrowRt.anchoredPosition = new Vector2(2f, 0f);
        _arrowImage = arrowGo.AddComponent<Image>();
        _arrowImage.sprite = CloseArrowSprite;
        _arrowImage.preserveAspect = true;
        var arrowBtn = arrowGo.AddComponent<Button>();
        arrowBtn.transition = Selectable.Transition.None;
        arrowBtn.onClick.AddListener(ToggleDrawer);

        // 2 Inventory Slots (aligned to the top 2 boxes in inventory.png)
        _slotRects = new RectTransform[2];
        _items = new DraggableRepairItem[2];
        float[] slotYOffsets = { 268f, 90f };
        string[] itemNames = { "CoreItem", "VoiceBoxItem" };

        for (int i = 0; i < 2; i++)
        {
            var slotGo = new GameObject($"Slot_{i + 1}");
            slotGo.transform.SetParent(_drawerRect, false);
            var slotRt = slotGo.AddComponent<RectTransform>();
            slotRt.anchorMin = new Vector2(0.5f, 0.5f);
            slotRt.anchorMax = new Vector2(0.5f, 0.5f);
            slotRt.pivot = new Vector2(0.5f, 0.5f);
            slotRt.sizeDelta = new Vector2(142f, 142f);
            slotRt.anchoredPosition = new Vector2(0f, slotYOffsets[i]);
            _slotRects[i] = slotRt;

            var itemGo = new GameObject(itemNames[i]);
            itemGo.transform.SetParent(slotRt, false);
            var itemRt = itemGo.AddComponent<RectTransform>();
            itemRt.anchorMin = new Vector2(0.5f, 0.5f);
            itemRt.anchorMax = new Vector2(0.5f, 0.5f);
            itemRt.pivot = new Vector2(0.5f, 0.5f);
            itemRt.sizeDelta = new Vector2(134f, 134f);
            itemRt.anchoredPosition = Vector2.zero;

            var itemImg = itemGo.AddComponent<Image>();
            itemImg.preserveAspect = true;
            itemImg.raycastTarget = true;

            var draggable = itemGo.AddComponent<DraggableRepairItem>();
            draggable.Init(this, itemImg);
            _items[i] = draggable;
        }

        // 3. Teddy Overlay (frame + vignette, rendered on top of Teddy and the inventory drawer)
        var overlayGo = new GameObject("TeddyOverlay");
        overlayGo.transform.SetParent(_stageRect, false);
        _overlayImage = overlayGo.AddComponent<Image>();
        _overlayImage.sprite = TeddyOverlaySprite;
        _overlayImage.preserveAspect = true;
        _overlayImage.raycastTarget = false;
        StretchFull(_overlayImage.rectTransform);

        // 4. Hint text at top center
        var hintGo = new GameObject("HintText");
        hintGo.transform.SetParent(_stageRect, false);
        _hintLabel = hintGo.AddComponent<TextMeshProUGUI>();
        if (FontAsset != null) _hintLabel.font = FontAsset;
        _hintLabel.fontSize = 44f;
        _hintLabel.alignment = TextAlignmentOptions.Center;
        _hintLabel.color = new Color(0.94f, 0.84f, 0.89f, 1f);
        _hintLabel.raycastTarget = false;
        var hintRt = _hintLabel.rectTransform;
        hintRt.anchorMin = new Vector2(0.2f, 0.81f);
        hintRt.anchorMax = new Vector2(0.8f, 0.89f);
        hintRt.offsetMin = Vector2.zero;
        hintRt.offsetMax = Vector2.zero;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private sealed class DraggableRepairItem : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private TeddyRepairOverlay _owner;
        private Image _image;
        private RectTransform _slot;
        private bool _dragging;
        private bool _stuffed;

        public RectTransform RectTransform { get; private set; }

        public void Init(TeddyRepairOverlay owner, Image image)
        {
            _owner = owner;
            _image = image;
            RectTransform = image.rectTransform;
        }

        public void ResetToSlot(RectTransform slot, Sprite sprite)
        {
            _slot = slot;
            _dragging = false;
            _stuffed = false;
            gameObject.SetActive(true);
            _image.sprite = sprite;
            _image.raycastTarget = true;
            SetAlpha(1f);
            RectTransform.SetParent(_slot, false);
            RectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            RectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            RectTransform.pivot = new Vector2(0.5f, 0.5f);
            RectTransform.sizeDelta = new Vector2(134f, 134f);
            RectTransform.anchoredPosition = Vector2.zero;
            RectTransform.localScale = Vector3.one;
        }

        public void MarkStuffed()
        {
            _dragging = false;
            _stuffed = true;
            _image.raycastTarget = false;
        }

        public void SetAlpha(float a)
        {
            var c = _image.color;
            c.a = a;
            _image.color = c;
        }

        public void SnapBackToSlot()
        {
            _dragging = false;
            if (_stuffed || _slot == null) return;
            RectTransform.SetParent(_slot, false);
            RectTransform.anchoredPosition = Vector2.zero;
            RectTransform.localScale = Vector3.one;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_stuffed || !_owner.CanDrag || eventData.button != PointerEventData.InputButton.Left) return;

            _dragging = true;
            RectTransform.SetParent(_owner.StageRect, true);
            RectTransform.SetAsLastSibling();
            RectTransform.localScale = Vector3.one * 1.15f;
            MoveToPointer(eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || _stuffed) return;
            MoveToPointer(eventData.position);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_dragging || _stuffed) return;
            _dragging = false;
            _owner.HandleItemDropped(this, eventData.position);
        }

        private void MoveToPointer(Vector2 screenPos)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_owner.StageRect, screenPos, null, out var localPoint))
            {
                RectTransform.anchoredPosition = localPoint;
            }
        }
    }
}
