using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// The save and load screen, shared by the main menu and the pause menu. The slots are shown a page
/// at a time, each with a picture of the game and where and when it was saved. Saving over a used
/// slot asks first, loading leaves empty slots disabled. A used slot can be deleted with its small X.
/// </summary>
public class SaveSlotsMenu : MonoBehaviour
{
    public GameObject SlotList;
    public List<Button> Slots;
    // The small X on each slot, in the same order
    public List<Button> DeleteButtons;
    public Button PreviousButton;
    public Button NextButton;
    public TMP_Text PageLabel;
    public Button BackButton;
    public GameObject Confirm;
    public TMP_Text Question;
    public Button YesButton;
    public Button NoButton;
    public string EmptyText = "Empty";
    public string OverwriteQuestion = "Overwrite this save?";
    public string DeleteQuestion = "Delete this save?";
    public AudioClip Music;

    public UnityEvent OnClose;
    // Called right before a save is loaded, so an open pause menu can close itself
    public UnityEvent OnLoad;

    private bool _saving;
    private int _page;
    private int _pendingSlot;
    private bool _deleting;

    void Awake()
    {
        for (var i = 0; i < Slots.Count; i++)
        {
            var index = i;
            Slots[i].onClick.AddListener(() => Choose(_page * Slots.Count + index));
            DeleteButtons[i].onClick.AddListener(() => Ask(_page * Slots.Count + index, deleting: true));
        }

        PreviousButton.onClick.AddListener(() => ShowPage(_page - 1));
        NextButton.onClick.AddListener(() => ShowPage(_page + 1));
        BackButton.onClick.AddListener(Close);
        YesButton.onClick.AddListener(Agree);
        NoButton.onClick.AddListener(ShowSlots);
    }

    public void Open(bool saving)
    {
        _saving = saving;
        gameObject.SetActive(true);
        GameAudio.PlayMusic(Music);
        ShowPage(0);
    }

    // Steps back from a question first, then closes the screen
    public void Close()
    {
        if (Confirm.activeSelf)
        {
            ShowSlots();
            return;
        }

        gameObject.SetActive(false);
        GameAudio.PlaySceneMusic();
        OnClose.Invoke();
    }

    private void Choose(int slot)
    {
        if (!_saving)
        {
            OnLoad.Invoke();
            SaveSystem.Load(slot);
            return;
        }

        if (!SaveSystem.HasSave(slot))
        {
            Save(slot);
            return;
        }

        Ask(slot, deleting: false);
    }

    private void Ask(int slot, bool deleting)
    {
        _pendingSlot = slot;
        _deleting = deleting;
        Question.text = deleting ? DeleteQuestion : OverwriteQuestion;
        SlotList.SetActive(false);
        Confirm.SetActive(true);
    }

    private void Agree()
    {
        if (_deleting) SaveSystem.Delete(_pendingSlot);
        else SaveSystem.Save(_pendingSlot);
        ShowSlots();
    }

    private void Save(int slot)
    {
        SaveSystem.Save(slot);
        ShowSlots();
    }

    private void ShowPage(int page)
    {
        _page = page;
        ShowSlots();
    }

    private void ShowSlots()
    {
        Confirm.SetActive(false);
        SlotList.SetActive(true);

        var pageCount = (SaveSystem.SlotCount + Slots.Count - 1) / Slots.Count;
        PageLabel.text = (_page + 1).ToString();
        PreviousButton.interactable = _page > 0;
        NextButton.interactable = _page < pageCount - 1;

        for (var i = 0; i < Slots.Count; i++)
        {
            // The last page is not full
            var slot = _page * Slots.Count + i;
            Slots[i].gameObject.SetActive(slot < SaveSystem.SlotCount);
            if (slot >= SaveSystem.SlotCount) continue;

            var description = SaveSystem.Describe(slot);
            Slots[i].GetComponentInChildren<TMP_Text>().text = description ?? EmptyText;
            Slots[i].interactable = _saving || description != null;
            DeleteButtons[i].gameObject.SetActive(SaveSystem.HasSave(slot));
            ShowPicture(Slots[i].GetComponentInChildren<RawImage>(), description == null ? null : SaveSystem.LoadPicture(slot));
        }
    }

    private static void ShowPicture(RawImage image, Texture2D picture)
    {
        if (image.texture != null) Destroy(image.texture);
        image.texture = picture;
        image.enabled = picture != null;
    }
}
