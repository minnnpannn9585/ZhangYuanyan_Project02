using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>Runs the hands-on close-ups between captions on the ending timeline.</summary>
internal sealed class EndingEvidenceInteraction : MonoBehaviour
{
    private static readonly Color WarmWhite = new Color(1f, 0.92f, 0.76f);
    private static readonly Color Gold = new Color(1f, 0.77f, 0.44f);
    private static readonly Rect FamilyCrop = new Rect(0.125f, 0f, 0.75f, 1f);
    private static readonly Rect LedgerCrop = Rect.MinMaxRect(0.085f, 0.045f, 0.875f, 0.96f);
    private static readonly Rect NewspaperCrop = Rect.MinMaxRect(0.309f, 0.345f, 0.59f, 0.785f);
    private static readonly Rect DebtBody = Rect.MinMaxRect(0.12f, 0.54f, 0.51f, 0.76f);
    private static readonly Rect DebtStamp = Rect.MinMaxRect(0.24f, 0.41f, 0.51f, 0.55f);
    private static readonly Rect Signature = Rect.MinMaxRect(0.33f, 0.12f, 0.67f, 0.34f);
    private static readonly Rect PaperHeadline = Rect.MinMaxRect(0.335f, 0.59f, 0.562f, 0.656f);
    private static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);

    private RectTransform stage;
    private RectTransform panel;
    private EndingEvidenceMarks pointer;
    private bool originalCursor;
    private bool hasCursor;
    private bool finished;
    private Action<PointerFrame> interaction;
    private CanvasGroup overlay;

    private readonly struct PointerFrame
    {
        public readonly Vector2 Point;
        public readonly bool Down;
        public readonly bool Held;
        public readonly bool Up;

        public PointerFrame(Vector2 point, bool down, bool held, bool up)
        {
            Point = point;
            Down = down;
            Held = held;
            Up = up;
        }
    }

    public void Initialize(RectTransform viewport) => stage = viewport;

    private void Open(string title, bool dark = true)
    {
        panel = MakeRect(title, stage, Vector2.zero, stage.rect.size);
        overlay = panel.gameObject.AddComponent<CanvasGroup>();
        overlay.alpha = 0f;
        if (dark)
        {
            Image shade = MakeRect("Close-up shade", panel, Vector2.zero, stage.rect.size).gameObject.AddComponent<Image>();
            shade.color = new Color(0.015f, 0.012f, 0.01f, 0.87f);
            shade.raycastTarget = false;
        }
    }

    private IEnumerator WaitForAction(Action<PointerFrame> action)
    {
        if (overlay.alpha < 1f)
            yield return FadeIn();

        finished = false;
        originalCursor = Cursor.visible;
        hasCursor = true;
        pointer = MakeMarks("Interaction cursor", panel);
        pointer.transform.SetAsLastSibling();
        interaction = action;
        yield return new WaitUntil(() => finished);
        interaction = null;
        ReleaseCursor();
    }

    private void Update()
    {
        if (interaction == null || !Application.isFocused)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, Input.mousePosition, null, out Vector2 point);
        bool inside = stage.rect.Contains(point);
        Cursor.visible = !inside && originalCursor;
        pointer.enabled = inside;
        if (inside)
        {
            pointer.transform.SetAsLastSibling();
            pointer.ClearDrawing();
            pointer.Ring(point, Input.GetMouseButton(0) ? 11f : 9f, WarmWhite);
            pointer.Refresh();
        }

        interaction(new PointerFrame(point, inside && Input.GetMouseButtonDown(0),
            Input.GetMouseButton(0), Input.GetMouseButtonUp(0)));
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus && hasCursor)
            Cursor.visible = originalCursor;
    }

    private void OnDisable() => ReleaseCursor();

    private void ReleaseCursor()
    {
        if (!hasCursor)
            return;

        Cursor.visible = originalCursor;
        hasCursor = false;
        if (pointer != null)
            pointer.enabled = false;
    }

    private IEnumerator Close(CanvasGroup evidence)
    {
        for (float time = 0f; time < 0.3f; time += Time.unscaledDeltaTime)
        {
            float fade = Mathf.SmoothStep(0f, 1f, time / 0.3f);
            overlay.alpha = 1f - fade;
            evidence.alpha = fade;
            yield return null;
        }
        evidence.alpha = 1f;
        Destroy(panel.gameObject);
        panel = null;
    }

    private IEnumerator FadeIn()
    {
        const float duration = .32f;
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            overlay.alpha = Mathf.SmoothStep(0f, 1f, time / duration);
            yield return null;
        }
        overlay.alpha = 1f;
    }

    // The photo uses its visible bounds. Adjacent pieces share the same cut.
    private sealed class PuzzlePiece
    {
        public EndingPhotoPiece Art;
        public Vector2 Slot;
        public Vector2 Home;
        public float Tilt;
        public bool Placed;
    }

    private readonly List<PuzzlePiece> photoPieces = new List<PuzzlePiece>();
    private EndingEvidenceMarks photoFrame;

    public IEnumerator StageFamily(Sprite photo, CanvasGroup evidence)
    {
        if (photo == null || evidence == null)
            yield break;
        Open("Family photo puzzle", dark: false);
        evidence.alpha = 0f;
        photoFrame = MakeMarks("Family photo frame", panel);
        const float width = 660f;
        const float height = 495f;
        Vector2 center = new Vector2(110f, 122f);
        photoFrame.Frame(new Rect(center - new Vector2(width, height) / 2f, new Vector2(width, height)), WarmWhite);
        photoFrame.Refresh();

        float[] edges = { 0f, 0.16f, 0.33f, 0.5f, 0.67f, 0.84f, 1f };
        float[] cut = { .49f, .54f, .43f, .52f, .60f, .45f, .50f };
        int[] starts = { 0, 2, 4, 0, 3 };
        int[] ends = { 2, 4, 6, 3, 6 };
        Vector2[] homes = {
            new Vector2(-290f, -326f), new Vector2(110f, -353f), new Vector2(535f, -319f),
            new Vector2(312f, -320f), new Vector2(-89f, -344f)
        };
        float[] tilts = { -10f, 8f, -9f, 8f, -8f };

        for (int i = 0; i < starts.Length; i++)
        {
            bool top = i < 3;
            var low = new List<Vector2>();
            var high = new List<Vector2>();
            for (int j = starts[i]; j <= ends[i]; j++)
            {
                low.Add(new Vector2(edges[j], top ? cut[j] : 0f));
                high.Add(new Vector2(edges[j], top ? 1f : cut[j]));
            }
            Vector2 uvCenter = new Vector2((edges[starts[i]] + edges[ends[i]]) * 0.5f, top ? .75f : .25f);
            RectTransform pieceRect = MakeRect("Photo piece " + (i + 1), panel, homes[i], new Vector2(width, height));
            var piece = pieceRect.gameObject.AddComponent<EndingPhotoPiece>();
            piece.Configure(photo, FamilyCrop, uvCenter, low, high);
            pieceRect.localRotation = Quaternion.Euler(0f, 0f, tilts[i]);
            photoPieces.Add(new PuzzlePiece
            {
                Art = piece, Home = homes[i], Tilt = tilts[i],
                Slot = center + Vector2.Scale(uvCenter - Vector2.one * .5f, new Vector2(width, height))
            });
        }
        yield return FadeIn();
    }

    public IEnumerator Family(CanvasGroup evidence)
    {
        if (photoPieces.Count == 0)
            yield break;
        PuzzlePiece held = null;
        Vector2 offset = Vector2.zero;
        int count = 0;
        yield return WaitForAction(input =>
        {
            if (input.Down)
            {
                for (int i = photoPieces.Count - 1; i >= 0; i--)
                {
                    PuzzlePiece candidate = photoPieces[i];
                    if (candidate.Placed || !candidate.Art.Contains(input.Point))
                        continue;
                    held = candidate;
                    photoPieces.RemoveAt(i);
                    photoPieces.Add(candidate);
                    RectTransform rect = held.Art.rectTransform;
                    offset = rect.anchoredPosition - input.Point;
                    rect.SetAsLastSibling();
                    break;
                }
            }
            if (held == null)
                return;

            RectTransform moving = held.Art.rectTransform;
            if (input.Held || input.Up)
            {
                moving.anchoredPosition = input.Point + offset;
                moving.localRotation = Quaternion.identity;
            }
            if (input.Held)
                return;

            if (Vector2.Distance(moving.anchoredPosition, held.Slot) < 75f)
            {
                moving.anchoredPosition = held.Slot;
                moving.SetSiblingIndex(photoFrame.transform.GetSiblingIndex() + 1);
                held.Placed = true;
                finished = ++count == photoPieces.Count;
            }
            else
            {
                moving.anchoredPosition = held.Home;
                moving.localRotation = Quaternion.Euler(0f, 0f, held.Tilt);
            }
            held = null;
        });
        yield return new WaitForSecondsRealtime(0.45f);
        photoPieces.Clear();
        yield return Close(evidence);
    }

    public IEnumerator Ledger(Sprite sprite, CanvasGroup evidence)
    {
        if (sprite == null || evidence == null)
            yield break;
        Open("Compare the two ledger entries");
        Rect book = DrawPhoto(sprite, LedgerCrop, new Vector2(0f, 90f), new Vector2(1270f, 755f));
        var marks = MakeMarks("Ledger verification", panel);
        Rect[] sourceRows = {
            Rect.MinMaxRect(.164f, .075f, .483f, .245f),
            Rect.MinMaxRect(.500f, .485f, .836f, .678f)
        };
        Rect[] rows = { Map(book, LedgerCrop, sourceRows[0]), Map(book, LedgerCrop, sourceRows[1]) };
        Rect target = new Rect(-280f, -502f, 560f, 76f);
        RawImage strip = CreatePhoto(sprite, Whole, Rect.zero, "Selected ledger entry");
        strip.enabled = false;
        int selected = -1;
        float checkedUntil = 0f;
        yield return WaitForAction(input =>
        {
            if (input.Down && selected < 0)
            {
                selected = Array.FindIndex(rows, row => row.Contains(input.Point));
                if (selected >= 0)
                {
                    SetUv(strip, sprite, sourceRows[selected]);
                    strip.enabled = true;
                    Vector2 resolution = Vector2.Scale(sprite.rect.size, sourceRows[selected].size);
                    strip.rectTransform.sizeDelta = resolution * (470f / resolution.x);
                }
            }
            if (selected >= 0 && (input.Held || input.Down || input.Up))
                strip.rectTransform.anchoredPosition = input.Point;
            if (selected >= 0 && !input.Held && !input.Down)
            {
                if (target.Contains(input.Point) && selected == 1)
                {
                    strip.rectTransform.anchoredPosition = target.center;
                    finished = true;
                }
                else
                {
                    if (target.Contains(input.Point))
                    {
                        strip.rectTransform.anchoredPosition = target.center;
                        checkedUntil = Time.unscaledTime + 1.25f;
                    }
                    else
                        strip.enabled = false;
                    selected = -1;
                }
            }
            if (selected < 0 && Time.unscaledTime >= checkedUntil)
                strip.enabled = false;

            marks.ClearDrawing();
            for (int i = 0; i < rows.Length; i++)
                marks.Frame(rows[i], selected == i ? Gold : Hint(WarmWhite, i * .5f));
            marks.Frame(target, selected >= 0 ? Gold : Hint(WarmWhite, 0f));
            marks.Refresh();
        });
        yield return new WaitForSecondsRealtime(0.55f);
        yield return Close(evidence);
    }

    public IEnumerator Certificate(Sprite sprite, CanvasGroup evidence)
    {
        if (sprite == null || evidence == null)
            yield break;
        Open("Align the signature and crossed-out ink");
        DrawPhoto(sprite, Whole, new Vector2(-454f, 25f), new Vector2(490f, 680f));
        Rect fixedRect = new Rect(-70f, -95f, 650f, 285f);
        CreatePhoto(sprite, Signature, fixedRect, "Signature detail").color = new Color(.72f, .65f, .53f);
        Vector2 origin = fixedRect.center + new Vector2(80f, -138f);
        RawImage layer = CreatePhoto(sprite, Signature, new Rect(origin - fixedRect.size / 2f, fixedRect.size),
            "Raking-light detail");
        layer.color = new Color(0.87f, 0.92f, 1f, .78f);
        var marks = MakeMarks("Signature registration", panel);
        bool held = false;
        Vector2 grab = Vector2.zero;
        yield return WaitForAction(input =>
        {
            if (input.Down && layer.rectTransform.rect.Contains(input.Point - layer.rectTransform.anchoredPosition))
            {
                held = true;
                grab = layer.rectTransform.anchoredPosition - input.Point;
            }
            if (held && (input.Held || input.Up))
                layer.rectTransform.anchoredPosition = input.Point + grab;
            if (held && !input.Held)
            {
                held = false;
                finished = Vector2.Distance(layer.rectTransform.anchoredPosition, fixedRect.center) < 55f;
                if (finished)
                {
                    layer.rectTransform.anchoredPosition = fixedRect.center;
                    layer.color = Color.white;
                }
            }
            marks.ClearDrawing();
            marks.Frame(fixedRect, finished ? Gold : Hint(WarmWhite, 0f));
            marks.Frame(new Rect(layer.rectTransform.anchoredPosition - fixedRect.size / 2f, fixedRect.size),
                held ? Gold : Hint(WarmWhite, 1f));
            marks.Refresh();
        });
        yield return new WaitForSecondsRealtime(0.6f);
        yield return Close(evidence);
    }

    public IEnumerator Debt(Sprite paid, Sprite folded, CanvasGroup evidence)
    {
        if (paid == null || folded == null || evidence == null)
            yield break;
        Open("Uncover the debt and repayment");
        Rect note = DrawPhoto(paid, Rect.MinMaxRect(.065f, .21f, .98f, .83f),
            new Vector2(226f, 85f), new Vector2(980f, 695f));
        Rect cover = DrawPhoto(folded, Whole, new Vector2(-420f, 33f), new Vector2(590f, 605f));
        RawImage foldedImage = panel.GetChild(panel.childCount - 1).GetComponent<RawImage>();
        var marks = MakeMarks("Debt evidence marks", panel);
        Rect amount = Map(note, Rect.MinMaxRect(.065f, .21f, .98f, .83f), DebtBody);
        Rect repayment = Map(note, Rect.MinMaxRect(.065f, .21f, .98f, .83f), DebtStamp);
        bool opened = false, foundAmount = false, foundPaid = false, holding = false;
        Vector2 offset = Vector2.zero;
        yield return WaitForAction(input =>
        {
            if (!opened)
            {
                if (input.Down && cover.Contains(input.Point))
                {
                    holding = true;
                    offset = foldedImage.rectTransform.anchoredPosition - input.Point;
                }
                if (holding && input.Held)
                {
                    Vector2 drag = input.Point + offset - cover.center;
                    foldedImage.rectTransform.anchoredPosition = cover.center + new Vector2(drag.x, drag.y * .65f);
                }
                if (holding && !input.Held)
                {
                    holding = false;
                    opened = Vector2.Distance(foldedImage.rectTransform.anchoredPosition, cover.center) > 68f;
                    foldedImage.rectTransform.anchoredPosition = opened ? cover.center + Vector2.left * 105f : cover.center;
                    if (opened)
                        foldedImage.color = new Color(.66f, .62f, .55f);
                }
            }
            else if (input.Down)
            {
                foundAmount |= amount.Contains(input.Point);
                foundPaid |= repayment.Contains(input.Point);
                finished = foundAmount && foundPaid;
            }
            marks.ClearDrawing();
            if (!opened)
                marks.Frame(cover, Hint(WarmWhite, 0f));
            else
            {
                marks.Frame(amount, foundAmount ? Gold : Hint(WarmWhite, 0f));
                marks.Frame(repayment, foundPaid ? Gold : Hint(WarmWhite, 1f));
            }
            marks.Refresh();
        });
        yield return new WaitForSecondsRealtime(0.55f);
        yield return Close(evidence);
    }

    public IEnumerator Newspaper(Sprite sprite, CanvasGroup evidence)
    {
        if (sprite == null || evidence == null)
            yield break;
        Open("Frame the newspaper headline");
        Rect page = DrawPhoto(sprite, NewspaperCrop, new Vector2(0f, 12f), new Vector2(1000f, 870f));
        Rect headline = Map(page, NewspaperCrop, PaperHeadline);
        var marks = MakeMarks("Hand-drawn headline frame", panel);
        Vector2 start = Vector2.zero;
        bool dragging = false;
        yield return WaitForAction(input =>
        {
            if (input.Down && page.Contains(input.Point))
            {
                dragging = true;
                start = input.Point;
            }

            marks.ClearDrawing();
            if (dragging)
            {
                Rect box = Between(start, new Vector2(Mathf.Clamp(input.Point.x, page.xMin, page.xMax),
                    Mathf.Clamp(input.Point.y, page.yMin, page.yMax)));
                if (!input.Held)
                {
                    dragging = false;
                    Rect overlap = Rect.MinMaxRect(Mathf.Max(box.xMin, headline.xMin), Mathf.Max(box.yMin, headline.yMin),
                        Mathf.Min(box.xMax, headline.xMax), Mathf.Min(box.yMax, headline.yMax));
                    float area = Mathf.Max(0f, overlap.width) * Mathf.Max(0f, overlap.height);
                    finished = area >= headline.width * headline.height * .62f && box.height < headline.height * 3.3f;
                }
                if (input.Held)
                {
                    marks.ShadeOutside(page, box);
                    marks.Frame(box, WarmWhite, rough: true);
                }
            }
            if (finished)
            {
                marks.ShadeOutside(page, headline);
                marks.Frame(headline, WarmWhite, rough: true);
            }
            else if (!dragging)
            {
                marks.Corners(headline, Hint(WarmWhite, 0f));
            }
            marks.Refresh();
        });
        yield return new WaitForSecondsRealtime(0.65f);
        yield return Close(evidence);
    }

    public IEnumerator Locket(Sprite front, Sprite back, Image portrait, CanvasGroup evidence)
    {
        if (front == null || back == null || portrait == null || evidence == null)
            yield break;
        Open("Lift and turn the locket portrait", dark: false);
        RectTransform portraitRect = portrait.rectTransform;
        Vector2 slot = stage.InverseTransformPoint(portraitRect.position);
        Vector2 size = stage.InverseTransformVector(portraitRect.TransformVector(portraitRect.rect.size));
        Rect photoRect = new Rect(slot - size / 2f, size);
        RawImage loose = CreatePhoto(front, Whole, photoRect, "Loose locket portrait");
        portrait.enabled = false;
        var marks = MakeMarks("Locket portrait guide", panel);
        int state = 0;
        bool held = false, dragged = false, turning = false;
        Vector2 start = Vector2.zero, offset = Vector2.zero;
        yield return WaitForAction(input =>
        {
            Vector2 position = loose.rectTransform.anchoredPosition;
            Rect hit = new Rect(position - size / 2f, size);
            if (!turning && input.Down && hit.Contains(input.Point))
            {
                held = true;
                dragged = false;
                start = input.Point;
                offset = position - input.Point;
            }
            if (held && input.Held)
            {
                dragged |= Vector2.Distance(start, input.Point) > 12f;
                if (dragged)
                    loose.rectTransform.anchoredPosition = input.Point + offset;
            }
            if (held && !input.Held)
            {
                held = false;
                if (state == 0 && Vector2.Distance(loose.rectTransform.anchoredPosition, slot) > 65f)
                {
                    state = 1;
                }
                else if (state == 0)
                {
                    loose.rectTransform.anchoredPosition = slot;
                }
                else if (state == 1 && !dragged)
                {
                    turning = true;
                    StartCoroutine(TurnPortrait(loose, back, () => { state = 2; turning = false; }));
                }
                else if (state == 2 && dragged && Vector2.Distance(loose.rectTransform.anchoredPosition, slot) < 90f)
                {
                    loose.rectTransform.anchoredPosition = slot;
                    portrait.sprite = back;
                    finished = true;
                }
            }
            marks.ClearDrawing();
            marks.Corners(state == 2 ? photoRect : hit, Hint(WarmWhite, 0f));
            marks.Refresh();
        });
        yield return new WaitForSecondsRealtime(0.48f);
        portrait.enabled = true;
        Destroy(panel.gameObject);
        panel = null;
    }

    private static IEnumerator TurnPortrait(RawImage loose, Sprite back, Action complete)
    {
        const float duration = .36f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float phase = Mathf.SmoothStep(0f, 1f, t / duration);
            float scale = Mathf.Max(.025f, Mathf.Abs(Mathf.Cos(Mathf.PI * phase)));
            loose.rectTransform.localScale = new Vector3(scale, 1f, 1f);
            if (phase >= .5f)
                SetUv(loose, back, Whole);
            yield return null;
        }
        SetUv(loose, back, Whole);
        loose.rectTransform.localScale = Vector3.one;
        complete();
    }

    private static Color Hint(Color color, float phase)
    {
        color.a = .40f + .32f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 3.1f + phase));
        return color;
    }

    private static Rect Between(Vector2 a, Vector2 b) =>
        Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

    private static Rect Map(Rect screen, Rect crop, Rect region)
    {
        Vector2 min = screen.min + Vector2.Scale(screen.size, (region.min - crop.min) / crop.size);
        Vector2 max = screen.min + Vector2.Scale(screen.size, (region.max - crop.min) / crop.size);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Rect DrawPhoto(Sprite sprite, Rect uv, Vector2 center, Vector2 bounds)
    {
        Vector2 size = Vector2.Scale(sprite.rect.size, uv.size);
        size *= Mathf.Min(bounds.x / size.x, bounds.y / size.y);
        Rect area = new Rect(center - size / 2f, size);
        CreatePhoto(sprite, uv, area, sprite.name);
        return area;
    }

    private RawImage CreatePhoto(Sprite sprite, Rect uv, Rect area, string label)
    {
        RawImage image = MakeRect(label, panel, area.center, area.size).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        SetUv(image, sprite, uv);
        return image;
    }

    private static void SetUv(RawImage image, Sprite sprite, Rect crop)
    {
        Vector4 uv = DataUtility.GetOuterUV(sprite);
        Vector2 size = new Vector2(uv.z - uv.x, uv.w - uv.y);
        image.texture = sprite.texture;
        image.uvRect = new Rect(new Vector2(uv.x, uv.y) + Vector2.Scale(size, crop.min),
            Vector2.Scale(size, crop.size));
    }

    private static EndingEvidenceMarks MakeMarks(string name, RectTransform parent)
    {
        var marks = MakeRect(name, parent, Vector2.zero, parent.rect.size).gameObject.AddComponent<EndingEvidenceMarks>();
        marks.raycastTarget = false;
        return marks;
    }

    private static RectTransform MakeRect(string name, RectTransform parent, Vector2 center, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = center;
        rect.sizeDelta = size;
        return rect;
    }
}

