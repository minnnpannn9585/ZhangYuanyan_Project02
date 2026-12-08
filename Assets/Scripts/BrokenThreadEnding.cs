using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class BrokenThreadEnding : MaskableGraphic
{
    private const float FadeSeconds = 0.48f;
    private const float BreakAt = 1.25f;
    private const float SwingSeconds = 4.4f;
    private Image black;
    private float elapsed;

    internal static void Show(Transform parent, bool animate)
    {
        var overlay = new GameObject("Black Ending", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster), typeof(Image)).GetComponent<Image>();
        Stretch(overlay.rectTransform, parent);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 31000;
        overlay.color = animate ? new Color(0f, 0f, 0f, 0f) : Color.black;

        var thread = new GameObject("Broken Red Thread", typeof(RectTransform), typeof(BrokenThreadEnding))
            .GetComponent<BrokenThreadEnding>();
        Stretch(thread.rectTransform, overlay.transform);
        thread.raycastTarget = false;
        thread.black = overlay;
        thread.elapsed = animate ? 0f : BreakAt + SwingSeconds;
    }

    private static void Stretch(RectTransform rect, Transform parent)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void Update()
    {
        if (elapsed >= BreakAt + SwingSeconds)
            return;

        elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, BreakAt + SwingSeconds);
        black.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, elapsed / FadeSeconds));
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (elapsed <= FadeSeconds)
            return;

        Rect rect = rectTransform.rect;
        float radius = Mathf.Min(rect.width * 0.31f, rect.height * 0.56f);
        float alpha = Mathf.Clamp01((elapsed - FadeSeconds) / 0.24f);
        if (elapsed < BreakAt)
        {
            float tension = Mathf.SmoothStep(0f, 1f, (elapsed - FadeSeconds) / (BreakAt - FadeSeconds));
            Draw(mesh, rect.center + Vector2.left * radius, rect.center + Vector2.right * radius,
                Mathf.Lerp(-24f, 0f, tension), alpha, false);
            return;
        }

        float t = elapsed - BreakAt;
        float angle = Mathf.PI * 0.5f *
            (1f - Mathf.Cos(t * 5.65f) * Mathf.Exp(-t * 1.62f));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 anchor = rect.center + Vector2.right * (radius * side);
            float recoil = radius * (1f - Mathf.Exp(-t * 15f) * 0.02f);
            Vector2 tip = anchor + recoil * new Vector2(-side * Mathf.Cos(angle), -Mathf.Sin(angle));
            Draw(mesh, anchor, tip, -Mathf.Sin(t * 15f) * Mathf.Exp(-t * 2.4f) * 17f, alpha, true);
        }
    }

    private static void Draw(VertexHelper mesh, Vector2 start, Vector2 tip, float slack, float alpha, bool frayed)
    {
        const int segments = 40;
        Vector2 normal = Vector2.Perpendicular(tip - start).normalized;
        int first = mesh.currentVertCount;
        var red = new Color(0.76f, 0.12f, 0.17f, alpha);
        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            Vector2 center = Vector2.Lerp(start, tip, u) + Vector2.up * (4f * u * (1f - u) * slack);
            float halfWidth = frayed && i == segments ? 1.15f : 3.45f;
            mesh.AddVert(center - normal * halfWidth, red, Vector2.zero);
            mesh.AddVert(center + normal * halfWidth, red, Vector2.zero);
            if (i == 0)
                continue;

            int edge = first + i * 2;
            mesh.AddTriangle(edge - 2, edge - 1, edge);
            mesh.AddTriangle(edge, edge - 1, edge + 1);
        }
    }
}
