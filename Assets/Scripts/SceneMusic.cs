using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class SceneMusic : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float fadeInSeconds = 0.85f;

    private static AudioClip previousClip;
    private static float previousTime;
    private static float previousSceneClosedAt = float.NegativeInfinity;

    private AudioSource source;
    private float targetVolume;
    private float fade;
    private bool fadingOut;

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
        targetVolume = source.volume;
    }

    private void Start()
    {
        if (source.clip == null)
            return;

        bool resume = source.clip == previousClip &&
            Time.realtimeSinceStartup - previousSceneClosedAt < 2f;
        source.volume = 0f;
        if (resume)
            source.time = Mathf.Repeat(previousTime, source.clip.length);
        source.Play();
    }

    private void Update()
    {
        if (fadingOut || fade >= 1f || !source.isPlaying)
            return;

        fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / fadeInSeconds);
        source.volume = targetVolume * Mathf.SmoothStep(0f, 1f, fade);
    }

    internal static float FadeOutForExit(float suggestedDuration)
    {
        SceneMusic music = FindFirstObjectByType<SceneMusic>();
        if (music == null || music.source == null || !music.source.isPlaying)
            return 0f;

        float duration = Mathf.Max(0.4f, suggestedDuration);
        if (!music.fadingOut)
            music.StartCoroutine(music.FadeOut(duration));
        return duration;
    }

    private IEnumerator FadeOut(float duration)
    {
        fadingOut = true;
        float initialVolume = source.volume;
        float startedAt = Time.unscaledTime;
        while (Time.unscaledTime - startedAt < duration)
        {
            float progress = (Time.unscaledTime - startedAt) / duration;
            source.volume = Mathf.SmoothStep(initialVolume, 0f, progress);
            yield return null;
        }
        source.volume = 0f;
    }

    private void OnDisable()
    {
        if (source == null || !source.isPlaying)
            return;

        previousClip = source.clip;
        previousTime = source.time;
        previousSceneClosedAt = Time.realtimeSinceStartup;
    }
}
