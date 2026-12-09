using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Displays the player's current reputation in the top-left corner during gameplay scenes.
/// Automatically spawned before scene load and persists across scenes.
/// </summary>
public class ReputationHud : MonoBehaviour
{
    private GameObject _panel;
    private TextMeshProUGUI _label;
    private Coroutine _flashRoutine;

    private static readonly Color NormalTextColor = new Color(0.96f, 0.94f, 0.88f, 1f);
    private static readonly Color DropTextColor = new Color(1f, 0.42f, 0.42f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var root = new GameObject("ReputationHud");
        DontDestroyOnLoad(root);
        root.AddComponent<ReputationHud>();
    }

    private void Awake()
    {
        BuildUi();
        DialogueState.GetInstance().OnReputationChanged += HandleReputationChanged;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        UpdateVisibility();
        RefreshLabel(DialogueState.GetInstance().Machine.s_reputation, 0);
    }

    private void OnDestroy()
    {
        DialogueState.GetInstance().OnReputationChanged -= HandleReputationChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void BuildUi()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _panel = new GameObject("ReputationPanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(transform, false);

        var panelRect = _panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchoredPosition = new Vector2(28f, -24f);
        panelRect.sizeDelta = new Vector2(300f, 58f);

        var bg = _panel.GetComponent<Image>();
        bg.color = new Color(0.1f, 0.08f, 0.12f, 0.78f);
        bg.raycastTarget = false;

        var textObj = new GameObject("ReputationText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(_panel.transform, false);

        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(16f, 4f);
        textRect.offsetMax = new Vector2(-16f, -4f);

        _label = textObj.GetComponent<TextMeshProUGUI>();
        _label.fontSize = 30f;
        _label.alignment = TextAlignmentOptions.MidlineLeft;
        _label.color = NormalTextColor;
        _label.raycastTarget = false;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UpdateVisibility();
        RefreshLabel(DialogueState.GetInstance().Machine.s_reputation, 0);
    }

    private void UpdateVisibility()
    {
        if (_panel == null) return;
        bool isMainMenu = FindAnyObjectByType<MainMenu>() != null;
        _panel.SetActive(!isMainMenu);
    }

    private void HandleReputationChanged(int newReputation, int delta)
    {
        RefreshLabel(newReputation, delta);
    }

    private void RefreshLabel(int reputation, int delta)
    {
        if (_label == null) return;

        if (_flashRoutine != null)
        {
            StopCoroutine(_flashRoutine);
            _flashRoutine = null;
        }

        if (delta < 0)
        {
            _flashRoutine = StartCoroutine(FlashDropRoutine(reputation, delta));
        }
        else
        {
            _label.color = NormalTextColor;
            _label.text = $"Reputation: {reputation}";
        }
    }

    private IEnumerator FlashDropRoutine(int reputation, int delta)
    {
        _label.color = DropTextColor;
        _label.text = $"Reputation: {reputation} ({delta})";
        yield return new WaitForSecondsRealtime(2.0f);
        _label.color = NormalTextColor;
        _label.text = $"Reputation: {reputation}";
        _flashRoutine = null;
    }
}
