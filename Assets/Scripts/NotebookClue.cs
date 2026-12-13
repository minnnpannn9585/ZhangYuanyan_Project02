using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class NotebookClue : MonoBehaviour
{
    private enum PageState { Ready, Extracted, Packed }

    private const float PullDistance = 62f;
    private RectTransform desk;
    private RectTransform notebook;
    private Image originalCorner;
    private Image corner;
    private Image certificate;
    private CanvasGroup cornerOpacity;
    private CanvasGroup certificateOpacity;
    private NotebookPullHint hint;
    private Material coverMaterial;
    private Action<Func<IEnumerator>> playDialogue;
    private AudioSource paperSound;
    private Vector2 cornerRest;
    private Vector2 pullStart;
    private Vector2 certificateDragOffset;
    private bool pulling;
    private PageState state;
    private bool movingCertificate;

    internal void Initialize(DragFoldItem item, Image authoredCorner, Image deathCertificate,
        RectTransform lowerDesk, Action<Func<IEnumerator>> showDialogue, AudioSource documentSound)
    {
        desk = lowerDesk;
        Image lowerNotebook = item.LowerImage;
        notebook = lowerNotebook.rectTransform;
        originalCorner = authoredCorner;
        certificate = deathCertificate;
        playDialogue = showDialogue;
        paperSound = documentSound;
        item.MovementLocked = () => state == PageState.Extracted;
        item.KeepLowerImageBelowDividerWhileLocked = true;
        item.DraggedBelowFold += () =>
        {
            if (state == PageState.Packed)
                state = PageState.Ready;
        };

        Shader coverShader = Resources.Load<Shader>("NotebookCover");
        if (coverShader != null)
        {
            coverMaterial = new Material(coverShader);
            originalCorner.transform.parent.GetComponent<Image>().material = coverMaterial;
            lowerNotebook.material = coverMaterial;
        }

        corner = Instantiate(originalCorner, notebook, false);
        corner.name = "Notebook Pull Tab";
        corner.raycastTarget = true;
        cornerRest = corner.rectTransform.anchoredPosition;
        cornerOpacity = corner.gameObject.AddComponent<CanvasGroup>();
        AddEvent(corner.gameObject, EventTriggerType.BeginDrag, BeginPull);
        AddEvent(corner.gameObject, EventTriggerType.Drag, Pull);
        AddEvent(corner.gameObject, EventTriggerType.EndDrag, EndPull);
        AddEvent(corner.gameObject, EventTriggerType.PointerClick, InspectTornCorner);

        hint = new GameObject("Pull Notebook Page Hint", typeof(NotebookPullHint)).GetComponent<NotebookPullHint>();
        hint.rectTransform.SetParent(desk, false);
        hint.rectTransform.sizeDelta = new Vector2(65f, 104f);
        hint.raycastTarget = false;
        hint.gameObject.SetActive(false);

        RectTransform paper = certificate.rectTransform;
        paper.SetParent(desk, false);
        paper.anchorMin = paper.anchorMax = paper.pivot = Vector2.one * 0.5f;
        paper.localRotation = Quaternion.identity;
        paper.localScale = Vector3.one;
        float paperSize = Mathf.Min(590f, desk.rect.height * 0.85f, desk.rect.width * 0.36f);
        paper.sizeDelta = Vector2.one * paperSize;
        certificate.preserveAspect = true;
        certificateOpacity = certificate.gameObject.AddComponent<CanvasGroup>();
        certificateOpacity.alpha = 0f;
        var birthDate = new GameObject("Birth date", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        birthDate.rectTransform.SetParent(paper, false);
        birthDate.rectTransform.anchorMin = new Vector2(0.21f, 0.421f);
        birthDate.rectTransform.anchorMax = new Vector2(0.67f, 0.477f);
        birthDate.rectTransform.offsetMin = birthDate.rectTransform.offsetMax = Vector2.zero;
        birthDate.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        birthDate.fontSize = 20;
        birthDate.fontStyle = FontStyle.Italic;
        birthDate.resizeTextForBestFit = true;
        birthDate.resizeTextMinSize = 9;
        birthDate.resizeTextMaxSize = 20;
        birthDate.alignment = TextAnchor.MiddleLeft;
        birthDate.color = new Color(0.13f, 0.18f, 0.29f);
        birthDate.text = "Date of birth   1995.03.02";
        birthDate.raycastTarget = false;
        AddEvent(certificate.gameObject, EventTriggerType.BeginDrag, BeginMoveCertificate);
        AddEvent(certificate.gameObject, EventTriggerType.Drag, MoveCertificate);
        AddEvent(certificate.gameObject, EventTriggerType.EndDrag, EndMoveCertificate);
        item.SaveClue = saved =>
        {
            saved.step = (int)state;
            saved.flags = certificate.gameObject.activeSelf ? 1 : 0;
            saved.firstPiece = corner.rectTransform.anchoredPosition;
            saved.secondPiece = certificate.rectTransform.anchoredPosition;
        };
        item.RestoreClue = saved =>
        {
            state = (PageState)saved.step;
            if (state != PageState.Extracted)
                return;

            originalCorner.gameObject.SetActive(false);
            RectTransform fragment = corner.rectTransform;
            fragment.SetParent(desk, true);
            fragment.anchorMin = fragment.anchorMax = Vector2.one * 0.5f;
            fragment.anchoredPosition = saved.firstPiece;
            fragment.localRotation *= Quaternion.Euler(0f, 0f, -11f);
            fragment.SetAsLastSibling();
            corner.gameObject.SetActive(true);
            cornerOpacity.alpha = 1f;
            certificate.rectTransform.anchoredPosition = (saved.flags & 1) != 0
                ? saved.secondPiece : CertificatePosition();
            certificate.rectTransform.SetAsLastSibling();
            certificate.gameObject.SetActive(true);
            certificateOpacity.alpha = 1f;
        };
    }

    private void LateUpdate()
    {
        bool showHint = state == PageState.Ready && notebook.gameObject.activeInHierarchy && !pulling;
        if (hint.gameObject.activeSelf != showHint)
            hint.gameObject.SetActive(showHint);
        if (state == PageState.Extracted)
            return;

        cornerOpacity.alpha = showHint ? Mathf.Lerp(0.38f, 1f,
            0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
        if (showHint)
        {
            Vector2 tab = desk.InverseTransformPoint(corner.rectTransform.position);
            float side = tab.x + 120f < desk.rect.xMax ? 1f : -1f;
            hint.rectTransform.anchoredPosition = ClampToDesk(tab + new Vector2(side * 104f, -13f),
                new Vector2(37f, 57f));
        }
    }

    private void BeginPull(PointerEventData pointer)
    {
        if (state != PageState.Ready || pointer.button != PointerEventData.InputButton.Left || TutorialInputShield.IsActive)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(desk, pointer.pressPosition,
            pointer.pressEventCamera, out pullStart);
        pulling = true;
    }

    private void Pull(PointerEventData pointer)
    {
        if (!pulling)
            return;

        Vector2 delta = DeskPoint(pointer) - pullStart;
        float distance = Mathf.Clamp(-delta.y, 0f, PullDistance);
        Vector3 offset = notebook.InverseTransformVector(desk.TransformVector(Vector2.down * distance));
        corner.rectTransform.anchoredPosition = cornerRest + (Vector2)offset;
    }

    private void EndPull(PointerEventData pointer)
    {
        if (!pulling)
            return;

        pulling = false;
        Vector2 delta = DeskPoint(pointer) - pullStart;
        if (-delta.y < PullDistance || -delta.y < Mathf.Abs(delta.x) * 0.75f)
        {
            corner.rectTransform.anchoredPosition = cornerRest;
            return;
        }

        state = PageState.Extracted;
        hint.gameObject.SetActive(false);
        originalCorner.gameObject.SetActive(false);
        cornerOpacity.alpha = 1f;
        RectTransform fragment = corner.rectTransform;
        fragment.SetParent(desk, true);
        fragment.anchorMin = fragment.anchorMax = Vector2.one * 0.5f;
        fragment.localPosition = ClampToDesk(DeskPoint(pointer), new Vector2(85f, 35f));
        fragment.localRotation *= Quaternion.Euler(0f, 0f, -11f);
        fragment.SetAsLastSibling();
        paperSound?.Play();
        playDialogue(RevealCertificate);
    }

    private void InspectTornCorner(PointerEventData pointer)
    {
        if (state == PageState.Extracted && certificate.gameObject.activeSelf && pointer.button == PointerEventData.InputButton.Left)
            certificate.rectTransform.SetAsLastSibling();
    }

    private Vector2 CertificatePosition()
    {
        Vector2 center = desk.InverseTransformPoint(notebook.position);
        Vector2 halfSize = certificate.rectTransform.rect.size * 0.5f;
        float gap = halfSize.x + 205f;
        float side = center.x + gap + halfSize.x <= desk.rect.xMax ? 1f : -1f;
        return ClampToDesk(center + Vector2.right * side * gap, halfSize);
    }

    private IEnumerator RevealCertificate()
    {
        certificate.rectTransform.anchoredPosition = CertificatePosition();
        certificate.rectTransform.SetAsLastSibling();
        certificate.gameObject.SetActive(true);
        const float duration = 0.42f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            certificateOpacity.alpha = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            yield return null;
        }
        certificateOpacity.alpha = 1f;
    }

    private void BeginMoveCertificate(PointerEventData pointer)
    {
        if (state != PageState.Extracted || certificateOpacity.alpha < 1f ||
            pointer.button != PointerEventData.InputButton.Left || TutorialInputShield.IsActive)
            return;
        certificateDragOffset = certificate.rectTransform.anchoredPosition - DeskPoint(pointer);
        movingCertificate = true;
    }

    private void MoveCertificate(PointerEventData pointer)
    {
        if (movingCertificate)
            certificate.rectTransform.anchoredPosition = ClampToDesk(DeskPoint(pointer) + certificateDragOffset,
                certificate.rectTransform.rect.size * 0.5f);
    }

    private void EndMoveCertificate(PointerEventData pointer)
    {
        if (!movingCertificate || pointer.button != PointerEventData.InputButton.Left)
            return;

        MoveCertificate(pointer);
        movingCertificate = false;
        Rect rect = notebook.rect;
        // The cover sprite has transparent padding around the book.
        Rect cover = Rect.MinMaxRect(rect.xMin + rect.width * 0.20f, rect.yMin + rect.height * 0.12f,
            rect.xMin + rect.width * 0.86f, rect.yMin + rect.height * 0.96f);
        Vector2 documentCenter = notebook.InverseTransformPoint(certificate.rectTransform.position);
        if (cover.Contains(documentCenter) ||
            (RectTransformUtility.ScreenPointToLocalPointInRectangle(notebook, pointer.position,
                pointer.pressEventCamera, out Vector2 release) && cover.Contains(release)))
        {
            PackNotebook();
        }
    }

    private void PackNotebook()
    {
        paperSound?.Play();
        certificate.gameObject.SetActive(false);
        certificateOpacity.alpha = 0f;
        RectTransform tab = corner.rectTransform;
        RectTransform original = originalCorner.rectTransform;
        tab.SetParent(notebook, false);
        tab.anchorMin = original.anchorMin;
        tab.anchorMax = original.anchorMax;
        tab.pivot = original.pivot;
        tab.sizeDelta = original.sizeDelta;
        tab.anchoredPosition3D = original.anchoredPosition3D;
        tab.localRotation = original.localRotation;
        tab.localScale = original.localScale;
        originalCorner.gameObject.SetActive(true);
        state = PageState.Packed;
    }

    private Vector2 DeskPoint(PointerEventData pointer)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(desk, pointer.position,
            pointer.pressEventCamera, out Vector2 local);
        return local;
    }

    private Vector2 ClampToDesk(Vector2 position, Vector2 margin)
    {
        Rect bounds = desk.rect;
        return new Vector2(Mathf.Clamp(position.x, bounds.xMin + margin.x, bounds.xMax - margin.x),
            Mathf.Clamp(position.y, bounds.yMin + margin.y, bounds.yMax - margin.y));
    }

    private static void AddEvent(GameObject target, EventTriggerType type, Action<PointerEventData> callback)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = target.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => callback((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private void OnDestroy()
    {
        if (coverMaterial != null)
            Destroy(coverMaterial);
    }
}

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class NotebookPullHint : MaskableGraphic
{
    private const float Beat = 0.34f;
    private static readonly Vector2[] Chevron =
    {
        new Vector2(-22f, 7f), new Vector2(0f, -13f), new Vector2(22f, 7f),
        new Vector2(29f, 0f), new Vector2(0f, -27f), new Vector2(-29f, 0f)
    };

    private float started;

    protected override void OnEnable()
    {
        base.OnEnable();
        started = Time.unscaledTime;
    }

    private void Update() => SetVerticesDirty();

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float cycle = Mathf.Repeat((Time.unscaledTime - started) / Beat, 4.65f);
        Color ink = Color.black;
        for (int i = 0; i < 2; i++)
        {
            ink.a = 0.43f + 0.57f * Mathf.Max(Pulse(cycle - i), Pulse(cycle - 3f));
            Vector2 center = new Vector2(0f, 35f - i * 16f);
            AddDot(mesh, center, 6.4f, new Color(1f, 1f, 1f, ink.a * 0.09f));
            AddDot(mesh, center, 4.7f, ink);
        }

        float step = Mathf.Min(3f, Mathf.Floor(cycle));
        float travel = 3f * (step + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cycle - step) * 3f)));
        Vector2 offset = Vector2.down * travel;
        AddChevron(mesh, offset, 1.24f, new Color(1f, 1f, 1f, 0.035f));
        AddChevron(mesh, offset, 1.13f, new Color(1f, 1f, 1f, 0.065f));
        AddChevron(mesh, offset, 1.05f, new Color(1f, 1f, 1f, 0.11f));
        ink.a = 0.82f + 0.18f * Mathf.Max(Pulse(cycle - 2f), Pulse(cycle - 3f));
        AddChevron(mesh, offset, 1f, ink);
    }

    private static float Pulse(float phase) => Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);

    private static void AddDot(VertexHelper mesh, Vector2 center, float radius, Color color)
    {
        const int sides = 16;
        int start = mesh.currentVertCount;
        mesh.AddVert(center, color, Vector2.zero);
        for (int i = 0; i < sides; i++)
        {
            float angle = i * (2f * Mathf.PI / sides);
            mesh.AddVert(center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), color, Vector2.zero);
            mesh.AddTriangle(start, start + i + 1, start + (i + 1) % sides + 1);
        }
    }

    private static void AddChevron(VertexHelper mesh, Vector2 offset, float scale, Color color)
    {
        int start = mesh.currentVertCount;
        foreach (Vector2 point in Chevron)
            mesh.AddVert(offset + point * scale, color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 5);
        mesh.AddTriangle(start + 1, start + 4, start + 5);
        mesh.AddTriangle(start + 1, start + 2, start + 3);
        mesh.AddTriangle(start + 1, start + 3, start + 4);
    }
}
