using UnityEngine;

/// <summary>
/// Allows to trigger a dialogue from UnityEvent
/// </summary>
public class DialogueTrigger : MonoBehaviour
{
    public string Label;

    public void Trigger()
    {
        Debug.Log($"DialogueTrigger: {Label}");
        var gui = DialogueGui.Instance;
        if (gui == null) return;

        var fallbackSprite = GetFallbackSprite();
        gui.StartDialogue(Label, fallbackSprite);
    }

    public Sprite GetFallbackSprite()
    {
        foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(includeInactive: false))
        {
            if (renderer.sprite != null)
            {
                return renderer.sprite;
            }
        }
        return null;
    }
}
