using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class BoardToolArtwork : MaskableGraphic
{
    // Coordinates are measured from the top-left of the supplied artwork.
    private static readonly Rect YarnCrop = Rect.MinMaxRect(548f, 448f, 1565f, 874f);
    private static readonly Rect TrashCrop = Rect.MinMaxRect(524f, 195f, 1565f, 847f);
    private static readonly Vector2 LidHinge = new Vector2(600f, 300f);
    private static readonly Vector2[] LidEdge =
    {
        new Vector2(593f, 303f), new Vector2(640f, 318f), new Vector2(720f, 327f),
        new Vector2(810f, 329f), new Vector2(900f, 325f), new Vector2(960f, 319f),
        new Vector2(1018f, 340f)
    };
    private const float SourceWidth = 1920f;
    private const float SourceHeight = 1080f;
    private Sprite source;
    private Rect crop;
    private bool isTrash;
    private float opening;

    public override Texture mainTexture => source != null ? source.texture : base.mainTexture;

    public void Initialize(Sprite sprite, bool trash)
    {
        source = sprite;
        isTrash = trash;
        crop = trash ? TrashCrop : YarnCrop;
        raycastTarget = false;
        SetAllDirty();
    }

    public void SetOpening(float value)
    {
        if (Mathf.Approximately(opening, value))
        {
            return;
        }

        opening = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (source == null)
        {
            return;
        }

        if (!isTrash || opening < 0.001f)
        {
            AddStrip(mesh, new Vector2(crop.xMin, crop.yMin), new Vector2(crop.xMax, crop.yMin),
                new Vector2(crop.xMin, crop.yMax), new Vector2(crop.xMax, crop.yMax), false);
            return;
        }

        AddBinOpening(mesh);

        // The left rim and the label are fixed. Only the top cutout hinges away.
        AddStrip(mesh, crop.min, new Vector2(LidEdge[0].x, crop.yMin),
            new Vector2(crop.xMin, crop.yMax), new Vector2(LidEdge[0].x, crop.yMax), false);
        Vector2 last = LidEdge[LidEdge.Length - 1];
        AddStrip(mesh, new Vector2(last.x, crop.yMin), new Vector2(crop.xMax, crop.yMin),
            new Vector2(last.x, crop.yMax), crop.max, false);

        for (int i = 1; i < LidEdge.Length; i++)
        {
            Vector2 left = LidEdge[i - 1];
            Vector2 right = LidEdge[i];
            AddStrip(mesh, left, right, new Vector2(left.x, crop.yMax), new Vector2(right.x, crop.yMax), false);
        }

        for (int i = 1; i < LidEdge.Length; i++)
        {
            Vector2 left = LidEdge[i - 1];
            Vector2 right = LidEdge[i];
            AddStrip(mesh, new Vector2(left.x, crop.yMin), new Vector2(right.x, crop.yMin), left, right, true);
        }
    }

    private void AddBinOpening(VertexHelper mesh)
    {
        const int segments = 20;
        Vector2 center = new Vector2(733f, 280f);
        Rect rect = rectTransform.rect;
        Rect textureRect = source.rect;
        Vector2 uv = new Vector2((textureRect.x + 0.39f * textureRect.width) / source.texture.width,
            (textureRect.y + 0.72f * textureRect.height) / source.texture.height);
        Color tint = new Color(0.25f, 0.19f, 0.13f, Mathf.Clamp01(opening * 3f));
        int first = mesh.currentVertCount;
        mesh.AddVert(ToLocal(rect, center), tint, uv);
        for (int i = 0; i <= segments; i++)
        {
            float angle = i * 2f * Mathf.PI / segments;
            Vector2 point = center + new Vector2(184f * Mathf.Cos(angle), 48f * Mathf.Sin(angle));
            mesh.AddVert(ToLocal(rect, point), tint, uv);
            if (i > 0)
            {
                mesh.AddTriangle(first, first + i, first + i + 1);
            }
        }
    }

    private void AddStrip(VertexHelper mesh, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, bool movingLid)
    {
        int first = mesh.currentVertCount;
        AddPoint(mesh, topLeft, movingLid);
        AddPoint(mesh, bottomLeft, movingLid);
        AddPoint(mesh, bottomRight, movingLid);
        AddPoint(mesh, topRight, movingLid);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }

    private void AddPoint(VertexHelper mesh, Vector2 pixel, bool movingLid)
    {
        Rect textureRect = source.rect;
        Vector2 uv = new Vector2(
            (textureRect.x + pixel.x / SourceWidth * textureRect.width) / source.texture.width,
            (textureRect.y + (1f - pixel.y / SourceHeight) * textureRect.height) / source.texture.height);
        if (movingLid)
        {
            float angle = -13f * opening * Mathf.Deg2Rad;
            Vector2 offset = pixel - LidHinge;
            pixel = LidHinge + new Vector2(
                offset.x * Mathf.Cos(angle) - offset.y * Mathf.Sin(angle),
                offset.x * Mathf.Sin(angle) + offset.y * Mathf.Cos(angle) - 24f * opening);
        }

        mesh.AddVert(ToLocal(rectTransform.rect, pixel), color, uv);
    }

    private Vector2 ToLocal(Rect rect, Vector2 pixel)
    {
        return new Vector2(
            Mathf.LerpUnclamped(rect.xMin, rect.xMax, (pixel.x - crop.xMin) / crop.width),
            Mathf.LerpUnclamped(rect.yMax, rect.yMin, (pixel.y - crop.yMin) / crop.height));
    }
}
