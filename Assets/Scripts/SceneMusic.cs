using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
public sealed class SceneMusic : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float fadeInSeconds = 0.85f;
    [SerializeField, Min(0f)] private float startAtSeconds;

    private static AudioClip previousClip;
    private static float previousTime;
    private static float previousSceneClosedAt = float.NegativeInfinity;

    private AudioSource source;
    private float fade;
    private float fadeInStartedAt;
    private float resultGain = 1f;
    private float targetResultGain = 1f;
    private bool fadingOut;
    private float fadeOutEndsAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetHandoff()
    {
        previousClip = null;
        previousTime = 0f;
        previousSceneClosedAt = float.NegativeInfinity;
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
    }

    private void Start()
    {
        if (source.clip == null)
            return;

        bool resume = source.clip == previousClip &&
            Time.realtimeSinceStartup - previousSceneClosedAt < 2f;
        SceneAudioLevels.SetEnvelope(source, 0f);
        if (resume)
            source.time = Mathf.Repeat(previousTime, source.clip.length);
        else if (startAtSeconds > 0f && startAtSeconds < source.clip.length)
            source.time = startAtSeconds;
        source.Play();
        fadeInStartedAt = Time.unscaledTime;
    }

    private void Update()
    {
        if (fadingOut || !source.isPlaying || (fade >= 1f && resultGain == targetResultGain))
            return;

        fade = Mathf.Clamp01((Time.unscaledTime - fadeInStartedAt) / fadeInSeconds);
        resultGain = Mathf.MoveTowards(resultGain, targetResultGain, Time.unscaledDeltaTime / 0.16f);
        SceneAudioLevels.SetEnvelope(source, Mathf.SmoothStep(0f, 1f, fade) * resultGain);
    }

    internal static void DuckForResult()
    {
        SceneMusic music = FindFirstObjectByType<SceneMusic>();
        if (music != null)
            music.targetResultGain = 0.15f;
    }

    internal static float FadeOutForExit(float suggestedDuration, string nextScene = null)
    {
        SceneMusic music = FindFirstObjectByType<SceneMusic>();
        if (music == null || music.source == null || !music.source.isPlaying)
            return 0f;

        string currentScene = music.gameObject.scene.name;
        bool deskAlbumTransition = (currentScene == LevelProgress.Level1SceneName && nextScene == "AlbumScene") ||
            (currentScene == "AlbumScene" && nextScene == LevelProgress.Level1SceneName);
        if (deskAlbumTransition && !music.fadingOut)
        {
            music.transform.SetParent(null, true);
            DontDestroyOnLoad(music.gameObject);
            SceneManager.sceneLoaded += music.AttachToLoadedScene;
            return 0f;
        }

        if (music.fadingOut)
            return Mathf.Max(0f, music.fadeOutEndsAt - Time.unscaledTime);

        float duration = Mathf.Max(0.72f, suggestedDuration);
        if (nextScene != "FinalEndingSence")
            SceneMusicBridge.Play();
        music.StartCoroutine(music.FadeOut(duration));
        return duration;
    }

    private void AttachToLoadedScene(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= AttachToLoadedScene;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            SceneMusic replacement = root.GetComponentInChildren<SceneMusic>();
            if (replacement == null || replacement.source.clip != source.clip)
                continue;

            // The incoming scene owns the volume slider while the live source keeps playing.
            SceneAudioLevels.ReplaceSource(replacement.source, source, Mathf.SmoothStep(0f, 1f, fade) * resultGain);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            transform.SetParent(replacement.transform.parent, false);
            replacement.gameObject.SetActive(false);
            Destroy(replacement.gameObject);
            return;
        }

        source.Stop();
        Destroy(gameObject);
    }

    private IEnumerator FadeOut(float duration)
    {
        fadingOut = true;
        float initialEnvelope = Mathf.SmoothStep(0f, 1f, fade) * resultGain;
        float startedAt = Time.unscaledTime;
        fadeOutEndsAt = startedAt + duration;
        while (Time.unscaledTime - startedAt < duration)
        {
            float progress = (Time.unscaledTime - startedAt) / duration;
            SceneAudioLevels.SetEnvelope(source, Mathf.SmoothStep(initialEnvelope, 0f, progress));
            yield return null;
        }
        SceneAudioLevels.SetEnvelope(source, 0f);
    }

    private void OnDisable()
    {
        if (source == null || !source.isPlaying)
            return;

        previousClip = source.clip;
        previousTime = source.time;
        previousSceneClosedAt = Time.realtimeSinceStartup;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= AttachToLoadedScene;
    }
}
