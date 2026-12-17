using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Every scene starts black and fades in, which hides the cut and gives the music time to change.
/// </summary>
public class ScreenFade : MonoBehaviour
{
    public const float BlackTime = 0.5f;
    public const float FadeTime = 0.6f;

    private Image _black;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        DontDestroyOnLoad(new GameObject("ScreenFade").AddComponent<ScreenFade>());
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Over the game, under the pause menu
        canvas.sortingOrder = 90;

        _black = new GameObject("Black").AddComponent<Image>();
        _black.transform.SetParent(transform, false);
        _black.rectTransform.anchorMin = Vector2.zero;
        _black.rectTransform.anchorMax = Vector2.one;
        _black.rectTransform.sizeDelta = Vector2.zero;
        _black.color = Color.black;
        _black.raycastTarget = false;

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StopAllCoroutines();
        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        _black.canvasRenderer.SetAlpha(1.0f);
        yield return new WaitForSecondsRealtime(BlackTime);

        for (var time = 0.0f; time < FadeTime; time += Time.unscaledDeltaTime)
        {
            _black.canvasRenderer.SetAlpha(1.0f - time / FadeTime);
            yield return null;
        }

        _black.canvasRenderer.SetAlpha(0.0f);
    }
}
