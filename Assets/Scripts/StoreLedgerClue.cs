using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class StoreLedgerClue : MonoBehaviour
{
    internal enum Dialogue { Ledger, Form, Photo, RightPage, AllProps }

    private enum BookState { Closed, Turning, Open }
    private enum CoverDrag { Undecided, SwipeLeft, Move }

    private const float SwipeDistance = 70f;
    private static readonly Rect CoverArt = Rect.MinMaxRect(0.327f, 0.09f, 0.667f, 0.98f);
    private static readonly Rect LeftSheet = Rect.MinMaxRect(0.14f, 0.09f, 0.475f, 0.895f);
    private static readonly Rect RightSheet = Rect.MinMaxRect(0.475f, 0.09f, 0.795f, 0.895f);
    private static readonly Rect SpreadArt = Rect.MinMaxRect(0.095f, 0.07f, 0.85f, 0.94f);
    private static readonly Rect FormArt = Rect.MinMaxRect(0.19f, 0.047f, 0.855f, 0.968f);
    private static readonly Rect PhotoArt = Rect.MinMaxRect(0.216f, 0.047f, 0.81f, 0.953f);

    private DragFoldItem item;
    private RectTransform desk;
    private Image cover;
    private Image spread;
    private Image form;
    private Image photo;
    private CanvasGroup coverGroup;
    private CanvasGroup spreadGroup;
    private NotebookPullHint hint;
    private RawImage turningPage;
    private Action<Dialogue> playDialogue;
    private BookState state;
    private CoverDrag coverDrag;
    private Vector2 dragStart;
    private Vector2 pieceOffset;
    private Vector2 pieceDragStart;
    private Image movingPiece;
    private AudioSource moveSound;
    private AudioSource openSound;
    private AudioSource closeSound;
    private bool playedMoveSound;
    private bool photoClipped;
    private bool photoExamined;
    private bool rightPageExamined;
    private bool allPropsDialoguePending;
    private bool openingDialogueScheduled;
    private bool openingDialogueQueued;
    private bool formMoved;
    private readonly Queue<Dialogue> pendingDialogue = new Queue<Dialogue>();

    internal void Initialize(DragFoldItem ledgerItem, RectTransform lowerDesk, Image openBook,
        Image application, Image vanPicture, Action<Dialogue> showDialogue, AudioSource documentsSound,
        AudioSource ledgerOpenSound, AudioSource ledgerCloseSound)
    {
        item = ledgerItem;
        desk = lowerDesk;
        cover = item.LowerImage;
        spread = openBook;
        form = application;
        photo = vanPicture;
        playDialogue = showDialogue;
        moveSound = documentsSound;
        openSound = ledgerOpenSound;
        closeSound = ledgerCloseSound;
        item.MovementLocked = () => state != BookState.Closed;
        item.KeepLowerImageBelowDividerWhileLocked = true;

        cover.GetComponent<DragFoldProxy>().enabled = false;
        coverGroup = cover.gameObject.AddComponent<CanvasGroup>();
        SetHitArea(cover, CoverArt);
        SetHitArea(item.GetComponent<Image>(), CoverArt);
        AddEvent(cover, EventTriggerType.BeginDrag, BeginCoverDrag);
        AddEvent(cover, EventTriggerType.Drag, DragCover);
        AddEvent(cover, EventTriggerType.EndDrag, EndCoverDrag);

        Vector2 authoredCenter = desk.InverseTransformPoint(spread.rectTransform.position);
        float aspect = spread.sprite.rect.width / spread.sprite.rect.height;
        float height = Mathf.Min(desk.rect.height * 0.9f, desk.rect.width * 0.76f / aspect);
        PreparePiece(spread, height, SpreadArt);
        spread.rectTransform.anchoredPosition = ClampToDesk(authoredCenter, spread.rectTransform.rect.size * 0.5f);
        spreadGroup = spread.gameObject.AddComponent<CanvasGroup>();
        AddEvent(spread, EventTriggerType.PointerClick, ClickSpread);

        PreparePiece(form, height * 0.77f, FormArt);
        PreparePiece(photo, height * 0.23f, PhotoArt);
        BindPiece(form);
        BindPiece(photo);

        turningPage = new GameObject("Ledger Turning Page", typeof(RawImage)).GetComponent<RawImage>();
        turningPage.rectTransform.SetParent(desk, false);
        turningPage.rectTransform.pivot = new Vector2(0f, 0.5f);
        turningPage.raycastTarget = false;
        turningPage.gameObject.SetActive(false);

        hint = new GameObject("Open Ledger Left Hint", typeof(NotebookPullHint)).GetComponent<NotebookPullHint>();
        hint.rectTransform.SetParent(desk, false);
        hint.rectTransform.sizeDelta = new Vector2(65f, 104f);
        hint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        hint.raycastTarget = false;
        hint.gameObject.SetActive(false);
        item.SaveClue = SaveLedger;
        item.RestoreClue = RestoreLedger;
    }

    private void SaveLedger(DragFoldItem.SavedProp saved)
    {
        saved.step = state == BookState.Open ? 1 : 0;
        saved.flags = (photoClipped ? 1 : 0) | (photoExamined ? 2 : 0) | (rightPageExamined ? 4 : 0)
                      | (formMoved ? 8 : 0) | (allPropsDialoguePending ? 16 : 0);
        saved.firstPiece = form.rectTransform.anchoredPosition;
        saved.secondPiece = photo.rectTransform.anchoredPosition;
    }

    private void RestoreLedger(DragFoldItem.SavedProp saved)
    {
        photoClipped = (saved.flags & 1) != 0;
        photoExamined = (saved.flags & 2) != 0;
        rightPageExamined = (saved.flags & 4) != 0;
        formMoved = (saved.flags & 8) != 0;
        allPropsDialoguePending = (saved.flags & 16) != 0;
        openingDialogueQueued = openingDialogueScheduled =
            LevelRunState.HasStartedClue(nameof(StoreLedgerClue) + "." + Dialogue.Ledger);
        if (saved.step == 0)
            return;

        state = BookState.Open;
        DrawTurn(1f);
        coverGroup.blocksRaycasts = false;
        spreadGroup.blocksRaycasts = true;
        spread.gameObject.SetActive(true);
        form.gameObject.SetActive(true);
        photo.gameObject.SetActive(true);
        form.rectTransform.anchoredPosition = saved.firstPiece;
        if (photoClipped)
            PlaceClippedPhoto();
        else
            photo.rectTransform.anchoredPosition = saved.secondPiece;
        if (!openingDialogueScheduled)
        {
            openingDialogueScheduled = true;
            StartCoroutine(AnnounceLedgerEntries());
        }
    }

    private void LateUpdate()
    {
        bool show = state == BookState.Closed && cover.gameObject.activeInHierarchy && coverDrag == CoverDrag.Undecided;
        if (hint.gameObject.activeSelf != show)
            hint.gameObject.SetActive(show);
        if (!show)
            return;

        RectTransform rect = cover.rectTransform;
        Vector2 edge = desk.InverseTransformPoint(rect.TransformPoint(ArtworkPoint(rect, CoverArt, 1f, 0.5f)));
        hint.rectTransform.anchoredPosition = ClampToDesk(edge + Vector2.right * 55f, new Vector2(53f, 36f));
    }

    private void BeginCoverDrag(PointerEventData pointer)
    {
        if (state == BookState.Closed && IsLeft(pointer))
        {
            dragStart = DeskPoint(pointer.pressPosition, pointer.pressEventCamera);
            coverDrag = CoverDrag.Undecided;
        }
    }

    private void DragCover(PointerEventData pointer)
    {
        if (state != BookState.Closed || !IsLeft(pointer))
            return;

        if (coverDrag == CoverDrag.Undecided)
        {
            Vector2 delta = DeskPoint(pointer.position, pointer.pressEventCamera) - dragStart;
            if (delta.sqrMagnitude < 64f)
                return;
            if (-delta.x > Mathf.Abs(delta.y) * 1.15f)
                coverDrag = CoverDrag.SwipeLeft;
            else
            {
                coverDrag = CoverDrag.Move;
                Vector2 position = pointer.position;
                pointer.position = pointer.pressPosition;
                item.BeginFromPointer(pointer, true);
                pointer.position = position;
            }
        }

        if (coverDrag == CoverDrag.Move)
            item.DragFromPointer(pointer);
    }

    private void EndCoverDrag(PointerEventData pointer)
    {
        if (coverDrag == CoverDrag.Move && pointer.button == PointerEventData.InputButton.Left)
            item.EndFromPointer();
        if (!IsLeft(pointer) || state != BookState.Closed)
            return;

        Vector2 delta = DeskPoint(pointer.position, pointer.pressEventCamera) - dragStart;
        bool open = coverDrag == CoverDrag.SwipeLeft && -delta.x >= SwipeDistance &&
            Mathf.Abs(delta.y) < -delta.x * 0.78f;
        coverDrag = CoverDrag.Undecided;
        if (open)
            StartCoroutine(FlipBook(true));
    }

    private IEnumerator FlipBook(bool opening)
    {
        state = BookState.Turning;
        (opening ? openSound : closeSound)?.Play();
        spreadGroup.blocksRaycasts = false;
        coverGroup.blocksRaycasts = false;
        form.gameObject.SetActive(false);
        photo.gameObject.SetActive(false);
        spread.gameObject.SetActive(true);

        RectTransform page = turningPage.rectTransform;
        RectTransform openRect = spread.rectTransform;
        page.sizeDelta = Vector2.Scale(openRect.rect.size, new Vector2(0.34f, 0.82f));
        page.anchoredPosition = openRect.anchoredPosition + Vector2.Scale(openRect.rect.size, new Vector2(-0.024f, 0f));
        turningPage.gameObject.SetActive(true);

        const float duration = 0.42f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            DrawTurn(opening ? t : 1f - t);
            yield return null;
        }

        DrawTurn(opening ? 1f : 0f);
        turningPage.gameObject.SetActive(false);
        spread.gameObject.SetActive(opening);
        spreadGroup.blocksRaycasts = opening;
        coverGroup.blocksRaycasts = !opening;
        state = opening ? BookState.Open : BookState.Closed;
        if (opening)
        {
            StackDocuments();
            if (!openingDialogueScheduled)
            {
                openingDialogueScheduled = true;
                StartCoroutine(AnnounceLedgerEntries());
            }
        }
    }

    private void DrawTurn(float progress)
    {
        bool back = progress >= 0.5f;
        Sprite sprite = back ? spread.sprite : cover.sprite;
        Rect region = back ? LeftSheet : CoverArt;
        Rect source = sprite.rect;
        Texture2D texture = sprite.texture;
        float x = (source.x + source.width * (back ? region.xMax : region.xMin)) / texture.width;
        float y = (source.y + source.height * region.yMin) / texture.height;
        float width = source.width * region.width / texture.width;
        turningPage.texture = texture;
        turningPage.uvRect = new Rect(x, y, back ? -width : width, source.height * region.height / texture.height);
        turningPage.rectTransform.localRotation = Quaternion.Euler(0f, 180f * progress, -3f * Mathf.Sin(progress * Mathf.PI));
        float shade = Mathf.Lerp(1f, 0.72f, Mathf.Sin(progress * Mathf.PI));
        float pageAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress, 1f - progress) * 7f);
        turningPage.color = new Color(shade, shade, shade, pageAlpha);
        coverGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, progress * 2f);
        spreadGroup.alpha = Mathf.SmoothStep(0f, 1f, progress * 2.7f);
    }

    private IEnumerator AnnounceLedgerEntries()
    {
        yield return new WaitForSecondsRealtime(2f);
        openingDialogueQueued = true;
        playDialogue(Dialogue.Ledger);
        while (pendingDialogue.Count > 0)
            playDialogue(pendingDialogue.Dequeue());
    }

    private void Announce(Dialogue dialogue)
    {
        if (openingDialogueQueued)
            playDialogue(dialogue);
        else
            pendingDialogue.Enqueue(dialogue);
    }

    internal void AnnounceAllProps()
    {
        if (formMoved)
            Announce(Dialogue.AllProps);
        else
            allPropsDialoguePending = true;
    }

    private void ClickSpread(PointerEventData pointer)
    {
        if (state != BookState.Open || !IsLeft(pointer) || pointer.dragging)
            return;

        RectTransform page = spread.rectTransform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(page, pointer.position,
                pointer.pressEventCamera, out Vector2 point) && ArtworkBounds(page, RightSheet).Contains(point))
        {
            if (!rightPageExamined)
            {
                rightPageExamined = true;
                Announce(Dialogue.RightPage);
            }
            return;
        }

        if (IsOnLedger(form) && IsOnLedger(photo))
            StartCoroutine(FlipBook(false));
    }

    private void StackDocuments()
    {
        RectTransform page = spread.rectTransform;
        form.rectTransform.anchoredPosition = page.anchoredPosition + Vector2.Scale(page.rect.size, new Vector2(0.185f, 0.004f));
        photoClipped = true;
        PlaceClippedPhoto();
        form.gameObject.SetActive(true);
        photo.gameObject.SetActive(true);
    }

    private void PlaceClippedPhoto()
    {
        RectTransform rect = form.rectTransform;
        photo.rectTransform.anchoredPosition = rect.anchoredPosition + Vector2.Scale(rect.rect.size, new Vector2(-0.151f, 0.338f));
        photo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 7f);
    }

    private void BindPiece(Image piece)
    {
        AddEvent(piece, EventTriggerType.BeginDrag, pointer =>
        {
            if (state != BookState.Open || !IsLeft(pointer))
                return;
            movingPiece = piece;
            playedMoveSound = false;
            pieceDragStart = piece.rectTransform.anchoredPosition;
            pieceOffset = pieceDragStart - DeskPoint(pointer.pressPosition, pointer.pressEventCamera);
        });
        AddEvent(piece, EventTriggerType.Drag, pointer => MovePiece(piece, pointer));
        AddEvent(piece, EventTriggerType.EndDrag, pointer =>
        {
            if (movingPiece != piece)
                return;
            MovePiece(piece, pointer);
            movingPiece = null;
            if (piece != photo)
                return;

            RectTransform formRect = form.rectTransform;
            Vector2 photoCenter = formRect.InverseTransformPoint(photo.rectTransform.position);
            Vector2 clipPoint = Vector2.Scale(formRect.rect.size, new Vector2(-0.151f, 0.338f));
            photoClipped = Vector2.Distance(photoCenter, clipPoint) < photo.rectTransform.rect.height * 0.35f;
            if (photoClipped)
                PlaceClippedPhoto();
        });
    }

    private void MovePiece(Image piece, PointerEventData pointer)
    {
        if (movingPiece != piece || !IsLeft(pointer))
            return;
        RectTransform rect = piece.rectTransform;
        rect.anchoredPosition = ClampToDesk(DeskPoint(pointer.position, pointer.pressEventCamera) + pieceOffset,
            rect.rect.size * 0.5f);
        bool moved = (rect.anchoredPosition - pieceDragStart).sqrMagnitude >= 1f;
        if (moved && !playedMoveSound)
        {
            playedMoveSound = true;
            moveSound?.Play();
        }
        if (piece == photo)
        {
            if (moved && formMoved && !photoExamined)
            {
                photoExamined = true;
                Announce(Dialogue.Photo);
            }
            return;
        }

        if (photoClipped)
            PlaceClippedPhoto();
        if (moved && !formMoved)
        {
            formMoved = true;
            Announce(Dialogue.Form);
            if (allPropsDialoguePending)
                Announce(Dialogue.AllProps);
        }
    }

    private void PreparePiece(Image image, float height, Rect art)
    {
        RectTransform rect = image.rectTransform;
        rect.SetParent(desk, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
        rect.sizeDelta = new Vector2(height * image.sprite.rect.width / image.sprite.rect.height, height);
        image.raycastTarget = true;
        SetHitArea(image, art);
        image.gameObject.SetActive(false);
    }

    private bool IsOnLedger(Image piece)
    {
        RectTransform page = spread.rectTransform;
        Rect art = piece == form ? FormArt : PhotoArt;
        Vector2 center = page.InverseTransformPoint(piece.rectTransform.TransformPoint(ArtworkPoint(piece.rectTransform, art, 0.5f, 0.5f)));
        return ArtworkBounds(page, SpreadArt).Contains(center);
    }

    private static bool IsLeft(PointerEventData pointer) =>
        pointer.button == PointerEventData.InputButton.Left && !TutorialInputShield.IsActive;

    private Vector2 DeskPoint(Vector2 screen, Camera eventCamera)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(desk, screen, eventCamera, out Vector2 result);
        return result;
    }

    private Vector2 ClampToDesk(Vector2 position, Vector2 halfSize) => new Vector2(
        Mathf.Clamp(position.x, desk.rect.xMin + halfSize.x, desk.rect.xMax - halfSize.x),
        Mathf.Clamp(position.y, desk.rect.yMin + halfSize.y, desk.rect.yMax - halfSize.y));

    private static Vector2 ArtworkPoint(RectTransform rect, Rect art, float x, float y) => rect.rect.min +
        Vector2.Scale(rect.rect.size, new Vector2(Mathf.Lerp(art.xMin, art.xMax, x), Mathf.Lerp(art.yMin, art.yMax, y)));

    private static Rect ArtworkBounds(RectTransform rect, Rect art) => new Rect(
        ArtworkPoint(rect, art, 0f, 0f), Vector2.Scale(rect.rect.size, art.size));

    private static void SetHitArea(Image image, Rect art)
    {
        Vector2 size = image.rectTransform.rect.size;
        image.raycastPadding = new Vector4(art.xMin * size.x, art.yMin * size.y,
            (1f - art.xMax) * size.x, (1f - art.yMax) * size.y);
    }

    private static void AddEvent(Image image, EventTriggerType type, Action<PointerEventData> callback)
    {
        EventTrigger trigger = image.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = image.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => callback((PointerEventData)data));
        trigger.triggers.Add(entry);
    }
}
