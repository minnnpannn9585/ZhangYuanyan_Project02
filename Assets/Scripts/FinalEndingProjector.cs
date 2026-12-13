using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class FinalEndingProjector : MonoBehaviour
{
    private const float StageAspect = 16f / 9f;
    private const float CaptionStripHeight = 0.058f;
    private const float AudioFadeSeconds = 3f;

    [Serializable]
    private sealed class Screening
    {
        public VideoPlayer video;
        public VideoClip Clip => video != null ? video.clip : null;
        public Rect crop = new Rect(0f, 0f, 1f, 1f);
        public bool fadeAudioAtEnd;
        [TextArea(2, 3)] public string[] captions = Array.Empty<string>();
    }

    [Header("Mother's last words")]
    [SerializeField] private Text intertitle;
    [SerializeField, TextArea] private string firstLine =
        "It was all our fault. I couldn't bring myself to come see you.";
    [SerializeField] private string happyLine = "You were happy.";
    [SerializeField, TextArea] private string secondLine =
        "Parents who love you. A steady job. A bright future...";
    [SerializeField, TextArea] private string lastLine =
        "As long as you are happy, I'm willing to let it all go.";

    [Header("Screening room")]
    [SerializeField] private CanvasGroup room;
    [SerializeField] private RawImage roomArtwork;
    [SerializeField] private Shader projectorLight;
    [SerializeField] private Rect wall = new Rect(0.17f, 0.425f, 0.66f, 0.535f);
    [SerializeField, Min(0f)] private float startupSeconds = 2.4f;
    [SerializeField] private AudioSource startupSound;
    [SerializeField] private AudioSource shutdownSound;

    [Header("Film")]
    [SerializeField] private RectTransform projection;
    [SerializeField] private RawImage screening;
    [SerializeField] private Text projectedCaption;
    [SerializeField] private Shader filmEffect;
    [SerializeField] private AudioSource filmAudio;
    [SerializeField] private AudioSource screeningMusic;
    [SerializeField] private Screening[] films = Array.Empty<Screening>();

    [Header("Closing cards")]
    [SerializeField] private Text finalWish;
    [SerializeField] private Text endTitle;
    [SerializeField] private AudioSource postScreeningMusic;
    [SerializeField] private AudioSource finalWishMusic;

    private Material lightMaterial;
    private Material filmMaterial;
    private VideoPlayer player;
    private bool projectionOn;
    private bool filmEnded;
    private bool filmFailed;
    private Rect projectedBounds;
    private float reelTravel;
    private float reelSpeed;
    private bool reelsRunning;

    private IEnumerator Start()
    {
        Screening firstFilm = Array.Find(films, film => film?.Clip != null);
        InitializeScreen(firstFilm);
        yield return new WaitForSecondsRealtime(0.55f);
        yield return ShowCard(intertitle, firstLine, 3.8f);
        yield return new WaitForSecondsRealtime(0.35f);
        yield return ShowCard(intertitle, happyLine, 2.1f);
        yield return new WaitForSecondsRealtime(0.35f);
        yield return ShowCard(intertitle, secondLine, 3.4f);
        yield return new WaitForSecondsRealtime(0.35f);
        yield return ShowCard(intertitle, lastLine, 3.8f);
        intertitle.gameObject.SetActive(false);
        if (firstFilm != null)
            PrepareFilm(firstFilm);
        yield return new WaitForSecondsRealtime(0.40f);
        yield return Fade(1.5f, value => room.alpha = value);
        if (startupSound != null)
            startupSound.Play();
        yield return new WaitForSecondsRealtime(startupSeconds);
        yield return Fade(1.65f, UpdateLight);
        projectionOn = true;
        BeginMusic(screeningMusic);
        StartCoroutine(Fade(0.8f, value => SceneAudioLevels.SetEnvelope(screeningMusic, value)));
        bool shownFirstFilm = false;
        foreach (Screening film in films)
        {
            if (film?.Clip == null)
                continue;
            if (shownFirstFilm)
                SceneMusicBridge.Play();
            yield return PlayFilm(film, !shownFirstFilm);
            shownFirstFilm |= !filmFailed;
        }

        BeginMusic(postScreeningMusic);
        SceneMusicBridge.Play();
        if (shutdownSound != null)
            shutdownSound.Play();
        projectionOn = false;
        yield return Fade(1.45f, value =>
        {
            UpdateLight(1f - value);
            SceneAudioLevels.SetEnvelope(screeningMusic, 1f - value);
            SceneAudioLevels.SetEnvelope(postScreeningMusic, value);
        });
        screeningMusic?.Stop();
        yield return new WaitForSecondsRealtime(0.40f);
        yield return Fade(1.5f, value => room.alpha = 1f - value);
        bool hasWishMusic = finalWishMusic != null && finalWishMusic.clip != null;
        if (hasWishMusic && postScreeningMusic != null && postScreeningMusic.isPlaying)
            SceneMusicBridge.Play();
        yield return Fade(0.75f, value =>
        {
            if (hasWishMusic)
                SceneAudioLevels.SetEnvelope(postScreeningMusic, 1f - value);
        });
        if (hasWishMusic)
            postScreeningMusic?.Stop();

        finalWish.gameObject.SetActive(true);
        BeginMusic(finalWishMusic);
        if (hasWishMusic)
            StartCoroutine(Fade(0.55f, value => SceneAudioLevels.SetEnvelope(finalWishMusic, value)));
        yield return ShowCard(finalWish, finalWish.text, 6.0f);
        finalWish.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.80f);
        endTitle.gameObject.SetActive(true);
        yield return Fade(1.25f, value => SetTextOpacity(endTitle, value));
    }

    private static void BeginMusic(AudioSource source)
    {
        if (source == null || source.clip == null)
            return;

        SceneAudioLevels.SetEnvelope(source, 0f);
        source.Play();
    }

    private void Update()
    {
        if (projectionOn)
            UpdateLight(1f);
        reelSpeed = Mathf.MoveTowards(reelSpeed, reelsRunning ? 1f : 0f,
            Time.unscaledDeltaTime * (reelsRunning ? 2.8f : 2.1f));
        reelTravel += reelSpeed * Time.unscaledDeltaTime;
        if (lightMaterial != null)
        {
            lightMaterial.SetVector("_ReelAngles", new Vector4(
                Mathf.Repeat(reelTravel * 0.48f, 1f) * Mathf.PI * 2f,
                -Mathf.Repeat(reelTravel * 0.37f, 1f) * Mathf.PI * 2f, 0f, 0f));
        }
        if (filmMaterial != null && screening.texture != null)
            filmMaterial.SetFloat("_FilmTime", Time.unscaledTime);
    }

    private IEnumerator PlayFilm(Screening film, bool revealFromTop)
    {
        if (player != film.video)
            PrepareFilm(film);

        float timeout = Time.realtimeSinceStartup + 12f;
        while (!player.isPrepared && !filmFailed && Time.realtimeSinceStartup < timeout)
            yield return null;
        if (!player.isPrepared || filmFailed)
        {
            SkipFilm(film.Clip);
            yield break;
        }

        Rect sourceCrop = film.crop.width > 0f && film.crop.height > 0f ? film.crop : new Rect(0f, 0f, 1f, 1f);
        Rect from = projectedBounds;
        Rect to = FitProjectedBounds(film, sourceCrop);
        if (from != to)
            yield return Fade(0.42f, value => SetProjectionBounds(new Rect(
                Mathf.Lerp(from.x, to.x, value), Mathf.Lerp(from.y, to.y, value),
                Mathf.Lerp(from.width, to.width, value), Mathf.Lerp(from.height, to.height, value))));
        if (filmMaterial != null)
            filmMaterial.SetVector("_SourceCrop", new Vector4(sourceCrop.x, sourceCrop.y, sourceCrop.width, sourceCrop.height));
        else
            screening.uvRect = sourceCrop;

        SetVideoVolume(0f);
        player.Play();
        timeout = Time.realtimeSinceStartup + 7f;
        while ((player.frame < 0 || player.texture == null) && !filmFailed && Time.realtimeSinceStartup < timeout)
            yield return null;
        if (player.frame < 0 || player.texture == null || filmFailed)
        {
            SkipFilm(film.Clip);
            yield break;
        }

        screening.texture = player.texture;
        string[] captions = film.captions;
        float[] captionEnds = GetCaptionEnds(captions, film.Clip.length);
        int captionIndex = 0;
        projectedCaption.text = captionEnds.Length > 0 ? captions[0] : string.Empty;
        SetTextOpacity(projectedCaption, 0f);
        SetFilmAppearance(0f, revealFromTop ? 0f : 1f);
        yield return Fade(revealFromTop ? 0.95f : 0.72f, value =>
            SetFilmAppearance(revealFromTop ? Mathf.SmoothStep(0f, 1f, value * 2.8f) : value,
                revealFromTop ? value : 1f));

        reelsRunning = true;
        yield return Fade(0.28f, value =>
        {
            SetVideoVolume(value);
            SetTextOpacity(projectedCaption, value);
        });

        timeout = Time.realtimeSinceStartup + (float)film.Clip.length + 20f;
        while (!filmEnded && !filmFailed && Time.realtimeSinceStartup < timeout)
        {
            double time = player.time;
            if (captionIndex + 1 < captionEnds.Length && time >= captionEnds[captionIndex])
            {
                while (captionIndex + 1 < captionEnds.Length && time >= captionEnds[captionIndex])
                    captionIndex++;
                projectedCaption.text = captions[captionIndex];
            }
            if (film.fadeAudioAtEnd)
            {
                float remaining = (float)(film.Clip.length - time);
                SetVideoVolume(Mathf.SmoothStep(0f, 1f, remaining / AudioFadeSeconds));
            }
            yield return null;
        }
        if (!filmEnded && !filmFailed)
            Debug.LogWarning($"Ending film '{film.Clip.name}' did not finish within its playback window.", this);

        reelsRunning = false;
        yield return Fade(0.58f, value =>
        {
            SetFilmAppearance(1f - value, 1f);
            SetTextOpacity(projectedCaption, 1f - value);
        });
        screening.texture = null;
        player.Stop();
    }

    private static float[] GetCaptionEnds(string[] captions, double duration)
    {
        if (captions == null || captions.Length == 0)
            return Array.Empty<float>();

        var ends = new float[captions.Length];
        float total = 0f;
        for (int i = 0; i < captions.Length; i++)
        {
            total += 18 + (captions[i]?.Length ?? 0);
            ends[i] = total;
        }
        float scale = (float)duration / total;
        for (int i = 0; i < ends.Length; i++)
            ends[i] *= scale;
        return ends;
    }

    private void SkipFilm(VideoClip clip)
    {
        if (!filmFailed)
            Debug.LogWarning($"Ending film '{clip.name}' did not provide a frame.", this);
        filmFailed = true;
        player.Stop();
    }

    private static IEnumerator ShowCard(Text card, string line, float holdSeconds)
    {
        card.text = line;
        yield return Fade(1.05f, value => SetTextOpacity(card, value));
        yield return new WaitForSecondsRealtime(holdSeconds);
        yield return Fade(1.05f, value => SetTextOpacity(card, 1f - value));
    }

    private void InitializeScreen(Screening firstFilm)
    {
        room.alpha = 0f;
        intertitle.gameObject.SetActive(true);
        screening.gameObject.SetActive(true);
        projectedCaption.gameObject.SetActive(true);
        finalWish.gameObject.SetActive(false);
        endTitle.gameObject.SetActive(false);
        SetTextOpacity(intertitle, 0f);
        SetTextOpacity(finalWish, 0f);
        SetTextOpacity(endTitle, 0f);
        SetTextOpacity(projectedCaption, 0f);

        if (projectorLight != null)
        {
            lightMaterial = new Material(projectorLight);
            roomArtwork.material = lightMaterial;
            UpdateLight(0f);
        }

        if (filmEffect != null)
        {
            filmMaterial = new Material(filmEffect);
            screening.material = filmMaterial;
        }
        SetFilmAppearance(0f, 0f);
        SetProjectionBounds(firstFilm != null ? FitProjectedBounds(firstFilm, firstFilm.crop) : wall);
    }

    private Rect FitProjectedBounds(Screening film, Rect crop)
    {
        float widthFraction = crop.width > 0f ? crop.width : 1f;
        float heightFraction = crop.height > 0f ? crop.height : 1f;
        float imageAspect = film.Clip.width * widthFraction /
            Mathf.Max(1f, film.Clip.height * heightFraction);
        float videoHeight = Mathf.Min(wall.height - CaptionStripHeight, wall.width * StageAspect / imageAspect);
        float width = videoHeight * imageAspect / StageAspect;
        float height = videoHeight + CaptionStripHeight;
        return new Rect(wall.center.x - width * 0.5f, wall.yMax - height, width, height);
    }

    private void SetProjectionBounds(Rect bounds)
    {
        projectedBounds = bounds;
        projection.anchorMin = bounds.min;
        projection.anchorMax = bounds.max;
        float strip = CaptionStripHeight / bounds.height;
        screening.rectTransform.anchorMin = new Vector2(0f, strip);
        RectTransform captionRect = projectedCaption.rectTransform;
        captionRect.anchorMin = new Vector2(captionRect.anchorMin.x, 0f);
        captionRect.anchorMax = new Vector2(captionRect.anchorMax.x, strip);
        if (lightMaterial != null)
            lightMaterial.SetVector("_Wall", new Vector4(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax));
    }

    private void PrepareFilm(Screening film)
    {
        ReleasePlayer();
        player = film.video;
        player.playOnAwake = false;
        player.waitForFirstFrame = true;
        player.renderMode = VideoRenderMode.APIOnly;
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.audioOutputMode = filmAudio != null ? VideoAudioOutputMode.AudioSource : VideoAudioOutputMode.Direct;
        if (filmAudio != null && film.Clip.audioTrackCount > 0)
        {
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, filmAudio);
        }
        player.loopPointReached += OnFilmEnded;
        player.errorReceived += OnFilmError;
        filmEnded = false;
        filmFailed = false;
        player.Prepare();
    }

    private void OnFilmEnded(VideoPlayer sender) => filmEnded = true;

    private void OnFilmError(VideoPlayer sender, string message)
    {
        filmFailed = true;
        Debug.LogWarning($"Could not play ending film '{sender.clip?.name}': {message}", this);
    }

    private void SetVideoVolume(float value)
    {
        if (filmAudio != null)
        {
            SceneAudioLevels.SetEnvelope(filmAudio, value);
            return;
        }
        for (ushort track = 0; track < player.audioTrackCount; track++)
            player.SetDirectAudioVolume(track, value);
    }

    private void SetFilmAppearance(float opacity, float reveal)
    {
        if (filmMaterial == null)
        {
            screening.color = new Color(1f, 1f, 1f, opacity);
            return;
        }
        filmMaterial.SetFloat("_Opacity", opacity);
        filmMaterial.SetFloat("_Reveal", reveal);
    }

    private static void SetTextOpacity(Text text, float opacity)
    {
        Color tone = text.color;
        tone.a = opacity;
        text.color = tone;
    }

    private void UpdateLight(float progress)
    {
        if (lightMaterial == null)
            return;
        float now = Time.unscaledTime;
        float flutter = Mathf.Sin(now * 35f) * 0.017f + Mathf.Sin(now * 56f) * 0.009f;
        float power = Mathf.SmoothStep(0f, 1f, progress / 0.22f);
        lightMaterial.SetFloat("_Power", power * (1f + flutter));
        lightMaterial.SetFloat("_BeamReach", Mathf.Clamp01(progress / 0.65f));
        lightMaterial.SetFloat("_WallReach", Mathf.InverseLerp(0.53f, 1f, progress));
    }

    private static IEnumerator Fade(float seconds, Action<float> apply)
    {
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            apply(Mathf.SmoothStep(0f, 1f, elapsed / seconds));
            yield return null;
        }
        apply(1f);
    }

    private void ReleasePlayer()
    {
        if (player != null)
        {
            player.loopPointReached -= OnFilmEnded;
            player.errorReceived -= OnFilmError;
            player.Stop();
        }
        player = null;
    }

    private void OnDestroy()
    {
        ReleasePlayer();
        if (filmMaterial != null)
            Destroy(filmMaterial);
        if (lightMaterial != null)
            Destroy(lightMaterial);
    }
}
