using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Plays a TalkDialogue in a TalkScene.
/// Assign the background, character, speaker name and dialogue text UI here;
/// fill the actual line content in a TalkDialogue asset.
/// Supports both legacy Text and TextMeshPro fields (TMP wins when assigned).
///
/// Typewriter: dialogue text is revealed character by character (like an AE
/// typewriter expression). While a line is still typing, a click / Space shows
/// the whole line instantly; the next click advances to the next line.
///
/// Advance the dialogue with:
///   - left mouse click anywhere (except on the NextButton, which handles itself)
///   - Space / Enter (when advanceWithSpace is on)
///   - the NextButton (when assigned)
/// </summary>
public class TalkSceneController : MonoBehaviour
{
    [Header("Content")]
    [SerializeField] private TalkDialogue dialogue;
    [SerializeField] private bool previewFirstLineInEditor;
    [SerializeField] private string nextSceneName = LevelProgress.LevelSelectSceneName;
    [SerializeField, Min(0f)] private float nextSceneMusicLeadIn;
    [SerializeField] private bool advanceWithSpace = true;
    [SerializeField] private bool advanceWithClick = true;
    [SerializeField, Min(0.1f)] private float autoAdvanceDelay = 1f;
    [Tooltip("Opening sounds played in order. The second line starts after the first line and all sounds finish.")]
    [SerializeField] private AudioSource[] openingLineSounds = System.Array.Empty<AudioSource>();

    [Header("Typewriter")]
    [Tooltip("Reveal the dialogue text character by character instead of all at once.")]
    [SerializeField] private bool typewriter = true;
    [Tooltip("Typing speed. 40 = 40 characters per second.")]
    [SerializeField] private float charactersPerSecond = 40f;

    [Header("Background Transition")]
    [Tooltip("Fade the screen to black and back when the line's background sprite changes.")]
    [SerializeField] private bool fadeOnBackgroundChange = true;
    [Tooltip("Total fade duration in seconds (half fading out, half fading in).")]
    [SerializeField] private float backgroundFadeDuration = 0.6f;
    [Tooltip("Optional fade overlay Image. Leave empty to auto-create a full-screen black overlay.")]
    [SerializeField] private Image fadeOverlayImage;
    [Tooltip("Optional dialogue box to reveal after the opening portrait fade and hide before the closing fade.")]
    [SerializeField] private GameObject stagedDialogueBox;
    [SerializeField, Min(0.05f)] private float stagedSceneFadeDuration = 0.8f;
    [Tooltip("In the ending dialogue, reveal the room through a first-person blink before this dialogue box appears.")]
    [SerializeField] private GameObject firstPersonOpeningDialogueBox;

    [Header("Character Fade")]
    [Tooltip("Fade duration used when a dialogue line has 'Fade Out Character On Advance' checked.")]
    [SerializeField] private float characterFadeDuration = 0.5f;

    [Tooltip("Fade-out / fade-in duration used when navigating to another scene.")]
    [SerializeField] private float sceneTransitionDuration = 0.35f;

