using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sets up the level-1 fold interaction:
/// - splits the screen into top/bottom RectMask2D areas at a red divider line
/// - keeps the original small props in the top area
/// - gives every prop a large lower copy in the bottom area
/// - dragging a prop past the divider reveals the large copy and hides the
///   small one at the fold line, like a paper fold.
/// </summary>
public class DragFoldScene : MonoBehaviour
{
    private const float ClueNoticeSeconds = 4f;
    private const float ClueEnterSeconds = 0.24f;
    private const float ClueExitSeconds = 0.18f;
    private const float ClueTextFadeSeconds = 0.15f;
    private const float ClueLift = 10f;
    private const string MoneySummary = "There’s a faint smell of baijiu on the money, and the surface is a little sticky.";
    [SerializeField] private float dividerCanvasY = 230f;
    [SerializeField] private float largeScale = 2f;
    [SerializeField] private string levelOnePrefix = "Image关卡一";
    [SerializeField] private bool showDividerGuide = false;

    private bool initialized;
    private Text clueSubtitle;
    private CanvasGroup cluePanel;
    private CanvasGroup clueText;
    private RectTransform clueNoticeRect;
    private Vector2 clueRestPosition;
    private Coroutine clueNoticeTimer;
    private readonly Queue<(string subtitle, float seconds, System.Action onStart)> clueNotices =
        new Queue<(string, float, System.Action)>();
    public RectTransform LowerDesk { get; private set; }