/// <summary>Warm, softly glowing frames drawn over the existing evidence artwork.</summary>
internal sealed class EndingEvidenceMarks : MaskableGraphic
{
    private readonly List<Vector2> points = new List<Vector2>();
    private readonly List<Color32> colors = new List<Color32>();

    public void ClearDrawing()
    {
        points.Clear();
        colors.Clear();
    }

    public void Refresh() => SetVerticesDirty();

    public void Frame(Rect rect, Color ink, bool rough = false)
    {
        if (rect.width < 1f || rect.height < 1f)
            return;
        Vector2[] corners = { rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin) };
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = corners[i], b = corners[(i + 1) % 4];
            if (!rough)
            {
                GlowLine(a, b, 2f, ink);
                continue;
            }
            Vector2 normal = new Vector2(a.y - b.y, b.x - a.x).normalized;
            int segments = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / 18f), 2, 48);
            Vector2 previous = a;
            for (int j = 1; j <= segments; j++)
            {
                float t = (float)j / segments;
                Vector2 next = Vector2.Lerp(a, b, t);
                if (j < segments)
                    next += normal * (Mathf.Sin(j * 2.81f + i) * .95f + Mathf.Sin(j * .71f) * .62f);
                GlowLine(previous, next, 2.05f + .42f * Mathf.Sin(j * 1.37f + i), ink);
                previous = next;
            }
        }
    }

    public void Corners(Rect area, Color ink)
    {
        float length = Mathf.Min(24f, area.height * .25f);
        foreach (int x in new[] { -1, 1 })
        foreach (int y in new[] { -1, 1 })
        {
            Vector2 corner = area.center + Vector2.Scale(area.size * .5f, new Vector2(x, y));
            GlowLine(corner, corner - Vector2.right * (x * length), 2f, ink);
            GlowLine(corner, corner - Vector2.up * (y * length), 2f, ink);
        }
    }

    public void Ring(Vector2 center, float radius, Color ink)
    {
        const int sides = 32;
        for (int i = 0; i < sides; i++)
        {
            float a = i * (2f * Mathf.PI / sides), b = (i + 1) * (2f * Mathf.PI / sides);
            GlowLine(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, 1.65f, ink);
        }
    }

    public void ShadeOutside(Rect page, Rect focus)
    {
        Color shade = new Color(0.025f, 0.018f, 0.012f, .55f);
        Fill(Rect.MinMaxRect(page.xMin, page.yMin, page.xMax, focus.yMin), shade);
        Fill(Rect.MinMaxRect(page.xMin, focus.yMax, page.xMax, page.yMax), shade);
        Fill(Rect.MinMaxRect(page.xMin, focus.yMin, focus.xMin, focus.yMax), shade);
        Fill(Rect.MinMaxRect(focus.xMax, focus.yMin, page.xMax, focus.yMax), shade);
    }

    private void Fill(Rect rect, Color ink)
    {
        if (rect.width > 0f && rect.height > 0f)
            Quad(rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin), ink);
    }

    private void GlowLine(Vector2 a, Vector2 b, float width, Color ink)
    {
        Vector2 delta = b - a;
        if (delta.sqrMagnitude < .0001f)
            return;
        Vector2 perpendicular = new Vector2(-delta.y, delta.x).normalized;
        Color halo = ink;
        halo.a *= .11f;
        Stroke(a, b, perpendicular * (width + 6f) / 2f, halo);
        halo.a = ink.a * .23f;
        Stroke(a, b, perpendicular * (width + 2.8f) / 2f, halo);
        Stroke(a, b, perpendicular * width / 2f, ink);
    }

    private void Stroke(Vector2 a, Vector2 b, Vector2 normal, Color ink) =>
        Quad(a + normal, b + normal, b - normal, a - normal, ink);

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ink)
    {
        points.Add(a); points.Add(b); points.Add(c); points.Add(d);
        Color32 rgba = ink;
        colors.Add(rgba); colors.Add(rgba); colors.Add(rgba); colors.Add(rgba);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int i = 0; i < points.Count; i += 4)
        {
            for (int j = 0; j < 4; j++)
                mesh.AddVert(points[i + j], colors[i + j], Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }
    }
}