    [Header("Scene UI")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image characterImage;
    [SerializeField] private GameObject characterRoot;
    [Tooltip("Optional container for portrait Images with custom positions. A line uses the Image whose Source Image matches its Character sprite.")]
    [SerializeField] private RectTransform characterVariants;
    [SerializeField] private Text speakerText;
    [SerializeField] private Text contentText;
    [SerializeField] private TMP_Text speakerTmpText;
    [SerializeField] private TMP_Text contentTmpText;
    [SerializeField] private Button nextButton;
    [SerializeField] private GameObject nextHint;

    [Header("Font (optional)")]
    [Tooltip("Optional font for the legacy Text fields. Leave empty to auto-use a system CJK font on Windows.")]
    [SerializeField] private Font dialogueFont;

    [Header("Finish")]
    [SerializeField] private UnityEvent onFinished;

    private int index;
    private bool finished;
    private float autoWait;
    private StoryControls storyControls;
    private static Font fallbackCjkFont;

    private Coroutine typeCoroutine;
    private Coroutine openingSoundRoutine;
    private AudioSource playingOpeningSound;
    private DialogueTypingAudio typingAudio;
    private bool typing;
    private string fullLineText;

    private bool lineComplete;
    private DialogueAdvancePrompt advancePrompt;

    private Sprite currentBackground;
    private Image activeCharacterImage;
    private Image[] variantImages;
    private bool fading;
    private Coroutine fadeCoroutine;
    private TalkDialogue runtimeDialogue;
    private System.Action runtimeFinished;
    private float runtimeOpeningDelay;

    internal void ConfigureRuntime(string speaker, string[] lines, string nextScene, System.Action completed,
        float openingDelay)
    {
        runtimeDialogue = ScriptableObject.CreateInstance<TalkDialogue>();
        foreach (string line in lines)
        {
            runtimeDialogue.lines.Add(new TalkDialogueLine { speakerName = speaker, dialogueText = line });
        }
        dialogue = runtimeDialogue;
        nextSceneName = nextScene;
        runtimeFinished = completed;
        runtimeOpeningDelay = openingDelay;
    }

    private void OnDestroy()
    {
        if (storyControls != null)
            Destroy(storyControls.gameObject);
        if (runtimeDialogue != null)
            Destroy(runtimeDialogue);
    }

    private void Start()
    {
        if (characterVariants != null)
        {
            variantImages = characterVariants.GetComponentsInChildren<Image>(true);
            foreach (Image variant in variantImages)
                variant.enabled = false;
        }

        if (TryGetComponent(out StoryControls originalControls))
        {
            originalControls.enabled = false;
            foreach (string controlName in new[] { "auto1", "auto2", "load", "menu" })
                transform.Find(controlName)?.gameObject.SetActive(false);
        }
        storyControls = StoryControls.Attach((RectTransform)transform, () => !finished && !fading,
            () => autoWait = 0f);
        storyControls.gameObject.SetActive(false);
        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(Next);
            nextButton.onClick.AddListener(Next);
        }

        SetupFonts();
        EnsureFadeOverlay();
        if (firstPersonOpeningDialogueBox != null && dialogue?.lines != null && dialogue.lines.Count > 0)
            StartCoroutine(PlayFirstPersonOpening());
        else if (stagedDialogueBox != null && dialogue?.lines != null && dialogue.lines.Count > 0)
            StartCoroutine(PlayStagedOpening());
        else if (runtimeOpeningDelay > 0f)
            StartCoroutine(ShowFirstLineAfterFade());
        else
            ShowLine(0);
    }

    private IEnumerator PlayFirstPersonOpening()
    {
        fading = true;
        firstPersonOpeningDialogueBox.SetActive(false);
        ClearDialogueForPortraitFade();
        SetCharacter(null, null, 0f);

        TalkDialogueLine firstLine = dialogue.lines[0];
        if (backgroundImage != null && firstLine.background != null)
        {
            currentBackground = firstLine.background;
            backgroundImage.sprite = currentBackground;
            backgroundImage.gameObject.SetActive(true);
        }
        if (!EndingBlink.ConsumeOpening(gameObject.scene.name))
            yield return EndingBlink.Play((RectTransform)transform, backgroundImage);

        Image portrait = FindCharacterImage(firstLine.character);
        if (portrait != null)
        {
            SetCharacter(firstLine.character, portrait, 0f);
            yield return FadeOpacity(portrait, 0f, 1f, characterFadeDuration);
        }

        CanvasGroup box = firstPersonOpeningDialogueBox.GetComponent<CanvasGroup>();
        if (box == null)
            box = firstPersonOpeningDialogueBox.AddComponent<CanvasGroup>();
        box.alpha = 0f;
        firstPersonOpeningDialogueBox.SetActive(true);
        const float duration = 0.35f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            box.alpha = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            yield return null;
        }
        box.alpha = 1f;

