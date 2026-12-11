using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Depth, tears and subtle paper movement on the main-menu artwork.</summary>
public sealed class StartMenuAtmosphere : MonoBehaviour
{
    private static readonly Vector2 OriginalArtSize = new Vector2(1600f, 900f);
    private static readonly int Blur = Shader.PropertyToID("_Blur");
    private static readonly int DeskFocus = Shader.PropertyToID("_DeskFocus");
    private static readonly int TearMask = Shader.PropertyToID("_TearMask");
    private static readonly int PhotoGustAge = Shader.PropertyToID("_PhotoGustAge");
    private const float TearInterval = 6f;
    private const float GustInterval = 8f;
    private const float GustDuration = 1.35f;

    private sealed class Layer
    {
        public RectTransform Rect;
        public Vector2 Rest;
        public float Depth;
    }

    private readonly List<Layer> layers = new List<Layer>();
    private readonly List<Material> materials = new List<Material>();
    private RectTransform canvas;
    private RectTransform person;
    private RawImage tear;
    private RawImage splash;
    private Material portraitMaterial;
    private Vector2 drift;
    private float nextTearAt;
    private float tearStartedAt = float.NegativeInfinity;
    private float nextGustAt;
    private float gustStartedAt = float.NegativeInfinity;

    private void Awake()
    {
        Shader shader = Resources.Load<Shader>("StartMenuDepth");
        if (shader == null || !shader.isSupported)
            return;

        canvas = (RectTransform)transform;
        AddLayer("Image桌板", 0.17f, shader, 0.4f, 3.7f);
        AddLayer("Image档案册", 0.83f, shader, 1.6f);
        AddLayer("Image手铐", 0.48f, shader, 1.2f);
        Image portrait = AddLayer("Image一寸照", 0.54f, shader, 0.8f);
        if (portrait != null)
            portraitMaterial = portrait.material;
        nextGustAt = Time.unscaledTime + GustInterval;
        AddLayer("Image相片", 0.64f, shader, 0.35f);
        AddLayer("Image毛巾", 0.22f, shader, 2.2f);
        AddLayer("Image加黑层", 0f);
        Image figure = AddLayer("Image人物", 0.72f, shader, tearMask: 1f);
        if (figure == null)
            return;

        person = figure.rectTransform;
        Material waterMaterial = NewMaterial(shader);
        waterMaterial.SetFloat(TearMask, 2f);
        Texture texture = figure.sprite.texture;
        tear = CreateWater("Falling tear", person, texture, waterMaterial, new Rect(765f, 69f, 23f, 47f));
        splash = CreateWater("Tabletop ripple", person, texture, waterMaterial, new Rect(774f, 563f, 33f, 22f));
        nextTearAt = Time.unscaledTime + TearInterval;
    }

    private Image AddLayer(string objectName, float depth, Shader shader = null, float blur = 0f,
        float deskFocus = 0f, float tearMask = 0f)
    {
        Image image = transform.Find(objectName)?.GetComponent<Image>();
        if (image == null || image.sprite == null)
            return null;

        RectTransform rect = image.rectTransform;
        layers.Add(new Layer { Rect = rect, Rest = rect.anchoredPosition, Depth = depth });
        if (shader != null)
        {
            Material material = NewMaterial(shader);
            material.SetFloat(Blur, blur);
            material.SetFloat(DeskFocus, deskFocus);
            material.SetFloat(TearMask, tearMask);
            image.material = material;
        }
        return image;
    }

    private Material NewMaterial(Shader shader)
    {
        var material = new Material(shader);
        materials.Add(material);
        return material;
    }

