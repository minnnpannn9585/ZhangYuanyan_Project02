using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CigaretteCaseClue : MonoBehaviour
{
    private enum PaperStep { Closed, Open, Strip, Folded, CalendarFace, TurningOver, Revealed, Returned }

    [SerializeField] private Sprite closedCase;
    [SerializeField] private Sprite caseWithNote;
    [SerializeField] private Sprite emptyCase;
    [SerializeField] private Sprite noteArtwork;
    [SerializeField] private Sprite foldedPaper;
    [SerializeField] private Sprite calendarFace;
    [SerializeField] private Sprite revealedPaper;
    [SerializeField] private Shader localizedPaperShader;
    [SerializeField] private Font paperFont;

    private const float FoldedPaperSize = 355f;
    private const float LargePaperSize = 560f;
    private PaperStep step;
    private RectTransform lowerDesk;
    private Image caseImage;
    private Image noteTab;
    private Image strip;
    private Image fold;
    private Image face;
    private Image reveal;
    private CanvasGroup faceOpacity;
    private CanvasGroup revealOpacity;
    private ClueGestureArrow swipeHint;
    private ClueGestureArrow turnHint;
    private Material foldMaterial;
    private Sprite stripSprite;
    private Action onCaseOpened;
    private Vector2 paperPosition;
    private Vector2 paperDragOffset;
    private bool paperDragging;
    private float turn;
    private float previousAngle;
    private bool hasAngle;
    private bool playedTurnSound;
    private AudioSource paperSound;
    private AudioSource swipeSound;
    private AudioSource turnSound;
    private AudioSource toggleSound;

    internal Image FindOrCreateClosedCase(RectTransform levelRoot)
    {
        foreach (Transform child in levelRoot)
        {
            if (child.TryGetComponent(out Image existing) && existing.sprite == closedCase)
                return existing;
        }

        Image image = CreateImage("关卡二  烟盒关", levelRoot, closedCase, new Vector2(146f, 146f));
        image.rectTransform.anchoredPosition = new Vector2(-411f, 385f);
        return image;
    }

    internal void Initialize(DragFoldItem item, Image largeCase, RectTransform desk, Action showClue,
        AudioSource returnSound, AudioSource calendarSwipeSound, AudioSource calendarTurnSound,
        AudioSource caseSound)
    {
        caseImage = largeCase;
        lowerDesk = desk;
        onCaseOpened = showClue;
        paperSound = returnSound;
        swipeSound = calendarSwipeSound;
        turnSound = calendarTurnSound;
        toggleSound = caseSound;

        // While the case is being examined (opened until it is closed again)
        // the whole cigarette case cannot be dragged back above the fold.
        item.MovementLocked = () => step != PaperStep.Closed;

        AddPointerEvent(caseImage.gameObject, EventTriggerType.PointerClick, OpenCase);

        noteTab = CreateImage("Exposed Paper Tab", caseImage.rectTransform, null, new Vector2(60f, 26f));
        noteTab.rectTransform.anchorMin = noteTab.rectTransform.anchorMax = new Vector2(0.61f, 0.692f);
        noteTab.rectTransform.anchoredPosition = Vector2.zero;
        noteTab.color = Color.clear;
        AddPointerEvent(noteTab.gameObject, EventTriggerType.PointerClick, PullStrip);
        noteTab.gameObject.SetActive(false);

        // Reuse the exposed cream paper and its crease for the extracted strip.
        Rect source = noteArtwork.rect;
        stripSprite = Sprite.Create(noteArtwork.texture, new Rect(source.x + source.width * 0.525f,
            source.y + source.height * 0.653f, source.width * 0.17f, source.height * 0.052f),
            new Vector2(0.5f, 0.5f), noteArtwork.pixelsPerUnit);
        strip = CreateImage("Extracted Paper Strip", lowerDesk, stripSprite, new Vector2(184f, 53f));
        AddPointerEvent(strip.gameObject, EventTriggerType.PointerClick, OpenFold);
        strip.gameObject.SetActive(false);

        float readingSize = Mathf.Min(LargePaperSize, lowerDesk.rect.height * 0.84f, lowerDesk.rect.width * 0.46f);
        fold = CreatePaper("关卡二 日历纸1", foldedPaper, Mathf.Min(FoldedPaperSize, readingSize));
        face = CreatePaper("关卡二 日历纸3", calendarFace, readingSize);
        reveal = CreatePaper("关卡二 日历纸2", revealedPaper, readingSize);
        faceOpacity = face.gameObject.AddComponent<CanvasGroup>();
        revealOpacity = reveal.gameObject.AddComponent<CanvasGroup>();
        AddPointerEvent(fold.gameObject, EventTriggerType.EndDrag, FinishSwipe);
        AddPointerEvent(face.gameObject, EventTriggerType.BeginDrag, BeginTurn);
        AddPointerEvent(face.gameObject, EventTriggerType.Drag, TurnPaper);

        // After the paper has been viewed (revealed), it can be dragged back
        // onto the open case to put the note away again.
        AddPointerEvent(reveal.gameObject, EventTriggerType.BeginDrag, BeginPaperDrag);
        AddPointerEvent(reveal.gameObject, EventTriggerType.Drag, DragPaper);
        AddPointerEvent(reveal.gameObject, EventTriggerType.EndDrag, EndPaperDrag);

        foldMaterial = AddFoldedPaperEnglishInk(fold, localizedPaperShader, paperFont);
        AddCalendarNotice(readingSize);

        swipeHint = CreateArrow("Swipe Right Hint", fold.rectTransform, new Vector2(165f, 52f), false);
        swipeHint.rectTransform.anchorMin = swipeHint.rectTransform.anchorMax = new Vector2(0.50f, 0.64f);
        swipeHint.color = new Color(0.16f, 0.10f, 0.075f, 0.94f);
        turnHint = CreateArrow("Turn Paper Hint", face.rectTransform, new Vector2(100f, 100f), true);
        turnHint.color = new Color(0.45f, 0.45f, 0.45f, 0.75f);
        item.SaveClue = saved =>
        {
            saved.step = (int)(step == PaperStep.TurningOver ? PaperStep.Revealed : step);
            saved.firstPiece = paperPosition;
            saved.secondPiece = reveal.rectTransform.anchoredPosition;
        };
        item.RestoreClue = RestorePaper;
    }

    private void RestorePaper(DragFoldItem.SavedProp saved)
    {
        step = (PaperStep)saved.step;
        paperPosition = saved.firstPiece;
        caseImage.sprite = step == PaperStep.Closed ? closedCase
            : (step == PaperStep.Open || step == PaperStep.Returned ? caseWithNote : emptyCase);
        noteTab.gameObject.SetActive(step == PaperStep.Open || step == PaperStep.Returned);
        strip.rectTransform.anchoredPosition = paperPosition;
        strip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -9f);
        strip.gameObject.SetActive(step == PaperStep.Strip);
        fold.rectTransform.anchoredPosition = paperPosition;
        fold.gameObject.SetActive(step == PaperStep.Folded);
        swipeHint.gameObject.SetActive(step == PaperStep.Folded);
        face.rectTransform.anchoredPosition = paperPosition;
        face.gameObject.SetActive(step == PaperStep.CalendarFace);
        turnHint.gameObject.SetActive(step == PaperStep.CalendarFace);
        reveal.rectTransform.anchoredPosition = saved.secondPiece;
        revealOpacity.alpha = 1f;
        reveal.gameObject.SetActive(step == PaperStep.Revealed);
    }

    private Image CreatePaper(string objectName, Sprite sprite, float size)
    {
        Image image = CreateImage(objectName, lowerDesk, sprite, Vector2.one * size);
        image.gameObject.SetActive(false);
        return image;
    }

    private void OpenCase(PointerEventData pointer)
    {
        if (!IsClick(pointer))
            return;

        if (step == PaperStep.Closed)
        {
            toggleSound?.Play();
            step = PaperStep.Open;
            caseImage.sprite = caseWithNote;
            noteTab.gameObject.SetActive(true);
            onCaseOpened?.Invoke();
        }
        else if (step == PaperStep.Returned)
        {
            // The note is back inside: one more click closes the case again.
            CloseCase();
        }
    }

    private void CloseCase()
    {
        toggleSound?.Play();
        step = PaperStep.Closed;
        caseImage.sprite = closedCase;
        noteTab.gameObject.SetActive(false);
    }

    private void PullStrip(PointerEventData pointer)
    {
        if (!IsClick(pointer))
            return;

        if (step == PaperStep.Returned)
        {
            // Clicking the exposed tab also tucks the note back in and closes.
            CloseCase();
            return;
        }

        if (step != PaperStep.Open)
            return;

        step = PaperStep.Strip;
        caseImage.sprite = emptyCase;
        noteTab.gameObject.SetActive(false);
        Vector2 tab = lowerDesk.InverseTransformPoint(noteTab.rectTransform.position);
        Vector2 caseCenter = lowerDesk.InverseTransformPoint(caseImage.rectTransform.position);
        Rect area = lowerDesk.rect;
        float paperWidth = face.rectTransform.rect.width;
        float margin = paperWidth * 0.55f + 8f;
        float gap = caseImage.rectTransform.rect.width + paperWidth * 0.47f;
        float side = caseCenter.x + gap + margin <= area.xMax ? 1f : -1f;
        paperPosition = new Vector2(
            Mathf.Clamp(caseCenter.x + gap * side, area.xMin + margin, area.xMax - margin),
            Mathf.Clamp(caseCenter.y, area.yMin + margin, area.yMax - margin));
        strip.rectTransform.anchoredPosition = tab;
        strip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -9f);
        strip.gameObject.SetActive(true);
        StartCoroutine(SlideOutStrip(tab));
    }

    private IEnumerator SlideOutStrip(Vector2 start)
    {
        const float duration = 0.24f;
        for (float elapsed = 0f; elapsed < duration && step == PaperStep.Strip; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            strip.rectTransform.anchoredPosition = Vector2.Lerp(start, paperPosition, t);
            yield return null;
        }
        strip.rectTransform.anchoredPosition = paperPosition;
    }

    private void OpenFold(PointerEventData pointer)
    {
        if (step != PaperStep.Strip || !IsClick(pointer))
            return;

        step = PaperStep.Folded;
        strip.gameObject.SetActive(false);
        fold.rectTransform.anchoredPosition = paperPosition;
        fold.gameObject.SetActive(true);
        swipeHint.gameObject.SetActive(true);
    }

    private void FinishSwipe(PointerEventData pointer)
    {
        if (step != PaperStep.Folded || pointer.button != PointerEventData.InputButton.Left)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(lowerDesk, pointer.pressPosition, pointer.pressEventCamera, out Vector2 start);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(lowerDesk, pointer.position, pointer.pressEventCamera, out Vector2 end);
        Vector2 delta = end - start;
        if (delta.x < 76f || Mathf.Abs(delta.y) > delta.x * 0.75f)
            return;

        step = PaperStep.CalendarFace;
        face.rectTransform.anchoredPosition = paperPosition;
        face.rectTransform.localRotation = Quaternion.identity;
        faceOpacity.alpha = 1f;
        turnHint.gameObject.SetActive(true);
        face.gameObject.SetActive(true);
        fold.gameObject.SetActive(false);
        swipeHint.gameObject.SetActive(false);
        swipeSound?.Play();
        StartCoroutine(UnfoldCalendar());
    }

    private IEnumerator UnfoldCalendar()
    {
        const float duration = 0.17f;
        Vector3 foldedScale = new Vector3(0.72f, 0.94f, 1f);
        for (float elapsed = 0f; elapsed < duration && step == PaperStep.CalendarFace; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            face.rectTransform.localScale = Vector3.Lerp(foldedScale, Vector3.one, t);
            yield return null;
        }
        face.rectTransform.localScale = Vector3.one;
    }

    private void BeginTurn(PointerEventData pointer)
    {
        if (step != PaperStep.CalendarFace || pointer.button != PointerEventData.InputButton.Left)
            return;

        turn = 0f;
        hasAngle = false;
        playedTurnSound = false;
        TrackTurn(pointer.pressPosition);
    }

    private void TurnPaper(PointerEventData pointer)
    {
        if (step == PaperStep.CalendarFace && pointer.button == PointerEventData.InputButton.Left)
            TrackTurn(pointer.position);
    }

    private void TrackTurn(Vector2 pointer)
    {
        Vector2 center = RectTransformUtility.WorldToScreenPoint(null, face.rectTransform.position);
        Vector2 offset = pointer - center;
        float deadZone = face.rectTransform.rect.width * face.rectTransform.lossyScale.x * 0.12f;
        if (offset.sqrMagnitude < deadZone * deadZone)
        {
            hasAngle = false;
            return;
        }

        float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
        if (hasAngle)
        {
            float delta = Mathf.DeltaAngle(previousAngle, angle);
            if (Mathf.Abs(delta) < 90f)
            {
                turn += delta;
                face.rectTransform.localRotation *= Quaternion.Euler(0f, 0f, delta);
                if (!playedTurnSound && Mathf.Abs(turn) >= 8f)
                {
                    playedTurnSound = true;
                    turnSound?.Play();
                }
            }
        }

        previousAngle = angle;
        hasAngle = true;
        if (Mathf.Abs(turn) >= 345f)
            StartCoroutine(RevealPaper());
    }

    private IEnumerator RevealPaper()
    {
        step = PaperStep.TurningOver;
        turnHint.gameObject.SetActive(false);
        reveal.rectTransform.anchoredPosition = paperPosition;
        revealOpacity.alpha = 0f;
        reveal.gameObject.SetActive(true);
        const float duration = 0.38f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            faceOpacity.alpha = 1f - t;
            revealOpacity.alpha = t;
            yield return null;
        }
        revealOpacity.alpha = 1f;
        face.gameObject.SetActive(false);
        step = PaperStep.Revealed;
    }

    private void BeginPaperDrag(PointerEventData pointer)
    {
        if (step != PaperStep.Revealed ||
            pointer.button != PointerEventData.InputButton.Left ||
            TutorialInputShield.IsActive)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lowerDesk, pointer.position, pointer.pressEventCamera, out Vector2 deskLocal);
        paperDragOffset = reveal.rectTransform.anchoredPosition - deskLocal;
        paperDragging = true;
    }

    private void DragPaper(PointerEventData pointer)
    {
        if (!paperDragging || pointer.button != PointerEventData.InputButton.Left)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lowerDesk, pointer.position, pointer.pressEventCamera, out Vector2 deskLocal);

        Vector2 position = deskLocal + paperDragOffset;
        // The paper stays inside the lower desk; its top edge is the
        // "invisible line" that blocks dragging the paper back up.
        float halfWidth = reveal.rectTransform.rect.width * 0.5f;
        float halfHeight = reveal.rectTransform.rect.height * 0.5f;
        position.x = Mathf.Clamp(position.x, lowerDesk.rect.xMin + halfWidth, lowerDesk.rect.xMax - halfWidth);
        position.y = Mathf.Clamp(position.y, lowerDesk.rect.yMin + halfHeight, lowerDesk.rect.yMax - halfHeight);
        reveal.rectTransform.anchoredPosition = position;
    }

    private void EndPaperDrag(PointerEventData pointer)
    {
        if (!paperDragging || pointer.button != PointerEventData.InputButton.Left)
            return;

        paperDragging = false;

        // Dropped over the open case: the note goes back inside. The hit rect
        // is expanded by the case's on-screen scale so dropping anywhere on
        // the visible case counts.
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                caseImage.rectTransform, pointer.position, pointer.pressEventCamera, out Vector2 caseLocal))
        {
            Vector2 scale = new Vector2(
                Mathf.Max(1f, caseImage.rectTransform.lossyScale.x),
                Mathf.Max(1f, caseImage.rectTransform.lossyScale.y));
            Rect hitRect = caseImage.rectTransform.rect;
            hitRect = new Rect(hitRect.center - hitRect.size * 0.5f * scale, hitRect.size * scale);

            if (hitRect.Contains(caseLocal))
            {
                ReturnPaperToCase();
            }
        }
    }

    /// <summary>
    /// The paper goes back into the open case: the case now shows the note
    /// again (烟盒含纸条). One more click closes it (烟盒关) and unlocks
    /// dragging the case back above the fold line.
    /// </summary>
    private void ReturnPaperToCase()
    {
        paperSound?.Play();
        step = PaperStep.Returned;
        reveal.gameObject.SetActive(false);
        face.gameObject.SetActive(false);
        caseImage.sprite = caseWithNote;
        noteTab.gameObject.SetActive(true);
    }

    internal static Material AddFoldedPaperEnglishInk(Image image, Shader shader, Font font, int fontSize = 18)
    {
        var material = new Material(shader);
        material.SetVector("_InkArea1", new Vector4(0.627f, 0.792f, 0.86f, 0.906f));
        material.SetVector("_InkArea2", Vector4.zero);
        material.SetVector("_PaperSample", new Vector4(0.575f, 0.862f, 0f, 0f));
        image.material = material;
        AddInk(image.rectTransform, font, "PAID", new Vector2(0.752f, 0.853f), fontSize, -5f);
        return material;
    }

    private void AddCalendarNotice(float readingSize)
    {
        var panel = CreateImage("Calendar Notice Paper", face.rectTransform, null,
            new Vector2(0.55f, 0.188f) * readingSize);
        panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0.51f, 0.25f);
        panel.rectTransform.anchoredPosition = Vector2.zero;
        panel.color = new Color32(245, 240, 215, 232);
        panel.raycastTarget = false;

        const string notice = "The Xu family of X County owes 1,200 yuan\n" +
            "for misconduct at the gambling table.\n" +
            "Pay in full by the deadline, or we will\n" +
            "come to collect in person!";
        AddInk(panel.rectTransform, paperFont, notice, Vector2.one * 0.5f,
            Mathf.RoundToInt(readingSize * 0.029f), 0f, new Vector2(0.53f, 0.18f) * readingSize);
    }

    private static void AddInk(RectTransform paper, Font font, string words, Vector2 anchor, int size,
        float angle, Vector2? textSize = null)
    {
        var text = new GameObject("English Ink", typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(paper, false);
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = anchor;
        text.rectTransform.anchoredPosition = Vector2.zero;
        text.rectTransform.sizeDelta = textSize ?? new Vector2(180f, 27f);
        text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        text.font = font;
        text.fontStyle = FontStyle.BoldAndItalic;
        text.fontSize = size;
        text.color = new Color32(42, 44, 62, 220);
        text.alignment = TextAnchor.MiddleCenter;
        text.text = words;
        text.raycastTarget = false;
    }

    private static Image CreateImage(string objectName, RectTransform parent, Sprite sprite, Vector2 size)
    {
        var image = new GameObject(objectName, typeof(Image)).GetComponent<Image>();
        image.gameObject.layer = parent.gameObject.layer;
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.one * 0.5f;
        image.rectTransform.anchoredPosition = Vector2.zero;
        image.rectTransform.sizeDelta = size;
        image.sprite = sprite;
        return image;
    }

    private static ClueGestureArrow CreateArrow(string objectName, RectTransform parent, Vector2 size, bool circle)
    {
        var arrow = new GameObject(objectName, typeof(ClueGestureArrow)).GetComponent<ClueGestureArrow>();
        arrow.rectTransform.SetParent(parent, false);
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = Vector2.one * 0.5f;
        arrow.rectTransform.anchoredPosition = Vector2.zero;
        arrow.rectTransform.sizeDelta = size;
        arrow.raycastTarget = false;
        arrow.Initialize(circle);
        arrow.gameObject.SetActive(circle);
        return arrow;
    }

    private static bool IsClick(PointerEventData pointer)
    {
        return pointer.button == PointerEventData.InputButton.Left && !pointer.dragging && !TutorialInputShield.IsActive;
    }

    private static void AddPointerEvent(GameObject target, EventTriggerType type, Action<PointerEventData> action)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = target.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => action((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private void OnDestroy()
    {
        if (stripSprite != null) Destroy(stripSprite);
        if (foldMaterial != null) Destroy(foldMaterial);
    }
}
