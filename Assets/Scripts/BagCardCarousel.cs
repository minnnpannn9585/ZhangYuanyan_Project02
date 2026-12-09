using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Figma-style card carousel for the level-select page.
/// Auto-discovers the level bags (bag1..bag5 / BagButton1..5 / Bag1..5) and
/// the LeftArrow / RightArrow objects, then applies the card interaction:
/// the centre card is biggest and fully opaque, the side cards are smaller,
/// tilted in 3D and slightly dimmed. The arrows slide the cards horizontally
/// with a smooth eased animation. The objects' scene sizeDelta is never
/// touched; only position, localScale, rotation and image alpha change.
/// </summary>
public class BagCardCarousel : MonoBehaviour
{
    [Header("Slots")]
    [Tooltip("Scale of the bag in the centre slot.")]
    [SerializeField] private float centerScale = 1f;
    [Tooltip("Scale of the bags in the side slots.")]
    [SerializeField] private float sideScale = 0.6f;
    [Tooltip("Horizontal distance between centre and side slot, used when the side offset cannot be derived from the scene.")]
    [SerializeField] private float slotSpacing = 560f;
    [Tooltip("Vertical lift of the side slots relative to the centre.")]
    [SerializeField] private float sideDrop = 40f;

    [Header("Card Interaction Look")]
    [Tooltip("3D tilt in degrees (around Y) of the side cards.")]
    [SerializeField] private float sideTiltDegrees = 12f;
    [Tooltip("Opacity of the side cards; the centre card is fully opaque.")]
    [SerializeField] private float sideOpacity = 0.9f;
    [Tooltip("Subtle overshoot pop of the centre card when it arrives.")]
    [SerializeField] private float centerPopAmount = 0.05f;

    [Header("Animation")]
    [Tooltip("Slide duration in seconds.")]
    [SerializeField] private float moveDuration = 0.55f;
    [Tooltip("How far outside the screen entering cards start from.")]
    [SerializeField] private float enterOffset = 700f;

    [Header("Auto Discovery")]
    [Tooltip("Comma separated name patterns for the level bags. '{n}' is replaced by the level number.")]
    [SerializeField] private string bagNamePatterns = "bag{n},BagButton{n},Bag{n},包{n}";

    [Header("Chapter Labels")]
    [Tooltip("Name pattern of the chapter labels; '{n}' is replaced by the level number.")]
    [SerializeField] private string chapterLabelPattern = "ChapterLabel{n}";
    [Tooltip("Colour of the label while its bag is in a side slot.")]
    [SerializeField] private Color labelSideGrey = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Vector2 chapterLabelOffset = new Vector2(-287f, 219f);

    [Header("Background Rings")]
    [SerializeField] private SelectionRingFeedback leftRings;
    [SerializeField] private SelectionRingFeedback centerRings;
    [SerializeField] private SelectionRingFeedback rightRings;

    private class Entry
    {
        public int Level;
        public GameObject Object;
        public RectTransform Rect;
        public Image Image;
        public bool IsUnlocked;
        public bool IsCompleted;
        public GameObject LockedObject;
        public RectTransform LockedRect;
        public Image LockedImage;
        public Text LabelText;
        public Rect ArtworkBounds;
    }

    private readonly List<Entry> entries = new List<Entry>();

    private Button leftButton;
    private Button rightButton;
    private Image leftImage;
    private Image rightImage;

