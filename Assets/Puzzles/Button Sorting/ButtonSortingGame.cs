using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Runs the button sorting puzzle. The player puts the jar on the table, pours the buttons out onto
/// the cloth and then has to put them back, leaving out the ones with the unwanted number of holes.
/// Wrong buttons cost time and when the time runs out the sorting starts over.
/// </summary>
public class ButtonSortingGame : MonoBehaviour
{
    [System.Serializable]
    public class ButtonKind
    {
        public Sprite Sprite;
        public int Holes;
        public int Count = 1;
    }

    public SortingButton ButtonPrefab;
    public ButtonDragger Dragger;
    public CountdownTimer Timer;
    public Collider2D Table;
    public ButtonJar Jar;
    public JarSpill Spill;
    public TMP_Text ProgressLabel;
    public TMP_Text HintLabel;
    // The puzzle opens on the table, the sorting view comes once the jar is put on it
    public GameObject TableView;
    public GameObject SortingView;
    public float TableDelay = 0.8f;

    public List<ButtonKind> ButtonKinds;
    public int UnwantedHoleCount = 2;
    // How far from the jar's mouth the poured buttons land, a smaller spread makes a deeper pile
    public float PourSpread = 1.2f;
    public float PourDuration = 0.35f;
    public bool RandomRotation = true;
    public float SlideDuration = 0.25f;
    // How far a slipped button flies, in seconds of the speed it was carried at
    public float SlipMomentum = 0.08f;
    public float WrongButtonPenalty = 5.0f;
    public float RestartDelay = 1.5f;
    public float SolvedDelay = 1.0f;

    public float HintDuration = 2.5f;
    public string OpenHint = "Take the lid off the jar";
    public string PourHint = "Drag the jar over the cloth to pour";
    public string SlipHint = "Too fast, it slipped!";
    public string WrongButtonHint = "Wrong button!";
    public string TimeUpHint = "Time's up!";
    public string SolvedHint = "All sorted!";

    public AudioClip PlaceSound;
    public AudioClip DropSound;

    public UnityEvent OnWrongButton;
    public UnityEvent OnSolved;
    public UnityEvent OnFailed;

    private Queue<ButtonKind> _toPour;
    private int _wantedTotal;
    private int _wantedInJar;
    private int _nextSortingOrder;
    private Vector3 _pickUpPosition;

    void Start()
    {
        Dragger.OnPickUp.AddListener(HandlePickUp);
        Dragger.OnRelease.AddListener(HandleRelease);
        Dragger.OnSlip.AddListener(HandleSlip);
        Spill.OnLidOff.AddListener(() => ShowHint(PourHint, stay: true));
        Spill.OnPour.AddListener(PourButton);
        Spill.OnEmpty.AddListener(StartSorting);
        Timer.OnTimeUp.AddListener(HandleTimeUp);

        TableView.SetActive(true);
        SortingView.SetActive(false);
    }

    /// <summary>
    /// Called by the inventory when the jar is put on the table.
    /// </summary>
    public void PlaceJar()
    {
        GameAudio.PlaySound(PlaceSound);
        StartCoroutine(OpenSorting());
    }

    private IEnumerator OpenSorting()
    {
        yield return new WaitForSeconds(TableDelay);
        TableView.SetActive(false);
        SortingView.SetActive(true);
        Begin();
    }

    private void Begin()
    {
        // Shuffled so the kinds come out of the jar mixed
        _toPour = new Queue<ButtonKind>(ButtonKinds
            .SelectMany(v => Enumerable.Repeat(v, v.Count))
            .OrderBy(_ => Random.value));
        _wantedTotal = _toPour.Count(v => IsWanted(v.Holes));
        _wantedInJar = 0;
        _nextSortingOrder = 0;
        UpdateProgress();

        Dragger.enabled = false;
        Timer.ResetTime();
        Spill.Fill(_toPour.Count);
        ShowHint(OpenHint, stay: true);
    }

    private void Restart()
    {
        foreach (var button in GetComponentsInChildren<SortingButton>(true))
        {
            Destroy(button.gameObject);
        }

        Begin();
    }

    // A button falls out of the tipped jar and lands on the cloth around its mouth
    private void PourButton(Vector3 mouth)
    {
        var kind = _toPour.Dequeue();
        var rotation = RandomRotation ? Quaternion.Euler(0.0f, 0.0f, Random.Range(0.0f, 360.0f)) : Quaternion.identity;
        var button = Instantiate(ButtonPrefab, mouth, rotation, transform);
        button.Setup(kind.Sprite, kind.Holes);
        button.SortingOrder = _nextSortingOrder++;
        button.transform.localScale = Vector3.one * Jar.ButtonScale;

        var landing = (Vector2)mouth + Random.insideUnitCircle * PourSpread;
        button.SlideTo(Table.ClosestPoint(landing), PourDuration);
    }

    private void StartSorting()
    {
        HintLabel.CrossFadeAlpha(0.0f, 0.3f, false);
        Dragger.enabled = true;
        Timer.Run();
    }

    private bool IsWanted(int holes)
    {
        return holes != UnwantedHoleCount;
    }

    private void HandlePickUp(SortingButton button)
    {
        _pickUpPosition = button.transform.position;
        // The held button is always drawn above the rest
        button.SortingOrder = _nextSortingOrder++;
    }

    private void HandleRelease(SortingButton button)
    {
        Vector2 position = button.transform.position;

        if (!Jar.Contains(position))
        {
            // Buttons can only lie on the table, one dropped anywhere else slides back onto it
            if (!Table.OverlapPoint(position)) button.SlideTo(Table.ClosestPoint(position), SlideDuration);
            return;
        }

        if (!IsWanted(button.Holes))
        {
            // The jar spits the button back to where it was taken from
            button.SlideTo(_pickUpPosition, SlideDuration);
            Timer.Penalize(WrongButtonPenalty);
            ShowHint($"{WrongButtonHint}  -{WrongButtonPenalty:0} s");
            OnWrongButton.Invoke();
            return;
        }

        button.DropInto(Jar);
        GameAudio.PlaySound(DropSound);
        _wantedInJar++;
        UpdateProgress();

        if (_wantedInJar < _wantedTotal) return;

        Timer.Stop();
        Dragger.enabled = false;
        StartCoroutine(Finish());
    }

    // The lid goes back on the jar and stays a moment before the puzzle counts as solved
    private IEnumerator Finish()
    {
        ShowHint(SolvedHint, stay: true);
        yield return new WaitForSeconds(SolvedDelay);
        Spill.CloseLid();
        yield return new WaitForSeconds(SolvedDelay);
        OnSolved.Invoke();
    }

    private void HandleSlip(SortingButton button, Vector2 velocity)
    {
        // The button flies on in the direction it was carried, but always lands on the table
        var landing = (Vector2)button.transform.position + velocity * SlipMomentum;
        button.SlideTo(Table.ClosestPoint(landing), SlideDuration);
        ShowHint(SlipHint);
    }

    private void HandleTimeUp()
    {
        Dragger.enabled = false;
        ShowHint(TimeUpHint);
        OnFailed.Invoke();
        Invoke(nameof(Restart), RestartDelay);
    }

    private void ShowHint(string text, bool stay = false)
    {
        HintLabel.text = text;
        HintLabel.canvasRenderer.SetAlpha(1.0f);
        // Fading to the alpha it already has stops any earlier fade, so the hint stays
        HintLabel.CrossFadeAlpha(stay ? 1.0f : 0.0f, HintDuration, false);
    }

    private void UpdateProgress()
    {
        ProgressLabel.text = $"{_wantedInJar} / {_wantedTotal}";
    }
}
