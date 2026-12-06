using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the photo grid in AlbumScene from the photos saved by the camera.
/// Each photo is under the original ImagePhotoWrapper, and clicking a photo
/// opens a large detail view with an "Image cancel" close button.
/// </summary>
public class AlbumSceneController : MonoBehaviour
{
    private const int Columns = 6;
    private const float HorizontalSpacing = 15f;
    private const float VerticalSpacing = 20f;
    private const float TopRowY = 300f;
    private const float LeftMargin = 40f;
    private const float DetailSize = 560f;
    private const float CancelSize = 72f;
    private const float ScrollWheelStep = 90f;
    private const float ScrollbarHeight = 214f;
    private const float ScrollbarCenterY = 293f;
    private const float ScrollViewportBottomCanvasY = -410f;
    private const float ScrollViewportTopInset = 105f;

    // Transparent window inside the original ImagePhotoWrapper sprite.
    private static readonly Vector4 WrapperInnerUv =
        new Vector4(0.26178f, 0.18571f, 0.73298f, 0.7f);

    private static readonly Vector4 WrapperFrameUv =
        new Vector4(0.21466f, 0.08857f, 0.78534f, 0.88f);

    private Vector4 wrapperInnerUv = WrapperInnerUv;
    private Vector4 wrapperFrameUv = WrapperFrameUv;
    private GameObject wrapperTemplate;
    private GameObject detailRoot;
    private RectTransform detailPhotoRoot;
    private GameObject detailPhotoInstance;
    private Image detailBackground;
    private Image detailVignette;
    private Sprite detailBackgroundSprite;
    private Texture2D detailBackgroundTexture;
    private CanvasGroup detailCanvasGroup;
    private GameObject imageCancelButton;
    private bool isOpeningDetail;
    private bool isClosingDetail;
    private bool closeRequestedDuringOpen;
    private AlbumBoardController albumBoard;
    private Coroutine detailOpening;

    private bool selectionMode;
    private GameObject deleteUi;
    private GameObject selectUi;
    private bool isReturningToGame;
    private CanvasGroup[] backVisuals;
    private bool backHintActive;
    private float backHintStartedAt;

    private RectTransform albumScrollViewport;
    private RectTransform albumScrollContent;
    private RectTransform albumScrollTrack;
    private RectTransform albumScrollThumb;
    private float albumScrollOffset;
    private float albumScrollMax;
    private static Sprite roundedScrollbarSprite;
    private static readonly Dictionary<string, Texture2D> photoTextureCache =
        new Dictionary<string, Texture2D>();

    private class AlbumPhotoEntry
    {
        public RectTransform Rect;
        public string Path;
        public bool Selected;
        public GameObject SelectionHighlight;
    }

    private readonly List<AlbumPhotoEntry> albumPhotoEntries = new List<AlbumPhotoEntry>();
    private readonly List<AlbumPhotoEntry> selectedEntries = new List<AlbumPhotoEntry>();

    internal bool IsViewingPhoto =>
        isOpeningDetail || isClosingDetail || (detailRoot != null && detailRoot.activeSelf);

    private bool AlbumInputBlocked => IsViewingPhoto || (albumBoard != null && albumBoard.BlocksAlbumInput);

    private void Start()
    {
        albumBoard = GetComponent<AlbumBoardController>();
        SceneFadeOverlay.PlayFadeIn(0.3f);
        HideSceneCancelPlaceholder();
        DisableLingeringSceneFade();

        if (!InitializePhotoTemplate())
        {
            Debug.LogWarning("AlbumSceneController: ImagePhotoWrapper needs a RectTransform and Image.");
            return;
        }

        RectTransform templateRect = (RectTransform)wrapperTemplate.transform;
        Transform parent = templateRect.parent;
        RectTransform parentRect = parent as RectTransform;
        float parentWidth = parentRect != null ? parentRect.rect.width : 1920f;
        Vector2 slotSize = templateRect.sizeDelta;
        wrapperTemplate.SetActive(false);

        ConfigureBackButton(parent);
        List<string> photoPaths = PhotoStorage.GetPhotoPaths();
        if (photoPaths.Count == 0)
        {
            return;
        }

        float stepX = slotSize.x + HorizontalSpacing;
        float stepY = slotSize.y + VerticalSpacing;
        float firstCenterX = -parentWidth * 0.5f + LeftMargin + slotSize.x * 0.5f;
        int rows = Mathf.CeilToInt(photoPaths.Count / (float)Columns);
        RectTransform photoContent = CreateAlbumScrollView(parent, parentRect, slotSize, rows, stepY);

        StartCoroutine(CreatePhotoSlotsRoutine(
            photoPaths,
            photoContent,
            slotSize,
            firstCenterX,
            stepX,
            stepY));

        CreateDetailView(parent, wrapperTemplate);
        ConfigureSelectionUi(parent);
        albumBoard?.PlaceIconAboveAlbumPhotos();
    }

    private bool InitializePhotoTemplate()
    {
        if (wrapperTemplate != null)
        {
            return true;
        }

        RectTransform wrapper = FindWrapper() as RectTransform;
        if (wrapper == null || !wrapper.TryGetComponent(out Image image))
        {
            return false;
        }

        wrapperTemplate = wrapper.gameObject;
        wrapperInnerUv = FindTransparentWindow(image.sprite);
        wrapperFrameUv = FindOpaqueBounds(image.sprite);
        return true;
    }

    internal bool CreateBoardPhoto(RectTransform card, string path)
    {
        if (!InitializePhotoTemplate() || LoadTexture(path) == null)
        {
            return false;
        }

        Vector2 slotSize = ((RectTransform)wrapperTemplate.transform).sizeDelta;
        Vector2 frameMin = new Vector2(wrapperFrameUv.x, wrapperFrameUv.y);
        Vector2 frameMax = new Vector2(wrapperFrameUv.z, wrapperFrameUv.w);
        Vector2 frameSize = Vector2.Scale(frameMax - frameMin, slotSize);
        float scale = Mathf.Min(1f, card.rect.width / frameSize.x, card.rect.height / frameSize.y);
        Vector2 frameCenter = Vector2.Scale((frameMin + frameMax) * 0.5f - Vector2.one * 0.5f, slotSize);

        // Size the visible frame while keeping the album's original photo crop and border.
        GameObject photo = CreatePhotoSlot(card, wrapperTemplate, slotSize, -frameCenter * scale, path, false, null);
        photo.transform.localScale = Vector3.one * scale;
        return true;
    }

