using TMPro;
using UnityEngine;

/// <summary>
/// Updates the Stuck Zipper HUD (progress counter and fading bottom hint),
/// matching Button Sorting's clean HUD layout.
/// </summary>
public class ZipperPuzzleFeedback : MonoBehaviour
{
    public TMP_Text ProgressLabel;
    public TMP_Text HintLabel;
    public float HintFadeDuration = 2.5f;

    public bool IsSolved { get; private set; }

    void Awake()
    {
        ClearHint();
    }

    public void ResetState()
    {
        IsSolved = false;
        ClearHint();
    }

    public void SetStagePrompt(int stageNumber, int totalStages, bool showHint = false)
    {
        if (IsSolved) return;

        ProgressLabel.text = $"{stageNumber - 1} / {totalStages}";
        if (showHint) ShowHint("Draw the pattern on the plush", fadeOut: true);
    }

    public void SetStageCleared(int completedStages, int totalStages)
    {
        ProgressLabel.text = $"{completedStages} / {totalStages}";
        ShowHint("Nice! Zipper moved up!", fadeOut: true);
    }

    public void SetGutsSpilledPrompt(int returnedCount, int totalCount)
    {
        if (!IsSolved)
            ShowHint($"Stuffing spilled! Put it back ({returnedCount} / {totalCount})", fadeOut: false);
    }

    public void ClearHint()
    {
        HintLabel.CrossFadeAlpha(1.0f, 0.0f, true);
        HintLabel.text = "";
    }

    public void MarkSolved(int totalStages)
    {
        IsSolved = true;
        ProgressLabel.text = $"{totalStages} / {totalStages}";
        ShowHint("Zipper fixed!", fadeOut: false);
    }

    public void MarkFailed()
    {
        if (!IsSolved) ShowHint("Not quite — try again!", fadeOut: true);
    }

    public void MarkTimeUp()
    {
        if (!IsSolved) ShowHint("Time's up!", fadeOut: true);
    }

    public void MarkStuffingTimeUp(bool steppedBack)
    {
        if (!IsSolved)
            ShowHint(steppedBack ? "Too slow! Back one pattern!" : "Too slow! Try again!", fadeOut: true);
    }

    private void ShowHint(string text, bool fadeOut)
    {
        HintLabel.text = text;
        // Cancel any previous fade coroutine before showing the new hint
        HintLabel.CrossFadeAlpha(1.0f, 0.0f, true);
        HintLabel.canvasRenderer.SetAlpha(1.0f);
        if (fadeOut) HintLabel.CrossFadeAlpha(0.0f, HintFadeDuration, false);
    }
}