    public void Initialize(GameObject clueNoticePrefab)
    {
        if (initialized)
        {
            return;
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = GetComponentInParent<Canvas>();
        }

        RectTransform canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        if (canvasRect == null)
        {
            return;
        }

        initialized = true;

        RectTransform levelRoot = FindActiveLevelRoot(canvasRect);
        if (levelRoot == null)
        {
            levelRoot = canvasRect;
        }

        bool levelOne = levelRoot.name == "Level1Root";
        bool levelTwo = levelRoot.name == "Level2Root";
        bool levelThree = levelRoot.name == "Level3Root";
        CigaretteCaseClue cigaretteCase = levelTwo || levelThree ? GetComponent<CigaretteCaseClue>() : null;
        Image closedCase = cigaretteCase != null ? cigaretteCase.FindOrCreateClosedCase(levelRoot) : null;
        if ((levelOne || levelTwo || levelThree) && clueNoticePrefab != null)
        {
            GameObject notice = Instantiate(clueNoticePrefab, canvasRect, false);
            notice.transform.SetSiblingIndex(levelRoot.GetSiblingIndex() + 1);
            clueSubtitle = notice.GetComponentInChildren<Text>();
            cluePanel = notice.AddComponent<CanvasGroup>();
            cluePanel.blocksRaycasts = false;
            cluePanel.interactable = false;
            clueText = clueSubtitle.gameObject.AddComponent<CanvasGroup>();
            clueNoticeRect = (RectTransform)notice.transform;
            clueRestPosition = clueNoticeRect.anchoredPosition;
            notice.SetActive(false);
        }

        string prefix = GetPrefixForLevel(levelRoot.name);
        if (string.IsNullOrEmpty(prefix))
        {
            prefix = levelOnePrefix;
        }

        List<RectTransform> props = new List<RectTransform>();
        Dictionary<string, Image> imagesByName = new Dictionary<string, Image>();
        Image notebook = null;
        Image notebookCorner = null;
        Image deathCertificate = null;
        foreach (Image image in levelRoot.GetComponentsInChildren<Image>(true))
        {
            Transform child = image.transform;
            if (child == levelRoot)
            {
                continue;
            }

            string key = child.name;
            if (levelThree)
            {
                switch (key)
                {
                    case "关卡三 黑皮笔记本": notebook = image; break;
                    case "关卡三 黑皮笔记本 角页": notebookCorner = image; break;
                    case "关卡三 死亡证明": deathCertificate = image; break;
                }
            }
            props.Add(child as RectTransform);
            if (!string.IsNullOrEmpty(key) && !imagesByName.ContainsKey(key))
            {
                imagesByName[key] = image;
            }
        }

        bool hasNotebookClue = notebook != null && notebookCorner != null && deathCertificate != null;
        if (hasNotebookClue)
        {
            props.Remove(notebookCorner.rectTransform);
            props.Remove(deathCertificate.rectTransform);
            notebookCorner.rectTransform.SetParent(notebook.rectTransform, true);
            deathCertificate.gameObject.SetActive(false);
        }

        if (props.Count == 0)
        {
            Debug.LogWarning(
                "DragFoldScene: no Image props found under " + levelRoot.name +
                ". Put the level props inside the corresponding LevelRoot.");
            return;
        }

        int firstIndex = levelRoot.childCount;
        foreach (RectTransform prop in props)
        {
            if (prop.parent == levelRoot)
            {
                firstIndex = Mathf.Min(firstIndex, prop.GetSiblingIndex());
            }
        }

        float halfHeight = canvasRect.rect.height * 0.5f;
        float split = Mathf.InverseLerp(-halfHeight, halfHeight, dividerCanvasY);

        RectTransform topMask = CreateMask(
            "DragTopMask",
            levelRoot,
            firstIndex,
            split,
            true);
        LowerDesk = CreateMask(
            "DragBottomMask",
            levelRoot,
            firstIndex + 1,
            split,
            false);

        foreach (RectTransform prop in props)
        {
            prop.SetParent(topMask, true);

            Image image = prop.GetComponent<Image>();
            bool money = levelTwo && IsMoney(prop.name);
            bool laserPen = levelTwo && prop.name == "关卡二  激光笔";
            if (image != null)
            {
                image.raycastTarget = true;
                if ((money || laserPen) && image.sprite != null && image.sprite.texture.isReadable)
                    image.alphaHitTestMinimumThreshold = 0.1f;
            }

            Sprite largeSpriteOverride = null;
            string largeArtworkName = prop.name;
            if (image != null && prefix == levelOnePrefix && prop.name.Contains("毛巾"))
            {
                Sprite originalSprite = image.sprite;
                Sprite towel1 = Resources.Load<Sprite>("Stage1Towel1");
                Sprite towel2 = Resources.Load<Sprite>("Stage1Towel2");

                if (towel2 != null)
                {
                    image.sprite = towel2;
                }

                largeSpriteOverride = towel1 != null ? towel1 : originalSprite;
            }

            if (image != null && largeSpriteOverride == null)
            {
                // A prop with a "...1" partner (like the hospital workbook)
                // reveals the partner's large artwork below the fold instead
                // of its own small sprite scaled up.
                Image partner;
                if (imagesByName.TryGetValue(prop.name + "1", out partner) &&
                    partner != null)
                {
                    largeSpriteOverride = partner.sprite;
                    largeArtworkName = partner.name;
                }
            }

            DragFoldItem item = prop.GetComponent<DragFoldItem>();
            if (item == null)
            {
                item = prop.gameObject.AddComponent<DragFoldItem>();
            }

            item.Initialize(
                canvasRect,
                topMask,
                LowerDesk,
                dividerCanvasY,
                largeScale,
                largeSpriteOverride);

            if (levelOne && clueSubtitle != null)
            {
                string subtitle = GetLevelOneClue(largeArtworkName);
                if (subtitle != null)
                    item.DraggedBelowFold += () => ShowLevelOneClue(subtitle);
            }

            if (money && clueSubtitle != null)
                item.DraggedBelowFold += ShowMoneyClue;
            if (levelThree && prop.name == "关卡三 报纸" && clueSubtitle != null)
                item.DraggedBelowFold += ShowNewspaperClue;
            if (laserPen)
                item.AddCounterfeitPenLight(ShowCounterfeitPenClue);
            if (image == closedCase && closedCase != null)
                cigaretteCase.Initialize(item, item.LowerImage, LowerDesk, dividerCanvasY, ShowPaperClue);
            if (hasNotebookClue && image == notebook)
                gameObject.AddComponent<NotebookClue>().Initialize(item, notebookCorner,
                    deathCertificate, LowerDesk, ShowNotebookClue);
        }

        if (showDividerGuide)
        {
            CreateDivider(canvasRect, split);
        }
    }

    private static string GetLevelOneClue(string artworkName)
    {
        switch (artworkName)
        {
            case "关卡一 对讲机":
                return "Looks like someone who uses this for work might have lost it...";
            case "关卡一 医院牛皮工作册1":
                return "These records are so detailed... This address... Where could this be?";
            default:
                return null;
        }
    }

