using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>
/// One draggable prop that has a small copy above the fold line and a large
/// copy below it. The two copies are clipped by top/bottom RectMask2D masks,
/// which produces the paper-fold reveal effect.
/// </summary>
public class DragFoldItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float ShakeStep = 20f;
    private const float ShakeReversalTime = 0.32f;
    private const float ShakeStopTime = 0.19f;
    private const float MinimumShakeHold = 0.20f;

    [Serializable]
    internal sealed class SavedProp
    {
        public string id;
        public Vector2 position;
        public int step;
        public int flags;
        public Vector2 firstPiece;
        public Vector2 secondPiece;
    }

    internal Action<SavedProp> SaveClue;
    internal Action<SavedProp> RestoreClue;
    internal bool HasMoved => hasDragged;

    public event Action DraggedBelowFold;
    internal event Action DraggedAboveFold;
    internal Image LowerImage => cloneImage;
    internal bool IsBelowFold => canvasRect.InverseTransformPoint(propRect.position).y < dividerCanvasY;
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
    private Image upperImage;
    private float dividerCanvasY;
    private float largeScale = 2f;
    private float currentScale = 1f;
    private float scaleVelocity;
    private Vector2 dragOffset;
    private bool lowerPointerDragging;
    private bool hasDragged;
    private bool initialized;
    private AudioSource dragSound;
    private AudioSource shakeSound;
    private bool trackingDragSound;
    private bool movedForSound;
    private bool shookDuringDrag;
    private bool playingShake;
    private Vector2 lastSoundPosition;
    private Vector2 lastShakeStep;
    private float lastShakeAt;
    private float lastReversalAt;
    private float dragSoundStartedAt;
    private int shakeReversals;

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
        upperImage = propImage;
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

    public void AddCounterfeitPenLight(Action onLit, AudioSource toggleSound = null)
    {
        if (cloneRect != null)
        {
            var light = cloneRect.gameObject.AddComponent<CounterfeitPenLight>();
            light.Initialize(onLit, toggleSound);
            SaveClue = saved => saved.step = light.IsLit ? 1 : 0;
            RestoreClue = saved => light.IsLit = saved.step == 1 && IsBelowFold;
        }
    }

    internal void SetDragSound(AudioSource source, AudioSource rattle = null)
    {
        dragSound = source;
        shakeSound = rattle;
        if (shakeSound == null)
            return;

        DeskPropArt.On(upperImage, EventTriggerType.PointerClick, PlayShakeClick);
        DeskPropArt.On(cloneImage, EventTriggerType.PointerClick, PlayShakeClick);
    }

    private void PlayShakeClick(PointerEventData pointer)
    {
        if (DeskPropArt.Left(pointer) && !pointer.dragging && !playingShake)
            shakeSound.Play();
    }

    private void UpdateDragSound(Vector2 position)
    {
        if (!trackingDragSound)
            return;

        Vector2 movement = position - lastSoundPosition;
        if (movement.sqrMagnitude >= 4f)
            movedForSound = true;

        float step = shakeSound != null ? ShakeStep : 2f;
        if (movement.sqrMagnitude < step * step)
            return;

        lastSoundPosition = position;
        if (shakeSound == null)
        {
            trackingDragSound = false;
            dragSound.Play();
            return;
        }

        float now = Time.unscaledTime;
        bool reversed = Vector2.Dot(lastShakeStep, movement) < -0.35f * lastShakeStep.magnitude * movement.magnitude;
        if (reversed && now - lastShakeAt <= ShakeReversalTime)
        {
            shakeReversals = now - lastReversalAt <= ShakeReversalTime ? shakeReversals + 1 : 1;
            lastReversalAt = now;
            if (!playingShake && shakeReversals >= 2 && now - dragSoundStartedAt >= MinimumShakeHold)
            {
                playingShake = true;
                shookDuringDrag = true;
                shakeSound.loop = true;
                shakeSound.Play();
            }
        }
        lastShakeStep = movement;
        lastShakeAt = now;
    }

    private void StopShakeSound()
    {
        if (!playingShake)
            return;

        playingShake = false;
        shakeSound.Stop();
        shakeSound.loop = false;
    }

    public void BeginFromPointer(PointerEventData eventData, bool fromLowerCopy = false)
    {
        // The large copy below the fold may only appear after the player
        // actually drags this prop. Props that merely start below the fold
        // (partner artwork like "工作册1") stay hidden until then.
        hasDragged = true;
        lowerPointerDragging = fromLowerCopy;

        if (propRect == null || topMaskRect == null)
        {
            return;
        }

        trackingDragSound = (dragSound != null || shakeSound != null) && DeskPropArt.Left(eventData);
        movedForSound = false;
        shookDuringDrag = false;
        dragSoundStartedAt = Time.unscaledTime;
        lastSoundPosition = canvasRect.InverseTransformPoint(propRect.position);
        lastShakeStep = Vector2.zero;
        lastShakeAt = lastReversalAt = float.NegativeInfinity;
        shakeReversals = 0;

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

            Vector3 wanted = canvasRect.InverseTransformPoint(topMaskRect.TransformPoint(newLocal));
            Vector3 position = ClampCanvasPosition(wanted, true);
            propRect.position = canvasRect.TransformPoint(position);
            UpdateDragSound(position);
            if (previousY >= dividerCanvasY && position.y < dividerCanvasY)
                DraggedBelowFold?.Invoke();
            else if (previousY < dividerCanvasY && position.y >= dividerCanvasY)
                DraggedAboveFold?.Invoke();
        }
    }

    private Vector3 ClampCanvasPosition(Vector3 position, bool enforceFoldLock)
    {
        const float rim = 8f;
        Rect game = canvasRect.rect;
        Rect upper = ArtworkOffsets(upperImage, 1f);
        Rect lower = ArtworkOffsets(cloneImage, currentScale);
        float ceiling = game.yMax - rim - upper.yMax;
        if (enforceFoldLock && MovementLocked != null && MovementLocked())
        {
            float inset = KeepLowerImageBelowDividerWhileLocked ? lower.yMax * largeScale / currentScale : 0f;
            ceiling = Mathf.Min(ceiling, dividerCanvasY - Mathf.Max(1f, inset));
        }

        position.y = ClampAxis(position.y, game.yMin + rim - lower.yMin, ceiling);
        bool showsUpper = position.y + upper.yMax > dividerCanvasY;
        bool showsLower = cloneImage != null && position.y + lower.yMin < dividerCanvasY &&
            (position.y < dividerCanvasY || lowerPointerDragging);
        float left = showsLower ? lower.xMin : upper.xMin;
        float right = showsLower ? lower.xMax : upper.xMax;
        if (showsUpper && showsLower)
        {
            left = Mathf.Min(left, upper.xMin);
            right = Mathf.Max(right, upper.xMax);
        }

        position.x = ClampAxis(position.x, game.xMin + rim - left, game.xMax - rim - right);
        return position;
    }

    private static float ClampAxis(float value, float min, float max) =>
        min <= max ? Mathf.Clamp(value, min, max) : (min + max) * 0.5f;

    private Rect ArtworkOffsets(Image image, float scale)
    {
        if (image == null)
            return propRect.rect;

        Rect rect = image.rectTransform.rect;
        if (image.sprite != null && image.type == Image.Type.Simple)
        {
            Vector4 raycast = image.raycastPadding;
            if (image.preserveAspect)
            {
                Vector2 originalSize = rect.size;
                float aspect = image.sprite.rect.width / image.sprite.rect.height;
                rect.size = new Vector2(Mathf.Min(rect.width, rect.height * aspect), Mathf.Min(rect.height, rect.width / aspect));
                rect.position += Vector2.Scale(originalSize - rect.size, image.rectTransform.pivot);
            }
            Vector4 spritePadding = DataUtility.GetPadding(image.sprite);
            Vector2 ratio = rect.size / image.sprite.rect.size;
            rect.xMin += Mathf.Max(raycast.x, spritePadding.x * ratio.x);
            rect.yMin += Mathf.Max(raycast.y, spritePadding.y * ratio.y);
            rect.xMax -= Mathf.Max(raycast.z, spritePadding.z * ratio.x);
            rect.yMax -= Mathf.Max(raycast.w, spritePadding.w * ratio.y);
        }
        Vector3 center = canvasRect.InverseTransformVector(propRect.TransformVector(rect.center));
        Vector3 right = canvasRect.InverseTransformVector(propRect.TransformVector(Vector3.right * rect.width * 0.5f));
        Vector3 up = canvasRect.InverseTransformVector(propRect.TransformVector(Vector3.up * rect.height * 0.5f));
        Vector2 half = new Vector2(Mathf.Abs(right.x) + Mathf.Abs(up.x), Mathf.Abs(right.y) + Mathf.Abs(up.y));
        return new Rect(((Vector2)center - half) * scale, half * (2f * scale));
    }

    internal void EndFromPointer()
    {
        if (trackingDragSound && shakeSound != null && movedForSound && !shookDuringDrag)
            dragSound?.Play();

        CancelDragSound();
    }

    private void CancelDragSound()
    {
        lowerPointerDragging = false;
        trackingDragSound = false;
        StopShakeSound();
    }

    private void OnDisable() => CancelDragSound();

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            CancelDragSound();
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
        EndFromPointer();
    }

    internal SavedProp Capture(string id)
    {
        var saved = new SavedProp { id = id, position = canvasRect.InverseTransformPoint(propRect.position) };
        saved.position /= canvasRect.rect.size;
        SaveClue?.Invoke(saved);
        return saved;
    }

    internal void Restore(SavedProp saved)
    {
        Vector2 position = Vector2.Scale(saved.position, canvasRect.rect.size);
        bool below = position.y < dividerCanvasY;
        hasDragged = true;
        currentScale = below ? DesiredScale(position.y) : 1f;
        propRect.position = canvasRect.TransformPoint(ClampCanvasPosition(position, false));
        Update();
        RestoreClue?.Invoke(saved);
    }

    private float DesiredScale(float y) =>
        Mathf.SmoothStep(1f, largeScale, Mathf.Clamp01((dividerCanvasY - y) / 175f));

    private void Update()
    {
        if (playingShake && (Time.unscaledTime - lastShakeAt >= ShakeStopTime ||
            Time.unscaledTime - lastReversalAt >= ShakeReversalTime))
            StopShakeSound();

        if (propRect == null || cloneRect == null || canvasRect == null)
        {
            return;
        }

        Vector3 canvasPoint = canvasRect.InverseTransformPoint(propRect.position);
        bool showLower = hasDragged && (canvasPoint.y < dividerCanvasY || lowerPointerDragging);
        if (cloneRect.gameObject.activeSelf != showLower)
            cloneRect.gameObject.SetActive(showLower);
        if (!showLower)
        {
            currentScale = 1f;
            scaleVelocity = 0f;
            return;
        }

        currentScale = Mathf.SmoothDamp(currentScale, DesiredScale(canvasPoint.y), ref scaleVelocity, 0.085f,
            Mathf.Infinity, Time.unscaledDeltaTime);

        propRect.position = canvasRect.TransformPoint(ClampCanvasPosition(canvasPoint, false));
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
            source.BeginFromPointer(eventData, true);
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
        source?.EndFromPointer();
    }
}
