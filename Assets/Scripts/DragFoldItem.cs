using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One draggable prop that has a small copy above the fold line and a large
/// copy below it. The two copies are clipped by top/bottom RectMask2D masks,
/// which produces the paper-fold reveal effect.
/// </summary>
public class DragFoldItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public event Action DraggedBelowFold;
    internal Image LowerImage => cloneImage;
    /// <summary>
    /// Optional lock: while it returns true the prop cannot be dragged back
    /// above the fold divider (the "invisible line"), only along or below it.
    /// </summary>
    internal Func<bool> MovementLocked;
    internal bool KeepLowerImageBelowDividerWhileLocked { get; set; }
    private RectTransform canvasRect;
    private RectTransform topMaskRect;
    private RectTransform propRect;
    private RectTransform cloneRect;
    private Image cloneImage;
    private float dividerCanvasY;
    private float largeScale = 2f;
    private float currentScale = 1f;
    private Vector2 dragOffset;
    private bool isBelow;
    private bool hasDragged;
    private bool initialized;

    public void Initialize(
        RectTransform canvas,
        RectTransform topMask,
        RectTransform bottomMask,
        float dividerY,
        float scale,
        Sprite largeSpriteOverride = null)
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        canvasRect = canvas;
        topMaskRect = topMask;
        dividerCanvasY = dividerY;
        largeScale = scale;

        propRect = transform as RectTransform;
        Image propImage = GetComponent<Image>();
        if (propImage != null)
        {
            propImage.raycastTarget = true;
        }

        CreateClone(bottomMask, propImage, largeSpriteOverride);
    }

    private void CreateClone(RectTransform bottomMask, Image propImage, Sprite largeSpriteOverride)
    {
        if (bottomMask == null || propImage == null || propRect == null)
        {
            return;
        }

        GameObject clone = new GameObject(
            "Large_" + name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        clone.layer = gameObject.layer;
        clone.transform.SetParent(bottomMask, false);

        cloneRect = clone.GetComponent<RectTransform>();
        cloneRect.anchorMin = new Vector2(0.5f, 0.5f);
        cloneRect.anchorMax = new Vector2(0.5f, 0.5f);
        cloneRect.pivot = propRect.pivot;
        cloneRect.sizeDelta = propRect.sizeDelta;
        cloneRect.position = propRect.position;
        cloneRect.rotation = propRect.rotation;
        cloneRect.localScale = propRect.localScale;

        cloneImage = clone.GetComponent<Image>();
        cloneImage.sprite = largeSpriteOverride != null
            ? largeSpriteOverride
            : propImage.sprite;
        cloneImage.color = propImage.color;
        cloneImage.type = propImage.type;
        cloneImage.preserveAspect = propImage.preserveAspect;
        cloneImage.material = propImage.material;
        cloneImage.raycastTarget = true;
        if (propImage.alphaHitTestMinimumThreshold > 0f && cloneImage.sprite != null && cloneImage.sprite.texture.isReadable)
            cloneImage.alphaHitTestMinimumThreshold = propImage.alphaHitTestMinimumThreshold;

        DragFoldProxy proxy = clone.AddComponent<DragFoldProxy>();
        proxy.Initialize(this);

        clone.SetActive(false);
    }

    public void AddCounterfeitPenLight(Action onLit)
    {
        if (cloneRect != null)
            cloneRect.gameObject.AddComponent<CounterfeitPenLight>().Initialize(onLit);
    }

    public void BeginFromPointer(PointerEventData eventData)
    {
        // The large copy below the fold may only appear after the player
        // actually drags this prop. Props that merely start below the fold
        // (partner artwork like "工作册1") stay hidden until then.
        hasDragged = true;

        if (propRect == null || topMaskRect == null)
        {
            return;
        }

        Vector2 localPoint;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            topMaskRect,
            eventData.position,
            eventData.pressEventCamera,
            out localPoint))
        {
            dragOffset = (Vector2)propRect.localPosition - localPoint;
        }
    }

    public void DragFromPointer(PointerEventData eventData)
    {
        if (propRect == null || topMaskRect == null)
        {
            return;
        }

        Vector2 localPoint;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            topMaskRect,
            eventData.position,
            eventData.pressEventCamera,
            out localPoint))
        {
            float previousY = canvasRect.InverseTransformPoint(propRect.position).y;
            Vector3 newLocal = new Vector3(
                localPoint.x + dragOffset.x,
                localPoint.y + dragOffset.y,
                propRect.localPosition.z);

            if (MovementLocked != null && MovementLocked())
            {
                // The invisible line: while locked the prop may not cross back
                // above the fold divider, only move along or below it.
                Vector2 proposedCanvas = canvasRect.InverseTransformPoint(
                    topMaskRect.TransformPoint(newLocal));
                float upperLimit = KeepLowerImageBelowDividerWhileLocked
                    ? dividerCanvasY - Mathf.Max(1f, LowerImageTopOffset())
                    : dividerCanvasY;
                if (proposedCanvas.y > upperLimit)
                {
                    Vector3 dividerWorld = canvasRect.TransformPoint(
                        new Vector3(proposedCanvas.x, upperLimit, 0f));
                    Vector2 clampedLocal = topMaskRect.InverseTransformPoint(dividerWorld);
                    newLocal = new Vector3(clampedLocal.x, clampedLocal.y, newLocal.z);
                }
            }

            propRect.localPosition = newLocal;
            if (previousY >= dividerCanvasY && canvasRect.InverseTransformPoint(propRect.position).y < dividerCanvasY)
                DraggedBelowFold?.Invoke();
        }
    }

    private float LowerImageTopOffset()
    {
        Rect rect = propRect.rect;
        Vector3 center = canvasRect.InverseTransformVector(propRect.TransformVector(rect.center));
        Vector3 right = canvasRect.InverseTransformVector(propRect.TransformVector(Vector3.right * rect.width * 0.5f));
        Vector3 up = canvasRect.InverseTransformVector(propRect.TransformVector(Vector3.up * rect.height * 0.5f));
        return (center.y + Mathf.Abs(right.y) + Mathf.Abs(up.y)) * largeScale;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        BeginFromPointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        DragFromPointer(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
    }

    private void Update()
    {
        if (propRect == null || cloneRect == null || canvasRect == null)
        {
            return;
        }

        Vector3 canvasPoint = canvasRect.InverseTransformPoint(propRect.position);
        bool below = canvasPoint.y < dividerCanvasY;

        if (below != isBelow)
        {
            isBelow = below;

            if (below)
            {
                currentScale = 1f;
                cloneRect.gameObject.SetActive(hasDragged);
            }
            else
            {
                cloneRect.gameObject.SetActive(false);
                currentScale = 1f;
            }
        }

        if (!isBelow)
        {
            return;
        }

        currentScale = Mathf.MoveTowards(
            currentScale,
            largeScale,
            Time.unscaledDeltaTime * 5f);

        cloneRect.position = propRect.position;
        cloneRect.rotation = propRect.rotation;
        cloneRect.localScale = propRect.localScale * currentScale;
    }
}

/// <summary>
/// Drag handler for the large lower copy. It forwards pointer drags to the
/// original item because the original lives under the top mask and may not be
/// raycastable once the pointer is below the fold line.
/// </summary>
public class DragFoldProxy : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private DragFoldItem source;

    public void Initialize(DragFoldItem item)
    {
        source = item;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (source != null)
        {
            source.BeginFromPointer(eventData);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (source != null)
        {
            source.DragFromPointer(eventData);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
    }
}
