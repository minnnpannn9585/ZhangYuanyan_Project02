using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class FamilyPhotoClue : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private enum Gesture { None, Turn, Move }
    private static readonly Rect PhotoArt = Rect.MinMaxRect(0.125f, 0f, 0.875f, 1f);
    private DragFoldItem prop;
    private RectTransform desk;
    private Image artwork;
    private Sprite front;
    private Sprite back;
    private NotebookPullHint hint;
    private Action onBack;
    private AudioSource flipToFrontSound;
    private AudioSource flipToBackSound;
    private Vector2 press;
    private Gesture gesture;
    private bool introRequested;
    private bool canTurn;
    private bool isBack;
    private bool turning;

    internal void Initialize(DragFoldItem item, RectTransform lowerDesk, Sprite reverse,
        Action<Action> showIntro, Action showBack, AudioSource toFrontSound, AudioSource toBackSound)
    {
        prop = item;
        desk = lowerDesk;
        back = reverse;
        onBack = showBack;
        flipToFrontSound = toFrontSound;
        flipToBackSound = toBackSound;
        Image host = item.LowerImage;
        front = host.sprite;
        host.rectTransform.sizeDelta = new Vector2(315f, 315f * front.rect.height / front.rect.width);
        DeskPropArt.HitArea(host, PhotoArt);
        DeskPropArt.HitArea(item.GetComponent<Image>(), PhotoArt);
        artwork = DeskPropArt.Artwork(host);
        item.SaveClue = saved => saved.step = isBack ? 1 : 0;
        item.RestoreClue = saved =>
        {
            canTurn = LevelRunState.HasStartedClue("ShowFamilyPhotoFront");
            isBack = saved.step == 1 && item.IsBelowFold;
            artwork.sprite = isBack ? back : front;
        };
        GetComponent<DragFoldProxy>().enabled = false;
        prop.DraggedBelowFold += () =>
        {
            if (!canTurn && !introRequested)
            {
                introRequested = true;
                showIntro(() => canTurn = true);
            }
        };

        hint = new GameObject("Flip Family Photo Left Hint", typeof(NotebookPullHint)).GetComponent<NotebookPullHint>();
        hint.rectTransform.SetParent(desk, false);
        hint.rectTransform.sizeDelta = new Vector2(65f, 104f);
        hint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        hint.raycastTarget = false;
        hint.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        bool show = canTurn && !turning && !isBack && gesture == Gesture.None;
        hint.gameObject.SetActive(show);
        if (!show)
            return;

        RectTransform rect = (RectTransform)transform;
        Rect art = DeskPropArt.Bounds(rect, PhotoArt);
        Vector2 edge = desk.InverseTransformPoint(rect.TransformPoint(art.xMax, art.center.y, 0f));
        hint.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(edge.x + 54f, desk.rect.xMin + 55f, desk.rect.xMax - 55f),
            Mathf.Clamp(edge.y, desk.rect.yMin + 34f, desk.rect.yMax - 34f));
    }

    private void OnDisable()
    {
        if (hint != null)
            hint.gameObject.SetActive(false);
        if (artwork != null)
        {
            artwork.sprite = front;
            artwork.rectTransform.localScale = Vector3.one;
        }
        gesture = Gesture.None;
        turning = isBack = false;
    }

    public void OnBeginDrag(PointerEventData pointer)
    {
        if (DeskPropArt.Left(pointer) && !turning)
            press = DeskPropArt.Point(desk, pointer, pointer.pressPosition);
    }

    public void OnDrag(PointerEventData pointer)
    {
        if (!DeskPropArt.Left(pointer) || turning)
            return;

        if (gesture == Gesture.None)
        {
            Vector2 delta = DeskPropArt.Point(desk, pointer, pointer.position) - press;
            if (delta.sqrMagnitude < 64f)
                return;
            float across = isBack ? delta.x : -delta.x;
            if (canTurn && across > Mathf.Abs(delta.y) * 1.2f)
                gesture = Gesture.Turn;
            else
            {
                gesture = Gesture.Move;
                Vector2 position = pointer.position;
                pointer.position = pointer.pressPosition;
                prop.BeginFromPointer(pointer, true);
                pointer.position = position;
            }
        }

        if (gesture == Gesture.Move)
            prop.DragFromPointer(pointer);
    }

    public void OnEndDrag(PointerEventData pointer)
    {
        if (gesture == Gesture.Move && pointer.button == PointerEventData.InputButton.Left)
            prop.EndFromPointer();
        if (!DeskPropArt.Left(pointer) || turning)
            return;

        Vector2 delta = DeskPropArt.Point(desk, pointer, pointer.position) - press;
        float across = isBack ? delta.x : -delta.x;
        bool turn = gesture == Gesture.Turn && across >= 62f && Mathf.Abs(delta.y) < across * 0.75f;
        gesture = Gesture.None;
        if (turn)
            StartCoroutine(TurnPhoto());
    }

    private IEnumerator TurnPhoto()
    {
        turning = true;
        (isBack ? flipToFrontSound : flipToBackSound)?.Play();
        yield return DeskPropArt.Flip(artwork, isBack ? front : back);
        isBack = !isBack;
        turning = false;
        if (isBack)
            onBack();
    }
}
