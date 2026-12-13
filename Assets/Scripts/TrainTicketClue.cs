using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Sprites;
using UnityEngine.UI;

internal sealed class TrainTicketClue : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private enum Gesture { Undecided, PullRight, Move }

    private const float SwipeDistance = 68f;
    private static readonly Rect BundleArt = Rect.MinMaxRect(0.04f, 0.22f, 0.975f, 0.80f);
    private DragFoldItem bundle;
    private RectTransform desk;
    private RectTransform bundleRect;
    private RectTransform ticket;
    private Image ticketImage;
    private NotebookPullHint hint;
    private Action onExtracted;
    private AudioSource returnSound;
    private Gesture gesture;
    private Vector2 pressPoint;
    private Vector2 ticketDragOffset;
    private bool extracted;
    private bool animating;
    private bool draggingTicket;

    internal void Initialize(DragFoldItem stack, RectTransform lowerDesk, Sprite artwork, Action showClue,
        AudioSource ticketReturnSound)
    {
        bundle = stack;
        desk = lowerDesk;
        bundleRect = (RectTransform)transform;
        onExtracted = showClue;
        returnSound = ticketReturnSound;
        bundle.MovementLocked = () => extracted;
        bundle.KeepLowerImageBelowDividerWhileLocked = true;
        GetComponent<DragFoldProxy>().enabled = false;
        Vector2 stackSize = bundleRect.rect.size;
        GetComponent<Image>().raycastPadding = new Vector4(stackSize.x * BundleArt.xMin, stackSize.y * BundleArt.yMin,
            stackSize.x * (1f - BundleArt.xMax), stackSize.y * (1f - BundleArt.yMax));

        ticketImage = new GameObject("关卡五 抽出的车票", typeof(Image)).GetComponent<Image>();
        ticketImage.sprite = artwork;
        ticket = ticketImage.rectTransform;
        ticket.SetParent(desk, false);
        ticket.anchorMin = ticket.anchorMax = Vector2.one * 0.5f;
        SizeTicketToBundle();
        ticketImage.raycastTarget = false;
        ticket.gameObject.SetActive(false);
        var drag = ticket.gameObject.AddComponent<EventTrigger>();
        AddDragEvent(drag, EventTriggerType.BeginDrag, BeginLooseTicketDrag);
        AddDragEvent(drag, EventTriggerType.Drag, DragLooseTicket);
        AddDragEvent(drag, EventTriggerType.EndDrag, EndLooseTicketDrag);

        hint = new GameObject("Pull Ticket Right Hint", typeof(NotebookPullHint)).GetComponent<NotebookPullHint>();
        hint.rectTransform.SetParent(desk, false);
        hint.rectTransform.sizeDelta = new Vector2(65f, 104f);
        hint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        hint.raycastTarget = false;
        hint.gameObject.SetActive(false);
        stack.SaveClue = saved =>
        {
            saved.step = extracted && ticket.gameObject.activeSelf ? 1 : 0;
            saved.firstPiece = ticket.anchoredPosition;
        };
        stack.RestoreClue = saved =>
        {
            if (saved.step == 0)
                return;
            extracted = true;
            SizeTicketToBundle();
            ticket.anchoredPosition = saved.firstPiece;
            ticket.localRotation = Quaternion.Euler(0f, 0f, -4f);
            ticketImage.raycastTarget = true;
            ticket.gameObject.SetActive(true);
        };
    }

    private void LateUpdate()
    {
        bool show = !extracted && gesture == Gesture.Undecided;
        if (hint.gameObject.activeSelf != show)
            hint.gameObject.SetActive(show);
        if (!show)
            return;

        Vector2 center = desk.InverseTransformPoint(bundleRect.position);
        float edge = desk.InverseTransformPoint(bundleRect.TransformPoint(bundleRect.rect.xMax, 0f, 0f)).x;
        hint.rectTransform.anchoredPosition = ClampToDesk(new Vector2(edge + 50f, center.y), new Vector2(53f, 36f));
    }

    private void OnDisable()
    {
        if (hint != null)
            hint.gameObject.SetActive(false);
        gesture = Gesture.Undecided;
    }

    private void BeginLooseTicketDrag(PointerEventData pointer)
    {
        if (!extracted || animating || !IsLeft(pointer))
            return;

        ticketDragOffset = ticket.anchoredPosition - DeskPoint(pointer.position, pointer.pressEventCamera);
        draggingTicket = true;
    }

    private void DragLooseTicket(PointerEventData pointer)
    {
        if (draggingTicket && IsLeft(pointer))
            ticket.anchoredPosition = ClampToDesk(DeskPoint(pointer.position, pointer.pressEventCamera) + ticketDragOffset,
                ticket.rect.size * 0.5f);
    }

    private void EndLooseTicketDrag(PointerEventData pointer)
    {
        if (!draggingTicket || pointer.button != PointerEventData.InputButton.Left)
            return;

        DragLooseTicket(pointer);
        draggingTicket = false;
        Rect bounds = bundleRect.rect;
        Rect artwork = new Rect(bounds.min + Vector2.Scale(bounds.size, BundleArt.min),
            Vector2.Scale(bounds.size, BundleArt.size));
        Vector2 ticketCenter = bundleRect.InverseTransformPoint(ticket.position);
        if (artwork.Contains(ticketCenter) ||
            (RectTransformUtility.ScreenPointToLocalPointInRectangle(bundleRect, pointer.position,
                pointer.pressEventCamera, out Vector2 release) && artwork.Contains(release)))
            StartCoroutine(ReturnTicket());
    }

    private IEnumerator ReturnTicket()
    {
        animating = true;
        returnSound?.Play();
        Image image = ticket.GetComponent<Image>();
        image.raycastTarget = false;
        Vector2 start = ticket.anchoredPosition;
        Vector2 destination = desk.InverseTransformPoint(bundleRect.position);
        Quaternion rotation = ticket.localRotation;
        const float duration = 0.24f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            ticket.anchoredPosition = Vector2.Lerp(start, destination, t);
            ticket.localRotation = Quaternion.Slerp(rotation, bundleRect.localRotation, t);
            image.color = new Color(1f, 1f, 1f, 1f - t);
            yield return null;
        }

        ticket.gameObject.SetActive(false);
        extracted = animating = false;
    }

    private static void AddDragEvent(EventTrigger trigger, EventTriggerType type, Action<PointerEventData> callback)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => callback((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    public void OnBeginDrag(PointerEventData pointer)
    {
        if (!IsLeft(pointer) || animating)
            return;

        gesture = Gesture.Undecided;
        pressPoint = DeskPoint(pointer.pressPosition, pointer.pressEventCamera);
    }

    public void OnDrag(PointerEventData pointer)
    {
        if (!IsLeft(pointer) || animating)
            return;

        if (gesture == Gesture.Undecided)
        {
            Vector2 delta = DeskPoint(pointer.position, pointer.pressEventCamera) - pressPoint;
            if (delta.sqrMagnitude < 64f)
                return;

            if (!extracted && delta.x > Mathf.Abs(delta.y) * 1.2f)
                gesture = Gesture.PullRight;
            else
            {
                gesture = Gesture.Move;
                Vector2 position = pointer.position;
                pointer.position = pointer.pressPosition;
                bundle.BeginFromPointer(pointer, true);
                pointer.position = position;
            }
        }

        if (gesture == Gesture.Move)
            bundle.DragFromPointer(pointer);
    }

    public void OnEndDrag(PointerEventData pointer)
    {
        if (gesture == Gesture.Move && pointer.button == PointerEventData.InputButton.Left)
            bundle.EndFromPointer();
        if (!IsLeft(pointer) || animating)
            return;

        Vector2 delta = DeskPoint(pointer.position, pointer.pressEventCamera) - pressPoint;
        bool pull = gesture == Gesture.PullRight && delta.x >= SwipeDistance && Mathf.Abs(delta.y) < delta.x * 0.75f;
        gesture = Gesture.Undecided;
        if (pull)
            StartCoroutine(ExtractTicket());
    }

    private IEnumerator ExtractTicket()
    {
        extracted = animating = true;
        hint.gameObject.SetActive(false);
        SizeTicketToBundle();
        Vector2 origin = desk.InverseTransformPoint(bundleRect.position);
        Vector2 half = ticket.rect.size * 0.5f;
        float bundleRight = desk.InverseTransformPoint(bundleRect.TransformPoint(bundleRect.rect.xMax, 0f, 0f)).x;
        Vector2 endpoint = ClampToDesk(new Vector2(bundleRight + half.x + 23f, origin.y), half);
        if (endpoint.x - half.x < bundleRight)
        {
            float offsetY = bundleRect.rect.height * bundleRect.lossyScale.y / desk.lossyScale.y * 0.29f + half.y + 18f;
            float side = origin.y - offsetY - half.y >= desk.rect.yMin ? -1f : 1f;
            endpoint = ClampToDesk(new Vector2(endpoint.x, origin.y + side * offsetY), half);
        }

        Image image = ticket.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0f);
        ticket.gameObject.SetActive(true);
        const float duration = 0.32f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            ticket.anchoredPosition = Vector2.Lerp(origin, endpoint, t);
            ticket.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -4f, t));
            image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 3f));
            yield return null;
        }

        ticket.anchoredPosition = endpoint;
        ticket.localRotation = Quaternion.Euler(0f, 0f, -4f);
        image.color = Color.white;
        image.raycastTarget = true;
        animating = false;
        onExtracted?.Invoke();
    }

    private void SizeTicketToBundle()
    {
        Sprite artwork = ticketImage.sprite;
        Vector4 padding = DataUtility.GetPadding(artwork);
        float visibleWidth = Mathf.Max(1f, artwork.rect.width - padding.x - padding.z);
        Vector3 stackWidth = bundleRect.TransformVector(Vector3.right * (bundleRect.rect.width * BundleArt.width));
        float paperWidth = desk.InverseTransformVector(stackWidth).magnitude;
        float scale = Mathf.Min(paperWidth / visibleWidth, desk.rect.width * 0.34f / artwork.rect.width);
        ticket.sizeDelta = artwork.rect.size * scale;
    }

    private Vector2 DeskPoint(Vector2 screen, Camera eventCamera)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(desk, screen, eventCamera, out Vector2 point);
        return point;
    }

    private Vector2 ClampToDesk(Vector2 point, Vector2 halfSize) => new Vector2(
        Mathf.Clamp(point.x, desk.rect.xMin + halfSize.x, desk.rect.xMax - halfSize.x),
        Mathf.Clamp(point.y, desk.rect.yMin + halfSize.y, desk.rect.yMax - halfSize.y));

    private static bool IsLeft(PointerEventData pointer) =>
        pointer.button == PointerEventData.InputButton.Left && !TutorialInputShield.IsActive;
}
