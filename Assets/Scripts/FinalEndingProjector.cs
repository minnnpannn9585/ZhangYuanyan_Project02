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
        public VideoClip clip;
        public Rect crop = new Rect(0f, 0f, 1f, 1f);
        public bool fadeAudioAtEnd;
        [TextArea(2, 3)] public string[] captions = Array.Empty<string>();
    }

    [Header("Mother's last words")]
    [SerializeField] private Font dialogueFont;
    [SerializeField, TextArea] private string firstLine =
        "It was all our fault. I couldn't bring myself to come see you. You were happy.";
    [SerializeField, TextArea] private string secondLine =
        "Parents who love you. A steady job. A bright future... As long as you're happy, I'm willing to let it all go.";

    [Header("Screening room")]
    [SerializeField] private Texture2D roomArt;
    [SerializeField] private Shader projectorLight;
    [SerializeField] private Rect wall = new Rect(0.17f, 0.425f, 0.66f, 0.535f);
    [SerializeField, Min(0f)] private float startupSeconds = 2.4f;
    [SerializeField] private AudioClip startupSound;

    [Header("Film")]
    [SerializeField] private Shader filmEffect;
    [SerializeField] private Screening[] films = Array.Empty<Screening>();

    [Header("Closing cards")]
    [SerializeField] private Font endFont;
    [SerializeField, Min(1)] private int endFontSize = 200;
    [SerializeField, TextArea] private string finalWish =
        "Girl, may you have courage to face all things, and a calm, resilient heart that dares to march forward.";

    private Text intertitle;
    private Text closingCard;
    private CanvasGroup room;
    private Material lightMaterial;
    private Material filmMaterial;
    private RawImage screening;
    private RectTransform projection;
    private Text projectedCaption;
    private VideoPlayer player;
    private RenderTexture filmFrame;
    private bool projectionOn;
    private bool filmEnded;
    private bool filmFailed;
    private Rect projectedBounds;
    private float reelTravel;
    private float reelSpeed;
    private bool reelsRunning;

    private IEnumerator Start()
    {
        BuildScreen();
        ConfigurePlayer();
        if (films.Length > 0 && films[0]?.clip != null)
            PrepareFilm(films[0].clip);
        yield return new WaitForSecondsRealtime(0.55f);
        yield return ShowCard(intertitle, firstLine, 4.6f);
        yield return new WaitForSecondsRealtime(0.35f);
        yield return ShowCard(intertitle, secondLine, 5.4f);
        intertitle.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.40f);
        yield return Fade(1.5f, value => room.alpha = value);

        if (startupSound != null)
        {
            AudioSource audio = gameObject.AddComponent<AudioSource>();
            audio.PlayOneShot(startupSound);
        }
        yield return new WaitForSecondsRealtime(startupSeconds);
        yield return Fade(1.12f, UpdateLight);
        projectionOn = true;
        bool shownFirstFilm = false;
        foreach (Screening film in films)
        {
            if (film?.clip == null)
                continue;
            yield return PlayFilm(film, !shownFirstFilm);
            shownFirstFilm |= !filmFailed;
        }

        yield return new WaitForSecondsRealtime(0.35f);
        projectionOn = false;
        yield return Fade(0.48f, value => UpdateLight(Mathf.Pow(1f - value, 2.5f)));
        yield return new WaitForSecondsRealtime(0.40f);
        yield return Fade(1.5f, value => room.alpha = 1f - value);
        yield return new WaitForSecondsRealtime(0.75f);
        yield return ShowCard(closingCard, finalWish, 6.0f);
        yield return new WaitForSecondsRealtime(0.80f);
        closingCard.text = "The End";
        if (endFont != null)
            closingCard.font = endFont;
        closingCard.fontSize = endFontSize;
        yield return Fade(1.25f, value => SetTextOpacity(closingCard, value));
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
        if (player.clip != film.clip || filmFrame == null)
            PrepareFilm(film.clip);

        float timeout = Time.realtimeSinceStartup + 12f;
        while (!player.isPrepared && !filmFailed && Time.realtimeSinceStartup < timeout)
            yield return null;
        if (!player.isPrepared || filmFailed)
        {
            SkipFilm(film.clip);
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
        while (player.frame < 0 && !filmFailed && Time.realtimeSinceStartup < timeout)
            yield return null;
        if (player.frame < 0 || filmFailed)
        {
            SkipFilm(film.clip);
            yield break;
        }

        player.Pause();
        screening.texture = filmFrame;
        string[] captions = film.captions;
        float[] captionEnds = GetCaptionEnds(captions, film.clip.length);
        int captionIndex = 0;
        projectedCaption.text = captionEnds.Length > 0 ? captions[0] : string.Empty;
        SetTextOpacity(projectedCaption, 0f);
        SetFilmAppearance(0f, revealFromTop ? 0f : 1f);
        yield return Fade(revealFromTop ? 0.95f : 0.72f, value =>
            SetFilmAppearance(revealFromTop ? Mathf.SmoothStep(0f, 1f, value * 2.8f) : value,
                revealFromTop ? value : 1f));

        reelsRunning = true;
        player.Play();
        yield return Fade(0.28f, value =>
        {
            SetVideoVolume(value);
            SetTextOpacity(projectedCaption, value);
        });

        timeout = Time.realtimeSinceStartup + (float)film.clip.length + 20f;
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
                float remaining = (float)(film.clip.length - time);
                SetVideoVolume(Mathf.SmoothStep(0f, 1f, remaining / AudioFadeSeconds));
            }
            yield return null;
        }
        if (!filmEnded && !filmFailed)
            Debug.LogWarning($"Ending film '{film.clip.name}' did not finish within its playback window.", this);

        reelsRunning = false;
        yield return Fade(0.58f, value =>
        {
            SetFilmAppearance(1f - value, 1f);
            SetTextOpacity(projectedCaption, 1f - value);
        });
        screening.texture = null;
        player.Stop();
        ReleaseFilmFrame();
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
        ReleaseFilmFrame();
    }

    private static IEnumerator ShowCard(Text card, string line, float holdSeconds)
    {
        card.text = line;
        yield return Fade(1.05f, value => SetTextOpacity(card, value));
        yield return new WaitForSecondsRealtime(holdSeconds);
        yield return Fade(1.05f, value => SetTextOpacity(card, 1f - value));
    }

    private void BuildScreen()
    {
        var canvasObject = new GameObject("Final Ending Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)canvasObject.transform;
        RawImage black = AddLayer<RawImage>("Black", root, Vector2.zero, Vector2.one);
        black.color = Color.black;
        RectTransform stage = AddRect("16:9 composition", root, Vector2.zero, Vector2.one);
        var stageFitter = stage.gameObject.AddComponent<AspectRatioFitter>();
        stageFitter.aspectRatio = StageAspect;
        stageFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        RectTransform roomRect = AddRect("Screening Room", stage, Vector2.zero, Vector2.one);
        room = roomRect.gameObject.AddComponent<CanvasGroup>();
        room.alpha = 0f;
        RawImage background = AddLayer<RawImage>("Room Artwork", roomRect, Vector2.zero, Vector2.one);
        background.texture = roomArt;
        background.color = roomArt != null ? new Color(0.54f, 0.54f, 0.54f) : Color.black;

        if (projectorLight != null)
        {
            lightMaterial = new Material(projectorLight);
            background.material = lightMaterial;
            UpdateLight(0f);
        }

        projection = AddRect("Projected Content", roomRect, wall.min, wall.max);
        projection.gameObject.AddComponent<RectMask2D>();
        screening = AddLayer<RawImage>("Film", projection, Vector2.zero, Vector2.one);
        if (filmEffect != null)
        {
            filmMaterial = new Material(filmEffect);
            screening.material = filmMaterial;
        }
        SetFilmAppearance(0f, 0f);

        projectedCaption = AddText("Film Captions", projection, Vector2.zero, Vector2.one);
        projectedCaption.color = new Color32(48, 31, 22, 0);
        projectedCaption.resizeTextForBestFit = true;
        projectedCaption.resizeTextMinSize = 23;
        projectedCaption.resizeTextMaxSize = 29;
        SetProjectionBounds(films.Length > 0 && films[0]?.clip != null
            ? FitProjectedBounds(films[0], films[0].crop)
            : wall);

        intertitle = AddText("Mother's Final Words", stage, new Vector2(0.065f, 0.37f), new Vector2(0.935f, 0.63f));
        SetTextOpacity(intertitle, 0f);
        Outline glow = intertitle.gameObject.AddComponent<Outline>();
        glow.effectColor = new Color(0.95f, 0.87f, 0.78f, 0.12f);
        glow.effectDistance = new Vector2(1.2f, -1.2f);

        closingCard = AddText("Closing Cards", stage, new Vector2(0.09f, 0.21f), new Vector2(0.91f, 0.79f));
        closingCard.fontSize = 72;
        SetTextOpacity(closingCard, 0f);
        Outline soft = closingCard.gameObject.AddComponent<Outline>();
        soft.effectColor = new Color(1f, 1f, 1f, 0.065f);
        soft.effectDistance = new Vector2(1.4f, -1.4f);
    }

    private Rect FitProjectedBounds(Screening film, Rect crop)
    {
        float widthFraction = crop.width > 0f ? crop.width : 1f;
        float heightFraction = crop.height > 0f ? crop.height : 1f;
        float imageAspect = film.clip.width * widthFraction /
            Mathf.Max(1f, film.clip.height * heightFraction);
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
        projectedCaption.rectTransform.anchorMin = new Vector2(0.04f, 0f);
        projectedCaption.rectTransform.anchorMax = new Vector2(0.96f, strip);
        projectedCaption.rectTransform.offsetMin = new Vector2(0f, 3f);
        projectedCaption.rectTransform.offsetMax = new Vector2(0f, -3f);
        if (lightMaterial != null)
            lightMaterial.SetVector("_Wall", new Vector4(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax));
    }

    private void ConfigurePlayer()
    {
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.waitForFirstFrame = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.loopPointReached += OnFilmEnded;
        player.errorReceived += OnFilmError;
    }

    private void PrepareFilm(VideoClip clip)
    {
        player.Stop();
        ReleaseFilmFrame();
        filmEnded = false;
        filmFailed = false;
        filmFrame = new RenderTexture(Mathf.Max(16, (int)clip.width), Mathf.Max(16, (int)clip.height), 0)
        {
            name = "Ending Film Frame",
            wrapMode = TextureWrapMode.Clamp
        };
        filmFrame.Create();
        player.targetTexture = filmFrame;
        player.clip = clip;
        player.Prepare();
    }

    private void ReleaseFilmFrame()
    {
        if (filmFrame == null)
            return;
        if (player != null)
            player.targetTexture = null;
        filmFrame.Release();
        Destroy(filmFrame);
        filmFrame = null;
    }

    private void OnFilmEnded(VideoPlayer sender) => filmEnded = true;

    private void OnFilmError(VideoPlayer sender, string message)
    {
        filmFailed = true;
        Debug.LogWarning($"Could not play ending film '{sender.clip?.name}': {message}", this);
    }

    private void SetVideoVolume(float value)
    {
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

    private void UpdateLight(float power)
    {
        if (lightMaterial == null)
            return;
        float now = Time.unscaledTime;
        float flutter = Mathf.Sin(now * 35f) * 0.017f + Mathf.Sin(now * 56f) * 0.009f;
        lightMaterial.SetFloat("_Power", power * (1f + flutter));
    }

    private Text AddText(string label, RectTransform parent, Vector2 min, Vector2 max)
    {
        Text text = AddLayer<Text>(label, parent, min, max);
        text.font = dialogueFont != null ? dialogueFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 32;
        text.alignment = TextAnchor.MiddleCenter;
        return text;
    }

    private static T AddLayer<T>(string label, RectTransform parent, Vector2 min, Vector2 max) where T : Graphic
    {
        T graphic = AddRect(label, parent, min, max).gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static RectTransform AddRect(string label, RectTransform parent, Vector2 min, Vector2 max)
    {
        var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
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

    private void OnDestroy()
    {
        if (player != null)
        {
            player.loopPointReached -= OnFilmEnded;
            player.errorReceived -= OnFilmError;
            player.Stop();
        }
        ReleaseFilmFrame();
        if (filmMaterial != null)
            Destroy(filmMaterial);
        if (lightMaterial != null)
            Destroy(lightMaterial);
    }
}