    private Vector2 centerPosition;
    private Vector2 rightPosition;
    private Vector2 leftPosition;
    private float referenceSize;
    private int centerIndex;
    private bool isAnimating;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        foreach (string rawPattern in bagNamePatterns.Split(','))
        {
            string pattern = rawPattern.Trim();
            if (pattern.Length == 0)
            {
                continue;
            }

            for (int level = 1; level <= 5; level++)
            {
                if (GetEntry(level) != null)
                {
                    continue;
                }

                string baseName = pattern.Replace("{n}", level.ToString());
                GameObject go = FindObject(baseName);
                GameObject locked = FindObject(baseName + "-1");

                if (go == null && locked == null)
                {
                    continue;
                }

                if (go == null)
                {
                    go = locked;
                }

                RectTransform rect = go.GetComponent<RectTransform>();
                if (rect == null)
                {
                    continue;
                }

                Entry entry = new Entry
                {
                    Level = level,
                    Object = go,
                    Rect = rect,
                    Image = go.GetComponent<Image>(),
                    IsUnlocked = level == 1 || LevelProgress.IsCompleted(level - 1),
                    IsCompleted = LevelProgress.IsCompleted(level),
                    LockedObject = locked != go ? locked : null
                };

                if (entry.LockedObject != null)
                {
                    entry.LockedRect = locked.GetComponent<RectTransform>();
                    entry.LockedImage = locked.GetComponent<Image>();
                }

                if (entry.Image != null)
                {
                    entry.Image.raycastTarget = true;
                    TryEnableAlphaHitTest(entry.Image, 0.15f);
                }

                Button button = go.GetComponent<Button>();
                if (button == null)
                {
                    button = go.AddComponent<Button>();
                }

                button.targetGraphic = entry.Image;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => OnBagClicked(entry));

                if (entry.LockedObject != null && entry.LockedImage != null)
                {
                    entry.LockedImage.raycastTarget = true;
                    TryEnableAlphaHitTest(entry.LockedImage, 0.15f);

                    Button lockedButton = locked.GetComponent<Button>();
                    if (lockedButton == null)
                    {
                        lockedButton = locked.AddComponent<Button>();
                    }

                    lockedButton.targetGraphic = entry.LockedImage;
                    lockedButton.onClick.RemoveAllListeners();
                    lockedButton.onClick.AddListener(() => OnBagClicked(entry));
                }

                Image artwork = !entry.IsCompleted && entry.LockedImage != null ? entry.LockedImage : entry.Image;
                entry.ArtworkBounds = GetArtworkBounds(artwork, rect);

                GameObject label = FindObject(chapterLabelPattern.Replace("{n}", level.ToString()));
                if (label != null)
                {
                    var visibleBag = !entry.IsCompleted && entry.LockedRect != null ? entry.LockedRect : rect;
                    entry.LabelText = label.GetComponent<Text>();
                    if (entry.LabelText != null)
                    {
                        RectTransform labelRect = entry.LabelText.rectTransform;
                        labelRect.SetParent(visibleBag, false);
                        labelRect.anchorMin = labelRect.anchorMax = visibleBag.pivot;
                        labelRect.pivot = Vector2.zero;
                        entry.LabelText.alignment = TextAnchor.LowerLeft;
                        foreach (Shadow shadow in label.GetComponents<Shadow>())
                            shadow.enabled = false;
                        var glow = label.AddComponent<Outline>();
                        glow.effectColor = new Color(0.9f, 0.94f, 1f, 0.17f);
                        glow.effectDistance = new Vector2(1.35f, 1.35f);
                    }
                }

                entries.Add(entry);
            }
        }

        entries.Sort((a, b) => a.Level.CompareTo(b.Level));

        if (entries.Count == 0)
        {
            Debug.LogWarning("BagCardCarousel: no bag objects found. Looked for names: " + bagNamePatterns);
            return;
        }

        Entry reference = entries[0];
        float authoredScale = Mathf.Max(0.01f, reference.Rect.localScale.x);
        Rect referenceBounds = GetArtworkBounds(reference.LockedImage != null ? reference.LockedImage : reference.Image,
            reference.Rect);
        referenceSize = Mathf.Max(referenceBounds.width, referenceBounds.height) * authoredScale;
        centerPosition = reference.Rect.anchoredPosition +
            referenceBounds.center * (centerScale * authoredScale);

        if (entries.Count > 1)
        {
            Vector2 sideOffset = entries[1].Rect.anchoredPosition - entries[0].Rect.anchoredPosition;
            float horizontal = Mathf.Abs(sideOffset.x) >= 120f ? Mathf.Abs(sideOffset.x) : slotSpacing;
            rightPosition = centerPosition + new Vector2(horizontal, sideDrop);
        }
        else
        {
            rightPosition = centerPosition + new Vector2(slotSpacing, sideDrop);
        }

        leftPosition = new Vector2(
            centerPosition.x - (rightPosition.x - centerPosition.x),
            rightPosition.y);

        SetupArrow("LeftArrow", -1);
        SetupArrow("RightArrow", 1);

        int restoredLevel = ManualSaveSlot.ConsumeRestoredLevel();
        centerIndex = Mathf.Max(0, entries.FindIndex(entry => entry.Level == restoredLevel));
        if (centerRings != null)
            ((RectTransform)centerRings.transform).anchoredPosition = centerPosition;
        ApplyLayout(true);
    }

    private Entry GetEntry(int level)
    {
        foreach (Entry entry in entries)
        {
            if (entry.Level == level)
            {
                return entry;
            }
        }

        return null;
    }

    private void OnBagClicked(Entry entry)
    {
        if (isAnimating || entry == null)
        {
            return;
        }

        int index = entries.IndexOf(entry);
        if (index < 0)
        {
            return;
        }

        if (index != centerIndex)
        {
            PlayRingFeedback(index - centerIndex, true);
            StartCoroutine(AnimateTo(index));
            return;
        }

        // Locked bags acknowledge the click without starting a level.
        float strength = entry.IsUnlocked ? 1.15f : 0.52f;
        centerRings?.PlayFullTurn(strength);
        leftRings?.Play(1f, strength * 0.35f);
        rightRings?.Play(-1f, strength * 0.35f);
        if (!entry.IsUnlocked)
        {
            return;
        }

        GameManager manager = FindFirstObjectByType<GameManager>();
        if (manager != null)
        {
            manager.EnterLevel(entry.Level);
        }
    }

    public void MoveLeft()
    {
        Move(-1);
    }

    public void MoveRight()
    {
        Move(1);
    }

    private void Move(int direction)
    {
        if (isAnimating || entries.Count == 0)
        {
            return;
        }

        int next = Mathf.Clamp(centerIndex + direction, 0, entries.Count - 1);
        if (next == centerIndex)
        {
            return;
        }

        PlayRingFeedback(direction, false);
        StartCoroutine(AnimateTo(next));
    }

    private void PlayRingFeedback(int direction, bool bagClicked)
    {
        // The arrow rings echo the navigation direction.
        float turn = -Mathf.Sign(direction);
        var near = direction < 0 ? leftRings : rightRings;
        var far = direction < 0 ? rightRings : leftRings;
        near?.Play(turn, bagClicked ? 0.65f : 1.15f);
        centerRings?.PlayFullTurn(bagClicked ? 1.10f : 0.8f);
        far?.Play(turn, 0.30f);
    }

    private static Rect GetArtworkBounds(Image artwork, RectTransform fallback)
    {
        if (artwork == null || artwork.sprite == null)
        {
            return fallback.rect;
        }

        RectTransform rectTransform = artwork.rectTransform;
        Rect drawRect = rectTransform.rect;
        Vector2 spriteSize = artwork.sprite.rect.size;
        if (artwork.preserveAspect)
        {
            float fit = Mathf.Min(drawRect.width / spriteSize.x, drawRect.height / spriteSize.y);
            Vector2 fittedSize = spriteSize * fit;
            drawRect.position += Vector2.Scale(drawRect.size - fittedSize, rectTransform.pivot);
            drawRect.size = fittedSize;
        }

        Vector4 pad = UnityEngine.Sprites.DataUtility.GetPadding(artwork.sprite);
        Vector2 unitsPerPixel = drawRect.size / spriteSize;
        Vector2 min = drawRect.min + Vector2.Scale(unitsPerPixel, new Vector2(pad.x, pad.y));
        Vector2 max = drawRect.max - Vector2.Scale(unitsPerPixel, new Vector2(pad.z, pad.w));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void SetupArrow(string objectName, int direction)
    {
        GameObject arrow = FindObject(objectName);
        if (arrow == null)
        {
            return;
        }

        Image image = arrow.GetComponent<Image>();
        if (image == null)
        {
            return;
        }

        image.raycastTarget = true;
        // The Image raycast padding in the scene encloses the visible arrow and its glow.

        Button button = arrow.GetComponent<Button>();
        if (button == null)
        {
            button = arrow.AddComponent<Button>();
        }

        button.targetGraphic = image;
        button.onClick.RemoveAllListeners();
        if (direction < 0)
        {
            leftButton = button;
            leftImage = image;
            button.onClick.AddListener(MoveLeft);
        }
        else
        {
            rightButton = button;
            rightImage = image;
            button.onClick.AddListener(MoveRight);
        }
    }

    private void ApplyLayout(bool instant)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            Entry entry = entries[i];
            int offset = i - centerIndex;
            bool visible = offset >= -1 && offset <= 1;

            if (visible)
            {
                ApplySlotVisual(entry, offset);
            }
            else if (instant)
            {
                entry.Object.SetActive(false);
                if (entry.LockedObject != null)
                {
                    entry.LockedObject.SetActive(false);
                }
            }
        }

        UpdateArrowState();
    }

    /// <summary>
    /// Shows the coloured bag only when the level has been completed; the
    /// grey "-1" bag shows while it has not (including level 1 before its
    /// first clear). Both share the same slot transform.
    /// </summary>
    private void ApplySlotVisual(Entry entry, int offset)
    {
        entry.Object.SetActive(entry.IsCompleted || entry.LockedObject == null);

        if (entry.LockedObject != null)
        {
            entry.LockedObject.SetActive(!entry.IsCompleted);
        }

        ApplyVisual(entry, offset, GetSlotPosition(offset), GetSlotScale(offset),
            GetSlotTilt(offset), GetSlotAlpha(offset));
    }

    private IEnumerator AnimateTo(int newCenterIndex)
    {
        isAnimating = true;
        UpdateArrowState();

        int oldCenterIndex = centerIndex;
        int count = entries.Count;

        Vector2[] startPositions = new Vector2[count];
        Vector2[] targetPositions = new Vector2[count];
        float[] startScales = new float[count];
        float[] targetScales = new float[count];
        float[] startTilts = new float[count];
        float[] targetTilts = new float[count];
        float[] startAlphas = new float[count];
        float[] targetAlphas = new float[count];
        bool[] animate = new bool[count];

        for (int i = 0; i < count; i++)
        {
            Entry entry = entries[i];
            int oldOffset = i - oldCenterIndex;
            int newOffset = i - newCenterIndex;
            bool wasVisible = oldOffset >= -1 && oldOffset <= 1;
            bool willVisible = newOffset >= -1 && newOffset <= 1;

            if (!wasVisible && !willVisible)
            {
                animate[i] = false;
                continue;
            }

            animate[i] = true;
            entry.Object.SetActive(entry.IsCompleted || entry.LockedObject == null);
            if (entry.LockedObject != null)
            {
                entry.LockedObject.SetActive(!entry.IsCompleted);
            }

            Vector2 start = GetSlotPosition(oldOffset);
            float startScale = GetSlotScale(oldOffset);

            if (!wasVisible && willVisible)
            {
                start = newOffset > 0
                    ? new Vector2(rightPosition.x + enterOffset, rightPosition.y)
                    : new Vector2(leftPosition.x - enterOffset, leftPosition.y);
                startScale = GetSlotScale(newOffset);
            }

            Vector2 target;
            float targetScale;

            if (willVisible)
            {
                target = GetSlotPosition(newOffset);
                targetScale = GetSlotScale(newOffset);
            }
            else
            {
                target = newOffset < 0
                    ? new Vector2(leftPosition.x - enterOffset, leftPosition.y)
                    : new Vector2(rightPosition.x + enterOffset, rightPosition.y);
                targetScale = GetSlotScale(Mathf.Clamp(newOffset, -1, 1));
            }

            float startTilt = wasVisible ? GetSlotTilt(oldOffset) : GetSlotTilt(newOffset);
            float startAlpha = wasVisible ? GetSlotAlpha(oldOffset) : GetSlotAlpha(newOffset);
            float targetTilt = GetSlotTilt(Mathf.Clamp(newOffset, -1, 1));
            float targetAlpha = GetSlotAlpha(Mathf.Clamp(newOffset, -1, 1));

            startPositions[i] = start;
            targetPositions[i] = target;
            startScales[i] = startScale;
            targetScales[i] = targetScale;
            startTilts[i] = startTilt;
            targetTilts[i] = targetTilt;
            startAlphas[i] = startAlpha;
            targetAlphas[i] = targetAlpha;
        }

        float timer = 0f;
        while (timer < moveDuration)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / moveDuration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);

            for (int i = 0; i < count; i++)
            {
                if (!animate[i])
                {
                    continue;
                }

                Entry entry = entries[i];
                Vector2 position = Vector2.LerpUnclamped(startPositions[i], targetPositions[i], eased);
                float scale = Mathf.LerpUnclamped(startScales[i], targetScales[i], eased);
                float tilt = Mathf.LerpUnclamped(startTilts[i], targetTilts[i], eased);
                float alpha = Mathf.LerpUnclamped(startAlphas[i], targetAlphas[i], eased);

                if (i - newCenterIndex == 0)
                {
                    scale *= 1f + Mathf.Sin(progress * Mathf.PI) * centerPopAmount;
                }

                ApplyVisual(entry, i - newCenterIndex, position, scale, tilt, alpha);
            }

            yield return null;
        }

        centerIndex = newCenterIndex;
        isAnimating = false;
        ApplyLayout(true);
    }

    private Vector2 GetSlotPosition(int offset)
    {
        if (offset == 0)
        {
            return centerPosition;
        }

        return offset < 0 ? leftPosition : rightPosition;
    }

    private float GetSlotScale(int offset)
    {
        return offset == 0 ? centerScale : sideScale;
    }

    private float GetSlotTilt(int offset)
    {
        if (offset == 0)
        {
            return 0f;
        }

        return offset < 0 ? sideTiltDegrees : -sideTiltDegrees;
    }

    private float GetSlotAlpha(int offset)
    {
        return offset == 0 ? 1f : sideOpacity;
    }

    private void ApplyVisual(Entry entry, int offset, Vector2 position, float scale, float tiltY, float alpha)
    {
        Quaternion rotation = Quaternion.Euler(0f, tiltY, 0f);
        float projectedWidth = entry.ArtworkBounds.width * Mathf.Cos(tiltY * Mathf.Deg2Rad);
        float projectedSize = Mathf.Max(1f, Mathf.Max(projectedWidth, entry.ArtworkBounds.height));
        // The square corners of chapter 4 and the wide base of chapter 5 need
        // extra clearance inside the circular frame at the same visual size.
        float centerSilhouetteScale = entry.Level == 4 ? 0.885f : entry.Level == 5 ? 0.93f : 1f;
        float silhouetteScale = Mathf.Lerp(1f, centerSilhouetteScale, Mathf.InverseLerp(sideScale, centerScale, scale));
        float uniformScale = scale * referenceSize / projectedSize * silhouetteScale;
        // Align the visible artwork, including assets with asymmetric transparent margins.
        Vector2 pivotPosition = position - (Vector2)(rotation * (Vector3)(entry.ArtworkBounds.center * uniformScale));
        entry.Rect.anchoredPosition = pivotPosition;
        entry.Rect.localScale = Vector3.one * uniformScale;
        entry.Rect.localRotation = rotation;

        if (entry.Image != null)
        {
            entry.Image.material = null;

            Color color = entry.Image.color;
            color.a = Mathf.Clamp01(alpha);
            entry.Image.color = color;
        }

        if (entry.LockedRect != null)
        {
            entry.LockedRect.anchoredPosition = pivotPosition;
            entry.LockedRect.localScale = Vector3.one * uniformScale;
            entry.LockedRect.localRotation = rotation;

            if (entry.LockedImage != null)
            {
                Color lockedColor = entry.LockedImage.color;
                lockedColor.a = Mathf.Clamp01(alpha);
                entry.LockedImage.color = lockedColor;
            }
        }

        if (entry.LabelText != null)
        {
            RectTransform label = entry.LabelText.rectTransform;
            float labelScale = scale / centerScale;
            label.anchoredPosition = entry.ArtworkBounds.center + chapterLabelOffset * (labelScale / uniformScale);
            label.localScale = Vector3.one * (0.88f * labelScale / uniformScale);
            label.localRotation = Quaternion.Inverse(rotation);
            entry.LabelText.color = offset == 0 ? Color.white : labelSideGrey;
        }
    }

    private void UpdateArrowState()
    {
        bool canLeft = !isAnimating && centerIndex > 0;
        bool canRight = !isAnimating && entries.Count > 0 && centerIndex < entries.Count - 1;

        SetArrowState(leftButton, leftImage, canLeft);
        SetArrowState(rightButton, rightImage, canRight);
    }

    private static void SetArrowState(Button button, Image image, bool enabled)
    {
        if (button != null)
        {
            button.interactable = enabled;
        }

        if (image != null)
        {
            Color color = image.color;
            color.a = enabled ? 1f : 0.35f;
            image.color = color;
        }
    }

    /// <summary>
    /// Makes the transparent pixels of a full-screen sprite unclickable when
    /// the texture is Read/Write enabled, so invisible areas never block
    /// clicks meant for other UI. Logs a helpful warning otherwise.
    /// </summary>
    private void TryEnableAlphaHitTest(Image image, float threshold)
    {
        if (image == null || image.sprite == null)
        {
            return;
        }

        Texture2D texture = image.sprite.texture;
        if (texture != null && texture.isReadable)
        {
            image.alphaHitTestMinimumThreshold = threshold;
            return;
        }

        Debug.LogWarning(
            "BagCardCarousel: sprite '" + image.sprite.name +
            "' is not Read/Write enabled, so its transparent area still blocks clicks. " +
            "Enable Read/Write on the texture to fix this.", image);
    }

    private GameObject FindObject(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
        {
            return null;
        }

        Transform[] transforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform t in transforms)
        {
            if (string.Equals(t.name, objectName, System.StringComparison.OrdinalIgnoreCase))
            {
                return t.gameObject;
            }
        }

        return null;
    }
}