    private static bool IsMoney(string artworkName)
    {
        return artworkName == "关卡二 纸币" || artworkName == "关卡二 硬币1" || artworkName == "关卡二 硬币2";
    }

    private void ShowLevelOneClue(string subtitle)
    {
        if (clueNoticeTimer != null)
            StopCoroutine(clueNoticeTimer);

        clueNotices.Clear();
        clueNotices.Enqueue((subtitle, ClueNoticeSeconds, null));
        clueNoticeTimer = StartCoroutine(PlayClueNotices());
    }

    private void ShowMoneyClue()
    {
        if (LevelRunState.TryStartMoneyClue())
        {
            clueNotices.Enqueue(("Ugh... What is this? It's sticky...", 2f, null));
            clueNotices.Enqueue(("(I waft the scent toward my nose.)", 1f, null));
            clueNotices.Enqueue(("It smells like baijiu...", 3f, null));
        }

        clueNotices.Enqueue((MoneySummary, 3f, null));
        StartQueuedClues();
    }

    private void ShowCounterfeitPenClue()
    {
        if (clueSubtitle == null)
            return;

        clueNotices.Enqueue(("Huh... A UV detector? People still use these to spot counterfeit bills?", 4f, null));
        StartQueuedClues();
    }

    private void ShowPaperClue()
    {
        if (clueSubtitle == null)
            return;

        clueNotices.Enqueue(("Is there a note tucked behind it?", 4f, null));
        StartQueuedClues();
    }

    private void ShowNewspaperClue()
    {
        clueNotices.Enqueue(("Crackdown on the trafficking of women and children... underway...", 3f, null));
        clueNotices.Enqueue(("If only the government had cracked down sooner. I still don't know why those notes were altered...", 3f, null));
        StartQueuedClues();
    }

    private void ShowNotebookClue(System.Action revealCertificate)
    {
        if (clueSubtitle == null)
        {
            revealCertificate();
            return;
        }

        if (clueNoticeTimer != null)
            StopCoroutine(clueNoticeTimer);
        clueNotices.Clear();
        clueNotices.Enqueue(("Ah! It tore?!", 2f, null));
        clueNotices.Enqueue(("Wait... This girl was born on the same day as me. And...", 3f, revealCertificate));
        clueNotices.Enqueue(("A record this important used to be filled out by hand? And someone made corrections... " +
            "That's so unprofessional. What if someone tampered with it?", 3f, null));
        clueNotices.Enqueue(("Forget it. I don't want any more trouble. I'll just finish today's work...", 2f, null));
        clueNotices.Enqueue((string.Empty, 1f, null));
        clueNotices.Enqueue(("Something feels off about the records I saw today... I'd better take a photo.", 2f, null));
        clueNoticeTimer = StartCoroutine(PlayClueNotices());
    }

    private void StartQueuedClues()
    {
        if (clueNoticeTimer == null)
            clueNoticeTimer = StartCoroutine(PlayClueNotices());
    }

    private IEnumerator PlayClueNotices()
    {
        GameObject notice = cluePanel.gameObject;
        if (!notice.activeSelf)
        {
            cluePanel.alpha = 0f;
            clueText.alpha = 0f;
            clueNoticeRect.anchoredPosition = clueRestPosition - Vector2.up * ClueLift;
            notice.SetActive(true);
        }

        do
        {
            while (clueNotices.Count > 0)
            {
                var entry = clueNotices.Dequeue();
                entry.onStart?.Invoke();
                clueSubtitle.text = entry.subtitle;
                float startAlpha = cluePanel.alpha;
                Vector2 startPosition = clueNoticeRect.anchoredPosition;
                double startedAt = Time.realtimeSinceStartupAsDouble;
                for (float elapsed = 0f; elapsed < entry.seconds;
                     elapsed = (float)(Time.realtimeSinceStartupAsDouble - startedAt))
                {
                    float enter = Mathf.SmoothStep(0f, 1f, elapsed / ClueEnterSeconds);
                    cluePanel.alpha = Mathf.Lerp(startAlpha, 1f, enter);
                    clueNoticeRect.anchoredPosition = Vector2.Lerp(startPosition, clueRestPosition, enter);
                    float textFade = Mathf.Min(elapsed, entry.seconds - elapsed) / ClueTextFadeSeconds;
                    clueText.alpha = Mathf.SmoothStep(0f, 1f, textFade);
                    yield return null;
                }

                clueText.alpha = 0f;
            }

            double exitStartedAt = Time.realtimeSinceStartupAsDouble;
            for (float elapsed = 0f; elapsed < ClueExitSeconds && clueNotices.Count == 0;
                 elapsed = (float)(Time.realtimeSinceStartupAsDouble - exitStartedAt))
            {
                float exit = Mathf.SmoothStep(0f, 1f, elapsed / ClueExitSeconds);
                cluePanel.alpha = 1f - exit;
                clueNoticeRect.anchoredPosition = clueRestPosition - Vector2.up * (ClueLift * 0.5f * exit);
                yield return null;
            }
        } while (clueNotices.Count > 0);

        notice.SetActive(false);
        clueNoticeTimer = null;
    }

