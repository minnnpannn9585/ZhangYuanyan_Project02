using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Minimal GameScene controller for the current vertical slice.
/// It exposes a temporary return button. The real level-complete condition is
/// still undefined, so that button deliberately does NOT mark level 1 cleared;
/// it only returns to the level-select screen. When the real condition exists,
/// call <see cref="CompleteLevelAndReturn"/> from it.
/// Escape also returns without marking the level cleared.
/// </summary>
public class LevelSceneController : MonoBehaviour
{
    [SerializeField] private int levelNumber = 1;
    [SerializeField] private string levelSelectSceneName = LevelProgress.LevelSelectSceneName;
    [SerializeField] private string albumSceneName = "AlbumScene";
    [SerializeField] private string completeButtonText = "Complete Level";
    [SerializeField] private GameObject clueNoticePrefab;

    private Button completeButton;
    private TutorialDialogueIntro tutorial;
    private CameraPhotoController photoCamera;
    private bool isLeaving;

    private RectTransform folderPanel;
    private Vector2 folderTargetPosition;
    private Vector2 folderHiddenPosition;
    private GameObject folderClickCatcher;
    private FolderPageController folderPageController;
    private bool isFolderShown;
    private bool isFolderSliding;

    private void Start()
    {
        tutorial = GetComponent<TutorialDialogueIntro>();
        SceneFadeOverlay.PlayFadeIn(0.3f);
        ApplySelectedLevel();
        ConfigureAlbumButton();
        ConfigureFolderPanel();
        SetupOwnerListHover();
        CreateCompleteButton();
        InitializeResultFlow();
        InitializePropDrag();
        InitializeCamera();
        StartCoroutine(AlbumSceneController.PreloadPhotoTextures());
    }

    private void InitializeResultFlow()
    {
        if (folderPageController == null)
        {
            return;
        }

        LevelResultFlow flow = GetComponent<LevelResultFlow>();
        if (flow == null)
        {
            flow = gameObject.AddComponent<LevelResultFlow>();
        }

        flow.Initialize(folderPageController);
    }

    private void SetupOwnerListHover()
    {
        OwnerListHoverController controller = GetComponent<OwnerListHoverController>();
        if (controller == null)
        {
            controller = gameObject.AddComponent<OwnerListHoverController>();
        }

        controller.Initialize();
    }

