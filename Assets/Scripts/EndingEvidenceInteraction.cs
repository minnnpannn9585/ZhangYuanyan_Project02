using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Runs the hands-on close-ups between captions on the ending timeline.</summary>
internal sealed class EndingEvidenceInteraction : MonoBehaviour
{
    private static readonly Color RedInk = new Color(0.78f, 0.33f, 0.29f, 0.72f);
    // The print occupies columns 200–1399 of the 1600-pixel source texture.
    private static readonly Rect FamilyPrintUv = new Rect(.125f, 0f, .75f, 1f);
    private static readonly Rect DebtFront = Rect.MinMaxRect(.133f, .558f, .695f, .802f);
    private static readonly Rect DebtReverse = Rect.MinMaxRect(.133f, .222f, .695f, .558f);
    private static readonly Rect DebtStamp = Rect.MinMaxRect(.278f, .474f, .609f, .558f);
    private static readonly Rect WholeImage = new Rect(0f, 0f, 1f, 1f);
    private static readonly Rect LedgerJune14 = Rect.MinMaxRect(.205f, .221f, .276f, .251f);
    private static readonly Rect LedgerJune15 = Rect.MinMaxRect(.538f, .655f, .609f, .687f);
    private static readonly Color PencilBrown = new Color(.38f, .21f, .11f, .92f);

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
        if (interaction == null || finished || !Application.isFocused)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, Input.mousePosition, null, out Vector2 point);
        bool inside = stage.rect.Contains(point);
        Cursor.visible = !inside && originalCursor;
        pointer.enabled = inside;
        if (inside)
        {
            pointer.transform.SetAsLastSibling();
            pointer.ClearDrawing();
            pointer.Ring(point, Input.GetMouseButton(0) ? 11f : 9f, Color.white);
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
        float initial = evidence.alpha;
        for (float time = 0f; time < 0.3f; time += Time.unscaledDeltaTime)
        {
            float fade = Mathf.SmoothStep(0f, 1f, time / 0.3f);
            overlay.alpha = 1f - fade;
            evidence.alpha = Mathf.Lerp(initial, 1f, fade);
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
        public float RestScale;
        public bool Placed;
    }

    private readonly List<PuzzlePiece> photoPieces = new List<PuzzlePiece>();
    private EndingEvidenceMarks photoFrame;
    private Coroutine photoGlow;
    private EndingEvidenceMarks photoSeams;
    private RawImage unitedPhoto;

    public IEnumerator StageFamily(Image original, CanvasGroup evidence)
    {
        if (original == null || original.sprite == null || evidence == null)
            yield break;
        Sprite photo = original.sprite;
        Open("Family photo puzzle", dark: false);
        evidence.alpha = 0f;
        photoFrame = MakeMarks("Family photo frame", panel);
        Texture paper = photo.texture;
        // Match the original aspect-fitted Image and map its visible print into the stage.
        Rect frame = Map(StageImageBounds(original), WholeImage, FamilyPrintUv);
        Vector2 size = frame.size;
        photoGlow = StartCoroutine(AnimatePhotoOutline(frame));

        // Shared cut points between rows keep the pieces flush when placed.
        float[] x = { 0f, .10f, .22f, .30f, .38f, .46f, .53f, .62f, .70f, .80f, .90f, 1f };
        float[,] y =
        {
            { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f },
            { .33f, .37f, .32f, .35f, .28f, .33f, .37f, .29f, .34f, .30f, .38f, .33f },
            { .64f, .61f, .70f, .63f, .68f, .58f, .66f, .72f, .65f, .70f, .61f, .64f },
            { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f }
        };
        int[,] cuts = { { 0, 2, 5, 9, 11 }, { 0, 3, 6, 8, 11 }, { 0, 2, 5, 8, 11 } };
        int[] pileOrder = { 8, 3, 11, 1, 7, 5, 2, 10, 0, 6, 4, 9 };
        Vector2[] pile =
        {
            new Vector2(-215f, -297f), new Vector2(-110f, -273f), new Vector2(15f, -279f),
            new Vector2(152f, -287f), new Vector2(-271f, -350f), new Vector2(-161f, -348f),
            new Vector2(-48f, -340f), new Vector2(81f, -321f), new Vector2(218f, -341f),
            new Vector2(-119f, -411f), new Vector2(18f, -406f), new Vector2(150f, -385f)
        };
        float[] tilts = { -21f, 13f, -9f, 18f, -14f, 21f, -6f, 11f, -17f, 8f, -13f, 20f };
        const float pileScale = .63f;
        const float layoutWidth = 690f;
        float spacing = size.x / layoutWidth;
        Vector2 pileCenter = new Vector2(frame.center.x, frame.yMin - 105f * spacing);

        for (int i = 0; i < pileOrder.Length; i++)
        {
            int row = i / 4, column = i % 4;
            int start = cuts[row, column], end = cuts[row, column + 1];
            var low = new List<Vector2>();
            var high = new List<Vector2>();
            for (int j = start; j <= end; j++)
            {
                low.Add(new Vector2(x[j], y[row, j]));
                high.Add(new Vector2(x[j], y[row + 1, j]));
            }
            Vector2 uvCenter = new Vector2((x[start] + x[end]) * .5f, (row + .5f) / 3f);
            int position = pileOrder[i];
            Vector2 layoutPosition = pile[position];
            Vector2 home = pileCenter + (layoutPosition + Vector2.up * 340f) * (pileScale * spacing);
            float tilt = tilts[position];
            float scale = pileScale * Mathf.Lerp(.64f, .74f, Mathf.InverseLerp(-270f, -415f, layoutPosition.y));
            RectTransform pieceRect = MakeRect("Photo piece " + (i + 1), panel, home, size);
            var piece = pieceRect.gameObject.AddComponent<EndingPhotoPiece>();
            piece.Configure(paper, FamilyPrintUv, uvCenter, low, high);
            pieceRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            pieceRect.localScale = Vector3.one * scale;
            photoPieces.Add(new PuzzlePiece
            {
                Art = piece, Home = home, Tilt = tilt, RestScale = scale,
                Slot = frame.min + Vector2.Scale(uvCenter, size)
            });
        }
        // Lay the nearest scraps in front and use the same order for hit testing.
        photoPieces.Sort((a, b) => b.Home.y.CompareTo(a.Home.y));
        foreach (PuzzlePiece piece in photoPieces)
            piece.Art.rectTransform.SetAsLastSibling();
        unitedPhoto = CreatePhoto(paper, FamilyPrintUv, frame, "Restored family photo");
        unitedPhoto.color = Color.clear;
        photoSeams = MakeMarks("Placed photo edges", panel);
        yield return FadeIn();
    }

    private IEnumerator AnimatePhotoOutline(Rect frame)
    {
        float start = Time.unscaledTime;
        while (true)
        {
            photoFrame.ClearDrawing();
            photoFrame.PhotoOutline(frame, Time.unscaledTime - start);
            photoFrame.Refresh();
            yield return null;
        }
    }

    public IEnumerator Family(CanvasGroup evidence)
    {
        if (photoPieces.Count == 0)
            yield break;
        PuzzlePiece held = null;
        Vector2 offset = Vector2.zero;
        float snapDistance = unitedPhoto.rectTransform.rect.width * .075f;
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
                    Vector2 grab = rect.InverseTransformPoint(panel.TransformPoint(input.Point));
                    offset = -grab;
                    rect.SetAsLastSibling();
                    break;
                }
            }
            if (held == null)
                return;

            RectTransform moving = held.Art.rectTransform;
            Vector2 position = input.Point + offset;
            bool near = Vector2.Distance(position, held.Slot) < snapDistance;
            if (input.Held || input.Up)
            {
                moving.anchoredPosition = near ? Vector2.Lerp(position, held.Slot, .66f) : position;
                moving.localRotation = Quaternion.identity;
                moving.localScale = Vector3.one;
            }
            if (input.Held)
                return;

            if (input.Up && near)
            {
                moving.anchoredPosition = held.Slot;
                moving.SetSiblingIndex(photoFrame.transform.GetSiblingIndex() + 1);
                held.Placed = true;
                held.Art.DrawCut(photoSeams);
                photoSeams.Refresh();
                finished = ++count == photoPieces.Count;
            }
            else
            {
                moving.anchoredPosition = held.Home;
                moving.localRotation = Quaternion.Euler(0f, 0f, held.Tilt);
                moving.localScale = Vector3.one * held.RestScale;
            }
            held = null;
        });
        StopCoroutine(photoGlow);
        unitedPhoto.transform.SetAsLastSibling();
        yield return Tween(.36f, t =>
        {
            unitedPhoto.color = new Color(1f, 1f, 1f, t);
            photoFrame.color = new Color(1f, 1f, 1f, 1f - t);
            photoSeams.color = photoFrame.color;
        });
        yield return new WaitForSecondsRealtime(0.55f);
        photoPieces.Clear();
        evidence.alpha = 1f;
        yield return Close(evidence);
    }

    public IEnumerator Debt(Sprite note, CanvasGroup evidence)
    {
        if (note == null || evidence == null)
            yield break;

        Open("Uncover the repayment");
        // These fields are measured against the source texture, including its transparent margins.
        Texture paper = note.texture;
        Vector2 textureSize = new Vector2(paper.width, paper.height);
        Vector2 faceBounds = new Vector2(690f, 450f);
        Rect front = FitArea(Vector2.Scale(textureSize, DebtFront.size), new Vector2(-380f, 110f), faceBounds);
        Rect reverse = FitArea(Vector2.Scale(textureSize, DebtReverse.size), new Vector2(380f, 110f), faceBounds);
        RawImage frontImage = CreatePhoto(paper, DebtFront, front, "Debt amount side");
        RawImage reverseImage = CreatePhoto(paper, DebtReverse, reverse, "Debt repayment side");
        reverseImage.enabled = false;
        Rect corner = new Rect(front.xMax - 120f, front.yMin - 12f, 132f, 115f);
        Rect repayment = Map(reverse, DebtReverse, DebtStamp);
        var marks = MakeMarks("Debt evidence marks", panel);
        bool opened = false, holding = false;
        Vector2 grab = Vector2.zero;

        void TurnPage(float t)
        {
            RectTransform page = reverseImage.rectTransform;
            float width = reverse.width * Mathf.Max(.02f, t);
            page.localScale = new Vector3(width / reverse.width, 1f, 1f);
            page.anchoredPosition = new Vector2(reverse.xMin + width * .5f, reverse.center.y);
            reverseImage.color = Alpha(Color.white, Mathf.SmoothStep(0f, 1f, t * 1.6f));
            reverseImage.enabled = t > 0f;
            frontImage.rectTransform.localRotation = Quaternion.Euler(0f, -16f * Mathf.Sin(t * Mathf.PI), 0f);
        }

        yield return WaitForAction(input =>
        {
            if (!opened)
            {
                if (input.Down && corner.Contains(input.Point))
                {
                    holding = true;
                    grab = input.Point;
                }
                if (holding)
                {
                    float t = Mathf.Clamp01((input.Point.x - grab.x) / 280f);
                    if (input.Held)
                        TurnPage(t);
                    else
                    {
                        holding = false;
                        opened = input.Up && t > .39f;
                        TurnPage(opened ? 1f : 0f);
                    }
                }
            }
            else if (input.Down && repayment.Contains(input.Point))
                finished = true;

            marks.ClearDrawing();
            if (!opened)
                marks.Frame(corner, holding ? Color.white : Hint(Color.white, 0f));
            else if (finished)
                marks.Oval(repayment, RedInk);
            marks.Refresh();
        });

        Rect paidCrop = Rect.MinMaxRect(.263f, .435f, .624f, .567f);
        Rect paidFocus = FitArea(Vector2.Scale(textureSize, paidCrop.size), Vector2.zero, new Vector2(670f, 245f));
        RawImage paidDetail = CreatePhoto(paper, paidCrop, paidFocus, "Paid in full");
        var verdict = MakeMarks("Repayment mark", panel);
        verdict.Oval(Map(paidFocus, paidCrop, DebtStamp), RedInk);
        verdict.Refresh();
        yield return Tween(.47f, t =>
        {
            frontImage.color = reverseImage.color = Alpha(Color.white, 1f - .82f * t);
            marks.color = Alpha(Color.white, 1f - t);
            verdict.color = Alpha(Color.white, t);
            MoveDetail(paidDetail, repayment, paidFocus.center, paidFocus.size, t);
        });
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Close(evidence);
    }

    public IEnumerator LedgerJourney(CanvasGroup openSpread, Image flatLedger, Texture2D van, CanvasGroup evidence)
    {
        if ((openSpread == null && flatLedger == null) || van == null || evidence == null)
            yield break;

        Open("Connect the ledger dates", dark: false);
        overlay.alpha = 1f;
        var spread = openSpread != null ? (RectTransform)openSpread.transform : null;
        Rect book = spread != null ? StageBounds(spread, spread.rect) : StageImageBounds(flatLedger);
        Rect start = Map(book, WholeImage, LedgerJune14);
        Rect end = Map(book, WholeImage, LedgerJune15);
        Rect startHit = AddMargin(start, 15f);
        Rect endHit = AddMargin(end, 15f);
        var marks = MakeMarks("Ledger date circles and pencil trail", panel);
        float spacing = book.width * .018f;
        const int maxTrailDots = 96;
        var trace = new List<Vector2>(maxTrailDots);
        bool drawing = false;
        float began = Time.unscaledTime;

        yield return WaitForAction(input =>
        {
            if (input.Down && startHit.Contains(input.Point))
            {
                drawing = true;
                trace.Add(start.center);
            }
            if (drawing && (input.Held || input.Up))
            {
                Vector2 point = new Vector2(Mathf.Clamp(input.Point.x, book.xMin, book.xMax),
                    Mathf.Clamp(input.Point.y, book.yMin, book.yMax));
                Vector2 tail = trace[trace.Count - 1];
                Vector2 delta = point - tail;
                int count = Mathf.Min(Mathf.FloorToInt(delta.magnitude / spacing), maxTrailDots - trace.Count);
                for (int i = 1; i <= count; i++)
                    trace.Add(tail + delta.normalized * (i * spacing));

                finished = endHit.Contains(input.Point);
            }
            if (drawing && !input.Held && !finished)
            {
                drawing = false;
                trace.Clear();
            }

            marks.ClearDrawing();
            foreach (Vector2 point in trace)
                marks.PencilDot(point, 1.8f, Alpha(PencilBrown, .6f));
            float elapsed = Time.unscaledTime - began;
            marks.Oval(start, DateRing(elapsed, drawing));
            marks.Oval(end, DateRing(elapsed + .13f, finished));
            marks.Refresh();
        });

        Vector2 departure = new Vector2(start.xMax + 7f, start.center.y + 6f);
        Vector2 arrival = new Vector2(end.xMin - 8f, end.center.y + 10f);
        Vector2 difference = arrival - departure;
        Vector2 bend = departure + new Vector2(difference.x * .72f, difference.y * .05f);
        Vector2 AlongRoute(float t) =>
            Vector2.Lerp(Vector2.Lerp(departure, bend, t), Vector2.Lerp(bend, arrival, t), t);
        int dotCount = Mathf.CeilToInt((Vector2.Distance(departure, bend) + Vector2.Distance(bend, arrival)) / spacing);
        Vector2 vanSize = new Vector2(van.width, van.height) * (book.width * .13f / van.width);
        RawImage movingVan = CreatePhoto(van, WholeImage, new Rect(departure - vanSize / 2f, vanSize),
            "Paper minivan");
        yield return Tween(2.7f, progress =>
        {
            marks.ClearDrawing();
            int visible = Mathf.Min(dotCount, Mathf.FloorToInt(progress * dotCount) + 1);
            for (int i = 0; i <= visible; i++)
                marks.PencilDot(AlongRoute((float)i / dotCount), 2.25f, PencilBrown);
            marks.Oval(start, Alpha(Color.white, .54f));
            marks.Oval(end, Alpha(Color.white, Mathf.Lerp(.54f, .8f, progress)));
            marks.Refresh();

            Vector2 tangent = Vector2.Lerp(bend - departure, arrival - bend, progress);
            float slope = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
            float bounce = Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 9f)) * 3f * (1f - progress);
            movingVan.rectTransform.anchoredPosition = AlongRoute(progress) + Vector2.up * (vanSize.y * .52f + bounce);
            movingVan.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(slope * .32f, -12f, 16f));
            movingVan.color = Alpha(Color.white, Mathf.Clamp01(progress * 15f));
        });
        yield return new WaitForSecondsRealtime(1.05f);
        yield return Close(evidence);
    }

    private static Rect AddMargin(Rect area, float margin)
    {
        Vector2 padding = Vector2.one * margin;
        return new Rect(area.min - padding, area.size + padding * 2f);
    }

    private static Color DateRing(float elapsed, bool active)
    {
        float phase = Mathf.Repeat(elapsed, 1.95f);
        float first = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / .28f));
        float second = Mathf.Sin(Mathf.PI * Mathf.Clamp01((phase - .43f) / .28f));
        return Alpha(Color.white, active ? 1f : .45f + .5f * Mathf.Max(first, second));
    }

    public IEnumerator TurnLocketPhoto(Image portrait, Sprite back)
    {
        Open("Turn the locket photo", dark: false);
        overlay.alpha = 1f;
        Rect photo = StageImageBounds(portrait);
        var glow = MakeMarks("White glow around heart-shaped portrait", panel);
        glow.HeartGlow(AddMargin(photo, 3f));
        glow.Refresh();
        yield return WaitForAction(input =>
        {
            if (input.Down && photo.Contains(input.Point))
                finished = true;
        });

        Destroy(panel.gameObject);
        panel = null;
        yield return DeskPropArt.Flip(portrait, back);
        yield return new WaitForSecondsRealtime(1.35f);
    }

    private static IEnumerator Tween(float duration, Action<float> draw)
    {
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            draw(Mathf.SmoothStep(0f, 1f, time / duration));
            yield return null;
        }
        draw(1f);
    }

    private static Color Alpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static void MoveDetail(RawImage detail, Rect source, Vector2 end, Vector2 size, float progress)
    {
        detail.rectTransform.anchoredPosition = Vector2.Lerp(source.center, end, progress);
        detail.rectTransform.sizeDelta = Vector2.Lerp(source.size, size, progress);
        detail.color = Alpha(Color.white, progress);
    }

    private static Color Hint(Color color, float phase)
    {
        color.a = .40f + .32f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 3.1f + phase));
        return color;
    }

    private static Rect Map(Rect screen, Rect crop, Rect region)
    {
        Vector2 min = screen.min + Vector2.Scale(screen.size, (region.min - crop.min) / crop.size);
        Vector2 max = screen.min + Vector2.Scale(screen.size, (region.max - crop.min) / crop.size);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Rect StageImageBounds(Image image)
    {
        Rect bounds = image.GetPixelAdjustedRect();
        RectTransform rect = image.rectTransform;
        if (image.preserveAspect && image.sprite != null)
        {
            Vector2 fitted = image.sprite.rect.size;
            fitted *= Mathf.Min(bounds.width / fitted.x, bounds.height / fitted.y);
            bounds = new Rect(bounds.min + Vector2.Scale(bounds.size - fitted, rect.pivot), fitted);
        }
        return StageBounds(rect, bounds);
    }

    private Rect StageBounds(RectTransform rect, Rect area)
    {
        Vector2 min = stage.InverseTransformPoint(rect.TransformPoint(area.min));
        Vector2 max = stage.InverseTransformPoint(rect.TransformPoint(area.max));
        return new Rect(min, max - min);
    }

    private static Rect FitArea(Vector2 size, Vector2 center, Vector2 bounds)
    {
        size *= Mathf.Min(bounds.x / size.x, bounds.y / size.y);
        return new Rect(center - size / 2f, size);
    }

    private RawImage CreatePhoto(Texture texture, Rect uv, Rect area, string label)
    {
        RawImage image = MakeRect(label, panel, area.center, area.size).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = texture;
        image.uvRect = uv;
        return image;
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
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class EndingEvidenceMarks : MaskableGraphic
{
    private readonly List<Vector2> points = new List<Vector2>();
    private readonly List<Color32> colors = new List<Color32>();
    private static readonly Vector2[] UnitCorners = { new Vector2(-1, -1), new Vector2(-1, 1),
        new Vector2(1, 1), new Vector2(1, -1) };
    private static readonly float[] HaloDistances = { 0f, .08f, .19f, .36f, .58f, .81f, 1f };
    private static readonly float[] HaloOpacity = { .21f, .15f, .097f, .055f, .026f, .008f, 0f };
    // Normalized contour of the cropped heart-shaped photograph.
    private static readonly Vector2[] PortraitContour =
    {
        new Vector2(.418f, .916f), new Vector2(.339f, .956f), new Vector2(.250f, .979f),
        new Vector2(.180f, .971f), new Vector2(.125f, .926f), new Vector2(.083f, .859f),
        new Vector2(.058f, .778f), new Vector2(.043f, .691f), new Vector2(.041f, .592f),
        new Vector2(.052f, .502f), new Vector2(.087f, .397f), new Vector2(.136f, .298f),
        new Vector2(.200f, .196f), new Vector2(.277f, .099f), new Vector2(.345f, .044f),
        new Vector2(.445f, .056f), new Vector2(.540f, .064f), new Vector2(.617f, .105f),
        new Vector2(.692f, .166f), new Vector2(.761f, .233f), new Vector2(.814f, .306f),
        new Vector2(.867f, .405f), new Vector2(.902f, .498f), new Vector2(.926f, .616f),
        new Vector2(.911f, .715f), new Vector2(.880f, .790f), new Vector2(.829f, .861f),
        new Vector2(.765f, .912f), new Vector2(.686f, .954f), new Vector2(.595f, .963f),
        new Vector2(.511f, .950f)
    };
    public void ClearDrawing()
    {
        points.Clear();
        colors.Clear();
    }

    public void Refresh() => SetVerticesDirty();

    public void Frame(Rect rect, Color ink)
    {
        if (rect.width < 1f || rect.height < 1f)
            return;
        Vector2[] corners = { rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin) };
        for (int i = 0; i < corners.Length; i++)
            GlowLine(corners[i], corners[(i + 1) % corners.Length], 2f, ink);
    }

    public void PhotoOutline(Rect frame, float elapsed)
    {
        Color core = new Color(1f, .995f, .985f, .70f);
        Color aura = new Color(.95f, .97f, 1f);
        const float halfWidth = 1.05f;
        const float spread = 40f;
        float swayTime = elapsed * 1.65f;
        Vector4 drift = new Vector4(Mathf.PerlinNoise(swayTime, 3.7f), Mathf.PerlinNoise(swayTime, 11.1f),
            Mathf.PerlinNoise(swayTime, 19.5f), Mathf.PerlinNoise(swayTime, 28.3f));
        drift = (drift - Vector4.one * .5f) * 6.4f;
        float brightness = Mathf.Lerp(.84f, 1.08f, Mathf.PerlinNoise(elapsed * 2.1f, 35.2f));

        // Only the middle of the halo shifts. The bright edge and the halo's outer reach stay fixed.
        Vector4 HaloRadius(float distance) =>
            Vector4.one * (halfWidth + distance * spread) + drift * (4f * distance * (1f - distance));

        for (int i = HaloDistances.Length - 1; i > 0; i--)
        {
            Color near = WithOpacity(aura, HaloOpacity[i - 1] * brightness);
            Color far = WithOpacity(aura, HaloOpacity[i] * brightness);
            Vector4 from = HaloRadius(HaloDistances[i - 1]);
            Vector4 to = HaloRadius(HaloDistances[i]);
            RectangleBand(frame, from, to, near, far);
            RectangleBand(frame, -to * .75f, -from * .75f, far, near);
        }

        RectangleBand(frame, Vector4.one * -halfWidth, Vector4.one * halfWidth, core, core);
    }

    private static Color WithOpacity(Color color, float opacity)
    {
        color.a = opacity;
        return color;
    }

    private void RectangleBand(Rect frame, Vector4 inner, Vector4 outer, Color inside, Color outside)
    {
        Vector2 half = frame.size / 2f;
        Vector2 center = frame.center;
        Vector2 Corner(int index, float offset) =>
            center + Vector2.Scale(UnitCorners[index], half + Vector2.one * offset);
        for (int i = 0; i < UnitCorners.Length; i++)
        {
            int next = (i + 1) % UnitCorners.Length;
            Quad(Corner(i, inner[i]), Corner(next, inner[next]),
                Corner(next, outer[next]), Corner(i, outer[i]), inside, outside);
        }
    }

    public void Ring(Vector2 center, float radius, Color ink) =>
        Ellipse(center, Vector2.one * radius, 1.65f, ink);

    public void HeartGlow(Rect area)
    {
        for (int i = 0; i < PortraitContour.Length; i++)
        {
            Vector2 a = Rect.NormalizedToPoint(area, PortraitContour[i]);
            Vector2 b = Rect.NormalizedToPoint(area, PortraitContour[(i + 1) % PortraitContour.Length]);
            Vector2 direction = (b - a).normalized * 1.2f;
            GlowLine(a - direction, b + direction, 3f, Color.white, 18f);
        }
    }

    public void PencilDot(Vector2 center, float radius, Color ink)
    {
        const int sides = 8;
        for (int i = 0; i < sides; i++)
        {
            float a = i * (2f * Mathf.PI / sides), b = (i + 1) * (2f * Mathf.PI / sides);
            Vector2 start = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            Vector2 end = center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
            Quad(center, start, end, center, ink);
        }
    }

    public void CutEdge(Vector2 a, Vector2 b)
    {
        Vector2 normal = new Vector2(a.y - b.y, b.x - a.x).normalized * .66f;
        Stroke(a, b, normal, new Color(.16f, .095f, .058f, .58f));
    }

    public void Oval(Rect area, Color ink) => Ellipse(area.center, area.size * .5f + Vector2.one * 8f, 2.1f, ink);

    private void Ellipse(Vector2 center, Vector2 radii, float width, Color ink)
    {
        const int sides = 32;
        for (int i = 0; i < sides; i++)
        {
            float a = i * (2f * Mathf.PI / sides), b = (i + 1) * (2f * Mathf.PI / sides);
            GlowLine(center + Vector2.Scale(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), radii),
                center + Vector2.Scale(new Vector2(Mathf.Cos(b), Mathf.Sin(b)), radii), width, ink);
        }
    }

    private void GlowLine(Vector2 a, Vector2 b, float width, Color ink, float haloWidth = 6f)
    {
        Vector2 delta = b - a;
        if (delta.sqrMagnitude < .0001f)
            return;
        Vector2 perpendicular = new Vector2(-delta.y, delta.x).normalized;
        Color halo = ink;
        halo.a *= .11f;
        Stroke(a, b, perpendicular * (width + haloWidth) / 2f, halo);
        halo.a = ink.a * .23f;
        Stroke(a, b, perpendicular * (width + haloWidth * .47f) / 2f, halo);
        Stroke(a, b, perpendicular * width / 2f, ink);
    }

    private void Stroke(Vector2 a, Vector2 b, Vector2 normal, Color ink) =>
        Quad(a + normal, b + normal, b - normal, a - normal, ink);

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ink) => Quad(a, b, c, d, ink, ink);

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color firstEdge, Color secondEdge)
    {
        points.Add(a); points.Add(b); points.Add(c); points.Add(d);
        colors.Add(firstEdge); colors.Add(firstEdge); colors.Add(secondEdge); colors.Add(secondEdge);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int i = 0; i < points.Count; i += 4)
        {
            for (int j = 0; j < 4; j++)
                mesh.AddVert(points[i + j], (Color32)((Color)colors[i + j] * color), Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }
    }
}

