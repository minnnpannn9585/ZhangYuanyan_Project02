using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the ImageCamera viewfinder in GameScene.
/// The viewfinder shows a masked copy of the scene inside its window, so the
/// wheel only zooms what is seen through the camera, not the whole Canvas.
/// </summary>
public class CameraPhotoController : MonoBehaviour
{
    private const float MinZoom = 0.8f;
    private const float MaxZoom = 2.5f;
    private const float ZoomStep = 0.15f;
    private const float InnerInsetUv = 0.0025f;

    // Transparent inner window of 取景框18-1.png, measured from its alpha.
    private static readonly Vector4 ViewfinderInnerUv =
        new Vector4(0.03646f, 0.03704f, 0.96354f, 0.82963f);

    private Canvas canvas;
    private TutorialDialogueIntro tutorial;
    private RectTransform canvasRect;
    private RectTransform frameRect;
    private Image frameImage;
    private GameObject frame;

    private GameObject cameraIcon;
    private GameObject albumIcon;
    private GameObject folderTrigger;
    private GameObject folderPanel;
    private GameObject completeButton;
    private GameObject folderClickCatcher;

    private RectTransform viewfinderView;
    private RectTransform viewfinderZoomRoot;
    private RectTransform cameraBlackout;
    private readonly List<GameObject> captureUi = new List<GameObject>();
    private readonly List<bool> captureUiStates = new List<bool>();

    private bool initialized;
    private bool cameraActive;
    private bool isCapturing;
    private float zoom = 1f;

    private void Start()
    {
        Initialize();
    }

    public void Initialize()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;

        canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = GetComponentInParent<Canvas>();
        }

        canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        tutorial = canvas != null ? canvas.GetComponent<TutorialDialogueIntro>() : null;

        frame = FindUi("ImageCamera1");
        if (frame == null)
        {
            frame = FindUi("ImageCamera");
        }
        frameRect = frame != null ? frame.transform as RectTransform : null;
        frameImage = frame != null ? frame.GetComponent<Image>() : null;

        cameraIcon = FindUi("Image Camera");
        albumIcon = FindUi("Image Album");
        folderTrigger = FindUi("Image File Foder");
        folderPanel = FindUi("Image file folder1");
        completeButton = FindUi("CompleteLevelButton");
        folderClickCatcher = FindUi("FolderClickCatcher");

        if (frame != null)
        {
            MoveFrameBehindIcons();
            frame.SetActive(false);
        }

        if (frameImage != null)
        {
            frameImage.raycastTarget = false;
        }

        ConfigureCameraIcon();
        BuildViewfinderView();
    }

    private GameObject FindUi(string objectName)
    {
        if (canvasRect != null)
        {
            Transform direct = canvasRect.Find(objectName);
            if (direct != null)
            {
                return direct.gameObject;
            }
        }

        Transform[] transforms = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in transforms)
        {
            if (child.name == objectName)
            {
                return child.gameObject;
            }
        }

        return null;
    }

    private void MoveFrameBehindIcons()
    {
        if (frame == null)
        {
            return;
        }

        int index = int.MaxValue;
        index = MinSiblingIndex(index, albumIcon);
        index = MinSiblingIndex(index, cameraIcon);
        index = MinSiblingIndex(index, folderTrigger);

        if (index != int.MaxValue)
        {
            frame.transform.SetSiblingIndex(index);
        }
    }

    private static int MinSiblingIndex(int current, GameObject candidate)
    {
        if (candidate == null)
        {
            return current;
        }

        return Mathf.Min(current, candidate.transform.GetSiblingIndex());
    }

    private void ConfigureCameraIcon()
    {
        if (cameraIcon == null)
        {
            Debug.LogWarning("CameraPhotoController: 'Image Camera' icon was not found.");
            return;
        }

        Image iconImage = cameraIcon.GetComponent<Image>();
        if (iconImage != null)
        {
            iconImage.raycastTarget = true;
        }

        Button button = cameraIcon.GetComponent<Button>();
        if (button == null)
        {
            button = cameraIcon.AddComponent<Button>();
        }

        button.targetGraphic = iconImage;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(ToggleCameraMode);
    }

    private void CreateCameraBlackout(Vector2 innerCentre, float innerWidth, float innerHeight)
    {
        if (canvasRect == null || frame == null)
        {
            return;
        }

        GameObject root = new GameObject("CameraBlackout", typeof(RectTransform));
        root.transform.SetParent(canvasRect, false);
        root.transform.SetSiblingIndex(frame.transform.GetSiblingIndex());

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        float halfWidth = canvasRect.rect.width * 0.5f;
        float halfHeight = canvasRect.rect.height * 0.5f;
        float left = innerCentre.x - innerWidth * 0.5f;
        float right = innerCentre.x + innerWidth * 0.5f;
        float bottom = innerCentre.y - innerHeight * 0.5f;
        float top = innerCentre.y + innerHeight * 0.5f;

        CreateBlackoutQuad(rootRect, "Top",
            new Vector2(0f, (top + halfHeight) * 0.5f),
            new Vector2(canvasRect.rect.width, halfHeight - top));
        CreateBlackoutQuad(rootRect, "Bottom",
            new Vector2(0f, (bottom - halfHeight) * 0.5f),
            new Vector2(canvasRect.rect.width, bottom + halfHeight));
        CreateBlackoutQuad(rootRect, "Left",
            new Vector2((left - halfWidth) * 0.5f, innerCentre.y),
            new Vector2(left + halfWidth, innerHeight));
        CreateBlackoutQuad(rootRect, "Right",
            new Vector2((right + halfWidth) * 0.5f, innerCentre.y),
            new Vector2(halfWidth - right, innerHeight));

        cameraBlackout = rootRect;
        root.SetActive(false);
    }

    private static void CreateBlackoutQuad(
        RectTransform parent,
        string objectName,
        Vector2 centre,
        Vector2 size)
    {
        if (size.x <= 0f || size.y <= 0f)
        {
            return;
        }

        GameObject quad = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        quad.transform.SetParent(parent, false);

        RectTransform rect = quad.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = centre;
        rect.sizeDelta = size;

        Image image = quad.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
    }

    private void BuildViewfinderView()
    {
        if (canvasRect == null || frameRect == null)
        {
            return;
        }

        Rect localRect = frameRect.rect;
        float u0 = ViewfinderInnerUv.x;
        float v0 = ViewfinderInnerUv.y;
        float u1 = ViewfinderInnerUv.z;
        float v1 = ViewfinderInnerUv.w;

        float innerWidth = (u1 - u0) * localRect.width;
        float innerHeight = (v1 - v0) * localRect.height;

        Vector3 localCentre = new Vector3(
            Mathf.Lerp(localRect.xMin, localRect.xMax, (u0 + u1) * 0.5f),
            Mathf.Lerp(localRect.yMin, localRect.yMax, (v0 + v1) * 0.5f),
            0f);

        Vector3 worldCentre = frameRect.TransformPoint(localCentre);
        Vector3 canvasCentre = canvasRect.InverseTransformPoint(worldCentre);

        // The mask clips the copy to the transparent part of the viewfinder.
        GameObject viewObject = new GameObject(
            "ViewfinderView",
            typeof(RectTransform),
            typeof(RectMask2D));
        viewObject.transform.SetParent(canvasRect, false);
        viewObject.transform.SetSiblingIndex(frame.transform.GetSiblingIndex());

        viewfinderView = viewObject.GetComponent<RectTransform>();
        viewfinderView.anchorMin = new Vector2(0.5f, 0.5f);
        viewfinderView.anchorMax = new Vector2(0.5f, 0.5f);
        viewfinderView.pivot = new Vector2(0.5f, 0.5f);
        viewfinderView.sizeDelta = new Vector2(innerWidth, innerHeight);
        viewfinderView.anchoredPosition = new Vector2(canvasCentre.x, canvasCentre.y);
        viewObject.SetActive(false);

        // Full-canvas copy, positioned so its content lines up with the original
        // scene, with its pivot at the viewfinder centre so zoom stays anchored.
        GameObject zoomObject = new GameObject("ViewfinderZoomRoot", typeof(RectTransform));
        zoomObject.transform.SetParent(viewfinderView, false);

        viewfinderZoomRoot = zoomObject.GetComponent<RectTransform>();
        viewfinderZoomRoot.anchorMin = new Vector2(0.5f, 0.5f);
        viewfinderZoomRoot.anchorMax = new Vector2(0.5f, 0.5f);
        viewfinderZoomRoot.pivot = new Vector2(
            0.5f + canvasCentre.x / Mathf.Max(1f, canvasRect.rect.width),
            0.5f + canvasCentre.y / Mathf.Max(1f, canvasRect.rect.height));
        viewfinderZoomRoot.sizeDelta = canvasRect.rect.size;
        viewfinderZoomRoot.anchoredPosition = new Vector2(-canvasCentre.x, -canvasCentre.y);
        viewfinderZoomRoot.localScale = Vector3.one;

        List<Transform> content = new List<Transform>();
        for (int i = 0; i < canvasRect.childCount; i++)
        {
            Transform child = canvasRect.GetChild(i);
            if (child == viewObject.transform ||
                child == frame.transform ||
                IsUiObject(child.name))
            {
                continue;
            }

            content.Add(child);
        }

        foreach (Transform child in content)
        {
            GameObject copy = Instantiate(child.gameObject, viewfinderZoomRoot, false);
            copy.name = "ViewfinderCopy_" + child.name;
            copy.SetActive(child.gameObject.activeSelf);

            Graphic[] graphics = copy.GetComponentsInChildren<Graphic>(true);
            foreach (Graphic graphic in graphics)
            {
                graphic.raycastTarget = false;
            }

            Button[] buttons = copy.GetComponentsInChildren<Button>(true);
            foreach (Button button in buttons)
            {
                button.enabled = false;
            }
        }
    }

    private static bool IsUiObject(string objectName)
    {
        switch (objectName)
        {
            case "Image Album":
            case "Image Camera":
            case "Image File Foder":
            case "Image file folder1":
            case "ImageCamera":
            case "ImageCamera1":
            case "CompleteLevelButton":
            case "FolderClickCatcher":
            case "DialogueBox1":
            case "DialogueBox2":
            case "tip":
                return true;
            default:
                return false;
        }
    }

    private void ToggleCameraMode()
    {
        if (isCapturing || (tutorial != null && !tutorial.CanToggleCamera))
        {
            return;
        }

        if (cameraActive)
        {
            ExitCameraMode(true);
        }
        else
        {
            EnterCameraMode();
        }
    }

    public void EnterCameraMode()
    {
        if (cameraActive || isCapturing)
        {
            return;
        }

        cameraActive = true;
        zoom = 1f;

        if (viewfinderZoomRoot != null)
        {
            viewfinderZoomRoot.localScale = Vector3.one;
        }

        if (viewfinderView != null)
        {
            viewfinderView.gameObject.SetActive(true);
        }

        if (cameraBlackout != null)
        {
            cameraBlackout.gameObject.SetActive(true);
        }

        if (frame != null)
        {
            frame.SetActive(true);
        }

        tutorial?.OnCameraOpened();
    }

    public void ExitCameraMode()
    {
        ExitCameraMode(false);
    }

    private void ExitCameraMode(bool usedCameraButton)
    {
        if (!cameraActive || isCapturing)
        {
            return;
        }

        cameraActive = false;
        zoom = 1f;

        if (viewfinderZoomRoot != null)
        {
            viewfinderZoomRoot.localScale = Vector3.one;
        }

        if (viewfinderView != null)
        {
            viewfinderView.gameObject.SetActive(false);
        }

        if (cameraBlackout != null)
        {
            cameraBlackout.gameObject.SetActive(false);
        }

        if (frame != null)
        {
            frame.SetActive(false);
        }

        tutorial?.OnCameraClosed(usedCameraButton);
    }

    private void Update()
    {
        if (!cameraActive || isCapturing)
        {
            return;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            zoom = Mathf.Clamp(zoom + scroll * ZoomStep, MinZoom, MaxZoom);
            if (viewfinderZoomRoot != null)
            {
                viewfinderZoomRoot.localScale = Vector3.one * zoom;
            }
        }

        if (Input.GetMouseButtonDown(1))
        {
            ExitCameraMode();
            return;
        }

        if (Input.GetMouseButtonDown(0) && !IsPointerOverUi())
        {
            StartCoroutine(CaptureRoutine());
        }
    }

    private bool IsPointerOverUi()
    {
        Vector2 pointer = Input.mousePosition;
        return ContainsPointer(cameraIcon, pointer) ||
               ContainsPointer(albumIcon, pointer) ||
               ContainsPointer(folderTrigger, pointer) ||
               ContainsPointer(folderPanel, pointer) ||
               ContainsPointer(completeButton, pointer) ||
               ContainsPointer(folderClickCatcher, pointer);
    }

    private static bool ContainsPointer(GameObject ui, Vector2 pointer)
    {
        if (ui == null || !ui.activeInHierarchy)
        {
            return false;
        }

        RectTransform rect = ui.transform as RectTransform;
        if (rect == null)
        {
            return false;
        }

        return RectTransformUtility.RectangleContainsScreenPoint(rect, pointer, null);
    }

    private IEnumerator CaptureRoutine()
    {
        if (isCapturing)
        {
            yield break;
        }

        isCapturing = true;

        RectInt screenRect = GetViewfinderScreenRect();
        CacheAndHideForCapture();

        yield return new WaitForEndOfFrame();

        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
        Texture2D photo = CropScreenshot(screenshot, screenRect);

        if (screenshot != null)
        {
            Destroy(screenshot);
        }

        if (photo != null)
        {
            string path = PhotoStorage.Save(photo);
            if (!string.IsNullOrEmpty(path))
            {
                LevelRunState.RegisterPhoto(path);
                Debug.Log("CameraPhotoController: photo saved to " + path);
            }

            Destroy(photo);
        }

        RestoreCaptureUi();
        isCapturing = false;
    }

    private void CacheAndHideForCapture()
    {
        captureUi.Clear();
        captureUiStates.Clear();

        AddCaptureUi(frame);
        AddCaptureUi(cameraIcon);
        AddCaptureUi(albumIcon);
        AddCaptureUi(folderTrigger);
        AddCaptureUi(folderPanel);
        AddCaptureUi(completeButton);
        AddCaptureUi(folderClickCatcher);

        foreach (GameObject ui in captureUi)
        {
            if (ui != null)
            {
                ui.SetActive(false);
            }
        }
    }

    private void AddCaptureUi(GameObject ui)
    {
        if (ui == null)
        {
            return;
        }

        captureUi.Add(ui);
        captureUiStates.Add(ui.activeSelf);
    }

    private void RestoreCaptureUi()
    {
        for (int i = 0; i < captureUi.Count; i++)
        {
            if (captureUi[i] != null)
            {
                captureUi[i].SetActive(captureUiStates[i]);
            }
        }
    }

    private RectInt GetViewfinderScreenRect()
    {
        if (frameRect == null)
        {
            return new RectInt(0, 0, 0, 0);
        }

        float u0 = Mathf.Clamp01(ViewfinderInnerUv.x + InnerInsetUv);
        float v0 = Mathf.Clamp01(ViewfinderInnerUv.y + InnerInsetUv);
        float u1 = Mathf.Clamp01(ViewfinderInnerUv.z - InnerInsetUv);
        float v1 = Mathf.Clamp01(ViewfinderInnerUv.w - InnerInsetUv);

        Rect localRect = frameRect.rect;
        Vector3 bottomLeft = frameRect.TransformPoint(new Vector3(
            Mathf.Lerp(localRect.xMin, localRect.xMax, u0),
            Mathf.Lerp(localRect.yMin, localRect.yMax, v0),
            0f));
        Vector3 topRight = frameRect.TransformPoint(new Vector3(
            Mathf.Lerp(localRect.xMin, localRect.xMax, u1),
            Mathf.Lerp(localRect.yMin, localRect.yMax, v1),
            0f));

        Vector2 screenBottomLeft = RectTransformUtility.WorldToScreenPoint(null, bottomLeft);
        Vector2 screenTopRight = RectTransformUtility.WorldToScreenPoint(null, topRight);

        int x = Mathf.RoundToInt(Mathf.Min(screenBottomLeft.x, screenTopRight.x));
        int y = Mathf.RoundToInt(Mathf.Min(screenBottomLeft.y, screenTopRight.y));
        int width = Mathf.RoundToInt(Mathf.Abs(screenTopRight.x - screenBottomLeft.x));
        int height = Mathf.RoundToInt(Mathf.Abs(screenTopRight.y - screenBottomLeft.y));

        x = Mathf.Clamp(x, 0, Mathf.Max(0, Screen.width - 1));
        y = Mathf.Clamp(y, 0, Mathf.Max(0, Screen.height - 1));
        width = Mathf.Clamp(width, 0, Screen.width - x);
        height = Mathf.Clamp(height, 0, Screen.height - y);

        return new RectInt(x, y, width, height);
    }

    private static Texture2D CropScreenshot(Texture2D screenshot, RectInt screenRect)
    {
        if (screenshot == null || screenRect.width <= 0 || screenRect.height <= 0)
        {
            return null;
        }

        float scaleX = (float)screenshot.width / Mathf.Max(1, Screen.width);
        float scaleY = (float)screenshot.height / Mathf.Max(1, Screen.height);

        int x = Mathf.Clamp(Mathf.RoundToInt(screenRect.x * scaleX), 0, screenshot.width - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(screenRect.y * scaleY), 0, screenshot.height - 1);
        int width = Mathf.Clamp(
            Mathf.RoundToInt(screenRect.width * scaleX),
            1,
            screenshot.width - x);
        int height = Mathf.Clamp(
            Mathf.RoundToInt(screenRect.height * scaleY),
            1,
            screenshot.height - y);

        Texture2D photo = new Texture2D(width, height, TextureFormat.RGB24, false);
        photo.ReadPixels(new Rect(x, y, width, height), 0, 0);
        photo.Apply();
        return photo;
    }
}
