using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Configures the desk tools and navigation shared by every level.
/// </summary>
public class LevelSceneController : MonoBehaviour
{
    [SerializeField] private int levelNumber = 1;
    [SerializeField] private string levelSelectSceneName = LevelProgress.LevelSelectSceneName;
    [SerializeField] private string albumSceneName = "AlbumScene";
    [SerializeField] private GameObject clueNoticePrefab;

    private GameObject deskNavigation;
    private TutorialDialogueIntro tutorial;
    [SerializeField] private AudioSource cameraShutterSound;
    [SerializeField] private AudioSource folderPageSound;
    [SerializeField] private AudioSource deskBackSound;
    [SerializeField] private AudioSource toolOpenSound;
    [SerializeField] private AudioSource toolCloseSound;
    [SerializeField] private AudioSource winSound;
    [SerializeField] private AudioSource wrong1Sound;
    [SerializeField] private AudioSource wrong2Sound;
    [SerializeField] private AudioSource wrongChoiceHover;
    [SerializeField] private AudioSource wrongChoiceClick;
    [SerializeField] private AudioSource ownerListSound;
    [SerializeField] private DragFoldScene.Sounds propSounds = new DragFoldScene.Sounds();
    private CameraPhotoController photoCamera;
    private bool isLeaving;

    private RectTransform folderPanel;
    private Vector2 folderTargetPosition;
    private Vector2 folderHiddenPosition;
    private GameObject folderClickCatcher;
    private FolderPageController folderPageController;
    private bool isFolderShown;
    private bool isFolderSliding;
    private bool cameraInUse;
    private Image albumTool;
    private Image cameraTool;
    private Image folderTool;
    private Color albumColor;
    private Color cameraColor;
    private Color folderColor;

    internal bool IsFolderInUse => isFolderShown || isFolderSliding;
    private bool CanLeaveDesk => !isLeaving && !cameraInUse && !IsFolderInUse &&
        tutorial?.IsDialogueVisible != true && !TutorialInputShield.IsActive;

    private void Start()
    {
        tutorial = GetComponent<TutorialDialogueIntro>();
        albumTool = transform.Find("Image Album")?.GetComponent<Image>();
        cameraTool = transform.Find("Image Camera")?.GetComponent<Image>();
        folderTool = transform.Find("Image File Foder")?.GetComponent<Image>();
        AnchorDeskToolToLeft(albumTool);
        AnchorDeskToolToLeft(cameraTool);
        AnchorDeskToolToLeft(folderTool);
        if (albumTool != null) albumColor = albumTool.color;
        if (cameraTool != null) cameraColor = cameraTool.color;
        if (folderTool != null) folderColor = folderTool.color;
        SceneFadeOverlay.PlayFadeIn(0.3f);
        ApplySelectedLevel();
        ConfigureAlbumButton();
        ConfigureFolderPanel();
        SetupOwnerListHover();
        CreateDeskNavigation();
        InitializeResultFlow();
        InitializePropDrag();
        InitializeCamera();
        tutorial?.BringDialogueToFront();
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

        flow.WinSound = winSound;
        flow.Wrong1Sound = wrong1Sound;
        flow.Wrong2Sound = wrong2Sound;
        flow.WrongChoiceHover = wrongChoiceHover;
        flow.WrongChoiceClick = wrongChoiceClick;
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

        dragFold.Initialize(clueNoticePrefab, propSounds);
    }

    private void InitializeCamera()
    {
        photoCamera = GetComponent<CameraPhotoController>();
        if (photoCamera == null)
        {
            photoCamera = gameObject.AddComponent<CameraPhotoController>();
        }

        photoCamera.ShutterSound = cameraShutterSound;
        photoCamera.Initialize();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            ReturnToLevelSelectWithoutCompleting();
    }

    private void LateUpdate()
    {
        if (folderTool != null)
            folderTool.enabled = tutorial?.IsDialogueVisible != true;
    }

    public void CompleteLevelAndReturn()
    {
        ReturnToLevelSelect(true);
    }

    public void ReturnToLevelSelectWithoutCompleting()
    {
        if (CanLeaveDesk)
        {
            deskBackSound?.Play();
            ReturnToLevelSelect(false);
        }
    }

    public void OpenAlbum()
    {
        if (isLeaving || cameraInUse || IsFolderInUse || (tutorial != null && !tutorial.CanOpenAlbum))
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
        GetComponent<DragFoldScene>()?.SaveDesk();
        tutorial?.OnAlbumOpened();
        toolOpenSound?.Play();

        // Short local fade-out, then load the album. The overlay belongs to
        // this scene and is destroyed with it, so it cannot block the album.
        SceneFadeOverlay.FadeOutAndLoad(albumSceneName, 0.2f);
    }

    internal void SetCameraMode(bool active)
    {
        cameraInUse = active;
        (active ? toolOpenSound : toolCloseSound)?.Play();
        deskNavigation?.SetActive(!active);
        RefreshToolIcons();
    }

    private void RefreshToolIcons()
    {
        SetToolDim(albumTool, albumColor, cameraInUse || IsFolderInUse);
        SetToolDim(cameraTool, cameraColor, IsFolderInUse);
        SetToolDim(folderTool, folderColor, cameraInUse);
    }

    private static void SetToolDim(Image icon, Color color, bool dim)
    {
        if (icon == null)
            return;

        if (dim)
            color.a *= 0.45f;
        icon.color = color;
    }

