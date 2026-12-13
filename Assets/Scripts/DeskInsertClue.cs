using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class DeskInsertClue : MonoBehaviour
{
    private static readonly Rect BoxArt = Rect.MinMaxRect(0.167f, 0.065f, 0.501f, 0.89f);
    private static readonly Rect BandageArt = Rect.MinMaxRect(0.30f, 0.50f, 0.67f, 0.82f);
    private static readonly Rect LocketArt = Rect.MinMaxRect(0.08f, 0.17f, 0.955f, 0.885f);
    private static readonly Rect LocketSlot = Rect.MinMaxRect(0.53f, 0.19f, 0.89f, 0.62f);
    private static readonly Rect PortraitArt = Rect.MinMaxRect(0.435f, 0.175f, 0.695f, 0.705f);
    private static readonly Rect PortraitCrop = Rect.MinMaxRect(0.426f, 0.152f, 0.709f, 0.715f);

    private RectTransform host;
    private RectTransform desk;
    private Image piece;
    private Image pieceArtwork;
    private Image flap;
    private Sprite flapCrop;
    private Sprite front;
    private Sprite back;
    private Action onLocketReady;
    private Action onPortraitFlipped;
    private Vector2 mountedSize;
    private Vector2 mountedPosition;
    private Quaternion mountedRotation;
    private Vector2 dragOffset;
    private Rect hostArt;
    private Rect insertArt;
    private bool locket;
    private bool loose;
    private bool dragging;
    private bool animating;
    private bool portraitBack;
    private float readyAt = -1f;

    internal void InitializeBandages(DragFoldItem item, RectTransform lowerDesk, Image bandages)
    {
        Initialize(item, lowerDesk, bandages, BoxArt, BandageArt);
        RectTransform rect = piece.rectTransform;
        rect.SetParent(desk, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = new Vector2(515f, 515f * front.rect.height / front.rect.width);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        DeskPropArt.HitArea(piece, insertArt);
        piece.gameObject.SetActive(false);
        DeskPropArt.HitArea(item.GetComponent<Image>(), BoxArt);

        Rect crop = Rect.MinMaxRect(0.233f, 0.785f, 0.464f, 0.89f);
        flapCrop = DeskPropArt.Crop(item.LowerImage.sprite, crop);
        flap = new GameObject("Bandage Box Flap", typeof(Image)).GetComponent<Image>();
        flap.rectTransform.SetParent(host, false);
        flap.rectTransform.anchorMin = flap.rectTransform.anchorMax = new Vector2(crop.center.x, crop.yMin);
        flap.rectTransform.pivot = new Vector2(0.5f, 0f);
        flap.rectTransform.sizeDelta = Vector2.Scale(host.rect.size, crop.size);
        flap.sprite = flapCrop;
        flap.raycastTarget = false;
        flap.gameObject.SetActive(false);
        DeskPropArt.On(item.LowerImage, EventTriggerType.PointerClick, pointer =>
        {
            if (DeskPropArt.Left(pointer) && !pointer.dragging && !loose && !animating)
                StartCoroutine(OpenBandageBox());
        });
    }

    internal void InitializeLocket(DragFoldItem item, RectTransform lowerDesk, Image opened,
        Image portrait, Sprite reverse, Action showLocket, Action showName, AudioSource flipSound)
    {
        locket = true;
        onLocketReady = showLocket;
        onPortraitFlipped = showName;
        RectTransform openRect = opened.rectTransform;
        item.LowerImage.rectTransform.sizeDelta = openRect.rect.size * 0.75f;
        Vector2 offset = openRect.InverseTransformPoint(portrait.rectTransform.position);
        mountedPosition = offset * 0.75f;
        mountedRotation = Quaternion.Inverse(openRect.rotation) * portrait.rectTransform.rotation;
        mountedSize = portrait.rectTransform.rect.size * 0.75f;

        Initialize(item, lowerDesk, portrait, LocketArt, PortraitArt);
        SeatPortrait();
        DeskPropArt.HitArea(piece, insertArt);
        pieceArtwork = DeskPropArt.Artwork(piece);
        front = DeskPropArt.Crop(front, PortraitCrop);
        front.name = portrait.sprite.name;
        back = DeskPropArt.Crop(reverse, PortraitCrop);
        back.name = reverse.name;
        pieceArtwork.sprite = front;
        pieceArtwork.preserveAspect = false;
        pieceArtwork.rectTransform.anchorMin = PortraitCrop.min;
        pieceArtwork.rectTransform.anchorMax = PortraitCrop.max;
        piece.gameObject.SetActive(true);
        DeskPropArt.On(piece, EventTriggerType.PointerClick, pointer =>
        {
            if (DeskPropArt.Left(pointer) && !pointer.dragging && !animating && readyAt >= 0f && Time.unscaledTime >= readyAt)
                StartCoroutine(FlipPortrait(flipSound));
        });
    }

    private void Initialize(DragFoldItem item, RectTransform lowerDesk, Image insert, Rect surfaceArt, Rect artwork)
    {
        host = item.LowerImage.rectTransform;
        desk = lowerDesk;
        piece = insert;
        front = insert.sprite;
        hostArt = surfaceArt;
        insertArt = artwork;
        item.MovementLocked = () => loose || animating;
        item.KeepLowerImageBelowDividerWhileLocked = true;
        item.SaveClue = saved =>
        {
            saved.flags = (loose ? 1 : 0) | (portraitBack ? 2 : 0) | (readyAt >= 0f ? 4 : 0);
            saved.firstPiece = piece.rectTransform.anchoredPosition;
        };
        item.RestoreClue = saved =>
        {
            loose = (saved.flags & 1) != 0;
            if (locket)
            {
                portraitBack = (saved.flags & 2) != 0;
                pieceArtwork.sprite = portraitBack ? back : front;
                if ((saved.flags & 4) != 0)
                    readyAt = Time.unscaledTime;
                if (loose)
                {
                    piece.rectTransform.SetParent(desk, true);
                    piece.rectTransform.anchorMin = piece.rectTransform.anchorMax = Vector2.one * 0.5f;
                }
            }
            else
            {
                piece.gameObject.SetActive(loose);
                flap.gameObject.SetActive(loose);
                if (loose)
                {
                    flap.rectTransform.localRotation = Quaternion.Euler(-132f, 0f, -4f);
                    flap.rectTransform.anchoredPosition = Vector2.up * (host.rect.height * 0.09f);
                }
            }
            if (loose)
                piece.rectTransform.anchoredPosition = saved.firstPiece;
        };
        DeskPropArt.HitArea(item.LowerImage, surfaceArt);
        DeskPropArt.On(piece, EventTriggerType.BeginDrag, BeginPieceDrag);
        DeskPropArt.On(piece, EventTriggerType.Drag, DragPiece);
        DeskPropArt.On(piece, EventTriggerType.EndDrag, EndPieceDrag);
    }

    private void LateUpdate()
    {
        if (!locket || readyAt >= 0f)
            return;

        Rect art = DeskPropArt.Bounds(host, LocketArt);
        Vector3 upperEdge = desk.InverseTransformPoint(host.TransformPoint(art.center.x, art.yMax, 0f));
        if (upperEdge.y <= desk.rect.yMax)
        {
            readyAt = Time.unscaledTime + 3f;
            onLocketReady();
        }
    }

    private IEnumerator OpenBandageBox()
    {
        animating = true;
        flap.gameObject.SetActive(true);
        Vector2 origin = desk.InverseTransformPoint(flap.rectTransform.position);
        const float lidDuration = 0.20f;
        for (float elapsed = 0f; elapsed < lidDuration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / lidDuration);
            flap.rectTransform.localRotation = Quaternion.Euler(-132f * t, 0f, -4f * t);
            flap.rectTransform.anchoredPosition = Vector2.up * (host.rect.height * 0.09f * t);
            yield return null;
        }
        flap.rectTransform.localRotation = Quaternion.Euler(-132f, 0f, -4f);
        flap.rectTransform.anchoredPosition = Vector2.up * (host.rect.height * 0.09f);

        RectTransform rect = piece.rectTransform;
        Vector2 insertCenter = ArtCenterOffset(rect);
        Vector2 visibleHalf = DeskPropArt.Bounds(rect, insertArt).size * 0.5f;
        float side = origin.x + 250f + visibleHalf.x <= desk.rect.xMax ? 1f : -1f;
        Vector2 destination = ClampVisibleCenter(origin + new Vector2(side * 246f, -90f), visibleHalf) - insertCenter;
        Vector2 start = origin - insertCenter;
        rect.anchoredPosition = start;
        piece.color = new Color(1f, 1f, 1f, 0f);
        piece.raycastTarget = false;
        piece.gameObject.SetActive(true);
        const float pullDuration = 0.28f;
        for (float elapsed = 0f; elapsed < pullDuration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / pullDuration);
            rect.anchoredPosition = Vector2.Lerp(start, destination, t);
            piece.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 3f));
            yield return null;
        }
        rect.anchoredPosition = destination;
        piece.color = Color.white;
        piece.raycastTarget = true;
        loose = true;
        animating = false;
    }

    private IEnumerator FlipPortrait(AudioSource flipSound)
    {
        animating = true;
        flipSound?.Play();
        yield return DeskPropArt.Flip(pieceArtwork, portraitBack ? front : back);
        portraitBack = !portraitBack;
        animating = false;
        if (portraitBack)
            onPortraitFlipped();
    }

    private void BeginPieceDrag(PointerEventData pointer)
    {
        if (!DeskPropArt.Left(pointer) || animating)
            return;

        RectTransform rect = piece.rectTransform;
        if (!loose && locket)
        {
            Vector3 world = rect.position;
            rect.SetParent(desk, true);
            rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
            rect.position = world;
            loose = true;
        }
        if (!loose)
            return;

        dragOffset = rect.anchoredPosition - DeskPropArt.Point(desk, pointer, pointer.pressPosition);
        dragging = true;
    }

    private void DragPiece(PointerEventData pointer)
    {
        if (!dragging || !DeskPropArt.Left(pointer))
            return;

        RectTransform rect = piece.rectTransform;
        Vector2 offset = ArtCenterOffset(rect);
        Vector2 size = DeskPropArt.Bounds(rect, insertArt).size;
        Vector2 right = desk.InverseTransformVector(rect.TransformVector(Vector2.right * size.x * 0.5f));
        Vector2 up = desk.InverseTransformVector(rect.TransformVector(Vector2.up * size.y * 0.5f));
        Vector2 half = new Vector2(Mathf.Abs(right.x) + Mathf.Abs(up.x), Mathf.Abs(right.y) + Mathf.Abs(up.y));
        Vector2 target = DeskPropArt.Point(desk, pointer, pointer.position) + dragOffset;
        rect.anchoredPosition = ClampVisibleCenter(target + offset, half) - offset;
    }

    private void EndPieceDrag(PointerEventData pointer)
    {
        if (!dragging || pointer.button != PointerEventData.InputButton.Left)
            return;

        DragPiece(pointer);
        dragging = false;
        RectTransform rect = piece.rectTransform;
        Rect target = DeskPropArt.Bounds(host, locket ? LocketSlot : hostArt);
        if (!target.Contains(host.InverseTransformPoint(rect.TransformPoint(DeskPropArt.Bounds(rect, insertArt).center))) &&
            !target.Contains(DeskPropArt.Point(host, pointer, pointer.position)))
            return;

        if (locket)
            SeatPortrait();
        else
        {
            flap.gameObject.SetActive(false);
            piece.gameObject.SetActive(false);
        }
        loose = false;
    }

    private void SeatPortrait()
    {
        RectTransform rect = piece.rectTransform;
        rect.SetParent(host, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = mountedSize;
        rect.anchoredPosition = mountedPosition;
        rect.localScale = Vector3.one;
        rect.localRotation = mountedRotation;
    }

    private Vector2 ArtCenterOffset(RectTransform rect) =>
        desk.InverseTransformVector(rect.TransformVector(DeskPropArt.Bounds(rect, insertArt).center));

    private Vector2 ClampVisibleCenter(Vector2 point, Vector2 half) => new Vector2(
        Mathf.Clamp(point.x, desk.rect.xMin + half.x, desk.rect.xMax - half.x),
        Mathf.Clamp(point.y, desk.rect.yMin + half.y, desk.rect.yMax - half.y));

    private void OnDisable()
    {
        readyAt = -1f;
        if (pieceArtwork != null)
        {
            pieceArtwork.sprite = front;
            pieceArtwork.rectTransform.localScale = Vector3.one;
        }
        portraitBack = animating = false;
    }

    private void OnDestroy()
    {
        if (flapCrop != null)
            Destroy(flapCrop);
        if (locket)
        {
            if (front != null)
                Destroy(front);
            if (back != null)
                Destroy(back);
        }
    }
}