        yield return new WaitForSecondsRealtime(0.10f);
        ApplyLineContent(firstLine, easeInTyping: true);
        fading = false;
    }

    private IEnumerator ShowFirstLineAfterFade()
    {
        fading = true;
        yield return new WaitForSecondsRealtime(runtimeOpeningDelay);
        fading = false;
        ShowLine(0);
    }

    private IEnumerator PlayStagedOpening()
    {
        fading = true;
        if (fadeOverlayImage != null)
            fadeOverlayImage.color = Color.black;
        stagedDialogueBox.SetActive(false);
        SetCharacter(null, null, 0f);

        TalkDialogueLine firstLine = dialogue.lines[0];
        if (backgroundImage != null && firstLine.background != null)
        {
            currentBackground = firstLine.background;
            backgroundImage.sprite = currentBackground;
            backgroundImage.gameObject.SetActive(true);
        }

        yield return FadeOpacity(fadeOverlayImage, 1f, 0f, stagedSceneFadeDuration);
        yield return new WaitForSecondsRealtime(0.18f);

        Image portrait = FindCharacterImage(firstLine.character);
        if (portrait != null)
        {
            SetCharacter(firstLine.character, portrait, 0f);
            yield return FadeOpacity(portrait, 0f, 1f, characterFadeDuration);
        }

        stagedDialogueBox.SetActive(true);
        ApplyLineContent(firstLine);
        fading = false;
    }

    private static IEnumerator FadeOpacity(Graphic graphic, float from, float to, float duration)
    {
        if (graphic == null)
            yield break;

        Color color = graphic.color;
        duration = Mathf.Max(0.05f, duration);
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            color.a = Mathf.SmoothStep(from, to, time / duration);
            graphic.color = color;
            yield return null;
        }
        color.a = to;
        graphic.color = color;
    }

    private void Update()
    {
        if (finished || fading || storyControls?.Leaving == true)
        {
            return;
        }

        if (advanceWithSpace &&
            (Input.GetKeyDown(KeyCode.Space) ||
             Input.GetKeyDown(KeyCode.Return) ||
             Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            Next();
            return;
        }

        if (advanceWithClick && Input.GetMouseButtonDown(0))
        {
            // When a NextButton exists it advances on its own onClick;
            // skip the global click so one click never advances twice.
            if (advancePrompt?.IsUnderPointer() == true || IsPointerOverButton() ||
                storyControls?.IsPointerOverControl(Input.mousePosition) == true)
            {
                return;
            }

            Next();
            return;
        }

        if (!StoryControls.AutoEnabled || typing || !lineComplete || openingSoundRoutine != null)
        {
            autoWait = 0f;
            return;
        }

        autoWait += Time.unscaledDeltaTime;
        if (autoWait >= autoAdvanceDelay)
        {
            Next();
        }
    }

    private void LateUpdate()
    {
        bool ready = lineComplete && openingSoundRoutine == null && !fading && !finished &&
            storyControls?.Leaving != true;
        if (ready && advancePrompt == null)
        {
            Graphic text = contentTmpText != null ? contentTmpText : (Graphic)contentText;
            if (text != null && text.rectTransform.parent is RectTransform box)
                advancePrompt = DialogueAdvancePrompt.Create(box, Next, DialogueAdvancePrompt.BoxCorner);
        }
        advancePrompt?.Show(ready);
    }

    public void Next()
    {
        if (finished || fading || storyControls?.Leaving == true)
        {
            return;
        }

        autoWait = 0f;
        // First advance while a line is still typing = reveal the whole line.
        if (typing)
        {
            CompleteLine();
            return;
        }

        if (openingSoundRoutine != null)
            return;

        lineComplete = false;
        advancePrompt?.Show(false);

        // Lines flagged in the dialogue asset fade the character out first.
        bool stagedLastLine = stagedDialogueBox != null && dialogue?.lines != null && index == dialogue.lines.Count - 1;
        if (!stagedLastLine && ShouldFadeCharacterOut())
        {
            fadeCoroutine = StartCoroutine(FadeCharacterThenAdvance());
            return;
        }

        Advance();
    }

    private void Advance()
    {
        if (dialogue == null || dialogue.lines == null || dialogue.lines.Count == 0)
        {
            Finish();
            return;
        }

        if (index + 1 >= dialogue.lines.Count)
        {
            Finish();
            return;
        }

        index++;
        ShowLine(index);
    }

    private bool ShouldFadeCharacterOut()
    {
        if (dialogue == null || dialogue.lines == null || dialogue.lines.Count == 0)
        {
            return false;
        }

        if (index < 0 || index >= dialogue.lines.Count)
        {
            return false;
        }

        if (!dialogue.lines[index].fadeOutCharacterOnAdvance)
        {
            return false;
        }

        return activeCharacterImage != null && activeCharacterImage.isActiveAndEnabled;
    }

    /// <summary>
    /// Fades the character image out, then shows the next line.
    /// </summary>
    private IEnumerator FadeCharacterThenAdvance()
    {
        fading = true;

        Image portrait = activeCharacterImage;
        Color color = portrait.color;
        color.a = 1f;
        portrait.color = color;

        float duration = Mathf.Max(0.05f, characterFadeDuration);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            color.a = 1f - Mathf.Clamp01(t / duration);
            portrait.color = color;
            yield return null;
        }

        color.a = 0f;
        portrait.color = color;

        fading = false;
        fadeCoroutine = null;

        Advance();
    }

    private void ShowLine(int lineIndex)
    {
        if (dialogue == null || dialogue.lines == null || dialogue.lines.Count == 0)
        {
            Debug.LogWarning("TalkSceneController: dialogue is empty.");
            if (nextHint != null) nextHint.SetActive(false);
            return;
        }

        index = Mathf.Clamp(lineIndex, 0, dialogue.lines.Count - 1);
        TalkDialogueLine line = dialogue.lines[index];

        bool backgroundChanged = backgroundImage != null
            && line.background != null
            && line.background != currentBackground;

        // Background changes fade the screen to black, swap, then fade back in.
        if (backgroundChanged && currentBackground != null && CanFade())
        {
            fadeCoroutine = StartCoroutine(FadeToLine(line));
            return;
        }

        if (backgroundChanged)
        {
            currentBackground = line.background;
            backgroundImage.sprite = line.background;
            backgroundImage.gameObject.SetActive(true);
        }

        // Character fade-in: show the character first, fade it in, then reveal text.
        Image portrait = FindCharacterImage(line.character);
        if (line.fadeInCharacterOnShow && portrait != null &&
            (portrait != activeCharacterImage || !portrait.isActiveAndEnabled || portrait.color.a <= 0f))
        {
            SetCharacter(line.character, portrait, 0f);
            fadeCoroutine = StartCoroutine(FadeCharacterInThenContent(line));
            return;
        }

        ApplyLineContent(line);
    }

    private Image FindCharacterImage(Sprite sprite)
    {
        if (sprite == null)
            return null;
        if (variantImages != null)
        {
            foreach (Image variant in variantImages)
            {
                if (variant != null && variant.sprite == sprite)
                    return variant;
            }
        }
        return characterImage;
    }

    private void SetCharacter(Sprite sprite, Image portrait, float opacity)
    {
        if (activeCharacterImage != null && activeCharacterImage != portrait)
            activeCharacterImage.enabled = false;
        if (characterImage != null)
            characterImage.enabled = portrait == characterImage;

        GameObject defaultRoot = characterRoot != null ? characterRoot : characterImage?.gameObject;
        if (defaultRoot != null)
            defaultRoot.SetActive(portrait != null && (portrait == characterImage ||
                portrait.transform.IsChildOf(defaultRoot.transform)));

        activeCharacterImage = portrait;
        if (portrait == null)
            return;

        portrait.gameObject.SetActive(true);
        portrait.enabled = true;
        if (portrait == characterImage)
            portrait.sprite = sprite;

        SetPortraitOpacity(portrait, opacity);
    }

    private static void SetPortraitOpacity(Image portrait, float opacity)
    {
        Color color = portrait.color;
        color.a = opacity;
        portrait.color = color;
    }

    /// <summary>
    /// Fades the character in from transparent, then reveals the line's text.
    /// </summary>
    private IEnumerator FadeCharacterInThenContent(TalkDialogueLine line)
    {
        fading = true;
        ClearDialogueForPortraitFade();
        yield return FadeOpacity(activeCharacterImage, 0f, 1f, characterFadeDuration);
        ApplyLineContent(line, easeInTyping: true);
        fading = false;
        fadeCoroutine = null;
    }

    private void ClearDialogueForPortraitFade()
    {
        lineComplete = false;
        advancePrompt?.Show(false);
        SetSpeaker(null);
        SetContent(null);
        if (nextHint != null)
            nextHint.SetActive(false);
    }

    private void ApplyLineContent(TalkDialogueLine line, bool easeInTyping = false)
    {
        storyControls.transform.SetAsLastSibling();
        storyControls.gameObject.SetActive(true);
        SetCharacter(line.character, FindCharacterImage(line.character), 1f);
        SetSpeaker(line.speakerName);
        WarnMissingGlyphs(line.speakerName);
        WarnMissingGlyphs(line.dialogueText);
        StartTyping(line.dialogueText, easeInTyping);
        if (index == 0 && dialogue.lines.Count > 1 && openingLineSounds.Length > 0)
            openingSoundRoutine = StartCoroutine(PlayOpeningLineSounds());

        if (nextHint != null)
        {
            nextHint.SetActive(true);
        }

        if (nextButton != null)
        {
            nextButton.interactable = true;
        }
    }

    private IEnumerator PlayOpeningLineSounds()
    {
        foreach (AudioSource sound in openingLineSounds)
        {
            if (sound == null || sound.clip == null || !sound.isActiveAndEnabled)
                continue;

            playingOpeningSound = sound;
            sound.Play();
            do
            {
                yield return null;
            }
            while (sound != null && sound.isPlaying && storyControls?.Leaving != true);

            if (storyControls?.Leaving == true)
            {
                StopOpeningSound();
                openingSoundRoutine = null;
                yield break;
            }
        }

        playingOpeningSound = null;
        do
        {
            yield return null;
        }
        while (!lineComplete && storyControls?.Leaving != true);

        openingSoundRoutine = null;
        Next();
    }

    private void StopOpeningSound()
    {
        if (playingOpeningSound != null)
            playingOpeningSound.Stop();
        playingOpeningSound = null;
    }

    private bool CanFade()
    {
        return fadeOnBackgroundChange && fadeOverlayImage != null;
    }

    /// <summary>
    /// Fades the overlay to black, swaps in the new line (background, character,
    /// speaker, text), then fades back out. Input is blocked while fading.
    /// When the line wants the character to fade in, the character stays
    /// transparent under the overlay, fades in after the background does, and
    /// only then does the text start typing.
    /// </summary>
    private IEnumerator FadeToLine(TalkDialogueLine line)
    {
        fading = true;
        float half = Mathf.Max(0.05f, backgroundFadeDuration * 0.5f);
        Color color = fadeOverlayImage.color;
        color.a = 0f;
        fadeOverlayImage.color = color;

        float t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            color.a = Mathf.Clamp01(t / half);
            fadeOverlayImage.color = color;
            yield return null;
        }

        color.a = 1f;
        fadeOverlayImage.color = color;

        Image portrait = FindCharacterImage(line.character);
        bool fadeCharacterIn = line.fadeInCharacterOnShow && portrait != null;

        currentBackground = line.background;
        backgroundImage.sprite = line.background;
        backgroundImage.gameObject.SetActive(true);
        if (fadeCharacterIn)
        {
            ClearDialogueForPortraitFade();
            SetCharacter(line.character, portrait, 0f);
        }
        else
        {
            ApplyLineContent(line);
        }

        t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            color.a = 1f - Mathf.Clamp01(t / half);
            fadeOverlayImage.color = color;
            yield return null;
        }

        color.a = 0f;
        fadeOverlayImage.color = color;

        if (fadeCharacterIn)
        {
            yield return FadeOpacity(portrait, 0f, 1f, characterFadeDuration);
            ApplyLineContent(line, easeInTyping: true);
        }

        fading = false;
        fadeCoroutine = null;
    }

    /// <summary>
    /// Creates a full-screen black overlay (last sibling of the canvas, above
    /// everything) the first time a fade is needed (background change or
    /// scene transition). Invisible (alpha 0) until a fade starts.
    /// </summary>
    private void EnsureFadeOverlay()
    {
        if (fadeOverlayImage != null)
        {
            return;
        }

        Canvas canvas = backgroundImage != null
            ? backgroundImage.GetComponentInParent<Canvas>()
            : GetComponentInParent<Canvas>();

        if (canvas == null)
        {
            return;
        }

        GameObject go = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        fadeOverlayImage = go.GetComponent<Image>();
        fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
        fadeOverlayImage.raycastTarget = false;
    }

    private void SetSpeaker(string value)
    {
        bool hasSpeaker = !string.IsNullOrWhiteSpace(value);

        if (speakerText != null)
        {
            speakerText.text = hasSpeaker ? value : string.Empty;
            speakerText.gameObject.SetActive(hasSpeaker);
        }

        if (speakerTmpText != null)
        {
            speakerTmpText.text = hasSpeaker ? value : string.Empty;
            speakerTmpText.gameObject.SetActive(hasSpeaker);
        }
    }

    private void SetContent(string value)
    {
        string content = value ?? string.Empty;

        if (contentText != null)
        {
            contentText.text = content;
        }

        if (contentTmpText != null)
        {
            contentTmpText.text = content;
        }
    }

    private void StartTyping(string full, bool easeIn)
    {
        StopTyping();
        fullLineText = full ?? string.Empty;
        lineComplete = false;
        SetContent(string.Empty);

        if (!typewriter || charactersPerSecond <= 0f || fullLineText.Length == 0 ||
            (contentText == null && contentTmpText == null))
        {
            CompleteLine();
            return;
        }

        typeCoroutine = StartCoroutine(TypeLine(easeIn));
    }

    /// <summary>
    /// Typewriter effect: reveals the line one character at a time,
    /// the same idea as an AE typewriter expression (substr(0, time * speed)).
    /// </summary>
    private IEnumerator TypeLine(bool easeIn)
    {
        typing = true;
        typingAudio ??= DialogueTypingAudio.Find(this);
        typingAudio?.Begin(this, fullLineText);
        int visible = 0;
        float delay = 1f / charactersPerSecond;

        while (visible < fullLineText.Length)
        {
            float interval = easeIn ? delay * Mathf.SmoothStep(2.8f, 1f, visible / 6f) : delay;
            yield return new WaitForSeconds(interval);
            visible++;
            SetContent(fullLineText.Substring(0, visible));
        }

        typingAudio?.End(this);
        typing = false;
        typeCoroutine = null;
        lineComplete = true;
    }

    /// <summary>
    /// Stops the typewriter and shows the full line at once.
    /// </summary>
    private void CompleteLine()
    {
        StopTyping();
        SetContent(fullLineText);
        lineComplete = true;
    }

    private void StopTyping()
    {
        typingAudio?.End(this);
        if (typeCoroutine != null)
        {
            StopCoroutine(typeCoroutine);
            typeCoroutine = null;
        }

        typing = false;
    }

    private void OnDisable()
    {
        StopTyping();
        if (openingSoundRoutine != null)
        {
            StopCoroutine(openingSoundRoutine);
            openingSoundRoutine = null;
            StopOpeningSound();
        }
        advancePrompt?.Show(false);
        if (storyControls != null)
            storyControls.gameObject.SetActive(false);

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        fading = false;

        if (fadeOverlayImage != null)
        {
            Color color = fadeOverlayImage.color;
            color.a = 0f;
            fadeOverlayImage.color = color;
        }
    }

    /// <summary>
    /// Logs a warning for every character the assigned font cannot render,
    /// so a missing glyph shows up as a clear message instead of a silent box.
    /// </summary>
    private void WarnMissingGlyphs(string value)
    {
        if (dialogueFont == null || string.IsNullOrEmpty(value))
        {
            return;
        }

        foreach (char c in value)
        {
            if (!dialogueFont.HasCharacter(c))
            {
                Debug.LogWarning(
                    $"TalkSceneController: font '{dialogueFont.name}' has no glyph for " +
                    $"'{c}' (U+{(int)c:X4}), it will render as an empty box.");
            }
        }
    }

    private bool IsPointerOverButton()
    {
        return nextButton != null && IsPointerOverRect(nextButton.transform as RectTransform);
    }

    private bool IsPointerOverRect(RectTransform rect)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy)
        {
            return false;
        }

        Camera eventCamera = null;
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            eventCamera = canvas.worldCamera;
        }

        return RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, eventCamera);
    }

    /// <summary>
    /// Legacy Text needs a font that contains CJK glyphs for Chinese dialogue.
    /// Prefer the optional dialogueFont; otherwise try common system CJK fonts.
    /// </summary>
    private void SetupFonts()
    {
        Font font = ResolveDialogueFont();
        if (font == null)
        {
            return;
        }

        if (speakerText != null)
        {
            speakerText.font = font;
        }

        if (contentText != null)
        {
            contentText.font = font;
        }
    }

    private Font ResolveDialogueFont()
    {
        if (dialogueFont != null)
        {
            return dialogueFont;
        }

        if (fallbackCjkFont != null)
        {
            return fallbackCjkFont;
        }

        string[] candidates =
        {
            "Microsoft YaHei",
            "SimHei",
            "DengXian",
            "Microsoft JhengHei",
            "PingFang SC",
            "Noto Sans CJK SC"
        };

        foreach (string candidate in candidates)
        {
            Font font = Font.CreateDynamicFontFromOSFont(candidate, 32);
            if (font != null && font.HasCharacter('你'))
            {
                fallbackCjkFont = font;
                break;
            }
        }

        return fallbackCjkFont;
    }

    private void Finish()
    {
        if (finished)
        {
            return;
        }

        finished = true;
        storyControls?.StopAuto();
        if (storyControls != null)
            storyControls.gameObject.SetActive(false);

        advancePrompt?.Show(false);

        if (nextButton != null)
        {
            nextButton.interactable = false;
        }

        if (nextHint != null)
        {
            nextHint.SetActive(false);
        }

        if (stagedDialogueBox != null)
            StartCoroutine(PlayStagedClosing());
        else
            CompleteFinish();
    }

    private IEnumerator PlayStagedClosing()
    {
        stagedDialogueBox.SetActive(false);
        Image portrait = activeCharacterImage;
        if (portrait != null && portrait.isActiveAndEnabled)
        {
            yield return FadeOpacity(portrait, portrait.color.a, 0f, characterFadeDuration);
            SetCharacter(null, null, 0f);
        }
        float musicFade = string.IsNullOrEmpty(nextSceneName)
            ? 0f : SceneMusic.FadeOutForExit(stagedSceneFadeDuration, nextSceneName);
        yield return FadeOpacity(fadeOverlayImage, 0f, 1f, Mathf.Max(stagedSceneFadeDuration, musicFade));
        CompleteFinish();
    }

    private void CompleteFinish()
    {
        if (onFinished != null)
        {
            onFinished.Invoke();
        }
        runtimeFinished?.Invoke();

        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneFade.LoadScene(nextSceneName, stagedDialogueBox != null ? 0f : sceneTransitionDuration,
                sceneTransitionDuration, nextSceneMusicLeadIn);
        }
    }

