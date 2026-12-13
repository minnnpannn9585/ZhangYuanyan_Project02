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
    private const float ClueEnterSeconds = 0.32f;
    private const float ClueExitSeconds = 0.26f;
    private const float ClueTextFadeSeconds = 0.31f;
    private const float ClueTextGapSeconds = 0.12f;
    private const float ClueLift = 10f;
    private const string MoneySummary = "There’s a faint smell of baijiu on the money, and the surface is a little sticky.";
    [SerializeField] private float dividerCanvasY = 230f;
    [SerializeField] private float largeScale = 2f;
    [SerializeField] private string levelOnePrefix = "Image关卡一";
    [SerializeField] private bool showDividerGuide = false;

    private bool initialized;
    [System.Serializable]
    private sealed class DeskSnapshot
    {
        public List<DragFoldItem.SavedProp> props = new List<DragFoldItem.SavedProp>();
    }

    private readonly Dictionary<string, DragFoldItem> savedItems = new Dictionary<string, DragFoldItem>();
    private readonly HashSet<DragFoldItem> examinedItems = new HashSet<DragFoldItem>();
    private string deskKey;
    private string lastSnapshot;
    private float nextSnapshotTime;
    private bool suppressCheckpoint;
    private readonly List<Sprite> framedArtwork = new List<Sprite>();
    private Text clueSubtitle;
    private CanvasGroup cluePanel;
    private CanvasGroup clueText;
    private RectTransform clueNoticeRect;
    private Vector2 clueRestPosition;
    private Coroutine clueNoticeTimer;
    private readonly Queue<(string subtitle, float seconds, System.Func<IEnumerator> before)> clueNotices =
        new Queue<(string, float, System.Func<IEnumerator>)>();
    public RectTransform LowerDesk { get; private set; }

    [System.Serializable]
    internal sealed class Sounds
    {
        public AudioSource paper;
        public AudioSource calendarSwipe;
        public AudioSource calendarTurn;
        public AudioSource vanDocuments;
        public AudioSource familyPhotoToFront;
        public AudioSource familyPhotoToBack;
        public AudioSource ledgerOpen;
        public AudioSource ledgerClose;
        public AudioSource knifeToggle;
        public AudioSource laserToggle;
        public AudioSource caseToggle;
        public AudioSource hospitalWorkbookDrag;
        public AudioSource newspaperDrag;
        public AudioSource waterBottleDrag;
        public AudioSource locketDrag;
        public AudioSource sugarFreeDrinkDrag;
        public AudioSource betelNutShake;
        public AudioSource dailyNutsShake;
        public AudioSource snackDrag;
        public AudioSource bankCardDrag;
        public AudioSource locketPhotoFlip;
        public AudioSource levelOneKeysDrag;
        public AudioSource levelFiveKeysDrag;
    }

    internal void Initialize(GameObject clueNoticePrefab, Sounds sounds)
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
        deskKey = LevelRunState.DeskKey(LevelProgress.SelectedLevel);

        RectTransform levelRoot = FindActiveLevelRoot(canvasRect);
        if (levelRoot == null)
        {
            levelRoot = canvasRect;
        }

        bool levelOne = levelRoot.name == "Level1Root";
        bool levelTwo = levelRoot.name == "Level2Root";
        bool levelThree = levelRoot.name == "Level3Root";
        bool levelFour = levelRoot.name == "Level4Root";
        bool levelFive = levelRoot.name == "Level5Root";
        CigaretteCaseClue cigaretteCase = levelTwo ? GetComponent<CigaretteCaseClue>() : null;
        Image closedCase = cigaretteCase != null ? cigaretteCase.FindOrCreateClosedCase(levelRoot) : null;
        if ((levelOne || levelTwo || levelThree || levelFour || levelFive) && clueNoticePrefab != null)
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
            FrameEnglishArtwork(image);
            if (key == "关卡一 合照1-1" || key == "关卡四 折叠刀打开" || key == "关卡五 存折1-1" ||
                key == "关卡五 创口贴1-1" || key == "关卡五 项链1-1" ||
                key == "关卡五 项链照片正面" || key == "关卡五 项链照片反面")
            {
                imagesByName[key] = image;
                image.gameObject.SetActive(false);
                continue;
            }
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

        imagesByName.TryGetValue("关卡四 营业册", out Image ledgerCover);
        imagesByName.TryGetValue("关卡四 营业册翻页", out Image ledgerSpread);
        imagesByName.TryGetValue("关卡四 面包车报废申请单", out Image vanForm);
        imagesByName.TryGetValue("关卡四 面包车照片", out Image vanPhoto);
        bool hasLedgerClue = levelFour && ledgerCover != null && ledgerSpread != null && vanForm != null && vanPhoto != null;
        if (hasLedgerClue)
        {
            props.Remove(ledgerSpread.rectTransform);
            props.Remove(vanForm.rectTransform);
            props.Remove(vanPhoto.rectTransform);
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

        var unexaminedProps = new HashSet<DragFoldItem>();
        DragFoldItem ledgerItem = null;
        StoreLedgerClue ledgerClue = null;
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

            switch (prop.name)
            {
                case "关卡一 钥匙" when levelOne:
                    item.SetDragSound(sounds.levelOneKeysDrag);
                    break;
                case "关卡五钥匙扣 5" when levelFive:
                    item.SetDragSound(sounds.levelFiveKeysDrag);
                    break;
                case "关卡一 医院牛皮工作册" when levelOne:
                case "关卡一 医院牛皮工作册1" when levelOne:
                    item.SetDragSound(sounds.hospitalWorkbookDrag);
                    break;
                case "关卡二 水壶" when levelTwo:
                    item.SetDragSound(sounds.waterBottleDrag);
                    break;
                case "关卡三 报纸" when levelThree:
                    item.SetDragSound(sounds.newspaperDrag);
                    break;
                case "关卡四 无糖饮料" when levelFour:
                    item.SetDragSound(sounds.sugarFreeDrinkDrag);
                    break;
                case "关卡四 槟榔" when levelFour:
                    item.SetDragSound(sounds.snackDrag, sounds.betelNutShake);
                    break;
                case "关卡五 坚果零食" when levelFive:
                    item.SetDragSound(sounds.snackDrag, sounds.dailyNutsShake);
                    break;
                case "关卡五 银行卡" when levelFive:
                    item.SetDragSound(sounds.bankCardDrag);
                    break;
                case "关卡五 项链1" when levelFive:
                    item.SetDragSound(sounds.locketDrag);
                    break;
            }

            string id = prop.name;
            for (int copy = 2; savedItems.ContainsKey(id); copy++)
                id = prop.name + "#" + copy;
            savedItems.Add(id, item);
            item.DraggedBelowFold += () => examinedItems.Add(item);

            switch (prop.name)
            {
                case "关卡一 合照" when levelOne:
                    item.DraggedBelowFold += () => sounds.paper?.Play();
                    break;
                case "关卡三 病例" when levelThree:
                case "关卡三 挂号单" when levelThree:
                case "关卡五 存折1" when levelFive:
                    item.DraggedBelowFold += () => sounds.paper?.Play();
                    item.DraggedAboveFold += () => sounds.paper?.Play();
                    break;
            }

            if (levelOne && prop.name == "关卡一 合照" && imagesByName.TryGetValue("关卡一 合照1-1", out Image photoBack))
                item.LowerImage.gameObject.AddComponent<FamilyPhotoClue>().Initialize(item, LowerDesk,
                    photoBack.sprite, ShowFamilyPhotoFront, ShowFamilyPhotoBack,
                    sounds.familyPhotoToFront, sounds.familyPhotoToBack);
            if (levelThree && prop.name == "关卡三 挂号单")
            {
                Rect receiptArt = Rect.MinMaxRect(0.407f, 0.25f, 0.60f, 0.705f);
                DeskPropArt.HitArea(image, receiptArt);
                DeskPropArt.HitArea(item.LowerImage, receiptArt);
                item.DraggedBelowFold += ShowBankQueueTicket;
            }
            if (levelFour && prop.name == "关卡四 折叠刀关闭" && imagesByName.TryGetValue("关卡四 折叠刀打开", out Image openKnife))
                item.LowerImage.gameObject.AddComponent<FoldingKnifeClue>()
                    .Initialize(item, openKnife.sprite, ShowFoldingKnife, sounds.knifeToggle);
            if (levelFive)
                InitializeLevelFiveArtwork(item, image, imagesByName, sounds.locketPhotoFlip);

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
                item.AddCounterfeitPenLight(ShowCounterfeitPenClue, sounds.laserToggle);
            if (image == closedCase && closedCase != null)
                cigaretteCase.Initialize(item, item.LowerImage, LowerDesk, ShowPaperClue,
                    sounds.paper, sounds.calendarSwipe, sounds.calendarTurn, sounds.caseToggle);
            if (hasNotebookClue && image == notebook)
                gameObject.AddComponent<NotebookClue>().Initialize(item, notebookCorner,
                    deathCertificate, LowerDesk, ShowNotebookClue, sounds.paper);
            if (levelFive && prop.name == "关卡五 布钱包" && clueSubtitle != null)
                item.DraggedBelowFold += ShowCoinPurseClue;
            if (levelFive && prop.name == "关卡五 车票")
            {
                Sprite ticketArtwork = Resources.Load<Sprite>("Level5SingleTrainTicket");
                if (ticketArtwork != null)
                    item.LowerImage.gameObject.AddComponent<TrainTicketClue>().Initialize(item, LowerDesk,
                        ticketArtwork, ShowTrainTicketClue, sounds.paper);
            }
            if (hasLedgerClue)
            {
                if (image == ledgerCover)
                    ledgerItem = item;
                if (prop.gameObject.activeSelf && canvasRect.InverseTransformPoint(prop.position).y >= dividerCanvasY)
                {
                    unexaminedProps.Add(item);
                    item.DraggedBelowFold += () =>
                    {
                        if (unexaminedProps.Remove(item) && unexaminedProps.Count == 0)
                            ledgerClue.AnnounceAllProps();
                    };
                }
            }
        }

        if (ledgerItem != null)
        {
            ledgerClue = gameObject.AddComponent<StoreLedgerClue>();
            ledgerClue.Initialize(ledgerItem, LowerDesk, ledgerSpread, vanForm, vanPhoto, ShowLedgerClue,
                sounds.vanDocuments, sounds.ledgerOpen, sounds.ledgerClose);
        }

        RestoreDesk(unexaminedProps);
        if (showDividerGuide)
        {
            CreateDivider(canvasRect, split);
        }
    }

    private void RestoreDesk(HashSet<DragFoldItem> unexaminedProps)
    {
        lastSnapshot = PlayerPrefs.GetString(deskKey);
        if (string.IsNullOrEmpty(lastSnapshot))
            return;
        try
        {
            DeskSnapshot snapshot = JsonUtility.FromJson<DeskSnapshot>(lastSnapshot);
            if (snapshot?.props == null)
                return;
            foreach (DragFoldItem.SavedProp prop in snapshot.props)
            {
                if (prop == null || !savedItems.TryGetValue(prop.id, out DragFoldItem item))
                    continue;
                item.Restore(prop);
                if ((prop.flags & ExaminedFlag) != 0)
                {
                    examinedItems.Add(item);
                    unexaminedProps.Remove(item);
                }
            }
        }
        catch (System.ArgumentException)
        {
            Debug.LogWarning("Could not read the saved desk layout.");
        }
    }

    private const int ExaminedFlag = 1 << 30;

    internal void SaveDesk()
    {
        if (string.IsNullOrEmpty(deskKey) || suppressCheckpoint)
            return;
        var snapshot = new DeskSnapshot();
        foreach (var pair in savedItems)
        {
            if (pair.Value.HasMoved)
            {
                DragFoldItem.SavedProp prop = pair.Value.Capture(pair.Key);
                if (examinedItems.Contains(pair.Value))
                    prop.flags |= ExaminedFlag;
                snapshot.props.Add(prop);
            }
        }
        string json = JsonUtility.ToJson(snapshot);
        if (json == lastSnapshot)
            return;
        lastSnapshot = json;
        PlayerPrefs.SetString(deskKey, json);
        PlayerPrefs.Save();
    }

    internal void DiscardDesk()
    {
        suppressCheckpoint = true;
        if (!string.IsNullOrEmpty(deskKey))
        {
            PlayerPrefs.DeleteKey(deskKey);
            PlayerPrefs.Save();
        }
    }

    private void LateUpdate()
    {
        if (Input.GetMouseButtonUp(0) || (!Input.GetMouseButton(0) && Time.unscaledTime >= nextSnapshotTime))
        {
            nextSnapshotTime = Time.unscaledTime + 0.75f;
            SaveDesk();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SaveDesk();
    }

    private void OnApplicationQuit() => SaveDesk();

    private void FrameEnglishArtwork(Image image)
    {
        Sprite source = image.sprite;
        if (source == null)
            return;

        // The new layout exports contain canvas margins. Crop them in sprite space
        // so the authored desk placement and the gesture hit areas still line up.
        Rect frame;
        switch (source.name)
        {
            case "报纸":
                frame = Rect.MinMaxRect(0.302f, 0.303f, 0.603f, 0.827f);
                break;
            case "车票":
                frame = Rect.MinMaxRect(0.210f, 0.036f, 0.744f, 0.973f);
                break;
            case "医院病历门诊":
                frame = Rect.MinMaxRect(0.277f, 0.132f, 0.725f, 0.935f);
                break;
            case "0ccef913637a88249022ab902fddcbdb.jpg-1":
                frame = Rect.MinMaxRect(0.227f, 0f, 0.775f, 1f);
                break;
            default:
                return;
        }

        Sprite framed = DeskPropArt.Crop(source, frame);
        framed.name = source.name;
        image.sprite = framed;
        framedArtwork.Add(framed);
    }

    private void OnDestroy()
    {
        foreach (Sprite sprite in framedArtwork)
            Destroy(sprite);
    }

    private void InitializeLevelFiveArtwork(DragFoldItem item, Image image, Dictionary<string, Image> props,
        AudioSource locketPhotoFlipSound)
    {
        Image lower = item.LowerImage;
        switch (image.name)
        {
            case "关卡五 存折1" when props.TryGetValue("关卡五 存折1-1", out Image passbook):
                lower.sprite = passbook.sprite;
                lower.rectTransform.sizeDelta = passbook.rectTransform.rect.size / largeScale;
                Coroutine passbookNotice = null;
                item.DraggedBelowFold += () =>
                {
                    if (passbookNotice != null)
                        StopCoroutine(passbookNotice);
                    passbookNotice = StartCoroutine(ShowPassbookAfterDelay(item));
                };
                break;
            case "关卡五 创口贴" when props.TryGetValue("关卡五 创口贴1-1", out Image bandages):
                lower.gameObject.AddComponent<DeskInsertClue>().InitializeBandages(item, LowerDesk, bandages);
                break;
            case "关卡五 项链1" when props.TryGetValue("关卡五 项链1-1", out Image locket) &&
                props.TryGetValue("关卡五 项链照片正面", out Image portrait) &&
                props.TryGetValue("关卡五 项链照片反面", out Image reverse):
                lower.sprite = locket.sprite;
                lower.gameObject.AddComponent<DeskInsertClue>().InitializeLocket(item, LowerDesk, locket,
                    portrait, reverse.sprite, ShowLocket, ShowLocketPhotoBack, locketPhotoFlipSound);
                break;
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
        if (!LevelRunState.TryStartClue(subtitle))
            return;

        clueNotices.Enqueue((subtitle, ClueNoticeSeconds, null));
        StartQueuedClues();
    }

    private void ShowMoneyClue()
    {
        if (!LevelRunState.TryStartClue(nameof(ShowMoneyClue)))
            return;

        clueNotices.Enqueue(("Ugh... What is this? It's sticky...", 2f, null));
        clueNotices.Enqueue(("(I waft the scent toward my nose.)", 1f, null));
        clueNotices.Enqueue(("It smells like baijiu...", 3f, null));
        clueNotices.Enqueue((MoneySummary, 3f, null));
        StartQueuedClues();
    }

    private void ShowCounterfeitPenClue()
    {
        if (clueSubtitle == null || !LevelRunState.TryStartClue(nameof(ShowCounterfeitPenClue)))
            return;

        clueNotices.Enqueue(("Huh... A UV detector? People still use these to spot counterfeit bills?", 4f, null));
        StartQueuedClues();
    }

    private void ShowPaperClue()
    {
        if (clueSubtitle == null || !LevelRunState.TryStartClue(nameof(ShowPaperClue)))
            return;

        clueNotices.Enqueue(("Is there a note tucked behind it?", 4f, null));
        StartQueuedClues();
    }

    private void ShowNewspaperClue()
    {
        if (!LevelRunState.TryStartClue(nameof(ShowNewspaperClue)))
            return;

        clueNotices.Enqueue(("Crackdown on the trafficking of women and children... underway...", 4f, null));
        clueNotices.Enqueue(("If only the government had cracked down sooner. I still don't know why those notes were altered...", 5f, null));
        StartQueuedClues();
    }

    private void ShowFamilyPhotoFront(System.Action finished)
    {
        if (!TryStartPropNotice(nameof(ShowFamilyPhotoFront)))
        {
            finished();
            return;
        }

        clueNotices.Enqueue(("Huh... The baby's swaddle looks like the towel I had as a kid. I think it's the same pattern... So cute.", 5f, null));
        clueNotices.Enqueue((string.Empty, 0f, () => FinishPhotoIntro(finished)));
        StartQueuedClues();
    }

    private static IEnumerator FinishPhotoIntro(System.Action finished)
    {
        finished();
        yield break;
    }

    private void ShowFamilyPhotoBack()
    {
        if (TryStartPropNotice(nameof(ShowFamilyPhotoBack)))
            StartCoroutine(ShowDatedPhoto());
    }

    private IEnumerator ShowDatedPhoto()
    {
        yield return new WaitForSecondsRealtime(2f);
        clueNotices.Enqueue(("Spring... This photo is so old. It was taken the year I was born.", 4f, null));
        StartQueuedClues();
    }

    private void ShowBankQueueTicket()
    {
        if (TryStartPropNotice(nameof(ShowBankQueueTicket)))
        {
            clueNotices.Enqueue(("It's a queue ticket from a bank.", 3f, null));
            StartQueuedClues();
        }
    }

    private void ShowFoldingKnife()
    {
        if (!TryStartPropNotice(nameof(ShowFoldingKnife)))
            return;

        clueNotices.Enqueue(("A folding knife?", 2f, null));
        clueNotices.Enqueue(("What kind of person carries a folding knife around?", 4f, null));
        StartQueuedClues();
    }

    private void ShowLocket()
    {
        if (TryStartPropNotice(nameof(ShowLocket)))
        {
            clueNotices.Enqueue(("There's a photo in the locket!", 3f, null));
            StartQueuedClues();
        }
    }

    private IEnumerator ShowPassbookAfterDelay(DragFoldItem item)
    {
        yield return new WaitForSecondsRealtime(3f);
        if (item.IsBelowFold && TryStartPropNotice(nameof(ShowPassbookAfterDelay)))
        {
            clueNotices.Enqueue(("The last transfer was in April 2011... It wasn't for much.", 4f, null));
            StartQueuedClues();
        }
    }

    private void ShowLocketPhotoBack()
    {
        if (TryStartPropNotice(nameof(ShowLocketPhotoBack)))
        {
            clueNotices.Enqueue(("That name! And this date...?", 4f, null));
            StartQueuedClues();
        }
    }

    private bool TryStartPropNotice(string key) => clueSubtitle != null && LevelRunState.TryStartClue(key);

    private void ShowCoinPurseClue()
    {
        if (!LevelRunState.TryStartClue(nameof(ShowCoinPurseClue)))
            return;

        clueNotices.Enqueue(("This coin purse... This coin purse... The fabric... Why does it feel so much like the towel I had as a kid?", 5f, null));
        clueNotices.Enqueue(("Wait... It was in that group photo from the first bag... That photo...", 4f, null));
        StartQueuedClues();
    }

    private void ShowTrainTicketClue()
    {
        if (clueSubtitle == null || !LevelRunState.TryStartClue(nameof(ShowTrainTicketClue)))
            return;

        clueNotices.Enqueue(("Tickets to nearby cities?", 4f, null));
        clueNotices.Enqueue(("...Tickets into the city... One, two, three... four...", 4f, null));
        clueNotices.Enqueue(("Why do they lead to Mom and Dad's place...?", 4f, null));
        StartQueuedClues();
    }

    private void ShowLedgerClue(StoreLedgerClue.Dialogue dialogue)
    {
        if (clueSubtitle == null || !LevelRunState.TryStartClue(nameof(StoreLedgerClue) + "." + dialogue))
            return;

        switch (dialogue)
        {
            case StoreLedgerClue.Dialogue.Ledger:
                clueNotices.Enqueue(("At the bottom of the page on the left...", 4f, null));
                clueNotices.Enqueue(("June 14, 1996... Isn't that around the same date as that IOU?", 4f, null));
                break;
            case StoreLedgerClue.Dialogue.RightPage:
                clueNotices.Enqueue(("Six hundred yuan was a lot of money back then... What could they have been hauling to charge so much?", 4f, null));
                clueNotices.Enqueue(("Only two days apart, I think... What happened in those two days?", 4f, null));
                break;
            case StoreLedgerClue.Dialogue.Form:
                clueNotices.Enqueue(("2008... Wasn't that the year of the crackdown on trafficking?", 4f, null));
                clueNotices.Enqueue(("Why do so many clues point to those years? Why was this van scrapped in 2008?", 4f, null));
                break;
            case StoreLedgerClue.Dialogue.Photo:
                clueNotices.Enqueue(("Actually, this van... It doesn't look old enough to scrap.", 3f, null));
                break;
            case StoreLedgerClue.Dialogue.AllProps:
                clueNotices.Enqueue(("The van's scrapping form... June 15, 1995... Wait. Something must have happened. I need to record this!", 5f, null));
                break;
        }

        StartQueuedClues();
    }

    private void ShowNotebookClue(System.Func<IEnumerator> revealCertificate)
    {
        if (clueSubtitle == null || !LevelRunState.TryStartClue(nameof(ShowNotebookClue)))
        {
            StartCoroutine(revealCertificate());
            return;
        }

        clueNotices.Enqueue(("Ah! It tore?!", 4f, null));
        clueNotices.Enqueue(("Wait... This girl was born on the same day as me. And...", 4f, revealCertificate));
        clueNotices.Enqueue(("A record this important used to be filled out by hand? And someone made corrections... " +
            "That's so unprofessional. What if someone tampered with it?", 5f, null));
        clueNotices.Enqueue(("Forget it. I don't want any more trouble. I'll just finish today's work...", 4f, null));
        clueNotices.Enqueue((string.Empty, 1f, null));
        clueNotices.Enqueue(("Something feels off about the records I saw today... I'd better take a photo.", 5f, null));
        StartQueuedClues();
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
                if (entry.before != null)
                {
                    clueSubtitle.text = string.Empty;
                    yield return entry.before();
                }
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
                if (entry.subtitle.Length > 0 && clueNotices.Count > 0 &&
                    clueNotices.Peek().subtitle.Length > 0 && clueNotices.Peek().before == null)
                    yield return new WaitForSecondsRealtime(ClueTextGapSeconds);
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