    private RawImage CreateWater(string objectName, RectTransform parent, Texture texture, Material material, Rect art)
    {
        var image = new GameObject(objectName, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.sizeDelta = Vector2.Scale(art.size, parent.rect.size / OriginalArtSize);
        image.texture = texture;
        image.material = material;
        image.uvRect = new Rect(art.x / OriginalArtSize.x, 1f - art.yMax / OriginalArtSize.y,
            art.width / OriginalArtSize.x, art.height / OriginalArtSize.y);
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    private void LateUpdate()
    {
        if (canvas == null)
            return;

        float now = Time.unscaledTime;
        Vector2 mouse = (Vector2)Input.mousePosition;
        var aim = new Vector2(
            Mathf.Clamp(mouse.x / Mathf.Max(1, Screen.width) * 2f - 1f, -1f, 1f),
            Mathf.Clamp(mouse.y / Mathf.Max(1, Screen.height) * 2f - 1f, -1f, 1f));
        Vector2 idle = new Vector2(Mathf.Sin(now * 0.48f) * 7f, Mathf.Sin(now * 0.35f) * 4f);
        drift = Vector2.Lerp(drift, Vector2.Scale(aim, new Vector2(23f, 14f)) + idle,
            1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f));

        foreach (Layer layer in layers)
        {
            Vector2 size = layer.Rect.rect.size;
            float cover = Mathf.Max(canvas.rect.width / size.x, canvas.rect.height / size.y);
            layer.Rect.localScale = Vector3.one * (cover * (1.037f + layer.Depth * 0.017f));
            layer.Rect.anchoredPosition = layer.Rest + drift * layer.Depth * cover;
        }

        if (portraitMaterial != null)
            AnimatePortrait(now);
        if (person != null)
            AnimateTears(now);
    }

    private void AnimatePortrait(float now)
    {
        if (now >= nextGustAt)
        {
            gustStartedAt = now;
            nextGustAt = now + GustInterval;
        }

        float age = now - gustStartedAt;
        portraitMaterial.SetFloat(PhotoGustAge, age >= 0f && age < GustDuration ? age : -1f);
    }

    private void AnimateTears(float now)
    {
        if (now >= nextTearAt)
        {
            tearStartedAt = now;
            nextTearAt = now + TearInterval;
        }

        const float fallTime = 0.86f;
        const float splashTime = 0.72f;
        const float x = 800f;
        const float tableY = 630f;
        float age = now - tearStartedAt;
        float fall = Mathf.Clamp01(age / fallTime);
        float impact = (age - fallTime) / splashTime;

        tear.enabled = age >= 0f && age < fallTime;
        if (tear.enabled)
        {
            Vector3 screenTop = canvas.TransformPoint(new Vector2(canvas.rect.center.x, canvas.rect.yMax));
            float localTop = person.InverseTransformPoint(screenTop).y;
            // Start one drop-height above the visible edge, including on cropped canvases.
            float originY = (0.5f - localTop / person.rect.height) * OriginalArtSize.y - 34f;
            float distance = fall * (0.22f + 0.78f * fall);
            SetWaterPose(tear, x, Mathf.Lerp(originY, tableY - 24f, distance),
                new Vector2(0.98f, Mathf.Lerp(0.82f, 1.17f, fall)), 0.96f);
        }

        splash.enabled = impact >= 0f && impact < 1f;
        if (splash.enabled)
        {
            float fade = 1f - Mathf.SmoothStep(0f, 1f, impact);
            SetWaterPose(splash, x, tableY,
                new Vector2(Mathf.Lerp(0.58f, 1.46f, impact), Mathf.Lerp(0.64f, 1.14f, impact)), fade * 0.79f);
        }
    }

    private void SetWaterPose(RawImage image, float x, float y, Vector2 scale, float alpha)
    {
        Vector2 relative = new Vector2(x / OriginalArtSize.x - 0.5f, 0.5f - y / OriginalArtSize.y);
        image.rectTransform.anchoredPosition = Vector2.Scale(relative, person.rect.size);
        image.rectTransform.localScale = new Vector3(scale.x, scale.y, 1f);
        image.color = new Color(1f, 1f, 1f, alpha);
    }

    private void OnDestroy()
    {
        foreach (Material material in materials)
            Destroy(material);
    }
}