    private IEnumerator CreatePhotoSlotsRoutine(
        List<string> photoPaths,
        RectTransform photoContent,
        Vector2 slotSize,
        float firstCenterX,
        float stepX,
        float stepY)
    {
        // Let the album background and fade-in render first; load the photo
        // slots one per frame so the transition does not freeze on decode.
        yield return null;

        for (int i = 0; i < photoPaths.Count; i++)
        {
            string photoPath = photoPaths[i];
            int row = i / Columns;
            int column = i % Columns;
            Vector2 position = new Vector2(
                firstCenterX + column * stepX,
                TopRowY - row * stepY);

            GameObject createdSlot = CreatePhotoSlot(
                photoContent,
                wrapperTemplate,
                slotSize,
                position,
                photoPath,
                true,
                () => OpenDetail(photoPath));

            if (createdSlot != null)
            {
                AlbumPhotoEntry entry = new AlbumPhotoEntry
                {
                    Rect = createdSlot.transform as RectTransform,
                    Path = photoPath
                };

                entry.SelectionHighlight = CreateSelectionHighlight(createdSlot.transform);
                albumPhotoEntries.Add(entry);
            }

            yield return null;
        }
    }

    private void ConfigureBackButton(Transform parent)
    {
        RectTransform parentRect = parent as RectTransform;
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        bool found = false;

        Transform[] transforms = parent.GetComponentsInChildren<Transform>(true);
        foreach (Transform candidate in transforms)
        {
            if (candidate == parent)
            {
                continue;
            }

            bool isBack = candidate.name.ToLowerInvariant().Contains("back");
            if (!isBack)
            {
                Text text = candidate.GetComponent<Text>();
                if (text != null &&
                    text.text.Trim().Equals("BACK", StringComparison.OrdinalIgnoreCase))
                {
                    isBack = true;
                }
            }

            RectTransform rect = candidate as RectTransform;
            if (!isBack || rect == null)
            {
                continue;
            }

            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                Vector3 local = parentRect.InverseTransformPoint(corner);
                minX = Mathf.Min(minX, local.x);
                minY = Mathf.Min(minY, local.y);
                maxX = Mathf.Max(maxX, local.x);
                maxY = Mathf.Max(maxY, local.y);
            }

            found = true;
        }

        Vector2 centre;
        Vector2 size;

        float width = maxX - minX;
        float height = maxY - minY;
        bool smallBackElement = found && width > 0f && height > 0f &&
                                width <= 700f && height <= 260f;

        if (smallBackElement)
        {
            centre = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            size = new Vector2(
                Mathf.Max(60f, width + 20f),
                Mathf.Max(60f, height + 20f));
        }
        else
        {
            // The BACK artwork is part of ImageBG; cover only its visible area.
            // A full-screen "back" object must not become a full-screen button.
            centre = new Vector2(-670f, 480f);
            size = new Vector2(340f, 100f);
        }

        GameObject hit = new GameObject(
            "AlbumBackButton",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        hit.layer = 5;
        hit.transform.SetParent(parent, false);

        RectTransform hitRect = hit.GetComponent<RectTransform>();
        hitRect.anchorMin = new Vector2(0.5f, 0.5f);
        hitRect.anchorMax = new Vector2(0.5f, 0.5f);
        hitRect.pivot = new Vector2(0.5f, 0.5f);
        hitRect.anchoredPosition = centre;
        hitRect.sizeDelta = size;

        Image image = hit.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0f);
        image.raycastTarget = true;

        Button button = hit.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(ReturnToGameScene);

