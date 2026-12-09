using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class AlbumBoardController : MonoBehaviour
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
    [SerializeField] private RectTransform boardOverlay;
    [SerializeField] private RectTransform evidenceArea;
    [SerializeField] private Image backdrop;
    [SerializeField] private Button connectButton;
    [SerializeField] private Text connectLabel;
    [SerializeField] private RectTransform removeDropZone;
    [SerializeField] private Sprite confirmSprite;
    [SerializeField] private GameObject guide;
    [SerializeField] private Text guideSubtitle;
    [SerializeField] private TutorialTip tip;

    private readonly Dictionary<string, RectTransform> cards = new Dictionary<string, RectTransform>();
    private readonly List<BoardThread> threadViews = new List<BoardThread>();
    private readonly List<Text> photoNumbers = new List<Text>();
    private readonly List<Text> threadNumbers = new List<Text>();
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
    private bool ShouldPlayGuide => TutorialDialogueIntro.WaitingForBoardReturn && !guideCompleted;
    public bool BlocksAlbumInput => ShouldPlayGuide || IsOpen || FinalInvestigation.IsFailed;
    internal Font ToolFont => connectLabel.font;
    private float CardScale => Mathf.Clamp((evidenceArea.rect.height / boardRows - 10f) / CardSize.y, 0.16f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        PinnedPhotos.Clear();
        Connections.Clear();
        guideCompleted = false;
        boardRows = Rows;
    }

    private void Awake()
    {
        guide.SetActive(false);
        tip.Hide();

        Button button = boardIcon.GetComponent<Button>();
        if (button == null)
        {
            button = boardIcon.gameObject.AddComponent<Button>();
        }

        button.targetGraphic = boardIcon;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(OpenBoard);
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
        label.raycastTarget = false;
        confirmButton.gameObject.SetActive(false);
    }

    private void RefreshConfirm()
    {
        bool show = IsOpen && FinalInvestigation.Active && Connections.Count == FinalInvestigation.MaxThreads;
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
        if (confirming || transitioning || draggedCard != null || !FinalInvestigation.Active ||
            Connections.Count != FinalInvestigation.MaxThreads)
            return;

        if (FinalInvestigation.RequiresThreadReset)
        {
            ShowNotice("Right-click each red thread to remove it, then reconnect the photos.", true);
            return;
        }

        confirming = true;
        RefreshConfirm();
        string problem = FinalInvestigation.Check(Connections, out bool orderOnly);
        if (problem == null)
        {
            FinalInvestigation.PlayDialogue(transform, new[] { "What... so that's what really happened..." }, null, () =>
            {
                if (SceneFade.TryLoadScene(FinalInvestigation.EndingScene, 0.6f, 0.7f))
                {
                    FinalInvestigation.Finish(true);
                    return;
                }
                confirming = false;
                RefreshConfirm();
            });
            return;
        }

        if (orderOnly)
        {
            FinalInvestigation.SetThreadResetRequired(true);
            RefreshConfirm();
        }

        bool lastAttempt = FinalInvestigation.RecordWrongAttempt();
        if (lastAttempt)
            FinalInvestigation.Finish(false);
        FinalInvestigation.PlayDialogue(transform, new[] { problem }, null, () =>
        {
            if (lastAttempt)
                BrokenThreadEnding.Show(transform, true);
            else
            {
                confirming = false;
                RefreshConfirm();
            }
        });
    }

    private void ShowNotice(string message, bool onBoard)
    {
        if (limitNotice != null)
            StopCoroutine(limitNotice);
        if (notice != null)
            Destroy(notice.transform.parent.gameObject);

        Transform parent = onBoard ? boardOverlay : boardIcon.transform.parent;
        notice = FeatheredNotice.Create(parent, "Investigation Notice", new Vector2(670f, 62f),
            new Vector2(0f, -158f), ToolFont);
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
        if (!IsOpen)
        {
            return;
        }

        FitBoardToViewport();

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
        if (!FinalInvestigation.Active)
            return;

        numberLayer.SetAsLastSibling();
        numberedPhotos.Clear();
        foreach (var link in Connections)
        {
            if (!numberedPhotos.Contains(link.From))
                numberedPhotos.Add(link.From);
            if (!numberedPhotos.Contains(link.To))
                numberedPhotos.Add(link.To);
        }

        ResizeNumbers(photoNumbers, numberedPhotos.Count, Color.white);
        ResizeNumbers(threadNumbers, Connections.Count, new Color(1f, 0.62f, 0.58f));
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
        LoadBoardLayout();
        var available = new HashSet<string>(PhotoStorage.GetPhotoPaths());
        bool removedMissingPhotos = false;
        foreach (string path in new List<string>(PinnedPhotos.Keys))
        {
            if (!available.Contains(path) || !CreateCard(path, PinnedPhotos[path]))
            {
                ForgetPhoto(path);
                removedMissingPhotos = true;
            }
        }

        if (removedMissingPhotos)
        {
            SaveBoardLayout();
        }
        RebuildThreads();
        if (FinalInvestigation.IsFailed)
            BrokenThreadEnding.Show(transform, false);
        if (ShouldPlayGuide)
        {
            StartCoroutine(PlayGuide());
        }
    }

    public void PinPhoto(string path)
    {
        if (PinnedPhotos.ContainsKey(path))
        {
            return;
        }
        if (FinalInvestigation.Active && PinnedPhotos.Count >= FinalInvestigation.MaxPhotos)
        {
            ShowNotice("The board can hold up to " + FinalInvestigation.MaxPhotos + " photos.", false);
            return;
        }

        for (int index = 0; index < Columns * boardRows; index++)
        {
            Vector2 position = SlotPosition(index);
            if (IsFreePosition(position))
            {
                if (CreateCard(path, position))
                {
                    PinnedPhotos.Add(path, position);
                    SaveBoardLayout();
                }
                return;
            }
        }

        if (!CreateCard(path, Vector2.zero))
        {
            return;
        }

        PinnedPhotos.Add(path, Vector2.zero);
        boardRows = Mathf.Max(boardRows, Mathf.CeilToInt(PinnedPhotos.Count / (float)Columns));
        int slot = 0;
        foreach (string pinnedPath in new List<string>(PinnedPhotos.Keys))
        {
            Vector2 position = SlotPosition(slot++);
            PinnedPhotos[pinnedPath] = position;
            cards[pinnedPath].anchoredPosition = position;
            cards[pinnedPath].localScale = Vector3.one * CardScale;
        }
        UpdateThreads();
        SaveBoardLayout();
    }

    private Vector2 SlotPosition(int index)
    {
        Vector2 cell = new Vector2(evidenceArea.rect.width / Columns, evidenceArea.rect.height / boardRows);
        return new Vector2((index % Columns - (Columns - 1) * 0.5f) * cell.x,
            ((boardRows - 1) * 0.5f - index / Columns) * cell.y);
    }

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

        string line = guideSubtitle.text;
        guideSubtitle.text = string.Empty;
        guide.SetActive(true);
        guide.transform.SetAsLastSibling();
        TutorialInputShield.Show(ref guideInputShield, boardIcon.transform.parent);

        float elapsed = 0f;
        int visible = 0;
        while (!IsOpen && visible < line.Length)
        {
            elapsed += Time.unscaledDeltaTime;
            int next = Mathf.Min(line.Length, Mathf.FloorToInt(elapsed * 32f));
            if (next != visible)
            {
                visible = next;
                guideSubtitle.text = line.Substring(0, visible);
            }

            yield return null;
        }

        TutorialInputShield.Hide(guideInputShield);
        tip.ShowAtUpperRight(boardIcon.rectTransform);
    }

    private void OpenBoard()
    {
        if (TutorialInputShield.IsActive || transitioning || IsOpen || album?.IsViewingPhoto == true)
        {
            return;
        }

        guide.SetActive(false);
        tip.Hide();
        PlaceIconAboveAlbumPhotos();
        backdrop.transform.SetAsLastSibling();
        boardOverlay.SetAsLastSibling();
        StartCoroutine(SlideBoard(true));
    }

    private void CloseBoard()
    {
        if (IsOpen && !transitioning && !confirming && draggedCard == null)
        {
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
        }
        transitioning = false;
        RefreshConfirm();
    }

    private void FitBoardToViewport()
    {
        Vector2 size = ((RectTransform)boardOverlay.parent).rect.size;
        float fit = Mathf.Min(1f, size.x / BoardDesignSize.x, size.y / BoardDesignSize.y);
        if (!Mathf.Approximately(boardOverlay.localScale.x, fit))
            boardOverlay.localScale = Vector3.one * fit;
    }

    private bool IsFreePosition(Vector2 position)
    {
        foreach (Vector2 other in PinnedPhotos.Values)
        {
            if (Mathf.Abs(position.x - other.x) < CardSize.x * CardScale &&
                Mathf.Abs(position.y - other.y) < CardSize.y * CardScale)
            {
                return false;
            }
        }

        return true;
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
        if (transitioning || confirming || draggedCard != null)
        {
            return;
        }

        connecting = !connecting;
        connectLabel.text = connecting ? "Connecting" : "Connect";
        connectClickedAt = Time.unscaledTime;
    }

    private void BeginDrag(RectTransform card, PointerEventData data)
    {
        if (transitioning || confirming || draggedCard != null || data.button != PointerEventData.InputButton.Left)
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
            draggedCard.anchoredPosition = pointer + dragOffset;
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
        int dragThreshold = EventSystem.current.pixelDragThreshold;
        bool moved = data.dragging || (data.position - data.pressPosition).sqrMagnitude >= dragThreshold * dragThreshold;
        if (!moved)
        {
            draggedCard = null;
            ClearPreviewThread();
            if (!connecting)
            {
                CloseBoard();
            }
            return;
        }

        if (!connecting && IsOverTrash(data))
        {
            PopTrashLid();
            Destroy(draggedCard.gameObject);
            cards.Remove(path);
            ForgetPhoto(path);
            RebuildThreads();
            SaveBoardLayout();
        }
        else if (connecting)
        {
            ConnectToPhotoUnderPointer(path, data);
        }
        else
        {
            Vector2 limit = (evidenceArea.rect.size - CardSize * CardScale) * 0.5f;
            Vector2 position = PointerPosition(data) + dragOffset;
            position = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x),
                Mathf.Clamp(position.y, -limit.y, limit.y));
            PinnedPhotos[path] = position;
            draggedCard.anchoredPosition = position;
            UpdateThreads();
            SaveBoardLayout();
        }

        ClearPreviewThread();
        draggedCard = null;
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
                {
                    continue;
                }

                string to = entry.Key;
                if (!Connections.Exists(link => (link.From == from && link.To == to) ||
                    (link.From == to && link.To == from)))
                {
                    if (FinalInvestigation.Active && Connections.Count >= FinalInvestigation.MaxThreads)
                    {
                        ShowNotice("You can't use any more red threads.", true);
                        return;
                    }
                    if (FinalInvestigation.Active && FinalInvestigation.RequiresThreadReset && Connections.Count > 0)
                    {
                        ShowNotice("Remove all the threads before connecting the photos again.", true);
                        return;
                    }
                    if (FinalInvestigation.RequiresThreadReset)
                        FinalInvestigation.SetThreadResetRequired(false);
                    Connections.Add((from, to));
                    threadViews.Add(CreateThread("Red Thread", true));
                    RefreshEvidenceNumbers();
                    UpdateThreads();
                    SaveBoardLayout();
                    RefreshConfirm();
                }

                return;
            }
        }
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

        boardRows = Mathf.Max(Mathf.Max(Rows, layout.RowCount), Mathf.CeilToInt(PinnedPhotos.Count / (float)Columns));
    }

    private static void SaveBoardLayout()
    {
        var layout = new BoardLayout { RowCount = boardRows };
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
            if (i < threadNumbers.Count && FinalInvestigation.Active)
                threadNumbers[i].rectTransform.anchoredPosition = (start + end) * 0.5f + Vector2.up * 14f;
        }
        for (int i = 0; i < numberedPhotos.Count; i++)
            photoNumbers[i].rectTransform.anchoredPosition = PinPosition(cards[numberedPhotos[i]]) + new Vector2(-19f, 12f);
    }

    private Vector2 PinPosition(RectTransform card)
    {
        return card.anchoredPosition + PinOffset * CardScale;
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
            CloseBoard();
        }
        else if (button == PointerEventData.InputButton.Right && !transitioning && !confirming && draggedCard == null)
        {
            int index = threadViews.IndexOf(thread);
            if (index >= 0)
            {
                Connections.RemoveAt(index);
                threadViews.RemoveAt(index);
                Destroy(thread.gameObject);
                if (Connections.Count == 0 && FinalInvestigation.RequiresThreadReset)
                    FinalInvestigation.SetThreadResetRequired(false);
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
