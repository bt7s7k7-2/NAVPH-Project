using UnityEngine;

/// <summary>
/// Swaps a SpriteRenderer's sprite based on a boolean dialogue flag.
/// </summary>
public class DialogueFlagSpriteSwap : MonoBehaviour
{
    public string Flag;
    public Sprite SpriteWhenFalse;
    public Sprite SpriteWhenTrue;

    private SpriteRenderer _renderer;

    private void Awake()
    {
        _renderer = GetComponent<SpriteRenderer>();
        if (_renderer == null) _renderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void UpdateSprite()
    {
        if (_renderer == null || string.IsNullOrEmpty(Flag)) return;
        var state = DialogueState.GetInstance().GetFlag(Flag).Value;
        var target = state ? SpriteWhenTrue : SpriteWhenFalse;
        if (target != null) _renderer.sprite = target;
    }

    private void Start()
    {
        DialogueState.GetInstance().OnFlagChange += UpdateSprite;
        UpdateSprite();
    }

    private void OnDestroy()
    {
        DialogueState.GetInstance().OnFlagChange -= UpdateSprite;
    }
}
