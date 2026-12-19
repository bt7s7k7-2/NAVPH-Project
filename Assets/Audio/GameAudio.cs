using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Music and sound effects for the whole game. Every scene has its own music, which changes during
/// the fade to black between scenes. Outside, the music follows the story: a character's music starts
/// when the player talks to them.
/// </summary>
public partial class GameAudio : MonoBehaviour
{
    [Serializable]
    public class SceneMusic
    {
        public string Scene;
        public AudioClip Clip;
    }

    [Serializable]
    public class CharacterMusic
    {
        public string Dialogue;
        // Set once the player has talked to them, so the music is still right after a puzzle or a load
        public string Flag;
        public AudioClip Clip;
    }

    public AudioSource MusicSource;
    public AudioSource SoundSource;
    public List<SceneMusic> Scenes;
    public string OutsideScene = "Outside";
    // In story order, the scene's own music plays before the first of them
    public List<CharacterMusic> OutsideCharacters;
    public AudioClip ClickSound;
    // Music stays a bit under the sound effects
    [Range(0.0f, 1.0f)] public float MusicVolume = 0.8f;
    public float FadeTime = 0.5f;

    [AutoStaticsCleanup] private static GameAudio _instance;

    private int _character;
    private float _fade;
    private float _cutsceneVolume = 1.0f;
    private bool _wasTransitioning;
    private Coroutine _change;
    private Coroutine _cutscene;
    private InputAction _click;
    private InputAction _point;
    private InputAction _submit;
    private readonly List<RaycastResult> _hits = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        _instance = Instantiate(Resources.Load<GameAudio>("GameAudio"));
        DontDestroyOnLoad(_instance.gameObject);
    }

    public static void PlaySound(AudioClip clip)
    {
        if (clip != null) _instance.SoundSource.PlayOneShot(clip);
    }

    public static void PlayMusic(AudioClip clip) => _instance.Run(_instance.Change(clip));

    public static void PlaySceneMusic() => PlayMusic(_instance.SceneClip());

    /// <summary>
    /// For cutscenes, makes the music quieter or silent for a while. A new scene brings it back.
    /// </summary>
    public static void FadeMusic(float volume, float seconds)
    {
        var audio = _instance;
        if (audio._cutscene != null) audio.StopCoroutine(audio._cutscene);
        audio._cutscene = audio.StartCoroutine(Fade(audio._cutsceneVolume, volume, seconds, value => audio._cutsceneVolume = value));
    }

    void Awake()
    {
        _click = InputSystem.actions.FindAction("UI/Click", throwIfNotFound: true);
        _point = InputSystem.actions.FindAction("UI/Point", throwIfNotFound: true);
        _submit = InputSystem.actions.FindAction("UI/Submit", throwIfNotFound: true);

        SceneManager.sceneLoaded += OnSceneLoaded;
        DialogueGui.OnDialogueStarted += OnDialogueStarted;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        DialogueGui.OnDialogueStarted -= OnDialogueStarted;
    }

    void Update()
    {
        // The music fades out together with the picture when a scene change starts
        if (SceneTransition.IsTransitioning && !_wasTransitioning) Run(FadeTo(0.0f));
        _wasTransitioning = SceneTransition.IsTransitioning;

        MusicSource.volume = MusicVolume * _fade * _cutsceneVolume;
        if (ButtonPressed()) PlaySound(ClickSound);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var flags = DialogueState.GetInstance().GetAllFlags().Where(flag => flag.Value).Select(flag => flag.Name).ToList();
        _character = OutsideCharacters.FindLastIndex(character => flags.Contains(character.Flag));

        if (_cutscene != null) StopCoroutine(_cutscene);
        _cutsceneVolume = 1.0f;
        PlaySceneMusic();
    }

    private void OnDialogueStarted(string label)
    {
        var character = OutsideCharacters.FindIndex(character => character.Dialogue == label);
        if (character <= _character) return;

        _character = character;
        PlaySceneMusic();
    }

    private AudioClip SceneClip()
    {
        var scene = SceneManager.GetActiveScene().name;
        if (scene == OutsideScene && _character >= 0) return OutsideCharacters[_character].Clip;
        return Scenes.Find(music => music.Scene == scene)?.Clip;
    }

    private void Run(IEnumerator change)
    {
        if (_change != null) StopCoroutine(_change);
        _change = StartCoroutine(change);
    }

    // The old music fades out first, the same music just comes back up
    private IEnumerator Change(AudioClip clip)
    {
        if (MusicSource.clip != clip)
        {
            yield return FadeTo(0.0f);
            MusicSource.clip = clip;
            MusicSource.Play();
        }

        yield return FadeTo(1.0f);
    }

    private IEnumerator FadeTo(float target)
    {
        while (_fade != target)
        {
            _fade = Mathf.MoveTowards(_fade, target, Time.unscaledDeltaTime / FadeTime);
            yield return null;
        }
    }

    private static IEnumerator Fade(float from, float to, float seconds, Action<float> set)
    {
        for (var time = 0.0f; time < seconds; time += Time.unscaledDeltaTime)
        {
            set(Mathf.Lerp(from, to, time / seconds));
            yield return null;
        }

        set(to);
    }

    // Buttons have no sounds of their own, any press on one plays the click
    private bool ButtonPressed()
    {
        var events = EventSystem.current;
        if (events == null) return false;

        if (_submit.WasPressedThisFrame()) return IsButton(events.currentSelectedGameObject);
        if (!_click.WasPressedThisFrame()) return false;

        events.RaycastAll(new PointerEventData(events) { position = _point.ReadValue<Vector2>() }, _hits);
        return _hits.Count > 0 && IsButton(_hits[0].gameObject);
    }

    private static bool IsButton(GameObject target)
    {
        var selectable = target == null ? null : target.GetComponentInParent<Selectable>();
        return selectable is Button or Toggle && selectable.IsInteractable();
    }
}
