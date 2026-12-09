using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class BrokenThreadEnding : MaskableGraphic
{
    private const float FadeSeconds = 0.48f;
    private const float BreakAt = 1.25f;
    private const float SettleAt = BreakAt + 3.5f;
    private const int Segments = 40;
    private readonly Strand left = new Strand(-1);
    private readonly Strand right = new Strand(1);
    private Image black;
    private float elapsed;
    private Vector2 previousPointer;
    private bool hasPointer;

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
        thread.elapsed = animate ? 0f : SettleAt;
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
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool changing = elapsed < SettleAt;
        elapsed = Mathf.Min(elapsed + dt, SettleAt);
        if (elapsed <= FadeSeconds || black.color.a < 1f)
            black.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, elapsed / FadeSeconds));

        if (elapsed >= BreakAt)
        {
            TrackPointer();
            changing |= left.Step(dt) | right.Step(dt);
        }

        if (changing)
            SetVerticesDirty();
    }

    private void TrackPointer()
    {
        Canvas target = canvas;
        Camera camera = target.renderMode == RenderMode.ScreenSpaceOverlay ? null : target.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, Input.mousePosition, camera,
                out Vector2 pointer) || !rectTransform.rect.Contains(pointer))
        {
            hasPointer = false;
            return;
        }

        if (hasPointer)
            ApplyPointerWind(previousPointer, pointer);
        previousPointer = pointer;
        hasPointer = true;
    }

    private void ApplyPointerWind(Vector2 from, Vector2 to)
    {
        if ((to - from).sqrMagnitude < 0.25f)
            return;

        Rect bounds = rectTransform.rect;
        left.AddWind(from, to, bounds, elapsed - BreakAt);
        right.AddWind(from, to, bounds, elapsed - BreakAt);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (elapsed < FadeSeconds)
            return;

        Rect rect = rectTransform.rect;
        Vector2 start = new Vector2(rect.xMin, rect.center.y);
        Vector2 end = new Vector2(rect.xMax, rect.center.y);
        float thickness = Mathf.Clamp(rect.height * 0.0058f, 2.5f, 8f);
        if (elapsed < BreakAt)
        {
            float sag = Mathf.Lerp(rect.height * 0.024f, 0f,
                Mathf.SmoothStep(0f, 1f, (elapsed - FadeSeconds) / (BreakAt - FadeSeconds)));
            Draw(mesh, u => Vector2.Lerp(start, end, u) + Vector2.down * (sag * 4f * u * (1f - u)),
                thickness, 1f, false);
            return;
        }

        float t = elapsed - BreakAt;
        float retreat = Mathf.SmoothStep(0f, 1f, t / 0.28f);
        if (retreat < 1f)
        {
            Vector2 leftAnchor = left.Anchor(rect);
            Vector2 rightAnchor = right.Anchor(rect);
            Draw(mesh, u => Vector2.Lerp(Vector2.Lerp(start, leftAnchor, retreat), leftAnchor, u),
                thickness, 1f - retreat, false);
            Draw(mesh, u => Vector2.Lerp(rightAnchor, Vector2.Lerp(end, rightAnchor, retreat), u),
                thickness, 1f - retreat, false);
        }
        Draw(mesh, u => left.Point(rect, t, u), thickness, 1f, true);
        Draw(mesh, u => right.Point(rect, t, u), thickness, 1f, true);
    }

    private static void Draw(VertexHelper mesh, System.Func<float, Vector2> point, float thickness, float alpha, bool frayed)
    {
        int first = mesh.currentVertCount;
        var red = new Color(0.86f, 0.08f, 0.14f, alpha);
        for (int i = 0; i <= Segments; i++)
        {
            float u = i / (float)Segments;
            Vector2 center = point(u);
            Vector2 tangent = point(Mathf.Min(1f, u + 1f / Segments)) - point(Mathf.Max(0f, u - 1f / Segments));
            Vector2 normal = Vector2.Perpendicular(tangent).normalized;
            float halfWidth = thickness * 0.5f * (frayed ? Mathf.Lerp(1f, 0.28f, Mathf.InverseLerp(0.94f, 1f, u)) : 1f);
            mesh.AddVert(center - normal * halfWidth, red, Vector2.zero);
            mesh.AddVert(center + normal * halfWidth, red, Vector2.zero);
            if (i == 0)
                continue;

            int edge = first + i * 2;
            mesh.AddTriangle(edge - 2, edge - 1, edge);
            mesh.AddTriangle(edge, edge - 1, edge + 1);
        }
    }

    private sealed class Strand
    {
        private readonly int side;
        private Vector2 sway, bend, swayVelocity, bendVelocity;

        public Strand(int side) => this.side = side;

        public Vector2 Anchor(Rect rect) => rect.center + Vector2.right * (side * rect.width * 0.31f);

        public Vector2 Point(Rect rect, float time, float u)
        {
            Vector2 anchor = Anchor(rect);
            float reach = rect.width * 0.31f;
            float length = Mathf.Min(reach, rect.height * 0.56f);
            float swing = 0f;
            if (time < SettleAt - BreakAt)
            {
                float naturalFall = Mathf.Exp(-2.2f * time) *
                    (Mathf.Cos(4.25f * time) + (2.2f / 4.25f) * Mathf.Sin(4.25f * time));
                swing = naturalFall * Mathf.PI * 0.5f *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.8f, 3.5f, time)));
            }
            float span = Mathf.Lerp(reach, length, Mathf.SmoothStep(0f, 1f, time / 0.48f));
            var direction = new Vector2(-side * Mathf.Sin(swing), -Mathf.Cos(swing));
            float flex = Flex(u);
            float flutter = Mathf.Sin(time * 13f - 4f * u) * Mathf.Exp(-3.2f * time) *
                Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / 1.4f)) * rect.height * 0.04f;
            return anchor + direction * (span * u) +
                Vector2.Perpendicular(direction) * (flutter * flex) + sway * (u * u) + bend * flex;
        }

        public void AddWind(Vector2 from, Vector2 to, Rect rect, float time)
        {
            Vector2 path = to - from;
            float pathLength = path.sqrMagnitude;
            float radius = Mathf.Clamp(rect.height * 0.067f, 22f, 90f);
            float best = 0f;
            float contact = 0f;
            for (int i = 1; i <= 16; i++)
            {
                float u = i / 16f;
                Vector2 point = Point(rect, time, u);
                Vector2 closest = from + path * Mathf.Clamp01(Vector2.Dot(point - from, path) / pathLength);
                float weight = 1f - Mathf.SmoothStep(0f, 1f, Vector2.Distance(point, closest) / radius);
                if (weight > best)
                {
                    best = weight;
                    contact = u;
                }
            }
            Vector2 wind = Vector2.Scale(Vector2.ClampMagnitude(path, radius * 0.85f), new Vector2(1f, 0.4f));
            swayVelocity = Vector2.ClampMagnitude(swayVelocity + wind * (7f * best * contact), radius * 6f);
            bendVelocity = Vector2.ClampMagnitude(bendVelocity + wind * (8f * best * Flex(contact)), radius * 6f);
        }

        public bool Step(float dt) => Integrate(ref sway, ref swayVelocity, 5.7f, 4.3f, dt) |
            Integrate(ref bend, ref bendVelocity, 8.2f, 5.7f, dt);

        private static float Flex(float u) => Mathf.Sin(Mathf.PI * u) * u;

        private static bool Integrate(ref Vector2 offset, ref Vector2 speed, float frequency, float drag, float dt)
        {
            if (offset == Vector2.zero && speed == Vector2.zero)
                return false;

            speed += (-frequency * frequency * offset - drag * speed) * dt;
            offset += speed * dt;
            if (offset.sqrMagnitude < 0.0025f && speed.sqrMagnitude < 0.0625f)
                offset = speed = Vector2.zero;
            return true;
        }
    }
}