/// <summary>Draws one textured piece without duplicating the original photo asset.</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class EndingPhotoPiece : MaskableGraphic
{
    private Texture photo;
    private Rect source;
    private Vector2 center;
    private List<Vector2> lower;
    private List<Vector2> upper;

    public override Texture mainTexture => photo != null ? photo : Texture2D.whiteTexture;

    public void Configure(Texture texture, Rect uv, Vector2 pieceCenter, List<Vector2> low, List<Vector2> high)
    {
        photo = texture;
        source = uv;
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

    public void DrawCut(EndingEvidenceMarks marks)
    {
        Vector2 position = rectTransform.anchoredPosition;
        Vector2 size = rectTransform.rect.size;
        Vector2 ToStage(Vector2 uv) => position + Vector2.Scale(uv - center, size);
        for (int i = 1; i < lower.Count; i++)
        {
            marks.CutEdge(ToStage(lower[i - 1]), ToStage(lower[i]));
            marks.CutEdge(ToStage(upper[i - 1]), ToStage(upper[i]));
        }
        int last = lower.Count - 1;
        marks.CutEdge(ToStage(lower[0]), ToStage(upper[0]));
        marks.CutEdge(ToStage(lower[last]), ToStage(upper[last]));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (photo == null)
            return;
        Vector2 size = rectTransform.rect.size;

        for (int i = 0; i < lower.Count; i++)
        {
            Vector2 a = lower[i], b = upper[i];
            mesh.AddVert(Vector2.Scale(a - center, size), color, source.min + Vector2.Scale(a, source.size));
            mesh.AddVert(Vector2.Scale(b - center, size), color, source.min + Vector2.Scale(b, source.size));
            if (i == 0)
                continue;
            int j = i * 2;
            mesh.AddTriangle(j - 2, j - 1, j);
            mesh.AddTriangle(j - 1, j + 1, j);
        }
    }
}
