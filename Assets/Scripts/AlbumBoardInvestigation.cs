using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AlbumBoardController
{
    private const float HangingPhotoScale = 0.94f;
    private const float HangingPhotoSpacing = 145f;
    private const float HangingPhotoAngle = 9f;
    private const float CordSag = 13f;
    private const float RailHeight = 155f;
    private const float RailDropTolerance = 42f;
    private const float GestureThreshold = 14f;
    private const float InvestigationHintDuration = 5f;
    private const string PhotoTransferNoticeSeenKey = "AlbumBoard.PhotoTransferNoticeSeen";
    private static readonly Color GuideInk = new Color(0.19f, 0.12f, 0.09f);
    private static readonly Color PinLight = new Color(1f, 0.83f, 0.55f);
    private static readonly List<string> CandidatePhotos = new List<string>();
    private static readonly List<string> InvestigationOrder = new List<string>();
    private static bool guidedLayout;

    [SerializeField] private GameObject investigationNoticePrefab;

    private static readonly string[] InvestigationHints =
    {
        "That baby wrapped in purple... I remember seeing it in one of the photos.",
        "What was written on that scrap of calendar paper in the cigarette case?",
        "There was another date that caught my eye... in the doctor's records.",
        "What was that newspaper in the doctor's bag about?",
        "Could a record of those trips tell me who went to the waterworks dormitory?",
        "That blanket in the family photo... I saw the same pattern in one of the bags.",
        "What was written on the back of the little photo she carried?",
        "She kept those train tickets, too. I should take a closer look."
    };

    private static readonly string[] CloseupHints =
    {
        "Find the front of the family photograph, with the person holding the baby and the purple blanket in view.",
        "Unfold and turn over the calendar note. Photograph any readable writing on the final side.",
        "Photograph the death certificate with the date of birth and the record above it in view.",
        "Photograph the newspaper headline that mentions the 2008 trafficking crackdown.",
        "Open the transport ledger and photograph either waterworks entry. Move any paperwork covering the writing.",
        "Photograph the purple cloth coin purse so I can see its spotted pattern.",
        "Turn over the photo inside the locket. Photograph the name and date on the back.",
        "A photo showing the stack of train tickets or one loose ticket will do."
    };

    private sealed class HangingPhoto
    {
        public RectTransform Clip;
        public RectTransform Hinge;
        public RectTransform Photo;
        public float Swing;
        public float SwingVelocity;
    }

    private enum PhotoGesture { Undecided, Browse, Take }

    private readonly List<HangingPhoto> hangingPhotos = new List<HangingPhoto>();
    private readonly Dictionary<string, float> pinFlashes = new Dictionary<string, float>();
    private RectTransform photoRail;
    private RectTransform candidateDrag;
    private HangingPhoto activeHangingPhoto;
    private PhotoGesture photoGesture;
    private float railOffset;
    private float railOffsetAtPress;
    private int railInsertionIndex = -1;
    private float railSwing;
    private float railSwingVelocity;
    private Vector2 photoDragOffset;
    private Vector2 photoDragTarget;
    private float photoDragAngle;
    private Text railInstructions;
    private Text investigationHint;
    private Text investigationProgress;
    private CanvasGroup investigationHintOpacity;
    private Coroutine guidedFeedback;
    private bool investigationIntroShown;
    private int rejectedPhotos;

    private bool AwaitingThread => Connections.Count < InvestigationOrder.Count - 1;
    private bool InvestigationComplete => FinalInvestigation.Active &&
        InvestigationOrder.Count == FinalInvestigation.ClueCount && !AwaitingThread;

    private static bool NormalizeInvestigation(HashSet<string> available)
    {
        bool changed = CandidatePhotos.RemoveAll(path => !available.Contains(path)) > 0;
        if (!guidedLayout)
        {
            foreach (string path in PinnedPhotos.Keys)
            {
                if (available.Contains(path) && !CandidatePhotos.Contains(path))
                    CandidatePhotos.Add(path);
            }

            PinnedPhotos.Clear();
            InvestigationOrder.Clear();
            Connections.Clear();
            guidedLayout = true;
            boardRows = Rows;
            FinalInvestigation.ResetConfirmCue();
            return true;
        }

        int accepted = 0;
        var seen = new HashSet<string>();
        while (accepted < InvestigationOrder.Count && accepted < FinalInvestigation.ClueCount)
        {
            string path = InvestigationOrder[accepted];
            if (!available.Contains(path) || !PinnedPhotos.ContainsKey(path) || !seen.Add(path))
                break;
            accepted++;
        }

        for (int i = accepted; i < InvestigationOrder.Count; i++)
        {
            string path = InvestigationOrder[i];
            if (available.Contains(path) && !seen.Contains(path) && !CandidatePhotos.Contains(path))
                CandidatePhotos.Add(path);
        }
        if (accepted < InvestigationOrder.Count)
        {
            InvestigationOrder.RemoveRange(accepted, InvestigationOrder.Count - accepted);
            changed = true;
        }

        foreach (string path in new List<string>(PinnedPhotos.Keys))
        {
            if (seen.Contains(path))
                continue;
            PinnedPhotos.Remove(path);
            changed = true;
        }
        changed |= CandidatePhotos.RemoveAll(seen.Contains) > 0;

        int link = 0;
        while (link < Connections.Count && link + 1 < accepted &&
            Connections[link] == (InvestigationOrder[link], InvestigationOrder[link + 1]))
            link++;
        if (link < Connections.Count)
        {
            Connections.RemoveRange(link, Connections.Count - link);
            changed = true;
        }
        return changed;
    }

    internal bool StagePhoto(string path)
    {
        if (string.IsNullOrEmpty(path) || OwnsPhoto(path))
            return false;

        CandidatePhotos.Add(path);
        return true;
    }

    internal void FinishPhotoTransfer(bool openingBoard)
    {
        SaveBoardLayout();
        if (!openingBoard && PlayerPrefs.GetInt(PhotoTransferNoticeSeenKey) == 0)
        {
            ShowAlbumNotice("Open the Display Board to see your photos on the cord.");
            PlayerPrefs.SetInt(PhotoTransferNoticeSeenKey, 1);
            PlayerPrefs.Save();
        }
    }

    private void CreateGuidedInterface()
    {
        float toolY = photoRail.anchoredPosition.y + RailHeight * 0.5f + 25f;
        float centerX = photoRail.anchoredPosition.x;

        investigationProgress = CreateGuideText(boardOverlay, "", new Vector2(140f, 38f),
            new Vector2(centerX, toolY + 20f), 29);
        investigationProgress.color = GuideInk;
        investigationProgress.fontStyle = FontStyle.Bold;
        GameObject notice = Instantiate(investigationNoticePrefab, boardOverlay, false);
        notice.name = "Investigation Hint";
        var noticeRect = (RectTransform)notice.transform;
        noticeRect.anchorMin = noticeRect.anchorMax = noticeRect.pivot = Vector2.one * 0.5f;
        noticeRect.anchoredPosition = new Vector2(0f, -448f);
        investigationHint = notice.GetComponentInChildren<Text>(true);
        investigationHint.rectTransform.anchorMin = new Vector2(0.12f, 0.035f);
        investigationHint.rectTransform.anchorMax = new Vector2(0.88f, 0.625f);
        investigationHint.resizeTextForBestFit = false;
        investigationHintOpacity = notice.AddComponent<CanvasGroup>();
        investigationHintOpacity.blocksRaycasts = false;
        investigationProgress.text = $"{InvestigationOrder.Count} / {FinalInvestigation.ClueCount}";
    }

    private void KeepPinnedPhotosBelowRail()
    {
        bool adjusted = false;
        foreach (var entry in cards)
        {
            Vector2 position = entry.Value.anchoredPosition;
            Vector2 clamped = ClampPinnedPosition(position);
            if (position == clamped)
                continue;

            entry.Value.anchoredPosition = clamped;
            PinnedPhotos[entry.Key] = clamped;
            adjusted = true;
        }
        if (adjusted)
        {
            UpdateThreads();
            SaveBoardLayout();
        }
    }

    private Text CreateGuideText(RectTransform parent, string message, Vector2 size, Vector2 position, int fontSize)
    {
        var text = new GameObject(message, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.sizeDelta = size;
        text.rectTransform.anchoredPosition = position;
        text.font = ToolFont;
        text.text = message;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = GuideInk;
        text.raycastTarget = false;
        return text;
    }

    private void CreatePhotoRail()
    {
        var viewport = new GameObject("Hanging Photo Rail", typeof(RectTransform), typeof(RectMask2D));
        photoRail = (RectTransform)viewport.transform;
        photoRail.SetParent(boardOverlay, false);
        photoRail.sizeDelta = new Vector2(evidenceArea.rect.width + 28f, RailHeight);
        photoRail.anchoredPosition = evidenceArea.anchoredPosition +
            Vector2.up * (evidenceArea.rect.yMax - RailHeight * 0.5f);
        railInstructions = CreateGuideText(boardOverlay, "", new Vector2(730f, 26f),
            photoRail.anchoredPosition + Vector2.up * (RailHeight * 0.5f + 16f), 19);

        // A shallow sag keeps the clips on the cord as they move across the board.
        const int segments = 28;
        float end = photoRail.rect.width * 0.5f - 7f;
        var previous = new Vector2(-end, CordHeight(-end));
        for (int i = 1; i <= segments; i++)
        {
            float x = Mathf.Lerp(-end, end, i / (float)segments);
            var next = new Vector2(x, CordHeight(x));
            Vector2 direction = next - previous;
            RectTransform strand = CreateRailPiece("Cord", photoRail, (previous + next) * 0.5f,
                new Vector2(direction.magnitude + 1f, 3f), new Color(0.31f, 0.19f, 0.11f));
            strand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            previous = next;
        }

        var metal = new Color(0.33f, 0.25f, 0.16f);
        var gleam = new Color(0.70f, 0.55f, 0.35f);
        CreateRailPiece("Left cord tack", photoRail, new Vector2(-end, CordHeight(-end)), new Vector2(11f, 11f), metal);
        CreateRailPiece("Right cord tack", photoRail, new Vector2(end, CordHeight(end)), new Vector2(11f, 11f), metal);
        CreateRailPiece("Left tack highlight", photoRail, new Vector2(-end - 1f, CordHeight(-end) + 2f), new Vector2(5f, 2f), gleam);
        CreateRailPiece("Right tack highlight", photoRail, new Vector2(end - 1f, CordHeight(end) + 2f), new Vector2(5f, 2f), gleam);
    }

    private float CordHeight(float x)
    {
        float ratio = Mathf.Clamp(x / (photoRail.rect.width * 0.5f - 7f), -1f, 1f);
        return RailHeight * 0.5f - 13f - CordSag * (1f - ratio * ratio);
    }

    private RectTransform CreateRailPiece(string name, RectTransform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = CreateImage(name, parent, color).rectTransform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private void RefreshPhotoRail()
    {
        if (photoRail == null)
            return;

        activeHangingPhoto = null;
        if (candidateDrag != null)
        {
            Destroy(candidateDrag.gameObject);
            candidateDrag = null;
        }

        foreach (HangingPhoto item in hangingPhotos)
        {
            item.Clip.gameObject.SetActive(false);
            Destroy(item.Clip.gameObject);
        }
        hangingPhotos.Clear();

        foreach (string path in CandidatePhotos)
        {
            var hit = CreateImage("Hanging Photo", photoRail, Color.clear);
            RectTransform clip = hit.rectTransform;
            clip.sizeDelta = new Vector2(121f, 126f);
            clip.pivot = new Vector2(0.5f, 1f);
            hit.raycastTarget = true;

            var hinge = new GameObject("Photo Pivot", typeof(RectTransform)).GetComponent<RectTransform>();
            hinge.SetParent(clip, false);
            hinge.anchorMin = hinge.anchorMax = new Vector2(0.5f, 1f);
            hinge.anchoredPosition = new Vector2(0f, -8f);
            RectTransform photo = CreateCandidatePhoto(hinge, path, "Candidate Photo");
            if (photo == null)
            {
                hit.raycastTarget = false;
                Destroy(clip.gameObject);
                continue;
            }

            photo.localScale = Vector3.one * HangingPhotoScale;
            photo.anchoredPosition = Vector2.down * (CardSize.y * HangingPhotoScale * 0.5f - 4f);

            RectTransform clasp = CreateRailPiece("Clip clasp", clip, Vector2.zero,
                new Vector2(16f, 25f), new Color(0.23f, 0.15f, 0.09f));
            clasp.anchorMin = clasp.anchorMax = new Vector2(0.5f, 1f);
            clasp.anchoredPosition = new Vector2(0f, -2f);
            CreateRailPiece("Clip wood face", clasp, new Vector2(-1f, 1f), new Vector2(11f, 21f),
                new Color(0.62f, 0.45f, 0.27f));
            CreateRailPiece("Clip spring", clasp, new Vector2(0f, -1f), new Vector2(15f, 3f),
                new Color(0.42f, 0.41f, 0.37f));

            var item = new HangingPhoto { Clip = clip, Hinge = hinge, Photo = photo };
            var trigger = clip.gameObject.AddComponent<EventTrigger>();
            BindPointer(trigger, EventTriggerType.PointerEnter, data => BrushHangingPhoto(item, data));
            BindPointer(trigger, EventTriggerType.PointerClick, data => PreviewHangingPhoto(path, item.Photo, data));
            BindPointer(trigger, EventTriggerType.BeginDrag, data => BeginHangingPhotoGesture(item, data));
            BindPointer(trigger, EventTriggerType.Drag, data => MoveHangingPhoto(path, item, data));
            BindPointer(trigger, EventTriggerType.EndDrag, data => EndHangingPhotoGesture(path, item, data));
            hangingPhotos.Add(item);
        }

        railOffset = Mathf.Clamp(railOffset, 0f, MaxRailOffset);
        railInstructions.text = hangingPhotos.Count == 0 ? "Select photos in the Album to hang them here." :
            MaxRailOffset > 0f ? "Click to view. Drag sideways to browse or down to pin." : "Click to view or drag down to pin.";
        PositionHangingPhotos();
    }

    private void PreviewHangingPhoto(string path, RectTransform thumbnail, PointerEventData data)
    {
        if (transitioning || confirming || !IsOpen || activeHangingPhoto != null || draggedCard != null ||
            candidateDrag != null || data.button != PointerEventData.InputButton.Left || data.dragging)
            return;

        album?.OpenBoardPhotoDetail(path, thumbnail);
    }

    private float FirstClipX => -photoRail.rect.width * 0.5f + 10f + HangingPhotoSpacing * 0.5f;

    private float MaxRailOffset => MaxRailOffsetFor(hangingPhotos.Count);

    private float MaxRailOffsetFor(int count) =>
        Mathf.Max(0f, count * HangingPhotoSpacing - photoRail.rect.width + 20f);

    private float RailOffsetWithInsertion =>
        Mathf.Min(railOffset + HangingPhotoSpacing * 0.5f, MaxRailOffsetFor(hangingPhotos.Count + 1));

    private void PositionHangingPhotos(float blend = 1f)
    {
        float offset = railInsertionIndex >= 0 ? RailOffsetWithInsertion : railOffset;
        // Give both neighbors a little movement even when the cord cannot scroll.
        if (railInsertionIndex > 0 && railInsertionIndex < hangingPhotos.Count)
            offset = Mathf.Max(offset, railOffset + 12f);
        for (int i = 0; i < hangingPhotos.Count; i++)
        {
            HangingPhoto item = hangingPhotos[i];
            int slot = railInsertionIndex >= 0 && i >= railInsertionIndex ? i + 1 : i;
            float x = FirstClipX + slot * HangingPhotoSpacing - offset;
            item.Clip.anchoredPosition = Vector2.Lerp(
                item.Clip.anchoredPosition, new Vector2(x, CordHeight(x)), blend);
        }
    }

    private int GetRailInsertionIndex(Vector2 pointer, Vector2 photoPosition)
    {
        if (photoRail == null)
            return -1;

        Vector2 pin = photoRail.InverseTransformPoint(evidenceArea.TransformPoint(photoPosition + PinOffset * CardScale));
        Vector2 cursor = photoRail.InverseTransformPoint(evidenceArea.TransformPoint(pointer));
        bool cursorOnCord = IsNearCord(cursor);
        if (!cursorOnCord && !IsNearCord(pin))
            return -1;

        float x = cursorOnCord ? cursor.x : pin.x;
        return Mathf.Clamp(Mathf.FloorToInt((x - FirstClipX + railOffset) / HangingPhotoSpacing) + 1,
            0, hangingPhotos.Count);
    }

    private bool IsNearCord(Vector2 point) =>
        point.x >= photoRail.rect.xMin && point.x <= photoRail.rect.xMax &&
        Mathf.Abs(point.y - CordHeight(point.x)) <= RailDropTolerance;

    private void ReturnPinnedPhotoToRail(string path, int index)
    {
        railOffset = RailOffsetWithInsertion;
        CandidatePhotos.Insert(index, path);
        railSwingVelocity = 24f;
        RemovePinnedPhoto(path);
    }

    private void BrushHangingPhoto(HangingPhoto item, PointerEventData data)
    {
        if (transitioning || confirming || activeHangingPhoto != null || draggedCard != null ||
            Input.GetMouseButton(0) || data.delta.sqrMagnitude < 0.01f || !item.Photo.gameObject.activeSelf)
            return;

        float direction = Mathf.Abs(data.delta.x) > 0.1f ? data.delta.x : -data.delta.y;
        item.SwingVelocity = Mathf.Sign(direction) * Mathf.Clamp(52f + data.delta.magnitude * 3f, 52f, 132f);
    }

    private void BeginHangingPhotoGesture(HangingPhoto item, PointerEventData data)
    {
        if (transitioning || confirming || draggedCard != null || activeHangingPhoto != null ||
            data.button != PointerEventData.InputButton.Left)
            return;

        activeHangingPhoto = item;
        railOffsetAtPress = railOffset;
        photoGesture = PhotoGesture.Undecided;
    }

    private void MoveHangingPhoto(string path, HangingPhoto item, PointerEventData data)
    {
        if (activeHangingPhoto != item || data.button != PointerEventData.InputButton.Left)
            return;

        Vector2 pointer = PointerPosition(data);
        Vector2 press = BoardPosition(data.pressPosition, data.pressEventCamera);
        Vector2 movement = pointer - press;
        if (photoGesture == PhotoGesture.Undecided)
        {
            float horizontal = Mathf.Abs(movement.x);
            float downward = -movement.y;
            if (horizontal >= GestureThreshold && horizontal >= downward)
                photoGesture = PhotoGesture.Browse;
            else if (downward >= GestureThreshold && BeginCandidateDrag(path, item, press))
                photoGesture = PhotoGesture.Take;
        }

        if (photoGesture == PhotoGesture.Browse)
        {
            float offset = Mathf.Clamp(railOffsetAtPress - movement.x, 0f, MaxRailOffset);
            railSwingVelocity = Mathf.Clamp(railSwingVelocity + (offset - railOffset) * 3f, -95f, 95f);
            railOffset = offset;
            PositionHangingPhotos();
        }
        else if (photoGesture == PhotoGesture.Take)
        {
            photoDragTarget = pointer + photoDragOffset;
        }
    }

    private RectTransform CreateCandidatePhoto(RectTransform parent, string path, string objectName)
    {
        var image = CreateImage(objectName, parent, Color.clear);
        var rect = image.rectTransform;
        rect.sizeDelta = CardSize;
        if (album.CreateBoardPhoto(rect, path))
            return rect;

        Destroy(image.gameObject);
        return null;
    }

    private bool BeginCandidateDrag(string path, HangingPhoto item, Vector2 press)
    {
        candidateDrag = CreateCandidatePhoto(evidenceArea, path, "Photo Being Placed");
        if (candidateDrag == null)
            return false;

        candidateDrag.anchoredPosition = evidenceArea.InverseTransformPoint(item.Photo.position);
        candidateDrag.localScale = Vector3.one * HangingPhotoScale;
        candidateDrag.localRotation = item.Hinge.localRotation;
        candidateDrag.anchoredPosition = ClampLoosePhoto(candidateDrag, candidateDrag.anchoredPosition);
        photoDragAngle = HangingPhotoAngle + railSwing + item.Swing + 10f;
        photoDragOffset = candidateDrag.anchoredPosition - press;
        photoDragTarget = candidateDrag.anchoredPosition;
        item.Photo.gameObject.SetActive(false);
        railSwingVelocity = -24f;
        return true;
    }

    private void UpdateHangingPhotos()
    {
        if (photoRail == null)
            return;

        float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 13f);
        PositionHangingPhotos(blend);
        float swingStep = Mathf.Min(Time.unscaledDeltaTime, 0.035f);
        StepHangingSwing(ref railSwing, ref railSwingVelocity, swingStep);
        foreach (HangingPhoto item in hangingPhotos)
        {
            StepHangingSwing(ref item.Swing, ref item.SwingVelocity, swingStep);
            item.Hinge.localRotation = Quaternion.Euler(0f, 0f, HangingPhotoAngle + railSwing + item.Swing);
        }
        if (candidateDrag != null)
        {
            candidateDrag.localScale = Vector3.Lerp(candidateDrag.localScale, Vector3.one * CardScale, blend);
            photoDragAngle = Mathf.Lerp(photoDragAngle, HangingPhotoAngle, blend);
            candidateDrag.localRotation = Quaternion.Euler(0f, 0f, photoDragAngle);
            Vector2 target = ClampLoosePhoto(candidateDrag, photoDragTarget);
            candidateDrag.anchoredPosition = ClampLoosePhoto(candidateDrag,
                Vector2.Lerp(candidateDrag.anchoredPosition, target, blend));
        }
    }

    private Vector2 ClampLoosePhoto(RectTransform photo, Vector2 position)
    {
        Vector2 halfSize = CardSize * (photo.localScale.x * 0.5f);
        Vector2 right = photo.localRotation * new Vector2(halfSize.x, 0f);
        Vector2 up = photo.localRotation * new Vector2(0f, halfSize.y);
        Vector2 bounds = new Vector2(Mathf.Abs(right.x) + Mathf.Abs(up.x), Mathf.Abs(right.y) + Mathf.Abs(up.y));
        return ClampPhotoToBoard(position, bounds, evidenceArea.rect.yMax);
    }

    private static void StepHangingSwing(ref float angle, ref float velocity, float dt)
    {
        velocity += (-angle * 68f - velocity * 8f) * dt;
        angle += velocity * dt;
        if (Mathf.Abs(angle) < 0.03f && Mathf.Abs(velocity) < 0.2f)
            angle = velocity = 0f;
    }

    private float PhotoRailBottom => photoRail.anchoredPosition.y - RailHeight * 0.5f - evidenceArea.anchoredPosition.y;

    private void EndHangingPhotoGesture(string path, HangingPhoto item, PointerEventData data)
    {
        if (activeHangingPhoto != item || data.button != PointerEventData.InputButton.Left)
            return;

        activeHangingPhoto = null;
        if (candidateDrag == null)
            return;

        RectTransform moving = candidateDrag;
        candidateDrag = null;
        Vector2 pointer = PointerPosition(data);
        if (!connecting && IsOverTrash(data) && DeleteBoardPhoto(path))
        {
            Destroy(moving.gameObject);
            return;
        }

        if (evidenceArea.rect.Contains(pointer) && pointer.y < PhotoRailBottom &&
            !IsOverTrash(data) && TryPinHangingPhoto(path, pointer + photoDragOffset))
        {
            Destroy(moving.gameObject);
            return;
        }

        StartCoroutine(ReturnPhotoToClip(moving, item));
    }

    private bool TryPinHangingPhoto(string path, Vector2 position)
    {
        if (FinalInvestigation.Active)
            return TryPinInvestigation(path, position);

        position = ClampPinnedPosition(position);
        if (!CandidatePhotos.Contains(path) || !CreateCard(path, position))
            return false;

        PinnedPhotos.Add(path, position);
        CandidatePhotos.Remove(path);
        RefreshPhotoRail();
        SaveBoardLayout();
        return true;
    }

    private IEnumerator ReturnPhotoToClip(RectTransform moving, HangingPhoto item)
    {
        Vector2 start = moving.anchoredPosition;
        Vector3 scale = moving.localScale;
        Quaternion rotation = moving.localRotation;
        const float duration = 0.28f;
        for (float time = 0f; time < duration && item.Photo != null; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, time / duration);
            Vector2 home = evidenceArea.InverseTransformPoint(item.Photo.position);
            moving.localScale = Vector3.Lerp(scale, Vector3.one * HangingPhotoScale, t);
            moving.localRotation = Quaternion.Lerp(rotation, item.Hinge.localRotation, t);
            moving.anchoredPosition = ClampLoosePhoto(moving, Vector2.Lerp(start, home, t));
            yield return null;
        }
        if (item.Photo != null)
            item.Photo.gameObject.SetActive(true);
        Destroy(moving.gameObject);
    }

    private bool TryPinInvestigation(string path, Vector2 position)
    {
        int step = InvestigationOrder.Count;
        if (AwaitingThread)
        {
            ShowGuidedFeedback("Connect the two highlighted pins before adding another photo.");
            return false;
        }
        if (step >= FinalInvestigation.ClueCount)
        {
            ShowGuidedFeedback("All eight photos are in place.");
            return false;
        }
        if (!CandidatePhotos.Contains(path))
            return false;

        PhotoEvidence evidence = PhotoStorage.ReadEvidence(path);
        if (!FinalInvestigation.Matches(evidence, step))
        {
            rejectedPhotos++;
            if (evidence == null)
                ShowGuidedFeedback("I'll need to take this photo again. " + CloseupHints[step]);
            else if (FinalInvestigation.ShowsTarget(evidence, step))
                ShowGuidedFeedback(CloseupHints[step]);
            else if (FinalInvestigation.MatchesAnotherClue(evidence, step))
                ShowGuidedFeedback("This may be useful later. " + CurrentInvestigationHint());
            else
                ShowGuidedFeedback(CurrentInvestigationHint());
            return false;
        }

        position = ClampPinnedPosition(position);
        if (!CreateCard(path, position))
            return false;

        PinnedPhotos.Add(path, position);
        InvestigationOrder.Add(path);
        CandidatePhotos.Remove(path);
        rejectedPhotos = 0;
        RefreshEvidenceNumbers();
        UpdateThreads();
        RefreshGuidedInterface();
        FlashPin(path);
        StartCoroutine(AnimateAcceptance(cards[path]));
        ShowGuidedFeedback(ClueReaction(step, evidence), 3.6f, thenShowCurrentHint: true);
        SaveBoardLayout();
        return true;
    }

    private static string ClueReaction(int step, PhotoEvidence evidence)
    {
        bool Has(string detail) => evidence.Details?.Contains(detail) == true;
        switch (step)
        {
            case 0: return "That baby's blanket... I know that pattern.";
            case 1: return Has(PhotoEvidence.PaidMark) ? "'Paid'... Someone settled the debt." :
                "I can make out some of the writing. I'll keep this here.";
            case 2: return Has(PhotoEvidence.CertificateBirthDate) ? "March 2, 1995. The same day I was born." :
                "The doctor changed the signature on this certificate.";
            case 3: return "A crackdown on human trafficking. In 2008.";
            case 4:
                if (Has(PhotoEvidence.LeftLedgerEntry) && Has(PhotoEvidence.RightLedgerEntry))
                    return "June 14 and 15. Both trips ended at the waterworks dormitory.";
                if (Has(PhotoEvidence.LeftLedgerEntry))
                    return "On June 14, two people were taken to the waterworks dormitory.";
                if (Has(PhotoEvidence.RightLedgerEntry))
                    return "June 15. The entry just says 'belongings'... six hundred yuan.";
                return "That trip to the waterworks dormitory... I should remember it.";
            case 5: return "The same fabric. Someone kept it all these years.";
            case 6: return "That name... It's so close to mine. And there's a date, too.";
            default: return "She kept these train tickets all those years.";
        }
    }

    private void TryConnectInvestigation(string from, string to)
    {
        if (!AwaitingThread)
        {
            ShowGuidedFeedback(InvestigationComplete ? "All seven threads are in place." : "Pin the next photo to start another thread.");
            return;
        }

        int next = Connections.Count;
        string first = InvestigationOrder[next];
        string second = InvestigationOrder[next + 1];
        if ((from != first || to != second) && (from != second || to != first))
        {
            ShowGuidedFeedback("That thread leads somewhere else. Try the two highlighted pins.");
            return;
        }

        AddConnection(first, second);
        SetConnecting(false);
        FlashPin(first);
        FlashPin(second);
        RefreshGuidedInterface();
        if (next == 3)
        {
            PhotoEvidence ledger = PhotoStorage.ReadEvidence(second);
            PhotoEvidence note = PhotoStorage.ReadEvidence(InvestigationOrder[1]);
            if (ledger?.Details?.Contains(PhotoEvidence.RightLedgerEntry) == true &&
                note?.Details?.Contains(PhotoEvidence.PaidMark) == true)
            {
                ShowGuidedFeedback("The June 15 entry and that 'paid' mark... I should keep them together.",
                    3.2f, thenShowCurrentHint: true);
                return;
            }
        }
        ShowGuidedFeedback(CurrentInvestigationHint());
    }

    private void RemoveInvestigationPhoto(string path)
    {
        int index = InvestigationOrder.IndexOf(path);
        if (index < 0)
            return;

        for (int i = index; i < InvestigationOrder.Count; i++)
        {
            string returned = InvestigationOrder[i];
            if (returned != path && !CandidatePhotos.Contains(returned))
                CandidatePhotos.Add(returned);
            if (cards.TryGetValue(returned, out RectTransform card))
                Destroy(card.gameObject);
            cards.Remove(returned);
            PinnedPhotos.Remove(returned);
            pinFlashes.Remove(returned);
        }
        InvestigationOrder.RemoveRange(index, InvestigationOrder.Count - index);
        int keptLinks = Mathf.Max(0, index - 1);
        if (keptLinks < Connections.Count)
            Connections.RemoveRange(keptLinks, Connections.Count - keptLinks);
        rejectedPhotos = 0;
        RebuildThreads();
        RefreshGuidedInterface();
        ShowGuidedFeedback(CurrentInvestigationHint());
        SaveBoardLayout();
    }

    private string CurrentInvestigationHint()
    {
        if (AwaitingThread)
            return "Use Connect to draw a thread between the two highlighted pins.";
        if (InvestigationComplete)
            return "The pieces fit. Select Confirm.";
        int step = Mathf.Min(InvestigationOrder.Count, InvestigationHints.Length - 1);
        return rejectedPhotos >= 2 ? CloseupHints[step] : InvestigationHints[step];
    }

    private void RefreshGuidedInterface()
    {
        if (investigationHint == null)
            return;

        RefreshPhotoRail();
        investigationProgress.text = $"{InvestigationOrder.Count} / {FinalInvestigation.ClueCount}";
        HideGuidedFeedback();
    }

    private void HideGuidedFeedback()
    {
        if (guidedFeedback != null)
            StopCoroutine(guidedFeedback);
        guidedFeedback = null;
        if (investigationHintOpacity != null)
            investigationHintOpacity.alpha = 0f;
    }

    private void ShowGuidedFeedback(string message, float duration = InvestigationHintDuration, bool thenShowCurrentHint = false)
    {
        if (investigationHint == null)
            return;
        HideGuidedFeedback();
        guidedFeedback = StartCoroutine(PlayGuidedFeedback(message, duration, thenShowCurrentHint));
    }

    private IEnumerator PlayGuidedFeedback(string message, float duration, bool thenShowCurrentHint)
    {
        yield return FadeGuidedSubtitle(message, duration);
        if (thenShowCurrentHint)
            yield return FadeGuidedSubtitle(CurrentInvestigationHint(), InvestigationHintDuration);
        guidedFeedback = null;
    }

    private IEnumerator FadeGuidedSubtitle(string message, float duration)
    {
        SetInvestigationHint(message);
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float fade = Mathf.Min(Mathf.Clamp01(time / 0.21f), Mathf.Clamp01((duration - time) / 0.3f));
            investigationHintOpacity.alpha = Mathf.SmoothStep(0f, 1f, fade);
            yield return null;
        }
        investigationHintOpacity.alpha = 0f;
    }

    private void SetInvestigationHint(string message)
    {
        investigationHint.text = message;
        investigationHint.fontSize = 28;
        var notice = (RectTransform)investigationHint.transform.parent;
        Vector2 textArea = investigationHint.rectTransform.anchorMax - investigationHint.rectTransform.anchorMin;
        float preferredWidth = investigationHint.preferredWidth;
        float width = Mathf.Clamp((preferredWidth + 24f) / textArea.x, 640f, 1120f);
        notice.sizeDelta = new Vector2(width, 82f);
        if (preferredWidth > investigationHint.rectTransform.rect.width)
            investigationHint.fontSize = 24;
        float height = (investigationHint.preferredHeight + 4f) / textArea.y;
        notice.sizeDelta = new Vector2(width, Mathf.Max(82f, Mathf.Ceil(height)));
    }

    private void FlashPin(string path)
    {
        pinFlashes[path] = Time.unscaledTime + 0.48f;
    }

    private IEnumerator AnimateAcceptance(RectTransform card)
    {
        var tick = CreateImage("Accepted", card, Color.clear).rectTransform;
        tick.anchoredPosition = new Vector2(CardSize.x * 0.39f, CardSize.y * 0.42f);
        var opacity = tick.gameObject.AddComponent<CanvasGroup>();
        var shortStroke = CreateImage("Short stroke", tick, PinLight).rectTransform;
        shortStroke.sizeDelta = new Vector2(11f, 3.8f);
        shortStroke.anchoredPosition = new Vector2(-4f, -2f);
        shortStroke.localRotation = Quaternion.Euler(0f, 0f, -40f);
        var longStroke = CreateImage("Long stroke", tick, PinLight).rectTransform;
        longStroke.sizeDelta = new Vector2(20f, 3.8f);
        longStroke.anchoredPosition = new Vector2(6f, 2f);
        longStroke.localRotation = Quaternion.Euler(0f, 0f, 52f);
        for (float elapsed = 0f; elapsed < 1.6f && tick != null; elapsed += Time.unscaledDeltaTime)
        {
            float appear = Mathf.SmoothStep(0f, 1f, elapsed / 0.18f);
            opacity.alpha = appear * Mathf.Clamp01((1.6f - elapsed) / 0.35f);
            tick.localScale = Vector3.one * Mathf.Lerp(0.68f, 1f, appear);
            yield return null;
        }
        if (tick != null)
            Destroy(tick.gameObject);
    }

    private void UpdateGuidedPins()
    {
        if (investigationHint == null)
            return;
        int next = Connections.Count;
        foreach (var entry in cards)
        {
            Image pin = entry.Value.Find("Pin").GetComponent<Image>();
            bool target = AwaitingThread &&
                (entry.Key == InvestigationOrder[next] || entry.Key == InvestigationOrder[next + 1]);
            float pulse = target ? 0.52f + Mathf.Sin(Time.unscaledTime * 4f) * 0.34f : 0f;
            if (pinFlashes.TryGetValue(entry.Key, out float stop))
                pulse = Mathf.Max(pulse, Mathf.Clamp01((stop - Time.unscaledTime) / 0.32f));

            pin.color = Color.Lerp(ThreadColor, PinLight, pulse);
            pin.rectTransform.localScale = Vector3.one * (1f + pulse * 0.55f);
        }
    }
}