        var visuals = new List<CanvasGroup>();
        foreach (string name in new[] { "back", "BACK" })
        {
            Transform visual = parent.Find(name);
            if (visual != null)
            {
                if (!visual.TryGetComponent(out CanvasGroup group))
                {
                    group = visual.gameObject.AddComponent<CanvasGroup>();
                }
                visuals.Add(group);
            }
        }
        backVisuals = visuals.ToArray();
    }

    private void ReturnToGameScene()
    {
        if (isReturningToGame || AlbumInputBlocked)
        {
            return;
        }

        string sceneName = LevelProgress.GetLevelSceneName(LevelProgress.SelectedLevel);
        if (string.IsNullOrEmpty(sceneName))
        {
            sceneName = LevelProgress.Level1SceneName;
        }

        isReturningToGame = true;
        if (albumBoard != null && !albumBoard.BlocksAlbumInput)
        {
            TutorialDialogueIntro.OnBoardTutorialFinished();
        }
        SceneFadeOverlay.FadeOutAndLoad(sceneName, 0.2f);
    }

    private static GameObject CreateSelectionHighlight(Transform slot)
    {
        GameObject highlight = new GameObject(
            "SelectionHighlight",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        highlight.transform.SetParent(slot, false);
        highlight.transform.SetAsLastSibling();

        RectTransform rect = highlight.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = highlight.GetComponent<Image>();
        image.color = new Color(0.25f, 0.85f, 1f, 0.28f);
        image.raycastTarget = false;

        highlight.SetActive(false);
        return highlight;
    }

    private void ConfigureSelectionUi(Transform parent)
    {
        deleteUi = FindAlbumUi(parent, "delete");
        selectUi = FindAlbumUi(parent, "select");

        ConfigureSelectionButton(deleteUi, DeleteSelectedPhotos);
        ConfigureSelectionButton(selectUi, ToggleSelectionMode);
    }

    private static GameObject FindAlbumUi(Transform parent, string objectName)
    {
        if (parent != null)
        {
            Transform direct = parent.Find(objectName);
            if (direct != null)
            {
                return direct.gameObject;
            }
        }

        Transform[] transforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        foreach (Transform transform in transforms)
        {
            if (transform.name == objectName)
            {
                return transform.gameObject;
            }
        }

        return null;
    }

    private static void ConfigureSelectionButton(GameObject target, UnityEngine.Events.UnityAction action)
    {
        if (target == null)
        {
            return;
        }

        Image image = target.GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = true;
            Texture2D texture = image.sprite != null ? image.sprite.texture : null;
            if (texture != null && texture.isReadable)
            {
                image.alphaHitTestMinimumThreshold = 0.1f;
            }
        }

        Button button = target.GetComponent<Button>();
        if (button == null)
        {
            button = target.AddComponent<Button>();
        }

        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    private static Sprite GetRoundedScrollbarSprite()
    {
        if (roundedScrollbarSprite != null)
        {
            return roundedScrollbarSprite;
        }

        const int size = 32;
        const float radius = 6f;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float qx = Mathf.Abs(px - half) - (half - radius);
                float qy = Mathf.Abs(py - half) - (half - radius);
                float outside =
                    Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                               Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) +
                    Mathf.Min(Mathf.Max(qx, qy), 0f) -
                    radius;

                float alpha = Mathf.Clamp01(0.5f - outside);
                pixels[y * size + x] = new Color32(
                    255,
                    255,
                    255,
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        roundedScrollbarSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));

        return roundedScrollbarSprite;
    }

    private RectTransform CreateAlbumScrollView(
        Transform parent,
        RectTransform parentRect,
        Vector2 slotSize,
        int rows,
        float stepY)
    {
        float viewportBottomInset = Mathf.Max(
            0f,
            parentRect.rect.height * 0.5f + ScrollViewportBottomCanvasY);
        float viewportHeight =
            parentRect.rect.height - viewportBottomInset - ScrollViewportTopInset;
        float topEdge = TopRowY + slotSize.y * 0.5f;
        float bottomEdge = TopRowY - (rows - 1) * stepY - slotSize.y * 0.5f;
        float contentHeight = Mathf.Max(viewportHeight, topEdge - bottomEdge + 40f);
        albumScrollMax = Mathf.Max(0f, contentHeight - viewportHeight);
        albumScrollOffset = 0f;

        GameObject view = new GameObject(
            "AlbumScrollView",
            typeof(RectTransform),
            typeof(RectMask2D));
        view.layer = 5;
        view.transform.SetParent(parent, false);
        view.transform.SetSiblingIndex(wrapperTemplate.transform.GetSiblingIndex());

        RectTransform viewRect = view.GetComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = new Vector2(0f, viewportBottomInset);
        viewRect.offsetMax = new Vector2(0f, -ScrollViewportTopInset);
        albumScrollViewport = viewRect;

        GameObject content = new GameObject("AlbumScrollContent", typeof(RectTransform));
        content.layer = 5;
        content.transform.SetParent(viewRect, false);

        RectTransform contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0.5f, 0.5f);
        contentRect.anchorMax = new Vector2(0.5f, 0.5f);
        contentRect.pivot = new Vector2(0.5f, 0.5f);
        contentRect.sizeDelta = new Vector2(parentRect.rect.width, contentHeight);
        contentRect.anchoredPosition = Vector2.zero;
        albumScrollContent = contentRect;

        float scrollbarX = parentRect.rect.width * 0.5f - 50f;
        Sprite barSprite = GetRoundedScrollbarSprite();

        GameObject track = new GameObject(
            "AlbumScrollbar",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        track.layer = 5;
        track.transform.SetParent(parent, false);
        track.transform.SetAsLastSibling();

        RectTransform trackRect = track.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0.5f, 0.5f);
        trackRect.anchorMax = new Vector2(0.5f, 0.5f);
        trackRect.pivot = new Vector2(0.5f, 0.5f);
        trackRect.anchoredPosition = new Vector2(scrollbarX, ScrollbarCenterY);
        trackRect.sizeDelta = new Vector2(10f, ScrollbarHeight);
        albumScrollTrack = trackRect;

        Image trackImage = track.GetComponent<Image>();
        trackImage.sprite = barSprite;
        trackImage.type = Image.Type.Sliced;
        trackImage.color = new Color(0.15f, 0.15f, 0.15f, 0.08f);
        trackImage.raycastTarget = false;

        GameObject thumb = new GameObject(
            "AlbumScrollbarThumb",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        thumb.layer = 5;
        thumb.transform.SetParent(trackRect, false);

        RectTransform thumbRect = thumb.GetComponent<RectTransform>();
        thumbRect.anchorMin = new Vector2(0.5f, 0.5f);
        thumbRect.anchorMax = new Vector2(0.5f, 0.5f);
        thumbRect.pivot = new Vector2(0.5f, 0.5f);
        thumbRect.sizeDelta = new Vector2(10f, ScrollbarHeight);
        thumbRect.anchoredPosition = Vector2.zero;
        albumScrollThumb = thumbRect;

        Image thumbImage = thumb.GetComponent<Image>();
        thumbImage.sprite = barSprite;
        thumbImage.type = Image.Type.Sliced;
        thumbImage.color = new Color(0.1f, 0.1f, 0.1f, 0.75f);
        thumbImage.raycastTarget = false;

        UpdateAlbumScrollbar();
        return contentRect;
    }

    private static Transform FindWrapper()
    {
        Transform[] transforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in transforms)
        {
            if (candidate.name == "ImagePhotoWrapper")
            {
                return candidate;
            }
        }

        return null;
    }

    private static void DisableLingeringSceneFade()
    {
        GameObject fade = GameObject.Find("SceneFade");
        if (fade == null)
        {
            return;
        }

        Image[] images = fade.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            image.raycastTarget = false;
        }

        GraphicRaycaster raycaster = fade.GetComponent<GraphicRaycaster>();
        if (raycaster != null)
        {
            raycaster.enabled = false;
        }
    }

    private static void HideSceneCancelPlaceholder()
    {
        Transform[] transforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in transforms)
        {
            if (candidate.name != "Image cancel" || candidate.parent == null)
            {
                continue;
            }

            // The scene-level placeholder is a full-screen Image used only as an
            // art reference. It must not stay on the album page or block clicks.
            if (candidate.parent.name != "Canvas")
            {
                continue;
            }

            Image image = candidate.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = false;
            }

            candidate.gameObject.SetActive(false);
        }
    }

    private GameObject CreatePhotoSlot(
        Transform parent,
        GameObject template,
        Vector2 slotSize,
        Vector2 position,
        string photoPath,
        bool clickable,
        Action onClick)
    {
        GameObject slot = new GameObject("PhotoSlot", typeof(RectTransform));
        slot.transform.SetParent(parent, false);

        RectTransform slotRect = slot.GetComponent<RectTransform>();
        slotRect.anchorMin = new Vector2(0.5f, 0.5f);
        slotRect.anchorMax = new Vector2(0.5f, 0.5f);
        slotRect.pivot = new Vector2(0.5f, 0.5f);
        slotRect.sizeDelta = slotSize;
        slotRect.anchoredPosition = position;

        if (clickable)
        {
            GameObject hitArea = new GameObject(
                "PhotoHitArea",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            hitArea.transform.SetParent(slotRect, false);
            hitArea.transform.SetAsFirstSibling();

            RectTransform hitRect = hitArea.GetComponent<RectTransform>();
            hitRect.anchorMin = Vector2.zero;
            hitRect.anchorMax = Vector2.one;
            hitRect.offsetMin = Vector2.zero;
            hitRect.offsetMax = Vector2.zero;

            Image hitImage = hitArea.GetComponent<Image>();
            hitImage.color = new Color(1f, 1f, 1f, 0f);
            hitImage.raycastTarget = true;

            Button hitButton = hitArea.GetComponent<Button>();
            hitButton.targetGraphic = hitImage;
            hitButton.transition = Selectable.Transition.None;
            if (onClick != null)
            {
                hitButton.onClick.AddListener(() => onClick());
            }
        }

        float innerWidth = Mathf.Max(1f, (wrapperInnerUv.z - wrapperInnerUv.x) * slotSize.x);
        float innerHeight = Mathf.Max(1f, (wrapperInnerUv.w - wrapperInnerUv.y) * slotSize.y);
        float innerCenterX = ((wrapperInnerUv.x + wrapperInnerUv.z) * 0.5f - 0.5f) * slotSize.x;
        float innerCenterY = ((wrapperInnerUv.y + wrapperInnerUv.w) * 0.5f - 0.5f) * slotSize.y;

        Texture2D texture = LoadTexture(photoPath);
        if (texture != null)
        {
            float targetAspect = innerWidth / Mathf.Max(0.001f, innerHeight);
            int textureWidth = texture.width;
            int textureHeight = texture.height;
            int cropWidth;
            int cropHeight;

            if (textureWidth / (float)textureHeight > targetAspect)
            {
                cropHeight = textureHeight;
                cropWidth = Mathf.Max(1, Mathf.RoundToInt(textureHeight * targetAspect));
            }
            else
            {
                cropWidth = textureWidth;
                cropHeight = Mathf.Max(1, Mathf.RoundToInt(textureWidth / targetAspect));
            }

            float cropX = (textureWidth - cropWidth) * 0.5f;
            float cropY = (textureHeight - cropHeight) * 0.5f;
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(cropX, cropY, cropWidth, cropHeight),
                new Vector2(0.5f, 0.5f),
                100f);

            GameObject photo = new GameObject(
                "Photo",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            photo.transform.SetParent(slotRect, false);

            RectTransform photoRect = photo.GetComponent<RectTransform>();
            photoRect.anchorMin = new Vector2(0.5f, 0.5f);
            photoRect.anchorMax = new Vector2(0.5f, 0.5f);
            photoRect.pivot = new Vector2(0.5f, 0.5f);
            photoRect.anchoredPosition = new Vector2(innerCenterX, innerCenterY);
            photoRect.sizeDelta = new Vector2(innerWidth, innerHeight);

            Image photoImage = photo.GetComponent<Image>();
            photoImage.sprite = sprite;
            photoImage.preserveAspect = false;
            photoImage.raycastTarget = false;
            photoImage.color = Color.white;
        }

        GameObject wrapper = Instantiate(template, slotRect, false);
        wrapper.name = "Wrapper";
        wrapper.SetActive(true);
        wrapper.transform.SetAsLastSibling();

        RectTransform wrapperRect = wrapper.GetComponent<RectTransform>();
        wrapperRect.anchorMin = new Vector2(0.5f, 0.5f);
        wrapperRect.anchorMax = new Vector2(0.5f, 0.5f);
        wrapperRect.pivot = new Vector2(0.5f, 0.5f);
        wrapperRect.anchoredPosition = Vector2.zero;
        wrapperRect.sizeDelta = slotSize;

        Image wrapperImage = wrapper.GetComponent<Image>();
        if (wrapperImage != null)
        {
            wrapperImage.type = Image.Type.Simple;
            wrapperImage.preserveAspect = false;

            if (clickable && onClick != null)
            {
                wrapperImage.raycastTarget = true;

                Button wrapperButton = wrapper.GetComponent<Button>();
                if (wrapperButton == null)
                {
                    wrapperButton = wrapper.AddComponent<Button>();
                }

                wrapperButton.targetGraphic = wrapperImage;
                wrapperButton.transition = Selectable.Transition.None;
                wrapperButton.onClick.AddListener(() => onClick());
            }
            else
            {
                wrapperImage.raycastTarget = false;
            }
        }

        return slot;
    }

    private void CreateDetailView(Transform parent, GameObject template)
    {
        GameObject root = new GameObject(
            "PhotoDetailView",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        root.transform.SetParent(parent, false);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image dim = root.GetComponent<Image>();
        dim.color = new Color(0.2f, 0.2f, 0.2f, 0.55f);
        dim.raycastTarget = true;
        detailBackground = dim;

        detailCanvasGroup = root.AddComponent<CanvasGroup>();
        detailCanvasGroup.alpha = 0f;
        detailCanvasGroup.interactable = false;
        detailCanvasGroup.blocksRaycasts = false;

        GameObject vignette = new GameObject(
            "PhotoVignette",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        vignette.transform.SetParent(rootRect, false);

        RectTransform vignetteRect = vignette.GetComponent<RectTransform>();
        vignetteRect.anchorMin = Vector2.zero;
        vignetteRect.anchorMax = Vector2.one;
        vignetteRect.offsetMin = Vector2.zero;
        vignetteRect.offsetMax = Vector2.zero;

        Image vignetteImage = vignette.GetComponent<Image>();
        vignetteImage.sprite = CreateVignetteSprite();
        vignetteImage.color = Color.white;
        vignetteImage.preserveAspect = false;
        vignetteImage.raycastTarget = false;
        detailVignette = vignetteImage;

        GameObject photoRoot = new GameObject("DetailPhotoRoot", typeof(RectTransform));
        photoRoot.transform.SetParent(rootRect, false);

        detailPhotoRoot = photoRoot.GetComponent<RectTransform>();
        detailPhotoRoot.anchorMin = new Vector2(0.5f, 0.5f);
        detailPhotoRoot.anchorMax = new Vector2(0.5f, 0.5f);
        detailPhotoRoot.pivot = new Vector2(0.5f, 0.5f);
        detailPhotoRoot.sizeDelta = new Vector2(DetailSize, DetailSize);
        detailPhotoRoot.anchoredPosition = Vector2.zero;

        GameObject cancel = new GameObject(
            "Image cancel",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        cancel.transform.SetParent(rootRect, false);

        RectTransform cancelRect = cancel.GetComponent<RectTransform>();
        cancelRect.anchorMin = new Vector2(0.5f, 0.5f);
        cancelRect.anchorMax = new Vector2(0.5f, 0.5f);
        cancelRect.pivot = new Vector2(0.5f, 0.5f);
        cancelRect.sizeDelta = new Vector2(CancelSize, CancelSize);
        cancelRect.anchoredPosition = new Vector2(
            (wrapperFrameUv.z - 0.5f) * DetailSize + 20f,
            (wrapperFrameUv.w - 0.5f) * DetailSize + 20f);

        Image cancelImage = cancel.GetComponent<Image>();
        cancelImage.raycastTarget = true;

        Sprite cancelSprite = Resources.Load<Sprite>("ImageCancel");
        if (cancelSprite != null)
        {
            cancelImage.sprite = cancelSprite;
            cancelImage.color = Color.white;
            cancelImage.preserveAspect = true;
        }
        else
        {
            cancelImage.color = new Color(1f, 1f, 1f, 0f);
        }

        Button cancelButton = cancel.GetComponent<Button>();
        cancelButton.targetGraphic = cancelImage;
        cancelButton.transition = Selectable.Transition.None;
        cancelButton.onClick.AddListener(ForceCloseDetailImmediate);

        imageCancelButton = cancel;
        cancel.SetActive(false);

        if (cancelSprite == null)
        {
            GameObject label = new GameObject("X", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(cancelRect, false);

            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            Text labelText = label.GetComponent<Text>();
            labelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelText.fontSize = 62;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.color = Color.black;
            labelText.text = "X";
            labelText.raycastTarget = false;
        }

        // Topmost transparent catcher restricted to the Image cancel area.
        // Clicking anywhere else in the enlarged photo must not close it.
        GameObject closeCatcher = new GameObject(
            "DetailCloseCatcher",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        closeCatcher.transform.SetParent(rootRect, false);
        closeCatcher.transform.SetAsLastSibling();

        RectTransform catcherRect = closeCatcher.GetComponent<RectTransform>();
        catcherRect.anchorMin = new Vector2(0.5f, 0.5f);
        catcherRect.anchorMax = new Vector2(0.5f, 0.5f);
        catcherRect.pivot = new Vector2(0.5f, 0.5f);
        catcherRect.sizeDelta = new Vector2(CancelSize, CancelSize);
        catcherRect.anchoredPosition = cancelRect.anchoredPosition;

        Image catcherImage = closeCatcher.GetComponent<Image>();
        catcherImage.color = new Color(1f, 1f, 1f, 0f);
        catcherImage.raycastTarget = true;

        Button catcherButton = closeCatcher.GetComponent<Button>();
        catcherButton.targetGraphic = catcherImage;
        catcherButton.transition = Selectable.Transition.None;
        catcherButton.onClick.AddListener(ForceCloseDetailImmediate);

        root.SetActive(false);
        detailRoot = root;
    }

    private void OpenDetail(string photoPath)
    {
        if (AlbumInputBlocked || selectionMode || detailRoot == null || detailPhotoRoot == null)
        {
            return;
        }

        detailOpening = StartCoroutine(OpenDetailRoutine(photoPath));
    }

    private IEnumerator OpenDetailRoutine(string photoPath)
    {
        isOpeningDetail = true;

        if (detailRoot != null)
        {
            detailRoot.SetActive(false);
        }

        ClearDetailBackground();

        // Capture the album frame before the detail overlay is activated, so the
        // blurred background really is the album page and its photos.
        yield return new WaitForEndOfFrame();
        ApplyBlurredBackground();
        yield return null;

        if (detailPhotoInstance != null)
        {
            Destroy(detailPhotoInstance);
            detailPhotoInstance = null;
        }

        detailPhotoInstance = CreatePhotoSlot(
            detailPhotoRoot,
            wrapperTemplate,
            new Vector2(DetailSize, DetailSize),
            Vector2.zero,
            photoPath,
            false,
            null);

        detailRoot.SetActive(true);
        detailRoot.transform.SetAsLastSibling();

        if (imageCancelButton != null)
        {
            imageCancelButton.SetActive(true);
        }

        if (detailCanvasGroup != null)
        {
            detailCanvasGroup.alpha = 1f;
            detailCanvasGroup.interactable = true;
            detailCanvasGroup.blocksRaycasts = true;
        }

        SetBackdropAlpha(0f);

        if (detailPhotoRoot != null)
        {
            detailPhotoRoot.localScale = Vector3.one * 0.9f;
        }

        const float duration = 0.26f;
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);

            SetBackdropAlpha(eased);

            if (detailPhotoRoot != null)
            {
                detailPhotoRoot.localScale = Vector3.one *
                    Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(progress));
            }

            yield return null;
        }

        SetBackdropAlpha(1f);

        if (detailCanvasGroup != null)
        {
            detailCanvasGroup.alpha = 1f;
            detailCanvasGroup.interactable = true;
            detailCanvasGroup.blocksRaycasts = true;
        }

        if (detailPhotoRoot != null)
        {
            detailPhotoRoot.localScale = Vector3.one;
        }

        isOpeningDetail = false;
        detailOpening = null;

        if (closeRequestedDuringOpen)
        {
            closeRequestedDuringOpen = false;
            StartCoroutine(CloseDetailRoutine());
        }
    }

    private void Update()
    {
        UpdateBackHint();
        if (AlbumInputBlocked)
        {
            return;
        }

        HandleSelectionInput();
        HandleAlbumScroll();
        HandleAlbumPhotoClick();
    }

    private void UpdateBackHint()
    {
        bool show = !isReturningToGame && !AlbumInputBlocked && albumBoard != null &&
                    TutorialDialogueIntro.WaitingForBoardReturn;
        if (!show && !backHintActive)
        {
            return;
        }

        if (show && !backHintActive)
        {
            backHintStartedAt = Time.unscaledTime;
        }
        backHintActive = show;

        if (backVisuals != null)
        {
            float alpha = show ? TutorialTip.PulseAlpha(backHintStartedAt) : 1f;
            foreach (CanvasGroup visual in backVisuals)
            {
                visual.alpha = alpha;
            }
        }
    }

    private void HandleSelectionInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ClearSelection();
            SetSelectionMode(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.S))
        {
            SetSelectionMode(true);
        }

        if (Input.GetKeyDown(KeyCode.E) && albumBoard != null && selectedEntries.Count > 0)
        {
            foreach (AlbumPhotoEntry entry in selectedEntries)
            {
                albumBoard.PinPhoto(entry.Path);
            }

            ClearSelection();
            SetSelectionMode(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.D) && selectedEntries.Count > 0)
        {
            DeleteSelectedPhotos();
            return;
        }

    }

    private void ToggleSelectionMode()
    {
        if (AlbumInputBlocked)
        {
            return;
        }

        if (selectionMode)
        {
            SetSelectionMode(false);
            return;
        }

        ClearSelection();
        SetSelectionMode(true);
    }

    private void SetSelectionMode(bool active)
    {
        selectionMode = active;
    }

    private void ToggleSelection(AlbumPhotoEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        entry.Selected = !entry.Selected;

        if (entry.Selected)
        {
            if (!selectedEntries.Contains(entry))
            {
                selectedEntries.Add(entry);
            }
        }
        else
        {
            selectedEntries.Remove(entry);
        }

        if (entry.SelectionHighlight != null)
        {
            entry.SelectionHighlight.SetActive(entry.Selected);
        }
    }

    private void ClearSelection()
    {
        foreach (AlbumPhotoEntry entry in selectedEntries)
        {
            if (entry == null)
            {
                continue;
            }

            entry.Selected = false;
            if (entry.SelectionHighlight != null)
            {
                entry.SelectionHighlight.SetActive(false);
            }
        }

        selectedEntries.Clear();
    }

    private void DeleteSelectedPhotos()
    {
        if (AlbumInputBlocked || selectedEntries.Count == 0)
        {
            return;
        }

        foreach (AlbumPhotoEntry entry in selectedEntries)
        {
            if (entry != null)
            {
                PhotoStorage.Delete(entry.Path);
                RemoveCachedTexture(entry.Path);
            }
        }

        selectedEntries.Clear();
        selectionMode = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void HandleAlbumScroll()
    {
        if (albumScrollContent == null || albumScrollMax <= 0f)
        {
            return;
        }

        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) < 0.01f)
        {
            return;
        }

        albumScrollOffset = Mathf.Clamp(
            albumScrollOffset - wheel * ScrollWheelStep,
            0f,
            albumScrollMax);

        albumScrollContent.anchoredPosition = new Vector2(
            albumScrollContent.anchoredPosition.x,
            albumScrollOffset);

        UpdateAlbumScrollbar();
    }

    private void UpdateAlbumScrollbar()
    {
        if (albumScrollViewport == null ||
            albumScrollContent == null ||
            albumScrollTrack == null ||
            albumScrollThumb == null)
        {
            return;
        }

        float trackHeight = albumScrollTrack.rect.height;
        float viewportHeight = albumScrollViewport.rect.height;
        float contentHeight = albumScrollContent.rect.height;
        float thumbHeight = contentHeight <= viewportHeight
            ? trackHeight
            : Mathf.Max(48f, trackHeight * viewportHeight / contentHeight);

        Vector2 thumbSize = albumScrollThumb.sizeDelta;
        thumbSize.y = thumbHeight;
        albumScrollThumb.sizeDelta = thumbSize;

        float top = trackHeight * 0.5f - thumbHeight * 0.5f;
        float progress = albumScrollMax <= 0f
            ? 0f
            : albumScrollOffset / albumScrollMax;

        albumScrollThumb.anchoredPosition = new Vector2(
            albumScrollThumb.anchoredPosition.x,
            Mathf.Lerp(top, -top, progress));
    }

    private void HandleAlbumPhotoClick()
    {
        if (isOpeningDetail || isClosingDetail || !Input.GetMouseButtonDown(0))
        {
            return;
        }

        Vector2 pointer = Input.mousePosition;

        if (albumScrollViewport != null &&
            !RectTransformUtility.RectangleContainsScreenPoint(albumScrollViewport, pointer, null))
        {
            return;
        }

        foreach (AlbumPhotoEntry entry in albumPhotoEntries)
        {
            if (entry.Rect == null || !entry.Rect.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (RectTransformUtility.RectangleContainsScreenPoint(entry.Rect, pointer, null))
            {
                if (selectionMode)
                {
                    ToggleSelection(entry);
                }
                else
                {
                    OpenDetail(entry.Path);
                }

                return;
            }
        }
    }

    private void ForceCloseDetailImmediate()
    {
        if (detailOpening != null)
        {
            StopCoroutine(detailOpening);
            detailOpening = null;
        }

        isOpeningDetail = false;
        isClosingDetail = false;
        closeRequestedDuringOpen = false;

        if (detailRoot != null)
        {
            detailRoot.SetActive(false);
        }

        if (imageCancelButton != null)
        {
            imageCancelButton.SetActive(false);
        }

        if (detailCanvasGroup != null)
        {
            detailCanvasGroup.alpha = 1f;
            detailCanvasGroup.interactable = false;
            detailCanvasGroup.blocksRaycasts = false;
        }

        if (detailPhotoRoot != null)
        {
            detailPhotoRoot.localScale = Vector3.one;
        }

        SetBackdropAlpha(0f);

        if (detailPhotoInstance != null)
        {
            Destroy(detailPhotoInstance);
            detailPhotoInstance = null;
        }

        ClearDetailBackground();
    }

    private void CloseDetail()
    {
        if (isClosingDetail)
        {
            return;
        }

        if (isOpeningDetail)
        {
            closeRequestedDuringOpen = true;
            return;
        }

        if (detailRoot == null || !detailRoot.activeSelf)
        {
            if (imageCancelButton != null)
            {
                imageCancelButton.SetActive(false);
            }

            if (detailPhotoInstance != null)
            {
                Destroy(detailPhotoInstance);
                detailPhotoInstance = null;
            }

            ClearDetailBackground();
            return;
        }

        StartCoroutine(CloseDetailRoutine());
    }

    private IEnumerator CloseDetailRoutine()
    {
        isClosingDetail = true;

        if (detailCanvasGroup != null)
        {
            detailCanvasGroup.alpha = 1f;
            detailCanvasGroup.interactable = false;
            detailCanvasGroup.blocksRaycasts = true;
        }

        const float duration = 0.16f;
        float timer = 0f;
        Vector3 startScale = detailPhotoRoot != null
            ? detailPhotoRoot.localScale
            : Vector3.one;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);

            SetBackdropAlpha(1f - eased);

            if (detailPhotoRoot != null)
            {
                detailPhotoRoot.localScale = Vector3.Lerp(startScale, Vector3.one * 0.94f, eased);
            }

            yield return null;
        }

        if (detailRoot != null)
        {
            detailRoot.SetActive(false);
        }

        if (imageCancelButton != null)
        {
            imageCancelButton.SetActive(false);
        }

        if (detailCanvasGroup != null)
        {
            detailCanvasGroup.alpha = 1f;
        }

        SetBackdropAlpha(0f);

        if (detailPhotoRoot != null)
        {
            detailPhotoRoot.localScale = Vector3.one;
        }

        if (detailPhotoInstance != null)
        {
            Destroy(detailPhotoInstance);
            detailPhotoInstance = null;
        }

        ClearDetailBackground();
        isClosingDetail = false;
    }

    private void SetBackdropAlpha(float alpha)
    {
        if (detailBackground != null)
        {
            Color color = detailBackground.color;
            color.a = alpha;
            detailBackground.color = color;
        }

        if (detailVignette != null)
        {
            Color color = detailVignette.color;
            color.a = alpha;
            detailVignette.color = color;
        }
    }

    private void ApplyBlurredBackground()
    {
        ClearDetailBackground();

        Texture2D blurred = CaptureBlurredAlbum();
        if (blurred == null)
        {
            if (detailBackground != null)
            {
                detailBackground.sprite = null;
                detailBackground.color = new Color(0.2f, 0.2f, 0.2f, 0.55f);
            }

            return;
        }

        detailBackgroundTexture = blurred;
        detailBackgroundSprite = Sprite.Create(
            blurred,
            new Rect(0f, 0f, blurred.width, blurred.height),
            new Vector2(0.5f, 0.5f),
            100f);

        if (detailBackground != null)
        {
            detailBackground.sprite = detailBackgroundSprite;
            detailBackground.color = Color.white;
            detailBackground.type = Image.Type.Simple;
            detailBackground.preserveAspect = false;
        }
    }

    private void ClearDetailBackground()
    {
        if (detailBackground != null)
        {
            detailBackground.sprite = null;
            detailBackground.color = new Color(0.2f, 0.2f, 0.2f, 0.55f);
        }

        if (detailBackgroundSprite != null)
        {
            Destroy(detailBackgroundSprite);
            detailBackgroundSprite = null;
        }

        if (detailBackgroundTexture != null)
        {
            Destroy(detailBackgroundTexture);
            detailBackgroundTexture = null;
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.1f;
        const float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    private static Sprite CreateVignetteSprite()
    {
        const int size = 256;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float normalizedY = ((y + 0.5f) / size) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float normalizedX = ((x + 0.5f) / size) * 2f - 1f;
                float edge = Mathf.Max(Mathf.Abs(normalizedX), Mathf.Abs(normalizedY));
                float alpha = Mathf.SmoothStep(0.5f, 1f, edge) * 0.45f;
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f);
    }

    private static Texture2D CaptureBlurredAlbum()
    {
        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
        if (screenshot == null)
        {
            return null;
        }

        Color32[] source;
        try
        {
            source = screenshot.GetPixels32();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("AlbumSceneController: screenshot was not readable. " + exception.Message);
            Destroy(screenshot);
            return null;
        }

        int sourceWidth = screenshot.width;
        int sourceHeight = screenshot.height;
        int width = Mathf.Max(1, sourceWidth / 4);
        int height = Mathf.Max(1, sourceHeight / 4);
        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int r = 0;
                int g = 0;
                int b = 0;
                int count = 0;

                for (int offsetY = 0; offsetY < 4; offsetY++)
                {
                    int sampleY = Mathf.Min(y * 4 + offsetY, sourceHeight - 1);
                    for (int offsetX = 0; offsetX < 4; offsetX++)
                    {
                        int sampleX = Mathf.Min(x * 4 + offsetX, sourceWidth - 1);
                        Color32 sample = source[sampleY * sourceWidth + sampleX];
                        r += sample.r;
                        g += sample.g;
                        b += sample.b;
                        count++;
                    }
                }

                pixels[y * width + x] = new Color32(
                    (byte)(r / count),
                    (byte)(g / count),
                    (byte)(b / count),
                    255);
            }
        }

        Texture2D small = new Texture2D(width, height, TextureFormat.RGBA32, false);
        small.SetPixels32(pixels);
        small.Apply();
        Destroy(screenshot);

        // About 30 screen pixels of Gaussian blur, applied at quarter resolution.
        GaussianBlur(small, 30f * width / Mathf.Max(1f, sourceWidth));
        small.filterMode = FilterMode.Bilinear;
        small.wrapMode = TextureWrapMode.Clamp;
        return small;
    }

    private static void GaussianBlur(Texture2D texture, float sigma)
    {
        if (sigma <= 0.01f)
        {
            return;
        }

        int radius = Mathf.Max(1, Mathf.CeilToInt(sigma * 3f));
        float[] kernel = new float[radius * 2 + 1];
        float kernelSum = 0f;

        for (int offset = -radius; offset <= radius; offset++)
        {
            float weight = Mathf.Exp(-(offset * offset) / (2f * sigma * sigma));
            kernel[offset + radius] = weight;
            kernelSum += weight;
        }

        for (int i = 0; i < kernel.Length; i++)
        {
            kernel[i] /= kernelSum;
        }

        int width = texture.width;
        int height = texture.height;
        Color32[] source = texture.GetPixels32();
        Color32[] horizontal = new Color32[source.Length];
        Color32[] result = new Color32[source.Length];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float r = 0f;
                float g = 0f;
                float b = 0f;

                for (int offset = -radius; offset <= radius; offset++)
                {
                    int sampleX = Mathf.Clamp(x + offset, 0, width - 1);
                    Color32 sample = source[y * width + sampleX];
                    float weight = kernel[offset + radius];
                    r += sample.r * weight;
                    g += sample.g * weight;
                    b += sample.b * weight;
                }

                horizontal[y * width + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                    255);
            }
        }

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                float r = 0f;
                float g = 0f;
                float b = 0f;

                for (int offset = -radius; offset <= radius; offset++)
                {
                    int sampleY = Mathf.Clamp(y + offset, 0, height - 1);
                    Color32 sample = horizontal[sampleY * width + x];
                    float weight = kernel[offset + radius];
                    r += sample.r * weight;
                    g += sample.g * weight;
                    b += sample.b * weight;
                }

                result[y * width + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                    255);
            }
        }

        texture.SetPixels32(result);
        texture.Apply();
    }

    private static Vector4 FindOpaqueBounds(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null || !sprite.texture.isReadable)
        {
            return WrapperFrameUv;
        }

        Texture2D texture = sprite.texture;
        int width = texture.width;
        int height = texture.height;
        Color32[] pixels = texture.GetPixels32();
        int minX = width;
        int maxX = -1;
        int minY = height;
        int maxY = -1;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a <= 10)
                {
                    continue;
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < minX || maxY < minY)
        {
            return WrapperFrameUv;
        }

        Rect spriteRect = sprite.rect;
        return new Vector4(
            Mathf.Clamp01((minX - spriteRect.x) / spriteRect.width),
            Mathf.Clamp01((minY - spriteRect.y) / spriteRect.height),
            Mathf.Clamp01((maxX + 1 - spriteRect.x) / spriteRect.width),
            Mathf.Clamp01((maxY + 1 - spriteRect.y) / spriteRect.height));
    }

    private static Vector4 FindTransparentWindow(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null || !sprite.texture.isReadable)
        {
            return WrapperInnerUv;
        }

        Texture2D texture = sprite.texture;
        int width = texture.width;
        int height = texture.height;
        Color32[] pixels = texture.GetPixels32();
        int centreX = width / 2;
        int centreY = height / 2;

        if (pixels[centreY * width + centreX].a > 10)
        {
            return WrapperInnerUv;
        }

        bool[] visited = new bool[width * height];
        Queue<int> queue = new Queue<int>();
        int start = centreY * width + centreX;
        visited[start] = true;
        queue.Enqueue(start);

        int minX = width;
        int maxX = -1;
        int minY = height;
        int maxY = -1;

        while (queue.Count > 0)
        {
            int index = queue.Dequeue();
            int x = index % width;
            int y = index / width;

            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;

            TryEnqueue(x - 1, y, width, height, pixels, visited, queue);
            TryEnqueue(x + 1, y, width, height, pixels, visited, queue);
            TryEnqueue(x, y - 1, width, height, pixels, visited, queue);
            TryEnqueue(x, y + 1, width, height, pixels, visited, queue);
        }

        if (maxX < minX || maxY < minY)
        {
            return WrapperInnerUv;
        }

        Rect spriteRect = sprite.rect;
        return new Vector4(
            Mathf.Clamp01((minX - spriteRect.x) / spriteRect.width),
            Mathf.Clamp01((minY - spriteRect.y) / spriteRect.height),
            Mathf.Clamp01((maxX + 1 - spriteRect.x) / spriteRect.width),
            Mathf.Clamp01((maxY + 1 - spriteRect.y) / spriteRect.height));
    }

    private static void TryEnqueue(
        int x,
        int y,
        int width,
        int height,
        Color32[] pixels,
        bool[] visited,
        Queue<int> queue)
    {
        if (x < 0 || x >= width || y < 0 || y >= height)
        {
            return;
        }

        int index = y * width + x;
        if (visited[index] || pixels[index].a > 10)
        {
            return;
        }

        visited[index] = true;
        queue.Enqueue(index);
    }

    internal static Texture2D LoadTexture(string path)
    {
        if (photoTextureCache.TryGetValue(path, out Texture2D cached) && cached != null)
        {
            return cached;
        }

        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (texture.LoadImage(bytes))
            {
                photoTextureCache[path] = texture;
                return texture;
            }

            Destroy(texture);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("AlbumSceneController: failed to load photo '" + path + "'. " + exception.Message);
        }

        return null;
    }

    public static IEnumerator PreloadPhotoTextures()
    {
        List<string> paths = PhotoStorage.GetPhotoPaths();
        foreach (string path in paths)
        {
            if (!photoTextureCache.ContainsKey(path))
            {
                LoadTexture(path);
                yield return null;
            }
        }
    }

    private static void RemoveCachedTexture(string path)
    {
        if (photoTextureCache.TryGetValue(path, out Texture2D texture))
        {
            photoTextureCache.Remove(path);
            if (texture != null)
            {
                Destroy(texture);
            }
        }
    }
}

/// <summary>
/// Adds AlbumSceneController when AlbumScene loads, without needing a scene edit.
/// </summary>
public static class AlbumSceneBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
    {
        if (scene.name != "AlbumScene")
        {
            return;
        }

        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        if (canvas != null && canvas.GetComponent<AlbumSceneController>() == null)
        {
            canvas.gameObject.AddComponent<AlbumSceneController>();
        }
    }
}
