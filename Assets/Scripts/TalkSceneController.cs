using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Plays a TalkDialogue in a TalkScene.
/// Assign the background, character, speaker name and dialogue text UI here;
/// fill the actual line content in a TalkDialogue asset.
/// Supports both legacy Text and TextMeshPro fields (TMP wins when assigned).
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
    [SerializeField] private string nextSceneName = "SampleScene";
    [SerializeField] private bool advanceWithSpace = true;
    [SerializeField] private bool advanceWithClick = true;

    [Header("Scene UI")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image characterImage;
    [SerializeField] private GameObject characterRoot;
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
    private static Font fallbackCjkFont;

    private void Start()
    {
        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(Next);
            nextButton.onClick.AddListener(Next);
        }

        SetupFonts();
        ShowLine(0);
    }

    private void Update()
    {
        if (finished)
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
            if (nextButton != null && IsPointerOverButton())
            {
                return;
            }

            Next();
        }
    }

    public void Next()
    {
        if (finished)
        {
            return;
        }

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

        if (backgroundImage != null && line.background != null)
        {
            backgroundImage.sprite = line.background;
            backgroundImage.gameObject.SetActive(true);
        }

        GameObject characterObject = characterRoot != null
            ? characterRoot
            : (characterImage != null ? characterImage.gameObject : null);

        if (characterObject != null)
        {
            bool showCharacter = line.character != null;
            characterObject.SetActive(showCharacter);

            if (showCharacter && characterImage != null)
            {
                characterImage.sprite = line.character;
            }
        }

        SetSpeaker(line.speakerName);
        SetContent(line.dialogueText);

        if (nextHint != null)
        {
            nextHint.SetActive(true);
        }

        if (nextButton != null)
        {
            nextButton.interactable = true;
        }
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

        WarnMissingGlyphs(value);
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

        WarnMissingGlyphs(content);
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
        if (nextButton == null || !nextButton.gameObject.activeInHierarchy)
        {
            return false;
        }

        RectTransform rect = nextButton.transform as RectTransform;
        if (rect == null)
        {
            return false;
        }

        Camera eventCamera = null;
        Canvas canvas = nextButton.GetComponentInParent<Canvas>();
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

        if (nextButton != null)
        {
            nextButton.interactable = false;
        }

        if (nextHint != null)
        {
            nextHint.SetActive(false);
        }

        if (onFinished != null)
        {
            onFinished.Invoke();
        }

        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
    }
}
