using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class BoardThread : MaskableGraphic, IPointerClickHandler
{
    private const int SegmentCount = 48;
    private const float HitRadius = 10f;
    private const float SpringFrequency = 14f;
    private const float SpringDamping = 8f;
    private readonly Vector2[] points = new Vector2[SegmentCount + 1];
    private readonly Vector2[] normals = new Vector2[SegmentCount + 1];
    private Vector2 from;
    private Vector2 to;
    private Vector2 deflection;
    private Vector2 velocity;
    private float length;
    private bool hasShape;
    private BoardThread projection;
    private BoardThread projectionSource;

    public Action<PointerEventData.InputButton> Clicked { get; set; }
    public Func<Vector2, Camera, bool> CanReceiveClick { get; set; }

    public void SetProjection(BoardThread shadow)
    {
        projection = shadow;
        shadow.projectionSource = this;
    }

    protected override void OnDestroy()
    {
        if (projection != null)
        {
            Destroy(projection.gameObject);
        }
        base.OnDestroy();
    }

    public void SetEndpoints(Vector2 start, Vector2 end)
    {
        if (hasShape && from == start && to == end)
        {
            return;
        }

        length = Vector2.Distance(start, end);
        if (hasShape && length > 1f)
        {
            Vector2 movement = (start - from) + (end - to);
            deflection = Vector2.ClampMagnitude(deflection - movement * 0.32f, Mathf.Min(52f, length * 0.20f));
        }
        else
        {
            deflection = velocity = Vector2.zero;
        }

        from = start;
        to = end;
        hasShape = length > 1f;
        UpdateCurve();
    }

    private void LateUpdate()
    {
        if (!hasShape || (deflection == Vector2.zero && velocity == Vector2.zero))
        {
            return;
        }

        // Integrate the damped spring even when pointer events arrive at uneven intervals.
        float dt = Time.unscaledDeltaTime;
        float phase = SpringFrequency * dt;
        float decay = Mathf.Exp(-SpringDamping * dt);
        float sine = Mathf.Sin(phase);
        float cosine = Mathf.Cos(phase);
        Vector2 initial = deflection;
        Vector2 coefficient = (velocity + SpringDamping * initial) / SpringFrequency;
        deflection = decay * (initial * cosine + coefficient * sine);
        velocity = decay * SpringFrequency * (coefficient * cosine - initial * sine) - SpringDamping * deflection;
        if (deflection.sqrMagnitude < 0.0025f && velocity.sqrMagnitude < 0.25f)
        {
            deflection = velocity = Vector2.zero;
        }

        UpdateCurve();
    }

    internal void Tug()
    {
        if (!hasShape)
            return;
        deflection = Vector2.up * Mathf.Min(18f, length * 0.10f);
        velocity = Vector2.down * 24f;
        UpdateCurve();
    }

    private void UpdateCurve()
    {
        float horizontal = to.x - from.x;
        float vertical = to.y - from.y;
        float span = Mathf.Abs(horizontal);
        float sidewaysBow = Mathf.Min(14f, Mathf.Abs(vertical) * 0.045f) * (1f - span / Mathf.Max(length, 1f));
        Vector2 slack = new Vector2(sidewaysBow, -Mathf.Min(138f, span * 0.20f + length * 0.022f));
        Vector2 bend = slack + deflection;

        for (int i = 0; i <= SegmentCount; i++)
        {
            float t = i / (float)SegmentCount;
            points[i] = Vector2.LerpUnclamped(from, to, t) + bend * (4f * t * (1f - t));
            normals[i] = Vector2.Perpendicular(((to - from) + bend * (4f - 8f * t)).normalized);
        }

        SetVerticesDirty();
        if (projection != null)
        {
            projection.SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (projectionSource != null)
        {
            projectionSource.DrawProjection(mesh);
            return;
        }

        if (!hasShape)
        {
            return;
        }

        AddStroke(mesh, 2.8f, new Color32(142, 24, 36, 255), Vector2.zero, false);
        AddStroke(mesh, 0.95f, new Color32(220, 68, 75, 240), Vector2.up * 0.44f, false);
    }

    private void DrawProjection(VertexHelper mesh)
    {
        if (!hasShape)
        {
            return;
        }

        float lift = Mathf.Min(1f, length / 300f);
        Vector2 offset = new Vector2(6f, -15f) * lift + deflection * 0.12f;
        AddStroke(mesh, 11f, new Color32(71, 37, 29, 43), offset, true);
    }

    private void AddStroke(VertexHelper mesh, float width, Color32 tint, Vector2 offset, bool shadow)
    {
        int start = mesh.currentVertCount;
        int verticesPerPoint = shadow ? 3 : 2;
        Color32 transparent = new Color32(tint.r, tint.g, tint.b, 0);
        for (int i = 0; i <= SegmentCount; i++)
        {
            float t = i / (float)SegmentCount;
            float slack = 4f * t * (1f - t);
            Vector2 center = points[i] + offset * (shadow ? slack : 1f);
            float strokeWidth = width * (shadow ? Mathf.Lerp(0.22f, 1f, slack) : Mathf.Lerp(0.84f, 1f, slack));
            Vector2 radius = normals[i] * (strokeWidth * 0.5f);
            mesh.AddVert(center - radius, shadow ? transparent : tint, Vector2.zero);
            if (shadow)
            {
                mesh.AddVert(center, tint, Vector2.zero);
            }
            mesh.AddVert(center + radius, shadow ? transparent : tint, Vector2.zero);

            if (i > 0)
            {
                int previous = start + (i - 1) * verticesPerPoint;
                for (int j = 0; j < verticesPerPoint - 1; j++)
                {
                    int edge = previous + j;
                    int next = edge + verticesPerPoint;
                    mesh.AddTriangle(edge, edge + 1, next);
                    mesh.AddTriangle(next, edge + 1, next + 1);
                }
            }
        }
    }

    public override bool Raycast(Vector2 screenPoint, Camera eventCamera)
    {
        if (!hasShape || !base.Raycast(screenPoint, eventCamera) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 point))
        {
            return false;
        }

        for (int i = 1; i <= SegmentCount; i++)
        {
            Vector2 segment = points[i] - points[i - 1];
            float t = Mathf.Clamp01(Vector2.Dot(point - points[i - 1], segment) / Mathf.Max(segment.sqrMagnitude, 0.001f));
            Vector2 closest = points[i - 1] + segment * t;
            if ((point - closest).sqrMagnitude <= HitRadius * HitRadius)
            {
                return CanReceiveClick?.Invoke(screenPoint, eventCamera) ?? true;
            }
        }

        return false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked?.Invoke(eventData.button);
    }
}
