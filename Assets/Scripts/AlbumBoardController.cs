using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AlbumBoardController : MonoBehaviour
{
    private const int Columns = 4;
    private const int Rows = 3;
    private const float SlideSeconds = 0.45f;
    private const float DimOpacity = 0.56f;
    private const string BoardLayoutKey = "AlbumBoard.Layout";
    private static readonly Vector2 BoardDesignSize = new Vector2(1920f, 1080f);
    private static readonly Vector2 CardSize = new Vector2(174f, 118f);
    private static readonly Vector2 PinOffset = new Vector2(0f, CardSize.y * 0.5f + 5f);
    private static readonly Color ThreadColor = new Color(0.65f, 0.06f, 0.09f);
    private static readonly Dictionary<string, Vector2> PinnedPhotos = new Dictionary<string, Vector2>();
    private static readonly List<(string From, string To)> Connections = new List<(string, string)>();
    private static bool guideCompleted;
    private static int boardRows = Rows;

    [Serializable]
    private sealed class BoardLayout
    {
        public int RowCount;
        public bool Guided;
        public List<string> Candidates = new List<string>();
        public List<string> Order = new List<string>();
        public List<SavedPhoto> Photos = new List<SavedPhoto>();
        public List<SavedConnection> Links = new List<SavedConnection>();
    }

    [Serializable]
    private struct SavedPhoto
    {
        public string Path;
        public Vector2 Position;
    }

    [Serializable]
    private struct SavedConnection
    {
        public string From;
        public string To;
    }

    [SerializeField] private Image boardIcon;
    private RectTransform boardIconArtwork;
    private bool boardIconHovered;
    private bool boardIconPressed;
    [SerializeField] private RectTransform boardOverlay;
    [SerializeField] private RectTransform evidenceArea;
    [SerializeField] private Image backdrop;
    [SerializeField] private Button connectButton;
    [SerializeField] private Text connectLabel;
    [SerializeField] private RectTransform removeDropZone;
    [SerializeField] private Sprite confirmSprite;
    [SerializeField] private GameObject guide;
    [SerializeField] private Text guideSubtitle;
    private DialogueTypingAudio guideTypingAudio;
    private DialogueAdvancePrompt guideAdvancePrompt;
    private bool guideReadyForBoard;
    private const string SelectionGuideLine =
        "Hold Shift and click to select one or more photos. Press E to send them to the Display Board. Click a selected photo again to deselect it.";
    [SerializeField] private TutorialTip tip;

    private readonly Dictionary<string, RectTransform> cards = new Dictionary<string, RectTransform>();
    private readonly List<BoardThread> threadViews = new List<BoardThread>();
    private readonly List<Text> photoNumbers = new List<Text>();

    private readonly List<string> numberedPhotos = new List<string>();
    private RectTransform threadLayer;
    private RectTransform threadProjectionLayer;
    private RectTransform numberLayer;
    private AlbumSceneController album;
    private RectTransform draggedCard;
    private Vector2 dragOffset;
    private BoardThread previewThread;
    private bool connecting;
    private bool transitioning;
    private GameObject guideInputShield;
    private BoardToolArtwork connectArtwork;
    private BoardToolArtwork trashArtwork;
    private float connectClickedAt = float.NegativeInfinity;
    private float trashOpenUntil;
    private float trashOpening;
    private bool draggingOverTrash;
    private Button confirmButton;
    private RectTransform confirmArtwork;
    private bool confirming;
    private Coroutine limitNotice;
    private Text notice;

    private bool IsOpen => boardOverlay.gameObject.activeSelf;
    private bool ShouldPlayGuide => !AlbumSceneController.OpenedFromLevelSelect && !FinalInvestigation.Active &&
        TutorialDialogueIntro.WaitingForBoardReturn && !guideCompleted;
    public bool BlocksAlbumInput => ShouldPlayGuide || IsOpen;
    internal Font ToolFont => connectLabel.font;
    private float CardScale => Mathf.Clamp((evidenceArea.rect.height / boardRows - 10f) / CardSize.y, 0.16f, 1.27f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        PinnedPhotos.Clear();
        Connections.Clear();
        CandidatePhotos.Clear();
        InvestigationOrder.Clear();
        guidedLayout = false;
        guideCompleted = false;
        boardRows = Rows;
    }

    internal static void BeginNewBoard()
    {
        ResetSession();
        PlayerPrefs.DeleteKey(BoardLayoutKey);
    }

    private void Awake()
    {
        LoadBoardLayout();
        boardOverlay.gameObject.SetActive(false);
        backdrop.gameObject.SetActive(false);
        guide.SetActive(false);
        tip.Hide();
        ConfigureAlbumNavigation();
        ConfigureBoardIcon();
        connectArtwork = ConfigureBoardTool(connectButton.image, connectLabel, false);
        connectButton.transition = Selectable.Transition.None;
        connectButton.onClick.AddListener(ToggleConnectMode);

        Image trashImage = removeDropZone.GetComponent<Image>();
        trashArtwork = ConfigureBoardTool(trashImage, removeDropZone.GetComponentInChildren<Text>(), true);
        Button trashButton = removeDropZone.gameObject.AddComponent<Button>();
        trashButton.targetGraphic = trashImage;
        trashButton.navigation = new Navigation { mode = Navigation.Mode.None };
        trashButton.transition = Selectable.Transition.None;
        trashImage.raycastTarget = true;
        trashButton.onClick.AddListener(PopTrashLid);

        Button dismiss = backdrop.gameObject.AddComponent<Button>();
        dismiss.targetGraphic = backdrop;
        dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
        dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(CloseBoard);

        threadProjectionLayer = CreateThreadLayer("Red Thread Shadows");
        threadProjectionLayer.SetAsFirstSibling();
        threadLayer = CreateThreadLayer("Red Threads");
        numberLayer = CreateThreadLayer("Investigation Numbers");
        CreateConfirmButton();
    }

    private void ConfigureBoardIcon()
    {
        // Keep the pointer hit area fixed while the artwork moves.
        var artworkObject = new GameObject("Artwork", typeof(RectTransform), typeof(Image));
        artworkObject.layer = boardIcon.gameObject.layer;
        Image artwork = artworkObject.GetComponent<Image>();
        artwork.sprite = boardIcon.sprite;
        artwork.color = boardIcon.color;
        artwork.preserveAspect = boardIcon.preserveAspect;
        artwork.raycastTarget = false;
        boardIconArtwork = artwork.rectTransform;
        boardIconArtwork.SetParent(boardIcon.rectTransform, false);
        boardIconArtwork.anchorMin = Vector2.zero;
        boardIconArtwork.anchorMax = Vector2.one;
        boardIconArtwork.offsetMin = boardIconArtwork.offsetMax = Vector2.zero;
        boardIcon.color = Color.clear;

        Button button = boardIcon.GetComponent<Button>();
        if (button == null)
            button = boardIcon.gameObject.AddComponent<Button>();

        button.targetGraphic = boardIcon;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(OpenBoard);

        var pointer = boardIcon.gameObject.AddComponent<EventTrigger>();
        BindPointer(EventTriggerType.PointerEnter, _ => boardIconHovered = true);
        BindPointer(EventTriggerType.PointerExit, _ => boardIconHovered = false);
        BindPointer(EventTriggerType.PointerDown, data =>
        {
            if (data.button == PointerEventData.InputButton.Left)
                boardIconPressed = true;
        });
        BindPointer(EventTriggerType.PointerUp, data =>
        {
            if (data.button == PointerEventData.InputButton.Left)
                boardIconPressed = false;
        });

        void BindPointer(EventTriggerType type, Action<PointerEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => action((PointerEventData)data));
            pointer.triggers.Add(entry);
        }
    }

    private void ConfigureAlbumNavigation()
    {
        Transform canvas = boardIcon.transform.parent;
        canvas.Find("delete")?.gameObject.SetActive(false);
        canvas.Find("select")?.gameObject.SetActive(false);
        canvas.Find("ESC")?.gameObject.SetActive(false);
    }

    private void CreateConfirmButton()
    {
        var hit = new GameObject("Confire", typeof(RectTransform), typeof(Image), typeof(Button))
            .GetComponent<Image>();
        RectTransform rect = hit.rectTransform;
        rect.SetParent(boardOverlay, false);
        Vector2 center = (connectButton.image.rectTransform.anchoredPosition + removeDropZone.anchoredPosition) * 0.5f;
        rect.anchoredPosition = center;
        rect.sizeDelta = new Vector2(230f, 108f);
        hit.color = Color.clear;
        hit.raycastTarget = true;

        var art = new GameObject("Artwork", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        confirmArtwork = art.rectTransform;
        confirmArtwork.SetParent(rect, false);
        confirmArtwork.sizeDelta = new Vector2(205f, 96f);
        art.texture = confirmSprite.texture;
        art.uvRect = Rect.MinMaxRect(0.35f, 0.22f, 0.81f, 0.60f);
        art.raycastTarget = false;
        confirmButton = hit.GetComponent<Button>();
        confirmButton.targetGraphic = art;
        confirmButton.navigation = new Navigation { mode = Navigation.Mode.None };
        confirmButton.onClick.AddListener(Confirm);

        Text label = Instantiate(connectLabel, confirmArtwork, false);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0.28f, 0.29f);
        labelRect.anchorMax = new Vector2(0.93f, 0.65f);
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        label.text = "Confirm";
        label.color = Color.white;
        label.raycastTarget = false;
        confirmButton.gameObject.SetActive(false);
    }

    private void RefreshConfirm()
    {
        bool show = IsOpen && InvestigationComplete;
        confirmButton.interactable = show && !transitioning && !confirming;
        confirmButton.gameObject.SetActive(show);
        if (show)
            confirmButton.transform.SetAsLastSibling();
        if (confirmButton.interactable && FinalInvestigation.MarkConfirmSeen())
            StartCoroutine(ShakeConfirm());
    }

    private IEnumerator ShakeConfirm()
    {
        const float duration = 1f;
        for (float elapsed = 0f; elapsed < duration && confirmArtwork.gameObject.activeInHierarchy; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            float wave = Mathf.Sin(t * Mathf.PI * 7f) * (1f - t);
            confirmArtwork.anchoredPosition = Vector2.right * (16f * wave);
            confirmArtwork.localRotation = Quaternion.Euler(0f, 0f, 9f * wave);
            yield return null;
        }
        confirmArtwork.anchoredPosition = Vector2.zero;
        confirmArtwork.localRotation = Quaternion.identity;
    }

    private void Confirm()
    {
        if (confirming || transitioning || draggedCard != null || candidateDrag != null || !IsOpen || !InvestigationComplete)
            return;

        confirming = true;
        RefreshConfirm();
        StartCoroutine(RevealSolution());
    }

    private IEnumerator RevealSolution()
    {
        for (int i = 0; i < InvestigationOrder.Count; i++)
        {
            FlashPin(InvestigationOrder[i]);
            if (i > 0)
                threadViews[i - 1].Tug();
            yield return new WaitForSecondsRealtime(0.12f);
        }

        FinalInvestigation.PlayDialogue(transform, new[] { "What... so that's what really happened..." }, null, () =>
        {
            if (SceneFade.TryLoadScene(FinalInvestigation.EndingScene, 0.6f, 0.7f))
            {
                FinalInvestigation.Finish();
                return;
            }

            confirming = false;
            RefreshConfirm();
        });
    }

    private void ShowAlbumNotice(string message)
    {
        if (limitNotice != null)
            StopCoroutine(limitNotice);
        if (notice != null)
            Destroy(notice.transform.parent.gameObject);

        notice = FeatheredNotice.Create(boardIcon.transform.parent, "Investigation Notice", new Vector2(670f, 62f),
            Vector2.zero, ToolFont);
        notice.text = message;
        limitNotice = StartCoroutine(SlideNotice((RectTransform)notice.transform.parent));
    }

    private IEnumerator SlideNotice(RectTransform rect)
    {
        Vector2 rest = rect.anchoredPosition;
        var opacity = rect.gameObject.AddComponent<CanvasGroup>();
        for (float elapsed = 0f; elapsed < 2.65f; elapsed += Time.unscaledDeltaTime)
        {
            float entry = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.30f));
            rect.anchoredPosition = rest - Vector2.up * (28f * (1f - entry));
            opacity.alpha = entry * Mathf.Clamp01((2.65f - elapsed) / 0.32f);
            yield return null;
        }
        Destroy(rect.gameObject);
        notice = null;
        limitNotice = null;
    }

    private static BoardToolArtwork ConfigureBoardTool(Image image, Text label, bool trash)
    {
        Sprite art = image.sprite;
        if (art == null)
        {
            return null;
        }

        image.rectTransform.sizeDelta = trash ? new Vector2(205f, 128.4f) : new Vector2(205f, 85.9f);
        image.sprite = null;
        image.color = Color.clear;

        var artwork = new GameObject("Artwork", typeof(RectTransform), typeof(BoardToolArtwork))
            .GetComponent<BoardToolArtwork>();
        artwork.transform.SetParent(image.transform, false);
        artwork.transform.SetAsFirstSibling();
        artwork.rectTransform.anchorMin = Vector2.zero;
        artwork.rectTransform.anchorMax = Vector2.one;
        artwork.rectTransform.sizeDelta = Vector2.zero;
        artwork.Initialize(art, trash);

        RectTransform labelRect = label.rectTransform;
        labelRect.SetParent(artwork.rectTransform, false);
        labelRect.anchorMin = new Vector2(trash ? 0.41f : 0.40f, trash ? 0.17f : 0.31f);
        labelRect.anchorMax = new Vector2(trash ? 0.91f : 0.90f, trash ? 0.43f : 0.73f);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = 25;
        return artwork;
    }

    private void Update()
    {
        float iconDepth = boardIconHovered ? (boardIconPressed ? 4f : 2f) : 0f;
        boardIconArtwork.anchoredPosition = Vector2.MoveTowards(
            boardIconArtwork.anchoredPosition, Vector2.down * iconDepth, Time.unscaledDeltaTime * 48f);

        if (!IsOpen)
        {
            return;
        }

        FitBoardToViewport();
        UpdateGuidedPins();
        UpdateHangingPhotos();

        if (connectArtwork != null)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - connectClickedAt) / 0.32f);
            float bump = Mathf.Sin(t * Mathf.PI);
            connectArtwork.rectTransform.localScale = Vector3.one * (1f + 0.09f * bump);
            connectArtwork.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f * bump);
        }

        if (trashArtwork != null)
        {
            float target = draggingOverTrash || Time.unscaledTime < trashOpenUntil ? 1f : 0f;
            trashOpening = Mathf.MoveTowards(trashOpening, target, Time.unscaledDeltaTime * 8f);
            trashArtwork.SetOpening(Mathf.SmoothStep(0f, 1f, trashOpening));
        }
    }

    private void RefreshEvidenceNumbers()
    {
        numberLayer.SetAsLastSibling();
        numberedPhotos.Clear();
        if (FinalInvestigation.Active)
            numberedPhotos.AddRange(InvestigationOrder);

        ResizeNumbers(photoNumbers, numberedPhotos.Count, Color.white);
    }

    private void ResizeNumbers(List<Text> numbers, int count, Color color)
    {
        while (numbers.Count < count)
        {
            var label = new GameObject("Number", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            RectTransform rect = label.rectTransform;
            rect.SetParent(numberLayer, false);
            rect.sizeDelta = new Vector2(38f, 28f);
            label.text = (numbers.Count + 1).ToString();
            label.font = ToolFont;
            label.fontSize = 20;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            label.GetComponent<Outline>().effectColor = new Color(0.12f, 0.07f, 0.055f, 0.95f);
            numbers.Add(label);
        }
        for (int i = 0; i < numbers.Count; i++)
            numbers[i].gameObject.SetActive(i < count);
    }

    private void PopTrashLid()
    {
        if (!transitioning)
        {
            trashOpenUntil = Time.unscaledTime + 0.35f;
        }
    }

    private RectTransform CreateThreadLayer(string name)
    {
        var layer = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(evidenceArea, false);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.sizeDelta = Vector2.zero;
        return layer;
    }

    private void Start()
    {
        album = GetComponent<AlbumSceneController>();
        var available = new HashSet<string>(PhotoStorage.GetPhotoPaths());
        bool removedMissingPhotos = CandidatePhotos.RemoveAll(path => !available.Contains(path)) > 0;
        if (FinalInvestigation.Active)
            removedMissingPhotos |= NormalizeInvestigation(available);
        foreach (string path in new List<string>(PinnedPhotos.Keys))
        {
            if (!available.Contains(path) || !CreateCard(path, PinnedPhotos[path]))
            {
                ForgetPhoto(path);
                available.Remove(path);
                removedMissingPhotos = true;
            }
        }

        if (FinalInvestigation.Active && NormalizeInvestigation(available))
        {
            foreach (string path in new List<string>(cards.Keys))
            {
                if (PinnedPhotos.ContainsKey(path))
                    continue;
                Destroy(cards[path].gameObject);
                cards.Remove(path);
            }
            removedMissingPhotos = true;
        }

        if (removedMissingPhotos)
        {
            SaveBoardLayout();
        }
        RebuildThreads();
        CreatePhotoRail();
        KeepPinnedPhotosBelowRail();
        if (FinalInvestigation.Active)
            CreateGuidedInterface();
        RefreshPhotoRail();
        if (ShouldPlayGuide)
        {
            StartCoroutine(PlayGuide());
        }
    }

    internal bool OwnsPhoto(string path) => PinnedPhotos.ContainsKey(path) || CandidatePhotos.Contains(path);

    public void PlaceIconAboveAlbumPhotos()
    {
        boardIcon.transform.SetAsLastSibling();
    }

    private IEnumerator PlayGuide()
    {
        backdrop.color = Color.clear;
        backdrop.gameObject.SetActive(true);
        backdrop.transform.SetAsLastSibling();
        PlaceIconAboveAlbumPhotos();

        string boardLine = guideSubtitle.text;
        guide.SetActive(true);
        guide.transform.SetAsLastSibling();
        guideTypingAudio = DialogueTypingAudio.Find(this);

        yield return TypeGuideLine(SelectionGuideLine);
        if (!isActiveAndEnabled || !guide.activeInHierarchy)
            yield break;

        bool advance = false;
        guideAdvancePrompt = DialogueAdvancePrompt.Create((RectTransform)guideSubtitle.transform.parent,
            () => advance = true, DialogueAdvancePrompt.BoxCorner);
        guideAdvancePrompt.Show(true);
        while (!advance && isActiveAndEnabled && guide.activeInHierarchy)
        {
            yield return null;
            advance |= Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        }
        guideAdvancePrompt.Show(false);
        if (!isActiveAndEnabled || !guide.activeInHierarchy)
            yield break;

        yield return TypeGuideLine(boardLine);
        if (isActiveAndEnabled && guide.activeInHierarchy)
        {
            guideReadyForBoard = true;
            tip.ShowAtUpperRight(boardIcon.rectTransform);
        }
    }

    private IEnumerator TypeGuideLine(string line)
    {
        guideSubtitle.text = string.Empty;
        TutorialInputShield.Show(ref guideInputShield, boardIcon.transform.parent);
        guideTypingAudio?.Begin(this, line);

        float elapsed = 0f;
        int visible = 0;
        while (isActiveAndEnabled && guide.activeInHierarchy && !IsOpen && visible < line.Length)
        {
            elapsed += Time.unscaledDeltaTime;
            int next = Mathf.Min(line.Length, Mathf.FloorToInt(elapsed * 32f));
            if (next != visible)
            {
                visible = next;
                guideSubtitle.text = line.Substring(0, visible);
                if (visible == line.Length)
                    break;
            }

            yield return null;
        }

        guideTypingAudio?.End(this);
        TutorialInputShield.Hide(guideInputShield);
    }

    private void OnDisable()
    {
        guideTypingAudio?.End(this);
        guideAdvancePrompt?.Show(false);
        TutorialInputShield.Hide(guideInputShield);
    }

    [SerializeField] private AudioSource boardClick;
    [SerializeField] private AudioSource binSound;
    [SerializeField] private AudioSource albumCloseSound;

    internal void PlayAlbumClose() => albumCloseSound?.Play();

    private void OpenBoard()
    {
        if (TutorialInputShield.IsActive || (ShouldPlayGuide && !guideReadyForBoard) ||
            transitioning || IsOpen || album?.IsViewingPhoto == true)
        {
            return;
        }

        boardClick?.Play();
        guide.SetActive(false);
        tip.Hide();
        PlaceIconAboveAlbumPhotos();
        backdrop.transform.SetAsLastSibling();
        boardOverlay.SetAsLastSibling();
        RefreshPhotoRail();
        StartCoroutine(SlideBoard(true));
    }

    private void CloseBoard()
    {
        if (IsOpen && !transitioning && !confirming && draggedCard == null && candidateDrag == null &&
            album?.IsViewingPhoto != true)
        {
            boardClick?.Play();
            StartCoroutine(SlideBoard(false));
        }
    }

    private IEnumerator SlideBoard(bool opening)
    {
        transitioning = true;
        FitBoardToViewport();
        Vector2 outside = Vector2.up * boardOverlay.rect.height;
        Vector2 from = opening ? outside : Vector2.zero;
        Vector2 to = opening ? Vector2.zero : outside;
        boardOverlay.anchoredPosition = from;
        backdrop.color = new Color(0f, 0f, 0f, opening ? 0f : DimOpacity);
        backdrop.gameObject.SetActive(true);
        boardOverlay.gameObject.SetActive(true);
        if (opening)
            RefreshConfirm();

        float elapsed = 0f;
        while (elapsed < SlideSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / SlideSeconds));
            boardOverlay.anchoredPosition = Vector2.Lerp(from, to, progress);
            backdrop.color = new Color(0f, 0f, 0f, DimOpacity * (opening ? progress : 1f - progress));
            yield return null;
        }

        boardOverlay.anchoredPosition = to;
        boardOverlay.gameObject.SetActive(opening);
        backdrop.gameObject.SetActive(opening);
        if (opening)
            boardOverlay.SetAsLastSibling();
        else
        {
            guideCompleted = true;
            if (FinalInvestigation.Active)
            {
                SetConnecting(false);
                HideGuidedFeedback();
            }
        }
        transitioning = false;
        if (opening && FinalInvestigation.Active)
        {
            RefreshGuidedInterface();
            if (!investigationIntroShown)
            {
                investigationIntroShown = true;
                ShowGuidedFeedback(CurrentInvestigationHint());
            }
        }
        RefreshConfirm();
    }

    private void FitBoardToViewport()
    {
        Vector2 size = ((RectTransform)boardOverlay.parent).rect.size;
        float fit = Mathf.Min(1f, size.x / BoardDesignSize.x, size.y / BoardDesignSize.y);
        if (!Mathf.Approximately(boardOverlay.localScale.x, fit))
            boardOverlay.localScale = Vector3.one * fit;
    }

    private bool CreateCard(string path, Vector2 position)
    {
        Image hitArea = CreateImage("Pinned Photo", evidenceArea, Color.clear);
        RectTransform rect = hitArea.rectTransform;
        rect.sizeDelta = CardSize;
        rect.anchoredPosition = position;
        rect.localScale = Vector3.one * CardScale;
        if (album == null || !album.CreateBoardPhoto(rect, path))
        {
            Destroy(rect.gameObject);
            return false;
        }

        threadLayer.SetAsLastSibling();
        hitArea.raycastTarget = true;
        Image pin = CreateImage("Pin", rect, ThreadColor);
        pin.rectTransform.sizeDelta = new Vector2(10f, 10f);
        pin.rectTransform.anchoredPosition = PinOffset;

        var trigger = rect.gameObject.AddComponent<EventTrigger>();
        BindPointer(trigger, EventTriggerType.PointerDown, data => BeginDrag(rect, data));
        BindPointer(trigger, EventTriggerType.Drag, Drag);
        BindPointer(trigger, EventTriggerType.PointerUp, data => EndDrag(path, data));
        cards.Add(path, rect);
        return true;
    }

    private static void BindPointer(
        EventTrigger trigger, EventTriggerType type, System.Action<PointerEventData> callback)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => callback((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private void ToggleConnectMode()
    {
        if (transitioning || confirming || draggedCard != null || candidateDrag != null)
        {
            return;
        }

        SetConnecting(!connecting);
        connectClickedAt = Time.unscaledTime;
    }

    private void SetConnecting(bool enabled)
    {
        connecting = enabled;
        connectLabel.text = connecting ? "Connecting" : "Connect";
    }

    private void BeginDrag(RectTransform card, PointerEventData data)
    {
        if (transitioning || confirming || draggedCard != null || candidateDrag != null || data.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        draggedCard = card;
        dragOffset = card.anchoredPosition - BoardPosition(data.pressPosition, data.pressEventCamera);
        if (connecting)
        {
            previewThread = CreateThread("Thread Preview", false);
            previewThread.SetEndpoints(PinPosition(card), PointerPosition(data));
        }
        else
        {
            card.SetAsLastSibling();
            threadLayer.SetAsLastSibling();
            numberLayer.SetAsLastSibling();
        }
    }

    private void Drag(PointerEventData data)
    {
        if (draggedCard == null || data.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        Vector2 pointer = PointerPosition(data);
        if (connecting)
        {
            previewThread.SetEndpoints(PinPosition(draggedCard), pointer);
        }
        else
        {
            draggingOverTrash = IsOverTrash(data);
            Vector2 position = pointer + dragOffset;
            railInsertionIndex = draggingOverTrash ? -1 : GetRailInsertionIndex(pointer, position);
            draggedCard.anchoredPosition = ClampLoosePhoto(draggedCard, position);
            UpdateThreads();
        }
    }

    private void EndDrag(string path, PointerEventData data)
    {
        if (draggedCard == null || !cards.TryGetValue(path, out RectTransform card) ||
            draggedCard != card || data.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        draggingOverTrash = false;
        railInsertionIndex = -1;
        int dragThreshold = EventSystem.current.pixelDragThreshold;
        bool moved = data.dragging || (data.position - data.pressPosition).sqrMagnitude >= dragThreshold * dragThreshold;
        if (!moved)
        {
            draggedCard = null;
            ClearPreviewThread();
            if (!connecting && !FinalInvestigation.Active)
                CloseBoard();
            return;
        }

        if (!connecting && IsOverTrash(data))
        {
            if (!DeleteBoardPhoto(path))
                draggedCard.anchoredPosition = PinnedPhotos[path];
        }
        else if (connecting)
        {
            ConnectToPhotoUnderPointer(path, data);
        }
        else
        {
            Vector2 pointer = PointerPosition(data);
            Vector2 position = pointer + dragOffset;
            int insertion = GetRailInsertionIndex(pointer, position);
            if (insertion >= 0)
                ReturnPinnedPhotoToRail(path, insertion);
            else
            {
                position = ClampPinnedPosition(position);
                PinnedPhotos[path] = position;
                draggedCard.anchoredPosition = position;
                UpdateThreads();
                SaveBoardLayout();
            }
        }

        ClearPreviewThread();
        draggedCard = null;
    }

    private bool DeleteBoardPhoto(string path)
    {
        if (!PhotoStorage.Delete(path))
            return false;

        binSound?.Play();
        PopTrashLid();
        AlbumSceneController.RemoveCachedTexture(path);
        CandidatePhotos.Remove(path);
        RemovePinnedPhoto(path);
        return true;
    }

    private void RemovePinnedPhoto(string path)
    {
        if (FinalInvestigation.Active && InvestigationOrder.Contains(path))
            RemoveInvestigationPhoto(path);
        else
        {
            if (cards.TryGetValue(path, out RectTransform card))
                Destroy(card.gameObject);
            cards.Remove(path);
            ForgetPhoto(path);
            RebuildThreads();
            RefreshPhotoRail();
            SaveBoardLayout();
        }
    }

    private Vector2 ClampPinnedPosition(Vector2 position)
    {
        float top = photoRail == null ? evidenceArea.rect.yMax : PhotoRailBottom - 16f;
        return ClampPhotoToBoard(position, CardSize * (CardScale * 0.5f), top);
    }

    private Vector2 ClampPhotoToBoard(Vector2 position, Vector2 halfSize, float top)
    {
        Rect board = evidenceArea.rect;
        return new Vector2(
            Mathf.Clamp(position.x, board.xMin + halfSize.x, board.xMax - halfSize.x),
            Mathf.Clamp(position.y, board.yMin + halfSize.y, top - halfSize.y));
    }

    private bool IsOverTrash(PointerEventData data) =>
        RectTransformUtility.RectangleContainsScreenPoint(removeDropZone, data.position, data.pressEventCamera);

    private void ClearPreviewThread()
    {
        if (previewThread != null)
        {
            Destroy(previewThread.gameObject);
            previewThread = null;
        }
    }

    private void ConnectToPhotoUnderPointer(string from, PointerEventData data)
    {
        for (int i = evidenceArea.childCount - 1; i >= 0; i--)
        {
            Transform child = evidenceArea.GetChild(i);
            foreach (var entry in cards)
            {
                if (entry.Value != child || entry.Key == from ||
                    !RectTransformUtility.RectangleContainsScreenPoint(entry.Value, data.position, data.pressEventCamera))
                    continue;

                string to = entry.Key;
                if (FinalInvestigation.Active)
                    TryConnectInvestigation(from, to);
                else if (!Connections.Exists(link => (link.From == from && link.To == to) ||
                    (link.From == to && link.To == from)))
                    AddConnection(from, to);
                return;
            }
        }
        if (FinalInvestigation.Active && AwaitingThread)
            ShowGuidedFeedback("The thread slipped. Connect the two highlighted pins.");
    }

    private void AddConnection(string from, string to)
    {
        Connections.Add((from, to));
        var thread = CreateThread("Red Thread", true);
        threadViews.Add(thread);
        RefreshEvidenceNumbers();
        UpdateThreads();
        thread.Tug();
        SaveBoardLayout();
        RefreshConfirm();
    }

    private Vector2 PointerPosition(PointerEventData data)
    {
        return BoardPosition(data.position, data.pressEventCamera);
    }

    private Vector2 BoardPosition(Vector2 screenPosition, Camera eventCamera)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            evidenceArea, screenPosition, eventCamera, out Vector2 position);
        return position;
    }

    private static void ForgetPhoto(string path)
    {
        PinnedPhotos.Remove(path);
        Connections.RemoveAll(link => link.From == path || link.To == path);
    }

    private static void LoadBoardLayout()
    {
        string json = PlayerPrefs.GetString(BoardLayoutKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            return;
        }

        BoardLayout layout;
        try
        {
            layout = JsonUtility.FromJson<BoardLayout>(json);
        }
        catch (ArgumentException)
        {
            return;
        }

        if (layout?.Photos == null || layout.Links == null)
        {
            return;
        }

        PinnedPhotos.Clear();
        Connections.Clear();
        foreach (SavedPhoto photo in layout.Photos)
        {
            if (!string.IsNullOrEmpty(photo.Path))
            {
                PinnedPhotos[photo.Path] = photo.Position;
            }
        }

        foreach (SavedConnection link in layout.Links)
        {
            if (!string.IsNullOrEmpty(link.From) && !string.IsNullOrEmpty(link.To) &&
                link.From != link.To && PinnedPhotos.ContainsKey(link.From) && PinnedPhotos.ContainsKey(link.To))
            {
                Connections.Add((link.From, link.To));
            }
        }

        guidedLayout = layout.Guided;
        CandidatePhotos.Clear();
        CandidatePhotos.AddRange(layout.Candidates ?? new List<string>());
        InvestigationOrder.Clear();
        InvestigationOrder.AddRange(layout.Order ?? new List<string>());
        boardRows = guidedLayout ? Rows :
            Mathf.Max(Mathf.Max(Rows, layout.RowCount), Mathf.CeilToInt(PinnedPhotos.Count / (float)Columns));
    }

    private static void SaveBoardLayout()
    {
        var layout = new BoardLayout
        {
            RowCount = boardRows,
            Guided = guidedLayout,
            Candidates = new List<string>(CandidatePhotos),
            Order = new List<string>(InvestigationOrder)
        };
        foreach (var photo in PinnedPhotos)
        {
            layout.Photos.Add(new SavedPhoto { Path = photo.Key, Position = photo.Value });
        }

        foreach (var link in Connections)
        {
            layout.Links.Add(new SavedConnection { From = link.From, To = link.To });
        }

        PlayerPrefs.SetString(BoardLayoutKey, JsonUtility.ToJson(layout));
        PlayerPrefs.Save();
    }

    private void RebuildThreads()
    {
        foreach (BoardThread thread in threadViews)
        {
            Destroy(thread.gameObject);
        }
        threadViews.Clear();

        for (int i = 0; i < Connections.Count; i++)
        {
            threadViews.Add(CreateThread("Red Thread", true));
        }
        RefreshEvidenceNumbers();
        UpdateThreads();
        RefreshConfirm();
    }

    private void UpdateThreads()
    {
        for (int i = 0; i < Connections.Count; i++)
        {
            var link = Connections[i];
            Vector2 start = PinPosition(cards[link.From]);
            Vector2 end = PinPosition(cards[link.To]);
            threadViews[i].SetEndpoints(start, end);
        }
        for (int i = 0; i < numberedPhotos.Count; i++)
            photoNumbers[i].rectTransform.anchoredPosition = PinPosition(cards[numberedPhotos[i]]) + new Vector2(-19f, 12f);
    }

    private Vector2 PinPosition(RectTransform card)
    {
        return card.anchoredPosition + PinOffset * card.localScale.y;
    }

    private BoardThread CreateThread(string name, bool interactive)
    {
        BoardThread thread = CreateThreadGraphic(name, threadLayer);
        thread.SetProjection(CreateThreadGraphic(name + " Shadow", threadProjectionLayer));
        thread.raycastTarget = interactive;
        if (interactive)
        {
            thread.CanReceiveClick = IsPointerOutsideCards;
            thread.Clicked = button => HandleThreadClick(thread, button);
        }
        return thread;
    }

    private static BoardThread CreateThreadGraphic(string name, RectTransform layer)
    {
        var thread = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(BoardThread))
            .GetComponent<BoardThread>();
        thread.transform.SetParent(layer, false);
        thread.rectTransform.anchorMin = Vector2.zero;
        thread.rectTransform.anchorMax = Vector2.one;
        thread.rectTransform.sizeDelta = Vector2.one * 200f;
        thread.raycastTarget = false;
        return thread;
    }

    private bool IsPointerOutsideCards(Vector2 screenPoint, Camera eventCamera)
    {
        foreach (RectTransform card in cards.Values)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(card, screenPoint, eventCamera))
            {
                return false;
            }
        }
        return true;
    }

    private void HandleThreadClick(BoardThread thread, PointerEventData.InputButton button)
    {
        if (button == PointerEventData.InputButton.Left)
        {
            if (!FinalInvestigation.Active)
                CloseBoard();
        }
        else if (button == PointerEventData.InputButton.Right && !transitioning && !confirming &&
            draggedCard == null && candidateDrag == null)
        {
            int index = threadViews.IndexOf(thread);
            if (index >= 0)
            {
                if (FinalInvestigation.Active)
                {
                    Connections.RemoveRange(index, Connections.Count - index);
                    RebuildThreads();
                    RefreshGuidedInterface();
                    ShowGuidedFeedback(CurrentInvestigationHint());
                }
                else
                {
                    Connections.RemoveAt(index);
                    threadViews.RemoveAt(index);
                    Destroy(thread.gameObject);
                }
                RefreshEvidenceNumbers();
                UpdateThreads();
                SaveBoardLayout();
                RefreshConfirm();
            }
        }
    }

    private static Image CreateImage(string name, RectTransform parent, Color color)
    {
        Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
