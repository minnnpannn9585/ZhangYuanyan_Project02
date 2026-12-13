using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

public class CameraPhotoController : MonoBehaviour
{
    private const float ZoomStep = 0.15f;
    private const float MaxZoom = 2.5f;
    // Transparent window in the frame sprite, in bottom-left UV coordinates.
    private static readonly Vector2 WindowMin = new Vector2(0.03646f, 0.17037f);
    private static readonly Vector2 WindowMax = new Vector2(0.96354f, 0.96296f);
    // Green guides in desk-art UV coordinates, inset above the bottom molding.
    private static readonly Rect PhotoArea = Rect.MinMaxRect(0.096f, 0.04f, 0.863f, 0.70f);

    private readonly List<(Graphic source, Graphic preview)> deskGraphics = new List<(Graphic, Graphic)>();
    private readonly List<(Image icon, int index)> modeControls = new List<(Image, int)>();
    private RectTransform canvasRect;
    private RectTransform lowerDesk;
    private Image background;
    private Image cameraIcon;
    private Image folderIcon;
    private TutorialDialogueIntro tutorial;
    private LevelSceneController levelScene;
    private RectTransform overlay;
    private RectTransform layout;
    private RectTransform window;
    private RectTransform zoomRoot;
    private Image frameArtwork;
    private CanvasGroup sideControls;
    private float zoom;
    private Vector2 focus;
    private Vector2 previousPanPointer;
    private bool isPanning;
    private bool isCapturing;

    public bool IsOpen => overlay != null && overlay.gameObject.activeSelf;

    private void Start()
    {
        Initialize();
    }

    public void Initialize()
    {
        if (overlay != null)
            return;

        canvasRect = (RectTransform)transform;
        var frame = (canvasRect.Find("ImageCamera1") ?? canvasRect.Find("ImageCamera")) as RectTransform;
        cameraIcon = canvasRect.Find("Image Camera")?.GetComponent<Image>();
        folderIcon = canvasRect.Find("Image File Foder")?.GetComponent<Image>();
        background = canvasRect.Find("Image背景")?.GetComponent<Image>();
        lowerDesk = GetComponent<DragFoldScene>()?.LowerDesk;
        tutorial = GetComponent<TutorialDialogueIntro>();
        levelScene = GetComponent<LevelSceneController>();
        if (frame == null || cameraIcon == null || background == null || lowerDesk == null)
            return;

        // Keep desk objects and navigation underneath the viewfinder from receiving input.
        overlay = CreateRect("CameraMode", canvasRect);
        Stretch(overlay);
        overlay.gameObject.SetActive(false);
        overlay.gameObject.AddComponent<Image>().color = Color.clear;

        layout = CreateRect("CameraLayout", overlay);
        layout.sizeDelta = background.rectTransform.rect.size;
        frame.SetParent(layout, false);
        frame.gameObject.SetActive(true);

        window = CreateRect("ViewfinderWindow", frame);
        window.anchorMin = WindowMin;
        window.anchorMax = WindowMax;
        window.offsetMin = window.offsetMax = Vector2.zero;
        window.gameObject.AddComponent<RectMask2D>();
        zoomRoot = CreateRect("DeskPreview", window);
        zoomRoot.sizeDelta = Vector2.zero;

        AddDeskImage(background);
        foreach (Graphic item in lowerDesk.GetComponentsInChildren<Graphic>(true))
        {
            if (item is Image image)
                AddDeskImage(image);
            else if (item is Text text)
                AddDeskText(text);
        }

        // Draw the reticle above the live desk, independently of the photo.
        Image original = frame.GetComponent<Image>();
        frameArtwork = CreateImage(original, frame);
        Stretch(frameArtwork.rectTransform);
        original.enabled = false;
        CreateShutter(frame);

        RectTransform side = CreateRect("Camera Side Icons", overlay);
        Stretch(side);
        sideControls = side.gameObject.AddComponent<CanvasGroup>();
        sideControls.blocksRaycasts = false;

        cameraIcon.raycastTarget = true;
        cameraIcon.alphaHitTestMinimumThreshold = 0.05f;
        Button toggle = cameraIcon.GetComponent<Button>();
        if (toggle == null)
            toggle = cameraIcon.gameObject.AddComponent<Button>();
        toggle.targetGraphic = cameraIcon;
        toggle.navigation = new Navigation { mode = Navigation.Mode.None };
        toggle.onClick.AddListener(ToggleCameraMode);
    }

