using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal static class DeskPropArt
{
    internal static void On(Image image, EventTriggerType type, Action<PointerEventData> callback)
    {
        EventTrigger trigger = image.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = image.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => callback((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    internal static bool Left(PointerEventData pointer) =>
        pointer.button == PointerEventData.InputButton.Left && !TutorialInputShield.IsActive;

    internal static Vector2 Point(RectTransform rect, PointerEventData pointer, Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, pointer.pressEventCamera, out Vector2 point);
        return point;
    }

    internal static Rect Bounds(RectTransform rect, Rect uv) => new Rect(
        rect.rect.min + Vector2.Scale(rect.rect.size, uv.min), Vector2.Scale(rect.rect.size, uv.size));

    internal static void HitArea(Image image, Rect uv)
    {
        Vector2 size = image.rectTransform.rect.size;
        image.raycastPadding = new Vector4(uv.xMin * size.x, uv.yMin * size.y,
            (1f - uv.xMax) * size.x, (1f - uv.yMax) * size.y);
    }

    internal static Image Artwork(Image host)
    {
        Image artwork = new GameObject("Artwork", typeof(Image)).GetComponent<Image>();
        artwork.gameObject.layer = host.gameObject.layer;
        artwork.rectTransform.SetParent(host.rectTransform, false);
        artwork.rectTransform.anchorMin = Vector2.zero;
        artwork.rectTransform.anchorMax = Vector2.one;
        artwork.rectTransform.sizeDelta = Vector2.zero;
        artwork.rectTransform.anchoredPosition = Vector2.zero;
        artwork.sprite = host.sprite;
        artwork.color = host.color;
        artwork.material = host.material;
        artwork.preserveAspect = host.preserveAspect;
        artwork.raycastTarget = false;
        host.color = Color.clear;
        return artwork;
    }

    internal static Sprite Crop(Sprite source, Rect uv)
    {
        Rect rect = source.rect;
        return Sprite.Create(source.texture, new Rect(rect.min + Vector2.Scale(rect.size, uv.min),
            Vector2.Scale(rect.size, uv.size)), Vector2.one * 0.5f, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    internal static IEnumerator Flip(Image image, Sprite next)
    {
        const float duration = 0.36f;
        RectTransform rect = image.rectTransform;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            rect.localScale = new Vector3(Mathf.Max(0.045f, Mathf.Abs(Mathf.Cos(t * Mathf.PI))), 1f + Mathf.Sin(t * Mathf.PI) * 0.04f, 1f);
            if (t >= 0.5f)
                image.sprite = next;
            yield return null;
        }
        rect.localScale = Vector3.one;
        image.sprite = next;
    }
}