    /// <summary>
    /// Emergency safe-mode cleanup: hide only the new feedback/selection
    /// objects, never a Canvas or an ancestor of the folder panel.
    /// The result flow stays disabled until these roots are confirmed.
    /// </summary>
    private void SafeHideResultOverlays()
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in all)
        {
            if (candidate == null ||
                candidate.GetComponent<Canvas>() != null ||
                candidate.GetComponent<LevelSceneController>() != null)
            {
                continue;
            }

            if (folderPanel != null &&
                (candidate == folderPanel || folderPanel.IsChildOf(candidate)))
            {
                continue;
            }

            string name = candidate.name.ToLowerInvariant()
                .Replace(" ", string.Empty)
                .Replace("-", string.Empty)
                .Replace("_", string.Empty);

            bool hide = name.Contains("selectionbox") ||
                        name.StartsWith("win1") ||
                        name.StartsWith("wrong1") ||
                        name.StartsWith("wrong2") ||
                        name.StartsWith("wrongchoose");

            if (!hide)
            {
                Image image = candidate.GetComponent<Image>();
                if (image != null && image.sprite != null)
                {
                    string sprite = image.sprite.name.ToLowerInvariant();
                    hide = sprite.Contains("win反馈") ||
                           sprite.Contains("错一次反馈") ||
                           sprite.Contains("错两次反馈") ||
                           sprite.Contains("物归原主选择框");
                }
            }

            if (hide)
            {
                candidate.gameObject.SetActive(false);
            }
        }
    }

    private void ApplySelectedLevel()
    {
        levelNumber = Mathf.Max(1, LevelProgress.SelectedLevel);

        for (int level = 1; level <= 5; level++)
        {
            Transform root = transform.Find("Level" + level + "Root");
            if (root != null)
            {
                root.gameObject.SetActive(level == levelNumber);
            }
        }
    }

    private void InitializePropDrag()
    {
        DragFoldScene dragFold = GetComponent<DragFoldScene>();
        if (dragFold == null)
        {
            dragFold = gameObject.AddComponent<DragFoldScene>();
        }

        dragFold.Initialize(clueNoticePrefab);
    }

    private void InitializeCamera()
    {
        photoCamera = GetComponent<CameraPhotoController>();
        if (photoCamera == null)
        {
            photoCamera = gameObject.AddComponent<CameraPhotoController>();
        }

        photoCamera.Initialize();
    }

    private void Update()
    {
        if (!isLeaving && !photoCamera.IsOpen && !TutorialInputShield.IsActive && Input.GetKeyDown(KeyCode.Escape))
        {
            ReturnToLevelSelect(false);
        }
    }

    public void CompleteLevelAndReturn()
    {
        ReturnToLevelSelect(true);
    }

    /// <summary>
    /// Temporary button path: return to the level select without granting a
    /// clear, because level 1's real success condition is not implemented yet.
    /// </summary>
    public void ReturnToLevelSelectWithoutCompleting()
    {
        ReturnToLevelSelect(false);
    }

    public void OpenAlbum()
    {
        if (isLeaving || (tutorial != null && !tutorial.CanOpenAlbum))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(albumSceneName) ||
            !Application.CanStreamedLevelBeLoaded(albumSceneName))
        {
            Debug.LogError(
                $"Scene '{albumSceneName}' is not available in Build Settings. " +
                "Add AlbumScene to the build settings list.");
            return;
        }

        isLeaving = true;
        tutorial?.OnAlbumOpened();

        // Short local fade-out, then load the album. The overlay belongs to
        // this scene and is destroyed with it, so it cannot block the album.
        SceneFadeOverlay.FadeOutAndLoad(albumSceneName, 0.2f);
    }

    private void ConfigureAlbumButton()
    {
        Transform album = transform.Find("Image Album");
        if (album == null)
        {
            Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Transform sceneTransform in transforms)
            {
                if (sceneTransform.name == "Image Album")
                {
                    album = sceneTransform;
                    break;
                }
            }
        }

        if (album == null)
        {
            Debug.LogWarning("GameScene: could not find the 'Image Album' UI object.");
            return;
        }

        Image albumImage = album.GetComponent<Image>();
        if (albumImage == null)
        {
            Debug.LogWarning("GameScene: 'Image Album' has no Image component.");
            return;
        }

        albumImage.raycastTarget = true;

        Button albumButton = album.GetComponent<Button>();
        if (albumButton == null)
        {
            albumButton = album.gameObject.AddComponent<Button>();
        }

        albumButton.targetGraphic = albumImage;
        albumButton.onClick.RemoveAllListeners();
        albumButton.onClick.AddListener(OpenAlbum);

        // The full-screen folder artwork is drawn above the album and would
        // otherwise absorb every click. Keep its visuals, let clicks through.
        DisableRaycastBlocker("Image file folder1");
    }

    private void DisableRaycastBlocker(string objectName)
    {
        Transform blocker = transform.Find(objectName);
        if (blocker == null)
        {
            return;
        }

        Image image = blocker.GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = false;
        }
    }

    private void ConfigureFolderPanel()
    {
        Transform folderTrigger = transform.Find("Image File Foder");
        Transform folder = transform.Find("Image file folder1");

        if (folderTrigger == null || folder == null)
        {
            Debug.LogWarning("GameScene: folder trigger or folder panel was not found.");
            return;
        }

        Image triggerImage = folderTrigger.GetComponent<Image>();
        if (triggerImage != null)
        {
            triggerImage.raycastTarget = true;
        }

        Button triggerButton = folderTrigger.GetComponent<Button>();
        if (triggerButton == null)
        {
            triggerButton = folderTrigger.gameObject.AddComponent<Button>();
        }

        triggerButton.targetGraphic = triggerImage;
        triggerButton.transition = Selectable.Transition.None;
        triggerButton.onClick.RemoveAllListeners();
        triggerButton.onClick.AddListener(ShowFolder);

        folderPanel = folder as RectTransform;
        if (folderPanel == null)
        {
            return;
        }

        Image folderImage = folder.GetComponent<Image>();
        if (folderImage != null)
        {
            // The folder artwork is a full-screen transparent image. Only its
            // opaque pixels should block clicks; transparent areas must fall
            // through to the close catcher so clicking outside closes it.
            bool alphaHitTest = SetupAlphaHitTest(folderImage);
            folderImage.raycastTarget = alphaHitTest;

            if (alphaHitTest)
            {
                Button folderBlocker = folder.GetComponent<Button>();
                if (folderBlocker == null)
                {
                    folderBlocker = folder.gameObject.AddComponent<Button>();
                }

                folderBlocker.targetGraphic = folderImage;
                folderBlocker.transition = Selectable.Transition.None;
                folderBlocker.onClick.RemoveAllListeners();
            }
        }

        // The folder is full-screen with transparent margins. Close only in
        // the four regions outside the folder artwork; nothing inside closes.
        Rect boardRect = GetFolderBoardLocalRect(folderPanel, folderImage);
        CreateFolderBoardBlocker(folderPanel, boardRect);

        // Remember the position the folder was placed at in the scene. Page
        // objects are collected/reparented while the folder is still here, so
        // they become children and slide off-screen with it.
        folderTargetPosition = folderPanel.anchoredPosition;
        folderPanel.gameObject.SetActive(true);

        FolderPageController pageController = folder.GetComponent<FolderPageController>();
        if (pageController == null)
        {
            pageController = folder.gameObject.AddComponent<FolderPageController>();
        }

        pageController.Initialize(folderPanel, tutorial);
        pageController.MiddleDetailDismissed += OnMiddleDetailDismissed;
        folderPageController = pageController;

        float offscreenOffset = Mathf.Max(2000f, Screen.width + 400f);
        folderHiddenPosition = new Vector2(
            folderTargetPosition.x + offscreenOffset,
            folderTargetPosition.y);
        folderPanel.anchoredPosition = folderHiddenPosition;

        CreateFolderOutsideClickAreas(folderPanel, boardRect);
        CreateFolderClickCatcher();

        // Keep the FILE FOLDER entry above the open folder and its close
        // areas so it can always toggle the folder closed again.
        folderTrigger.SetAsLastSibling();
        CreateFolderTriggerHitArea(folderTrigger);
        tutorial?.GuideFolderEntry(folderTrigger as RectTransform);
    }

    private void CreateFolderTriggerHitArea(Transform trigger)
    {
        if (trigger == null)
        {
            return;
        }

        GameObject hitObject = new GameObject(
            "FolderTriggerHit",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        hitObject.layer = 5;
        hitObject.transform.SetParent(trigger, false);
        hitObject.transform.SetAsLastSibling();

        RectTransform hitRect = hitObject.GetComponent<RectTransform>();
        hitRect.anchorMin = Vector2.zero;
        hitRect.anchorMax = Vector2.one;
        hitRect.offsetMin = Vector2.zero;
        hitRect.offsetMax = Vector2.zero;

        Image hitImage = hitObject.GetComponent<Image>();
        hitImage.color = new Color(1f, 1f, 1f, 0f);
        hitImage.raycastTarget = true;

        Button hitButton = hitObject.GetComponent<Button>();
        hitButton.targetGraphic = hitImage;
        hitButton.transition = Selectable.Transition.None;
        hitButton.onClick.RemoveAllListeners();
        hitButton.onClick.AddListener(ShowFolder);
    }

    private static readonly Rect FolderFallbackBoardRect =
        new Rect(100f, -504f, 789f, 992f);

    private static Rect GetFolderBoardLocalRect(RectTransform folder, Image folderImage)
    {
        Rect folderRect = folder != null ? folder.rect : new Rect(0f, 0f, 1920f, 1080f);
        if (folderImage == null || folderImage.sprite == null)
        {
            return FolderFallbackBoardRect;
        }

        Sprite sprite = folderImage.sprite;
        Texture2D texture = sprite.texture;
        if (texture == null || !texture.isReadable)
        {
            return FolderFallbackBoardRect;
        }

        Color32[] pixels = texture.GetPixels32();
        int minX = texture.width;
        int maxX = -1;
        int minY = texture.height;
        int maxY = -1;

        for (int y = 0; y < texture.height; y++)
        {
            for (int x = 0; x < texture.width; x++)
            {
                if (pixels[y * texture.width + x].a <= 10)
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
            return FolderFallbackBoardRect;
        }

        float u0 = Mathf.Clamp01((minX - sprite.rect.x) / sprite.rect.width);
        float v0 = Mathf.Clamp01((minY - sprite.rect.y) / sprite.rect.height);
        float u1 = Mathf.Clamp01((maxX + 1 - sprite.rect.x) / sprite.rect.width);
        float v1 = Mathf.Clamp01((maxY + 1 - sprite.rect.y) / sprite.rect.height);

        float xMin = Mathf.Lerp(folderRect.xMin, folderRect.xMax, u0);
        float xMax = Mathf.Lerp(folderRect.xMin, folderRect.xMax, u1);
        float yMin = Mathf.Lerp(folderRect.yMin, folderRect.yMax, v0);
        float yMax = Mathf.Lerp(folderRect.yMin, folderRect.yMax, v1);
        return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
    }

    private static void CreateFolderBoardBlocker(RectTransform folder, Rect boardRect)
    {
        if (folder == null || boardRect.width <= 1f || boardRect.height <= 1f)
        {
            return;
        }

        GameObject blockerObject = new GameObject(
            "FolderBoardBlocker",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        blockerObject.layer = 5;
        blockerObject.transform.SetParent(folder, false);
        blockerObject.transform.SetAsLastSibling();

        RectTransform blockerRect = blockerObject.GetComponent<RectTransform>();
        blockerRect.anchorMin = new Vector2(0.5f, 0.5f);
        blockerRect.anchorMax = new Vector2(0.5f, 0.5f);
        blockerRect.pivot = new Vector2(0.5f, 0.5f);
        blockerRect.anchoredPosition = boardRect.center;
        blockerRect.sizeDelta = boardRect.size;

        Image blockerImage = blockerObject.GetComponent<Image>();
        blockerImage.color = new Color(1f, 1f, 1f, 0f);
        blockerImage.raycastTarget = true;

        // A no-op button consumes clicks inside the board. The click catcher
        // underneath therefore only receives clicks outside the board.
        Button blockerButton = blockerObject.GetComponent<Button>();
        blockerButton.targetGraphic = blockerImage;
        blockerButton.transition = Selectable.Transition.None;
        blockerButton.onClick.RemoveAllListeners();
    }

    private void CreateFolderOutsideClickAreas(RectTransform folder, Rect boardRect)
    {
        Rect folderRect = folder.rect;
        float leftWidth = Mathf.Max(0f, boardRect.xMin - folderRect.xMin);
        float rightWidth = Mathf.Max(0f, folderRect.xMax - boardRect.xMax);
        float bottomHeight = Mathf.Max(0f, boardRect.yMin - folderRect.yMin);
        float topHeight = Mathf.Max(0f, folderRect.yMax - boardRect.yMax);

        CreateFolderCloseArea(folder, new Rect(
            folderRect.xMin, folderRect.yMin, leftWidth, folderRect.height), "FolderCloseLeft");
        CreateFolderCloseArea(folder, new Rect(
            boardRect.xMax, folderRect.yMin, rightWidth, folderRect.height), "FolderCloseRight");
        CreateFolderCloseArea(folder, new Rect(
            boardRect.xMin, folderRect.yMin, boardRect.width, bottomHeight), "FolderCloseBottom");
        CreateFolderCloseArea(folder, new Rect(
            boardRect.xMin, boardRect.yMax, boardRect.width, topHeight), "FolderCloseTop");
    }

    private void CreateFolderCloseArea(RectTransform folder, Rect area, string objectName)
    {        if (area.width <= 1f || area.height <= 1f)
        {
            return;
        }

        GameObject areaObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        areaObject.layer = 5;
        areaObject.transform.SetParent(folder, false);
        areaObject.transform.SetAsLastSibling();

        RectTransform areaRect = areaObject.GetComponent<RectTransform>();
        areaRect.anchorMin = new Vector2(0.5f, 0.5f);
        areaRect.anchorMax = new Vector2(0.5f, 0.5f);
        areaRect.pivot = new Vector2(0.5f, 0.5f);
        areaRect.anchoredPosition = area.center;
        areaRect.sizeDelta = area.size;

        Image areaImage = areaObject.GetComponent<Image>();
        areaImage.color = new Color(0f, 0f, 0f, 0f);
        areaImage.raycastTarget = true;

        Button areaButton = areaObject.GetComponent<Button>();
        areaButton.targetGraphic = areaImage;
        areaButton.transition = Selectable.Transition.None;
        areaButton.onClick.RemoveAllListeners();
        areaButton.onClick.AddListener(HideFolder);
    }

    private static bool SetupAlphaHitTest(Image image)
    {
        if (image == null || image.sprite == null)
        {
            return false;
        }

        Texture2D texture = image.sprite.texture;
        if (texture != null && texture.isReadable)
        {
            image.alphaHitTestMinimumThreshold = 0.1f;
            return true;
        }

        Debug.LogWarning(
            "GameScene: '" + image.sprite.name +
            "' needs Read/Write enabled so the folder only blocks on its opaque artwork.",
            image);
        return false;
    }

    private void CreateFolderClickCatcher()
    {
        GameObject catcherObject = new GameObject(
            "FolderClickCatcher",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));

        catcherObject.layer = 5;
        catcherObject.transform.SetParent(transform, false);
        catcherObject.transform.SetSiblingIndex(1);

        RectTransform catcherRect = catcherObject.GetComponent<RectTransform>();
        catcherRect.anchorMin = Vector2.zero;
        catcherRect.anchorMax = Vector2.one;
        catcherRect.offsetMin = Vector2.zero;
        catcherRect.offsetMax = Vector2.zero;

        Image catcherImage = catcherObject.GetComponent<Image>();
        catcherImage.color = new Color(0f, 0f, 0f, 0f);
        catcherImage.raycastTarget = true;

        Button catcherButton = catcherObject.GetComponent<Button>();
        catcherButton.targetGraphic = catcherImage;
        catcherButton.transition = Selectable.Transition.None;
        catcherButton.onClick.RemoveAllListeners();
        catcherButton.onClick.AddListener(HideFolder);

        catcherObject.SetActive(false);
        folderClickCatcher = catcherObject;
    }

    public void ShowFolder()
    {
        if (folderPanel == null || isFolderShown || isFolderSliding ||
            (tutorial != null && !tutorial.CanOpenFolder))
        {
            return;
        }

        isFolderSliding = true;
        if (tutorial?.BeginFolderTutorial() == true)
        {
            folderPageController.PrepareTutorialNavigation();
        }
        StartCoroutine(SlideFolderRoutine());
    }

    public void ToggleFolder()
    {
        if (folderPanel == null || isFolderSliding)
        {
            return;
        }

        bool folderOpen = isFolderShown ||
                          Vector2.Distance(folderPanel.anchoredPosition, folderTargetPosition) < 1f;

        if (folderOpen)
        {
            HideFolder();
        }
        else
        {
            ShowFolder();
        }
    }

    private IEnumerator SlideFolderRoutine()
    {
        Vector2 start = folderPanel.anchoredPosition;
        Vector2 end = folderTargetPosition;
        float duration = 0.6f;
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / duration);
            folderPanel.anchoredPosition = Vector2.LerpUnclamped(start, end, EaseOutBack(progress));
            yield return null;
        }

        folderPanel.anchoredPosition = end;
        isFolderSliding = false;
        isFolderShown = true;

        if (folderClickCatcher != null)
        {
            folderClickCatcher.SetActive(true);
        }
        tutorial?.OnFolderOpened(folderPageController.BackControl);
    }

    public void HideFolder()
    {
        if (folderPanel == null || isFolderSliding || (tutorial != null && !tutorial.CanCloseFolder))
        {
            return;
        }

        if (!isFolderShown)
        {
            // The panel may already be at its open position even if the state
            // flag was missed during a slide; allow it to close from there.
            if (Vector2.Distance(folderPanel.anchoredPosition, folderTargetPosition) > 1f)
            {
                return;
            }

            isFolderShown = true;
        }

        isFolderShown = false;
        isFolderSliding = true;

        if (folderClickCatcher != null)
        {
            folderClickCatcher.SetActive(false);
        }

        StartCoroutine(SlideFolderOutRoutine());
    }

    private void OnMiddleDetailDismissed()
    {
        if (tutorial?.FinishAfterMiddle() == true)
        {
            HideFolder();
        }
    }

    private IEnumerator SlideFolderOutRoutine()
    {
        Vector2 start = folderPanel.anchoredPosition;
        Vector2 end = folderHiddenPosition;
        float duration = 0.45f;
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / duration);
            folderPanel.anchoredPosition = Vector2.LerpUnclamped(start, end, EaseInBack(progress));
            yield return null;
        }

        folderPanel.anchoredPosition = end;
        isFolderSliding = false;
    }

    private static float EaseOutBack(float t)
    {
        // Small overshoot so the folder settles with a subtle pop.
        const float c1 = 0.8f;
        const float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    private static float EaseInBack(float t)
    {
        const float c1 = 0.8f;
        const float c3 = c1 + 1f;
        return c3 * t * t * t - c1 * t * t;
    }

    private void CreateCompleteButton()
    {
        if (completeButton != null)
        {
            return;
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = FindFirstObjectByType<Canvas>();
        }

        RectTransform canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        if (canvasRect == null)
        {
            return;
        }

        Transform existing = canvasRect.Find("CompleteLevelButton");
        GameObject buttonObject;
        if (existing != null)
        {
            buttonObject = existing.gameObject;
        }
        else
        {
            buttonObject = new GameObject(
                "CompleteLevelButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(canvasRect, false);
        }

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(1f, 1f);
        buttonRect.anchorMax = new Vector2(1f, 1f);
        buttonRect.pivot = new Vector2(1f, 1f);
        buttonRect.anchoredPosition = new Vector2(-36f, -36f);
        buttonRect.sizeDelta = new Vector2(292f, 82f);

        Image buttonImage = buttonObject.GetComponent<Image>();
        if (buttonImage == null)
        {
            buttonImage = buttonObject.AddComponent<Image>();
        }

        buttonImage.color = new Color(0.66f, 0.46f, 0.22f, 0.97f);

        completeButton = buttonObject.GetComponent<Button>();
        if (completeButton == null)
        {
            completeButton = buttonObject.AddComponent<Button>();
        }

        ColorBlock colors = completeButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.94f, 0.82f, 1f);
        colors.pressedColor = new Color(0.8f, 0.72f, 0.6f, 1f);
        colors.selectedColor = colors.highlightedColor;
        completeButton.colors = colors;
        completeButton.targetGraphic = buttonImage;
        completeButton.onClick.RemoveAllListeners();
        completeButton.onClick.AddListener(ReturnToLevelSelectWithoutCompleting);

        Transform labelTransform = buttonRect.Find("Text");
        GameObject labelObject;
        if (labelTransform != null)
        {
            labelObject = labelTransform.gameObject;
        }
        else
        {
            labelObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonRect, false);
        }

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Text label = labelObject.GetComponent<Text>();
        if (label == null)
        {
            label = labelObject.AddComponent<Text>();
        }

        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 28;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.99f, 0.95f, 0.86f, 1f);
        label.text = completeButtonText;
        label.raycastTarget = false;

        buttonObject.transform.SetAsLastSibling();
    }

    private void ReturnToLevelSelect(bool markCompleted)
    {
        if (isLeaving)
        {
            return;
        }

        isLeaving = true;

        if (markCompleted)
        {
            LevelProgress.MarkCompleted(levelNumber);
        }

        if (string.IsNullOrWhiteSpace(levelSelectSceneName) ||
            !Application.CanStreamedLevelBeLoaded(levelSelectSceneName))
        {
            Debug.LogError(
                $"Scene '{levelSelectSceneName}' is not available in Build Settings. " +
                "Add the level-select scene to the build settings list.");
            isLeaving = false;
            return;
        }

        SceneManager.LoadScene(levelSelectSceneName);
    }
}