    private static void AnchorDeskToolToLeft(Image icon)
    {
        if (icon == null)
            return;

        RectTransform rect = icon.rectTransform;
        Vector2 min = rect.anchorMin;
        Vector2 max = rect.anchorMax;
        if (min.x != 0.5f || max.x != 0.5f)
            return;

        // Keep the authored position at the 1920px reference width.
        Vector2 position = rect.anchoredPosition;
        rect.anchorMin = new Vector2(0f, min.y);
        rect.anchorMax = new Vector2(0f, max.y);
        rect.anchoredPosition = position + Vector2.right * 960f;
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
            folderTrigger.gameObject.SetActive(true);
            triggerImage.enabled = true;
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
        triggerButton.onClick.AddListener(ToggleFolder);

        folderPanel = folder as RectTransform;
        if (folderPanel == null)
        {
            return;
        }

        Image folderImage = folder.GetComponent<Image>();
        if (folderImage != null)
        {
            // The folder artwork is a full-screen transparent image. Only its
            // opaque pixels should catch input before the modal background.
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

        pageController.PageTurnSound = folderPageSound;
        pageController.OwnerListSound = ownerListSound;
        pageController.BackSound = deskBackSound;
        pageController.Initialize(folderPanel, tutorial);
        pageController.MiddleDetailDismissed += OnMiddleDetailDismissed;
        folderPageController = pageController;

        float offscreenOffset = Mathf.Max(2000f, Screen.width + 400f);
        folderHiddenPosition = new Vector2(
            folderTargetPosition.x + offscreenOffset,
            folderTargetPosition.y);
        folderPanel.anchoredPosition = folderHiddenPosition;

        CreateFolderClickCatcher();

        // Keep the FILE FOLDER entry above the open folder and its input blocker.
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
        hitButton.onClick.AddListener(ToggleFolder);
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

        // A no-op button consumes clicks on the board around its controls.
        Button blockerButton = blockerObject.GetComponent<Button>();
        blockerButton.targetGraphic = blockerImage;
        blockerButton.transition = Selectable.Transition.None;
        blockerButton.onClick.RemoveAllListeners();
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
            "Folder Input Blocker",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        catcherObject.layer = 5;
        catcherObject.transform.SetParent(transform, false);
        catcherObject.transform.SetSiblingIndex(folderPanel.GetSiblingIndex());

        RectTransform catcherRect = catcherObject.GetComponent<RectTransform>();
        catcherRect.anchorMin = Vector2.zero;
        catcherRect.anchorMax = Vector2.one;
        catcherRect.offsetMin = Vector2.zero;
        catcherRect.offsetMax = Vector2.zero;

        Image catcherImage = catcherObject.GetComponent<Image>();
        catcherImage.color = new Color(0f, 0f, 0f, 0f);
        catcherImage.raycastTarget = true;

        catcherObject.SetActive(false);
        folderClickCatcher = catcherObject;
    }

    public void ShowFolder()
    {
        if (folderPanel == null || isFolderShown || isFolderSliding || cameraInUse ||
            (tutorial != null && !tutorial.CanOpenFolder))
        {
            return;
        }

        isFolderSliding = true;
        folderClickCatcher?.SetActive(true);
        toolOpenSound?.Play();
        RefreshToolIcons();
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

        toolCloseSound?.Play();
        StartCoroutine(SlideFolderOutRoutine());
    }

    private void OnMiddleDetailDismissed()
    {
        tutorial?.FinishAfterMiddle();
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
        folderClickCatcher?.SetActive(false);
        RefreshToolIcons();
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

    private void CreateDeskNavigation()
    {
        Sprite artwork = Resources.Load<Sprite>("DeskNavigation");
        if (artwork == null)
            return;

        var bar = new GameObject("Desk Navigation", typeof(RectTransform), typeof(Image));
        bar.layer = gameObject.layer;
        var rect = (RectTransform)bar.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(0f, 36f);
        rect.sizeDelta = new Vector2(204f, 70f);

        Image image = bar.GetComponent<Image>();
        image.sprite = artwork;
        image.raycastTarget = false;
        deskNavigation = bar;
        CreateDeskNavigationButton(rect, "Back to Level Select", 0f, ReturnToLevelSelectWithoutCompleting);
        CreateDeskNavigationButton(rect, "Back to Main Menu", 0.5f, ReturnToMainMenu);
    }

    private static void CreateDeskNavigationButton(RectTransform parent, string name, float left,
        UnityEngine.Events.UnityAction action)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        item.layer = parent.gameObject.layer;
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left, 0f);
        rect.anchorMax = new Vector2(left + 0.5f, 1f);
        rect.offsetMin = new Vector2(5f, 5f);
        rect.offsetMax = new Vector2(-5f, -5f);

        var button = item.GetComponent<Button>();
        button.targetGraphic = item.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.clear;
        colors.highlightedColor = new Color(1f, 0.9f, 0.75f, 0.12f);
        colors.pressedColor = new Color(0f, 0f, 0f, 0.27f);
        colors.selectedColor = colors.highlightedColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(action);
    }

    private void ReturnToMainMenu()
    {
        if (!CanLeaveDesk || !Application.CanStreamedLevelBeLoaded(StartMenu.MenuSceneName))
            return;

        isLeaving = true;
        deskBackSound?.Play();
        GetComponent<DragFoldScene>()?.SaveDesk();
        SceneFadeOverlay.FadeOutAndLoad(StartMenu.MenuSceneName, 0.2f);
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
        GetComponent<DragFoldScene>()?.SaveDesk();

        if (string.IsNullOrWhiteSpace(levelSelectSceneName) ||
            !Application.CanStreamedLevelBeLoaded(levelSelectSceneName))
        {
            Debug.LogError(
                $"Scene '{levelSelectSceneName}' is not available in Build Settings. " +
                "Add the level-select scene to the build settings list.");
            isLeaving = false;
            return;
        }

        SceneFade.LoadScene(levelSelectSceneName, 0f, 0f);
    }
}