#if UNITY_EDITOR
    internal int EditorPreviewLineIndex { get; set; }

    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterEditorPreview()
    {
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (_, __) => RefreshEditorPreviews();
        UnityEditor.EditorApplication.playModeStateChanged += state =>
        {
            if (state == UnityEditor.PlayModeStateChange.EnteredEditMode)
                RefreshEditorPreviews();
        };
        UnityEditor.ObjectChangeEvents.changesPublished += PreviewDialogueAssetChange;
        UnityEditor.EditorApplication.delayCall += RefreshEditorPreviews;
    }

    private static void PreviewDialogueAssetChange(ref UnityEditor.ObjectChangeEventStream stream)
    {
        for (int i = 0; i < stream.length; i++)
        {
            if (stream.GetEventType(i) != UnityEditor.ObjectChangeKind.ChangeAssetObjectProperties)
                continue;
            stream.GetChangeAssetObjectPropertiesEvent(i, out var change);
            if (UnityEditor.EditorUtility.InstanceIDToObject(change.instanceId) is TalkDialogue)
            {
                UnityEditor.EditorApplication.delayCall -= RefreshEditorPreviews;
                UnityEditor.EditorApplication.delayCall += RefreshEditorPreviews;
                return;
            }
        }
    }

    private static void RefreshEditorPreviews()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        foreach (TalkSceneController controller in FindObjectsByType<TalkSceneController>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (controller.previewFirstLineInEditor)
                controller.RefreshEditorPreview();
        }
        UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        UnityEditor.SceneView.RepaintAll();
    }

    internal void RefreshEditorPreview()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        int lineIndex = dialogue != null && dialogue.lines.Count > 0
            ? Mathf.Clamp(EditorPreviewLineIndex, 0, dialogue.lines.Count - 1)
            : -1;
        TalkDialogueLine line = lineIndex >= 0 ? dialogue.lines[lineIndex] : null;
        if (stagedDialogueBox != null)
            stagedDialogueBox.SetActive(true);

        if (backgroundImage != null)
        {
            Sprite background = null;
            for (int i = lineIndex; i >= 0 && background == null; i--)
                background = dialogue.lines[i]?.background;

            backgroundImage.sprite = background;
            backgroundImage.gameObject.SetActive(background != null);
        }

        Sprite sprite = line?.character;
        Image portrait = sprite != null ? characterImage : null;
        if (characterVariants != null)
        {
            foreach (Image variant in characterVariants.GetComponentsInChildren<Image>(true))
            {
                bool matches = sprite != null && variant.sprite == sprite;
                variant.enabled = matches;
                if (matches)
                {
                    variant.gameObject.SetActive(true);
                    portrait = variant;
                }
            }
        }
        if (characterImage != null)
        {
            characterImage.sprite = portrait == characterImage ? sprite : null;
            characterImage.enabled = portrait == characterImage;
        }
        GameObject defaultRoot = characterRoot != null ? characterRoot : characterImage?.gameObject;
        if (defaultRoot != null)
            defaultRoot.SetActive(portrait != null && (portrait == characterImage ||
                portrait.transform.IsChildOf(defaultRoot.transform)));
        SetSpeaker(line?.speakerName);
        SetContent(line?.dialogueText);
    }