    private void CreateShutter(RectTransform frame)
    {
        RectTransform rect = CreateRect("Camera Shutter", frame);
        rect.anchorMin = rect.anchorMax = new Vector2(0.516f, 0.073f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(120f, 49f);
        var artwork = rect.gameObject.AddComponent<CameraShutterGraphic>();
        artwork.color = Color.white;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = artwork;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(TakePhoto);
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Image CreateImage(Image source, RectTransform parent)
    {
        Image image = CreateRect(source.name, parent).gameObject.AddComponent<Image>();
        image.sprite = source.overrideSprite;
        image.type = source.type;
        image.color = source.color;
        image.material = source.material;
        image.preserveAspect = source.preserveAspect;
        image.raycastTarget = false;
        return image;
    }

    private void AddDeskImage(Image source)
    {
        deskGraphics.Add((source, CreateImage(source, zoomRoot)));
    }

    private void AddDeskText(Text source)
    {
        Text preview = CreateRect(source.name, zoomRoot).gameObject.AddComponent<Text>();
        preview.font = source.font;
        preview.fontStyle = source.fontStyle;
        preview.fontSize = source.fontSize;
        preview.alignment = source.alignment;
        preview.horizontalOverflow = source.horizontalOverflow;
        preview.verticalOverflow = source.verticalOverflow;
        preview.resizeTextForBestFit = source.resizeTextForBestFit;
        preview.resizeTextMinSize = source.resizeTextMinSize;
        preview.resizeTextMaxSize = source.resizeTextMaxSize;
        preview.text = source.text;
        preview.raycastTarget = false;
        deskGraphics.Add((source, preview));
    }

    private void ToggleCameraMode()
    {
        if (isCapturing || (tutorial != null && !tutorial.CanToggleCamera) ||
            (!IsOpen && levelScene != null && levelScene.IsFolderInUse))
            return;

        if (IsOpen)
        {
            isPanning = false;
            foreach (var entry in modeControls)
            {
                entry.icon.transform.SetParent(canvasRect, false);
                entry.icon.transform.SetSiblingIndex(entry.index);
            }
            modeControls.Clear();
            overlay.gameObject.SetActive(false);
            levelScene?.SetCameraMode(false);
            tutorial?.OnCameraClosed();
            return;
        }

        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        RememberControl(cameraIcon);
        RememberControl(canvasRect.Find("Image Album")?.GetComponent<Image>());
        RememberControl(folderIcon);
        RememberControl(canvasRect.Find("Image Display Board")?.GetComponent<Image>());
        modeControls.Sort((left, right) => left.index.CompareTo(right.index));
        foreach (var entry in modeControls)
            entry.icon.transform.SetParent(entry.icon == cameraIcon ? overlay : sideControls.transform, false);
        cameraIcon.transform.SetAsLastSibling();
        FitLayoutToCanvas();
        zoom = 1f / layout.localScale.x;
        focus = canvasRect.InverseTransformPoint(window.TransformPoint(window.rect.center));
        UpdatePreview(0f);
        levelScene?.SetCameraMode(true);
        tutorial?.OnCameraOpened();
    }

    private void RememberControl(Image icon)
    {
        if (icon != null)
            modeControls.Add((icon, icon.transform.GetSiblingIndex()));
    }

    private void LateUpdate()
    {
        if (!IsOpen || isCapturing)
            return;

        FitLayoutToCanvas();
        Vector2 pan = Vector2.zero;
        if (Input.GetMouseButton(2))
        {
            Vector2 pointer = Input.mousePosition;
            if (isPanning && !Input.GetMouseButtonDown(2))
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(window, previousPanPointer, null, out Vector2 previous);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(window, pointer, null, out Vector2 current);
                pan = current - previous;
            }

            previousPanPointer = pointer;
            isPanning = true;
        }
        else
        {
            isPanning = false;
        }

        UpdatePreview(Input.mouseScrollDelta.y, pan);
    }

    private Rect BoundsInCanvas(RectTransform rect)
    {
        Vector2 min = canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
        Vector2 max = canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Rect GetDeskBounds()
    {
        Rect art = BoundsInCanvas(background.rectTransform);
        Rect mask = BoundsInCanvas(lowerDesk);
        Vector2 min = art.min + Vector2.Scale(art.size, PhotoArea.min);
        Vector2 max = art.min + Vector2.Scale(art.size, PhotoArea.max);
        float iconEdge = VisibleRightEdge(cameraIcon);
        if (folderIcon != null)
            iconEdge = Mathf.Max(iconEdge, VisibleRightEdge(folderIcon));

        return Rect.MinMaxRect(Mathf.Max(min.x, mask.xMin, iconEdge), Mathf.Max(min.y, mask.yMin),
            Mathf.Min(max.x, mask.xMax), Mathf.Min(max.y, mask.yMax));
    }

    private float VisibleRightEdge(Image icon)
    {
        RectTransform rect = icon.rectTransform;
        Sprite sprite = icon.overrideSprite;
        float right = rect.rect.xMax;
        if (sprite != null)
            right -= rect.rect.width * DataUtility.GetPadding(sprite).z / sprite.rect.width;

        return canvasRect.InverseTransformPoint(rect.TransformPoint(new Vector2(right, 0f))).x;
    }

    private void FitLayoutToCanvas()
    {
        Vector2 screen = canvasRect.rect.size;
        Vector2 design = layout.rect.size;
        layout.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(screen.x / design.x, screen.y / design.y));
    }

    private void UpdatePreview(float scroll, Vector2 pan = default)
    {
        Rect desk = GetDeskBounds();
        Vector2 size = window.rect.size;
        float minZoom = Mathf.Max(size.x / desk.width, size.y / desk.height);
        zoom = Mathf.Clamp(zoom + scroll * ZoomStep, minZoom, Mathf.Max(minZoom, MaxZoom));
        // The focus is the desk point under the fixed reticle at the window center.
        focus -= pan / zoom;
        Vector2 half = Vector2.Min(size * (0.5f / zoom), desk.size * 0.5f);
        focus = new Vector2(
            Mathf.Clamp(focus.x, desk.xMin + half.x, desk.xMax - half.x),
            Mathf.Clamp(focus.y, desk.yMin + half.y, desk.yMax - half.y));
        zoomRoot.localScale = Vector3.one * zoom;
        zoomRoot.anchoredPosition = -focus * zoom;

        foreach (var pair in deskGraphics)
        {
            Graphic source = pair.source;
            Graphic preview = pair.preview;
            bool visible = source.isActiveAndEnabled;
            preview.gameObject.SetActive(visible);
            if (!visible)
                continue;

            RectTransform rect = source.rectTransform;
            RectTransform copy = preview.rectTransform;
            copy.anchoredPosition = canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            copy.sizeDelta = rect.rect.size;
            copy.localRotation = Quaternion.Inverse(canvasRect.rotation) * rect.rotation;
            copy.localScale = rect.lossyScale / canvasRect.lossyScale.x;
            if (source is Image image)
                ((Image)preview).sprite = image.overrideSprite;

            Color color = source.color;
            color.a *= source.canvasRenderer.GetInheritedAlpha();
            preview.color = color;
        }
    }

    private void TakePhoto()
    {
        if (IsOpen && !isCapturing && !TutorialInputShield.IsActive)
        {
            if (ShutterSound != null && ShutterSound.clip != null)
                ShutterSound.PlayOneShot(ShutterSound.clip);
            StartCoroutine(CaptureRoutine());
        }
    }

    internal AudioSource ShutterSound { get; set; }

    private IEnumerator CaptureRoutine()
    {
        isCapturing = true;
        frameArtwork.enabled = false;
        cameraIcon.enabled = false;
        sideControls.alpha = 0f;
        Texture2D photo = null;
        try
        {
            yield return new WaitForEndOfFrame();
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, window.TransformPoint(window.rect.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, window.TransformPoint(window.rect.max));
            int x = Mathf.Clamp(Mathf.CeilToInt(min.x), 0, Screen.width);
            int y = Mathf.Clamp(Mathf.CeilToInt(min.y), 0, Screen.height);
            int width = Mathf.Min(Screen.width, Mathf.FloorToInt(max.x)) - x;
            int height = Mathf.Min(Screen.height, Mathf.FloorToInt(max.y)) - y;
            if (width <= 0 || height <= 0)
                yield break;

            photo = new Texture2D(width, height, TextureFormat.RGB24, false);
            photo.ReadPixels(new Rect(x, y, width, height), 0, 0);
            photo.Apply();
            var capture = new Rect(x, y, width, height);
            var visibleProps = new List<Image>();
            foreach (var pair in deskGraphics)
            {
                if (pair.source != background && pair.preview is Image image && image.isActiveAndEnabled &&
                    image.overrideSprite != null && image.color.a >= 0.65f)
                {
                    visibleProps.Add(image);
                }
            }
            LevelRunState.RegisterPhoto(PhotoStorage.Save(photo, PhotoEvidence.Identify(
                LevelProgress.SelectedLevel, capture, visibleProps)));
        }
        finally
        {
            if (photo != null)
                Destroy(photo);
            frameArtwork.enabled = true;
            cameraIcon.enabled = true;
            sideControls.alpha = 1f;
            isCapturing = false;
        }
    }
}

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class CameraShutterGraphic : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect outer = GetPixelAdjustedRect();
        Color32 ink = new Color32(36, 32, 31, 255);
        RoundedRect(mesh, outer, 8f, color);
        Vector2 center = outer.center;
        RoundedRect(mesh, new Rect(center.x - 16f, center.y - 10f, 32f, 20f), 3f, ink);
        RoundedRect(mesh, new Rect(center.x - 8f, center.y + 6f, 14f, 8f), 2f, ink);
        RoundedRect(mesh, new Rect(center.x - 6.5f, center.y - 6.5f, 13f, 13f), 6.5f, color);
        RoundedRect(mesh, new Rect(center.x - 4f, center.y - 4f, 8f, 8f), 4f, ink);
    }

    private static void RoundedRect(VertexHelper mesh, Rect bounds, float radius, Color32 tint)
    {
        const int arcSegments = 5;
        int start = mesh.currentVertCount;
        mesh.AddVert(bounds.center, tint, Vector2.zero);
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 center = new Vector2(corner < 2 ? bounds.xMax - radius : bounds.xMin + radius,
                corner == 1 || corner == 2 ? bounds.yMax - radius : bounds.yMin + radius);
            for (int segment = 0; segment <= arcSegments; segment++)
            {
                float angle = (-90f + 90f * (corner + segment / (float)arcSegments)) * Mathf.Deg2Rad;
                mesh.AddVert(center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), tint, Vector2.zero);
            }
        }
        const int count = 4 * (arcSegments + 1);
        for (int i = 0; i < count; i++)
            mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % count);
    }
}
