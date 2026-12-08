using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class ClueGestureArrow : MaskableGraphic
{
    private bool circle;

    public void Initialize(bool isCircle)
    {
        circle = isCircle;
        color = new Color(0f, 0f, 0f, 0.32f);
        SetVerticesDirty();
    }

    private void Update()
    {
        float phase = Time.unscaledTime * 3.2f;
        canvasRenderer.SetAlpha(Mathf.Lerp(circle ? 0.42f : 0.74f, 1f, 0.5f + 0.5f * Mathf.Sin(phase)));
        if (circle)
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, -16f * Mathf.Sin(phase * 0.55f));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (circle)
        {
            const int segments = 42;
            const float radius = 35f;
            const float halfWidth = 6f;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(344f, 54f, i / (float)segments) * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(direction * (radius - halfWidth), color, Vector2.zero);
                mesh.AddVert(direction * (radius + halfWidth), color, Vector2.zero);
                if (i == 0)
                    continue;

                int index = i * 2;
                mesh.AddTriangle(index - 2, index, index - 1);
                mesh.AddTriangle(index - 1, index, index + 1);
            }

            float end = 54f * Mathf.Deg2Rad;
            Vector2 normal = new Vector2(Mathf.Cos(end), Mathf.Sin(end));
            Vector2 tangent = new Vector2(normal.y, -normal.x);
            Vector2 point = normal * radius;
            AddTriangle(mesh, point - normal * 14f, point + normal * 14f, point + tangent * 19f);
            return;
        }

        float width = rectTransform.rect.width / 108f;
        AddTriangle(mesh, new Vector2(-48f * width, -5f), new Vector2(-48f * width, 5f), new Vector2(24f * width, 5f));
        AddTriangle(mesh, new Vector2(-48f * width, -5f), new Vector2(24f * width, 5f), new Vector2(24f * width, -5f));
        AddTriangle(mesh, new Vector2(20f * width, -21f), new Vector2(20f * width, 21f), new Vector2(49f * width, 0f));
    }

    private void AddTriangle(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(a, color, Vector2.zero);
        mesh.AddVert(b, color, Vector2.zero);
        mesh.AddVert(c, color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
    }
}
