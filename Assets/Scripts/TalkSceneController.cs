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
    [SerializeField] private bool advanceWithSpace = true;
    [SerializeField] private bool advanceWithClick = true;
    [SerializeField, Min(0.1f)] private float autoAdvanceDelay = 1f;

    [Header("Typewriter")]
    [Tooltip("Reveal the dialogue text character by character instead of all at once.")]
    [SerializeField] private bool typewriter = true;
    [Tooltip("Typing speed. 40 = 40 characters per second.")]
    [SerializeField] private float charactersPerSecond = 40f;

    [Header("Line Cursor")]
    [Tooltip("Show a blinking prompt at the end of each finished line.")]
    [SerializeField] private bool showCursor = true;
    [Tooltip("Optional cursor image. Leave empty to auto-load Resources/TalkCursor (a small rounded triangle).")]
    [SerializeField] private Sprite cursorSprite;
    [Tooltip("Cursor size in screen pixels when using the sprite cursor.")]
    [SerializeField] private Vector2 cursorSize = new Vector2(24f, 24f);
    [Tooltip("Character appended after the text when no sprite is available. Falls back to '>' when the font has no such glyph.")]
    [SerializeField] private string cursorSymbol = "▼";
    [SerializeField] private Color cursorColor = Color.white;
    [Tooltip("Blink on/off interval in seconds.")]
    [SerializeField] private float cursorBlinkInterval = 0.5f;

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
    private bool typing;
    private string fullLineText;

    private Coroutine cursorCoroutine;
    private bool cursorOn;
    private bool lineComplete;
    private string visibleText;
    private Sprite resolvedCursorSprite;
    private Image cursorImage;
    private RectTransform cursorRect;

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

        storyControls = GetComponent<StoryControls>();
        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(Next);
            nextButton.onClick.AddListener(Next);
        }

        SetupFonts();
        resolvedCursorSprite = cursorSprite != null ? cursorSprite : Resources.Load<Sprite>("TalkCursor");
        EnsureFadeOverlay();
        if (stagedDialogueBox != null && dialogue?.lines != null && dialogue.lines.Count > 0)
            StartCoroutine(PlayStagedOpening());
        else if (runtimeOpeningDelay > 0f)
            StartCoroutine(ShowFirstLineAfterFade());
        else
            ShowLine(0);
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
        if (finished || fading)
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
            if (IsPointerOverButton() || storyControls?.IsPointerOverControl(Input.mousePosition) == true)
            {
                return;
            }

            Next();
            return;
        }

        if (!StoryControls.AutoEnabled || typing || !lineComplete)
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

    public void Next()
    {
        if (finished || fading)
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
        StopCursor();
        SetSpeaker(null);
        SetContent(null);
        if (nextHint != null)
            nextHint.SetActive(false);
    }

    private void ApplyLineContent(TalkDialogueLine line, bool easeInTyping = false)
    {
        SetCharacter(line.character, FindCharacterImage(line.character), 1f);
        SetSpeaker(line.speakerName);
        WarnMissingGlyphs(line.speakerName);
        WarnMissingGlyphs(line.dialogueText);
        StartTyping(line.dialogueText, easeInTyping);

        if (nextHint != null)
        {
            nextHint.SetActive(true);
        }

        if (nextButton != null)
        {
            nextButton.interactable = true;
        }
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
        StopCursor();
        fullLineText = full ?? string.Empty;
        lineComplete = false;
        cursorOn = true;
        visibleText = string.Empty;
        RefreshContent();

        if (!typewriter || charactersPerSecond <= 0f)
        {
            visibleText = fullLineText;
            lineComplete = true;
            RefreshContent();
            StartCursor();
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
        int visible = 0;
        float delay = 1f / charactersPerSecond;

        while (visible < fullLineText.Length)
        {
            float interval = easeIn ? delay * Mathf.SmoothStep(2.8f, 1f, visible / 6f) : delay;
            yield return new WaitForSeconds(interval);
            visible++;
            visibleText = fullLineText.Substring(0, visible);
            RefreshContent();
        }

        typing = false;
        typeCoroutine = null;
        lineComplete = true;
        StartCursor();
    }

    /// <summary>
    /// Stops the typewriter and shows the full line at once.
    /// </summary>
    private void CompleteLine()
    {
        StopTyping();
        visibleText = fullLineText;
        lineComplete = true;
        RefreshContent();
        StartCursor();
    }

    private void StopTyping()
    {
        if (typeCoroutine != null)
        {
            StopCoroutine(typeCoroutine);
            typeCoroutine = null;
        }

        typing = false;
    }

    /// <summary>
    /// Renders the current visible text plus the blinking cursor suffix
    /// (hidden cursor keeps its space via a transparent color, so the text
    /// does not jump while blinking).
    /// </summary>
    private void RefreshContent()
    {
        string shown = visibleText ?? string.Empty;

        if (showCursor && lineComplete && !finished && !UsingSpriteCursor())
        {
            string symbol = ResolveCursorSymbol();
            if (!string.IsNullOrEmpty(symbol))
            {
                string rgb = ColorUtility.ToHtmlStringRGB(cursorColor);
                shown += cursorOn
                    ? $"<color=#{rgb}FF>{symbol}</color>"
                    : $"<color=#{rgb}00>{symbol}</color>";
            }
        }

        SetContent(shown);
    }

    private bool UsingSpriteCursor()
    {
        return resolvedCursorSprite != null && contentText != null;
    }

    private string ResolveCursorSymbol()
    {
        if (string.IsNullOrEmpty(cursorSymbol))
        {
            return string.Empty;
        }

        // Prefer the configured symbol; fall back to '>' when the font
        // cannot render it, so the cursor never blinks as an empty box.
        if (dialogueFont != null && !dialogueFont.HasCharacter(cursorSymbol[0]))
        {
            return ">";
        }

        return cursorSymbol;
    }

    private void StartCursor()
    {
        StopCursor();

        if (!showCursor || finished || !lineComplete)
        {
            return;
        }

        cursorOn = true;

        if (UsingSpriteCursor())
        {
            EnsureCursorImage();
            UpdateCursorPosition();
            if (cursorImage != null)
            {
                cursorImage.enabled = true;
            }
        }
        else
        {
            RefreshContent();
        }

        cursorCoroutine = StartCoroutine(BlinkCursor());
    }

    private IEnumerator BlinkCursor()
    {
        float interval = Mathf.Max(0.1f, cursorBlinkInterval);

        while (!finished && lineComplete)
        {
            yield return new WaitForSeconds(interval);

            if (finished || !lineComplete)
            {
                break;
            }

            cursorOn = !cursorOn;

            if (UsingSpriteCursor())
            {
                UpdateCursorPosition();
                if (cursorImage != null)
                {
                    cursorImage.enabled = cursorOn;
                }
            }
            else
            {
                RefreshContent();
            }
        }

        cursorCoroutine = null;
    }

    private void StopCursor()
    {
        if (cursorCoroutine != null)
        {
            StopCoroutine(cursorCoroutine);
            cursorCoroutine = null;
        }

        if (cursorImage != null)
        {
            cursorImage.enabled = false;
        }
    }

    /// <summary>
    /// Creates the cursor Image (child of the dialogue text's parent) the
    /// first time a finished line needs it. Hidden by default.
    /// </summary>
    private void EnsureCursorImage()
    {
        if (cursorImage != null || resolvedCursorSprite == null || contentText == null)
        {
            return;
        }

        GameObject go = new GameObject("CursorImage", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(contentText.transform.parent, false);
        go.transform.SetAsLastSibling();

        cursorRect = (RectTransform)go.transform;
        cursorRect.sizeDelta = cursorSize;

        cursorImage = go.GetComponent<Image>();
        cursorImage.sprite = resolvedCursorSprite;
        cursorImage.color = cursorColor;
        cursorImage.raycastTarget = false;
        cursorImage.preserveAspect = true;
        cursorImage.enabled = false;
    }

    /// <summary>
    /// Positions the cursor right after the last character of the last line.
    /// TextGenerator coordinates use the rect's TOP-LEFT corner as origin with
    /// y pointing down, so they are converted to pivot-relative local space.
    /// </summary>
    private void UpdateCursorPosition()
    {
        if (cursorImage == null || contentText == null)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();

        TextGenerator generator = contentText.cachedTextGeneratorForLayout;
        if (generator == null || generator.characterCountVisible <= 0)
        {
            cursorImage.enabled = false;
            return;
        }

        UICharInfo last = generator.characters[generator.characterCountVisible - 1];
        UILineInfo lastLine = generator.lines[generator.lineCount - 1];

        Vector2 topLeft = new Vector2(
            last.cursorPos.x + last.charWidth,
            last.cursorPos.y + lastLine.height * 0.5f);

        RectTransform rt = contentText.rectTransform;
        Vector2 size = rt.rect.size;
        Vector2 pivot = rt.pivot;

        // Generator origin is the rect's TOP-LEFT corner with y pointing down,
        // while anchoredPosition locates the PIVOT with y pointing up:
        //   x = genX - size.x * pivot.x
        //   y = size.y * (1 - pivot.y) - genY
        Vector2 local = new Vector2(
            topLeft.x - size.x * pivot.x,
            size.y * (1f - pivot.y) - topLeft.y);

        cursorRect.anchoredPosition = rt.anchoredPosition + local
            + new Vector2(cursorSize.x * 0.5f + 3f, 0f);
    }

    private void OnDisable()
    {
        StopTyping();
        StopCursor();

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

        StopCursor();
        RefreshContent();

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
        yield return FadeOpacity(fadeOverlayImage, 0f, 1f, stagedSceneFadeDuration);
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
                sceneTransitionDuration);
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