    private static RectTransform FindActiveLevelRoot(RectTransform canvasRect)
    {
        for (int level = 1; level <= 5; level++)
        {
            Transform root = canvasRect.Find("Level" + level + "Root");
            if (root != null && root.gameObject.activeSelf)
            {
                return root as RectTransform;
            }
        }

        return null;
    }

    private static string GetPrefixForLevel(string rootName)
    {
        switch (rootName)
        {
            case "Level1Root":
                return "Image关卡一";
            case "Level2Root":
                return "Image关卡二";
            case "Level3Root":
                return "Image关卡三";
            case "Level4Root":
                return "Image关卡四";
            case "Level5Root":
                return "Image关卡五";
            default:
                return null;
        }
    }

    private RectTransform CreateMask(
        string objectName,
        RectTransform parent,
        int siblingIndex,
        float split,
        bool top)
    {
        GameObject mask = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(RectMask2D));
        mask.layer = parent.gameObject.layer;
        mask.transform.SetParent(parent, false);
        mask.transform.SetSiblingIndex(siblingIndex);

        RectTransform rect = mask.GetComponent<RectTransform>();
        if (top)
        {
            rect.anchorMin = new Vector2(0f, split);
            rect.anchorMax = new Vector2(1f, 1f);
        }
        else
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, split);
        }

        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void CreateDivider(RectTransform canvasRect, float split)
    {
        int lineIndex = canvasRect.childCount;
        string[] iconNames = { "Image Album", "Image Camera", "Image File Foder" };
        foreach (string iconName in iconNames)
        {
            Transform icon = canvasRect.Find(iconName);
            if (icon != null)
            {
                lineIndex = Mathf.Min(lineIndex, icon.GetSiblingIndex());
            }
        }

        GameObject root = new GameObject("DragDivider", typeof(RectTransform));
        root.layer = canvasRect.gameObject.layer;
        root.transform.SetParent(canvasRect, false);
        root.transform.SetSiblingIndex(lineIndex);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = new Vector2(canvasRect.rect.width, 4f);
        rootRect.anchoredPosition = new Vector2(0f, dividerCanvasY);

        Color red = new Color(0.92f, 0.12f, 0.08f, 0.9f);
        CreateLineImage(
            rootRect,
            "Line",
            Vector2.zero,
            new Vector2(canvasRect.rect.width, 4f),
            0f,
            red);
        CreateLineImage(
            rootRect,
            "ArrowTop",
            new Vector2(canvasRect.rect.width * 0.5f - 18f, 7f),
            new Vector2(30f, 4f),
            30f,
            red);
        CreateLineImage(
            rootRect,
            "ArrowBottom",
            new Vector2(canvasRect.rect.width * 0.5f - 18f, -7f),
            new Vector2(30f, 4f),
            -30f,
            red);
    }

    private static void CreateLineImage(
        RectTransform parent,
        string objectName,
        Vector2 position,
        Vector2 size,
        float rotation,
        Color color)
    {
        GameObject part = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        part.layer = parent.gameObject.layer;
        part.transform.SetParent(parent, false);

        RectTransform rect = part.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);

        Image image = part.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
