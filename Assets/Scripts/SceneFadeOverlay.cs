using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Short black fade for GameScene <-> AlbumScene transitions.
/// Fades the current scene to black, loads the next scene, then fades the new
/// scene in from black. The overlay is local and destroyed after the fade.
/// </summary>
public class SceneFadeOverlay : MonoBehaviour
{
    private const float FadeOpacity = 1f;

    private Image overlayImage;

    public static void PlayFadeIn(float duration = 0.55f)
    {
        SceneFadeOverlay overlay = Create();
        if (overlay == null)
        {
            return;
        }

        overlay.overlayImage.color = new Color(0f, 0f, 0f, FadeOpacity);
        overlay.StartCoroutine(overlay.FadeRoutine(FadeOpacity, 0f, duration, true, null));
    }

    public static void FadeOutAndLoad(string sceneName, float duration = 0.35f, Action beforeLoad = null)
    {
        if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            return;
        }

        SceneFadeOverlay overlay = Create();
        if (overlay == null)
        {
            beforeLoad?.Invoke();
            SceneFade.LoadScene(sceneName, 0f, 0f);
            return;
        }

        overlay.overlayImage.color = new Color(0f, 0f, 0f, 0f);
        float fadeOut = Mathf.Max(duration, SceneMusic.FadeOutForExit(duration, sceneName));
        overlay.StartCoroutine(overlay.FadeRoutine(0f, FadeOpacity, fadeOut, false, sceneName, beforeLoad));
    }

    private static SceneFadeOverlay Create()
    {
        GameObject root = new GameObject(
            "LocalSceneFade",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(GraphicRaycaster));
        root.layer = 5;

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        rootRect.localScale = Vector3.one;

        GameObject black = new GameObject(
            "FadeBlack",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        black.layer = 5;
        black.transform.SetParent(root.transform, false);

        RectTransform blackRect = black.GetComponent<RectTransform>();
        blackRect.anchorMin = Vector2.zero;
        blackRect.anchorMax = Vector2.one;
        blackRect.offsetMin = Vector2.zero;
        blackRect.offsetMax = Vector2.zero;

        Image image = black.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = true;

        SceneFadeOverlay overlay = root.AddComponent<SceneFadeOverlay>();
        overlay.overlayImage = image;
        return overlay;
    }

    private IEnumerator FadeRoutine(
        float from,
        float to,
        float duration,
        bool destroyAtEnd,
        string nextScene,
        Action beforeLoad = null)
    {
        Color startColor = overlayImage.color;
        startColor.a = from;
        overlayImage.color = startColor;

        // Hold a full black frame so a newly loaded scene cannot pop in before
        // its fade-in starts.
        yield return null;

        float timer = 0f;
        while (timer < duration)
        {
            // Cap the first post-load delta so the fade-in is not skipped.
            timer += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float progress = Mathf.Clamp01(timer / Mathf.Max(0.0001f, duration));
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float alpha = Mathf.Lerp(from, to, eased);

            Color color = overlayImage.color;
            color.a = alpha;
            overlayImage.color = color;

            yield return null;
        }

        Color finalColor = overlayImage.color;
        finalColor.a = to;
        overlayImage.color = finalColor;

        if (!string.IsNullOrEmpty(nextScene))
        {
            yield return null;
            beforeLoad?.Invoke();
            SceneManager.LoadScene(nextScene);
            yield break;
        }

        if (destroyAtEnd)
        {
            Destroy(gameObject);
        }
    }
}
