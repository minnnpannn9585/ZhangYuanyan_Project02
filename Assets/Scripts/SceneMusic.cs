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
        source.Play();
    }

    private void Update()
    {
        if (fadingOut || fade >= 1f || !source.isPlaying)
            return;

        fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / fadeInSeconds);
        SceneAudioLevels.SetEnvelope(source, Mathf.SmoothStep(0f, 1f, fade));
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
        float initialEnvelope = Mathf.SmoothStep(0f, 1f, fade);
        float startedAt = Time.unscaledTime;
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
}
