using UnityEngine;
using UnityEngine.UI;

internal static class FeatheredNotice
{
    private static Texture2D background;
    private static Texture2D softEndedBackground;

    internal static Text Create(Transform parent, string name, Vector2 size, Vector2 offset, Font font,
        bool softenEnds = false)
    {
        Texture2D texture;
        if (softenEnds)
        {
            if (softEndedBackground == null)
                softEndedBackground = MakeBackground(softenEnds: true);
            texture = softEndedBackground;
        }
        else
        {
            if (background == null)
                background = MakeBackground(softenEnds: false);
            texture = background;
        }

        var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;
        image.texture = texture;
        image.color = softenEnds ? new Color(0.13f, 0.09f, 0.065f, 0.64f) : new Color(0f, 0f, 0f, 0.73f);
        image.raycastTarget = false;

        Text label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        RectTransform labelRect = label.rectTransform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = new Vector2(0.12f, 0.10f);
        labelRect.anchorMax = new Vector2(0.88f, 0.90f);
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 28;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 15;
        label.resizeTextMaxSize = 28;
        label.raycastTarget = false;
        return label;
    }

    private static Texture2D MakeBackground(bool softenEnds)
    {
        const int width = 192;
        const int height = 48;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = softenEnds ? "Feathered rectangle" : "Feathered oval",
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float horizontal = Mathf.Abs(2f * x / (width - 1) - 1f);
                float vertical = Mathf.Abs(2f * y / (height - 1) - 1f);
                float edge;
                if (softenEnds)
                {
                    float side = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.43f, 1f, horizontal));
                    float topAndBottom = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.32f, 1f, vertical));
                    edge = side * topAndBottom;
                }
                else
                {
                    float radius = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
                    edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, radius));
                }
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * edge));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