/// <summary>Draws one textured piece without duplicating the original photo asset.</summary>
internal sealed class EndingPhotoPiece : MaskableGraphic
{
    private Sprite photo;
    private Rect source;
    private Vector2 center;
    private List<Vector2> lower;
    private List<Vector2> upper;

    public override Texture mainTexture => photo != null ? photo.texture : Texture2D.whiteTexture;

    public void Configure(Sprite sprite, Rect crop, Vector2 pieceCenter, List<Vector2> low, List<Vector2> high)
    {
        photo = sprite;
        source = crop;
        center = pieceCenter;
        lower = low;
        upper = high;
        raycastTarget = false;
        SetMaterialDirty();
        SetVerticesDirty();
    }

    public bool Contains(Vector2 stagePoint)
    {
        Vector2 local = rectTransform.InverseTransformPoint(rectTransform.parent.TransformPoint(stagePoint));
        Vector2 point = local / rectTransform.rect.size + center;
        for (int i = 0; i + 1 < lower.Count; i++)
        {
            if (point.x < lower[i].x || point.x > lower[i + 1].x)
                continue;
            float t = Mathf.InverseLerp(lower[i].x, lower[i + 1].x, point.x);
            return point.y >= Mathf.Lerp(lower[i].y, lower[i + 1].y, t) &&
                point.y <= Mathf.Lerp(upper[i].y, upper[i + 1].y, t);
        }
        return false;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (photo == null)
            return;
        Vector4 outer = DataUtility.GetOuterUV(photo);
        Vector2 uvSize = new Vector2(outer.z - outer.x, outer.w - outer.y);
        Vector2 uvMin = new Vector2(outer.x, outer.y) + Vector2.Scale(uvSize, source.min);
        uvSize = Vector2.Scale(uvSize, source.size);
        Vector2 size = rectTransform.rect.size;

        for (int i = 0; i < lower.Count; i++)
        {
            Vector2 a = lower[i], b = upper[i];
            mesh.AddVert(Vector2.Scale(a - center, size), color, uvMin + Vector2.Scale(a, uvSize));
            mesh.AddVert(Vector2.Scale(b - center, size), color, uvMin + Vector2.Scale(b, uvSize));
            if (i == 0)
                continue;
            int j = i * 2;
            mesh.AddTriangle(j - 2, j - 1, j);
            mesh.AddTriangle(j - 1, j + 1, j);
        }
    }
}