#endif
}

#if UNITY_EDITOR
[UnityEditor.CustomEditor(typeof(TalkSceneController))]
internal sealed class TalkSceneControllerEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        DrawDialogueContent();

        if (DrawDefaultInspector() && serializedObject.FindProperty("previewFirstLineInEditor").boolValue)
            ((TalkSceneController)target).RefreshEditorPreview();
    }

    private void DrawDialogueContent()
    {
        if (!serializedObject.FindProperty("previewFirstLineInEditor").boolValue ||
            UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
            serializedObject.FindProperty("dialogue").objectReferenceValue is not TalkDialogue dialogue)
            return;

        var controller = (TalkSceneController)target;
        var dialogueProperties = new UnityEditor.SerializedObject(dialogue);
        var lines = dialogueProperties.FindProperty("lines");

        UnityEditor.EditorGUILayout.Space();
        UnityEditor.EditorGUILayout.LabelField("Dialogue Content", UnityEditor.EditorStyles.boldLabel);
        bool previewChanged = false;
        if (lines.arraySize > 1)
        {
            UnityEditor.EditorGUI.BeginChangeCheck();
            controller.EditorPreviewLineIndex = UnityEditor.EditorGUILayout.IntSlider(
                "Preview Line", Mathf.Clamp(controller.EditorPreviewLineIndex + 1, 1, lines.arraySize),
                1, lines.arraySize) - 1;
            previewChanged = UnityEditor.EditorGUI.EndChangeCheck();
        }
        UnityEditor.EditorGUILayout.PropertyField(lines, includeChildren: true);
        bool dialogueChanged = dialogueProperties.ApplyModifiedProperties();
        if (dialogueChanged || previewChanged)
        {
            controller.RefreshEditorPreview();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            UnityEditor.SceneView.RepaintAll();
        }
    }
}
#endif
