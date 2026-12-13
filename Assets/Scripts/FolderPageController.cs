using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>
/// Pages through statement/photo pairs inside the file-folder panel.
/// Layer order (bottom to top): folder image, statements, middle, photos, lid.
/// Next is bottom-right; Back is bottom-left and appears only after page 0.
/// </summary>
public class FolderPageController : MonoBehaviour
{
    public event Action<int> MiddleOptionChosen;
    public event Action MiddleDetailDismissed;

    private RectTransform folderPanel;
    private TutorialDialogueIntro tutorial;
    private readonly List<GameObject> statements = new List<GameObject>();
    private readonly List<GameObject> photos = new List<GameObject>();
    private readonly List<MiddleOptionView> middleOptionViews = new List<MiddleOptionView>();
    private GameObject middle;
    private GameObject lid;
    private GameObject nextButton;
    private GameObject backButton;
    private GameObject middleDetailRoot;
    private Sprite middleCheckmark;
    private Coroutine pendingOwnerConfirmation;
    private int currentPage;

    public int SelectedMiddleNumber { get; private set; }
    public RectTransform BackControl => backButton != null ? backButton.transform as RectTransform : null;

    public Transform FolderRoot
    {
        get { return folderPanel; }
    }

    public int CurrentStatementNumber
    {
        get
        {
            if (currentPage < 0 || currentPage >= statements.Count)
            {
                return 0;
            }

            return GetPageNumber(statements[currentPage].name);
        }
    }

    public void Initialize(RectTransform folder, TutorialDialogueIntro dialogue)
    {
        folderPanel = folder;
        tutorial = dialogue;
        if (folderPanel == null)
        {
            return;
        }

        CollectPageObjects();
        AttachMiddleLabels();
        OrderLayers();
        DisablePageRaycasts();
        SetupMiddleClick();
        SetupPageButtons();
        ShowPage(0);
        HideSceneDeleteSource();
    }

    public void PrepareTutorialNavigation()
    {
        // The first page has no Back button. Open on the second page so Back
        // can take the player to the first page before they try Next.
        ShowPage(1);
    }

    private static void HideSceneDeleteSource()
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in all)
        {
            string name = candidate.name.ToLowerInvariant();
            if (name == "delete" || name.StartsWith("delete "))
            {
                candidate.gameObject.SetActive(false);
            }
        }
    }

    private void SetupMiddleClick()
    {
        if (middle == null)
        {
            return;
        }

        Image clickImage = middle.GetComponent<Image>();
        if (clickImage == null)
        {
            clickImage = middle.GetComponentInChildren<Image>(true);
        }

        if (clickImage == null)
        {
            clickImage = middle.AddComponent<Image>();
            clickImage.color = new Color(1f, 1f, 1f, 0f);
        }

        clickImage.raycastTarget = true;

        Button button = middle.GetComponent<Button>();
        if (button == null)
        {
            button = middle.AddComponent<Button>();
        }

        button.targetGraphic = clickImage;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OpenMiddleDetail);
    }

    private void OpenMiddleDetail()
    {
        if (middle == null || middleDetailRoot != null || (tutorial != null && !tutorial.CanOpenMiddle))
        {
            return;
        }

        tutorial?.OnMiddleOpened();
        OwnerListSound?.Play();
        GameObject canvasObject = new GameObject(
            "MiddleDetailCanvas",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.layer = 5;

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32700;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject blackObject = new GameObject(
            "MiddleDetailBlack",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        blackObject.layer = 5;
        blackObject.transform.SetParent(canvasObject.transform, false);

        RectTransform blackRect = blackObject.GetComponent<RectTransform>();
        blackRect.anchorMin = Vector2.zero;
        blackRect.anchorMax = Vector2.one;
        blackRect.offsetMin = Vector2.zero;
        blackRect.offsetMax = Vector2.zero;

        Image blackImage = blackObject.GetComponent<Image>();
        blackImage.color = new Color(0f, 0f, 0f, 0.45f);
        blackImage.raycastTarget = true;
        blackObject.transform.SetAsFirstSibling();

        GameObject copy = Instantiate(middle, canvasObject.transform, false);
        copy.name = "MiddleDetailCopy";
        RectTransform copyRect = copy.GetComponent<RectTransform>();
        RectTransform middleRect = middle.GetComponent<RectTransform>();
        float width = Mathf.Max(1f, middleRect != null ? middleRect.rect.width : 900f);
        float height = Mathf.Max(1f, middleRect != null ? middleRect.rect.height : 700f);

        copyRect.anchorMin = new Vector2(0.5f, 0.5f);
        copyRect.anchorMax = new Vector2(0.5f, 0.5f);
        copyRect.pivot = new Vector2(0.5f, 0.5f);
        copyRect.anchoredPosition = Vector2.zero;
        copyRect.localRotation = Quaternion.identity;
        float scale = Mathf.Min(1500f / width, 900f / height);
        copyRect.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        copy.transform.SetSiblingIndex(1);

        foreach (Button copyButton in copy.GetComponentsInChildren<Button>(true))
        {
            copyButton.enabled = false;
        }

        foreach (Graphic graphic in copy.GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
        }

        SetupMiddleOptions(copy);

        GameObject closeObject = new GameObject(
            "MiddleDetailDelete",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        closeObject.layer = 5;
        closeObject.transform.SetParent(canvasObject.transform, false);
        closeObject.transform.SetAsLastSibling();

        RectTransform closeRect = closeObject.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(0.5f, 0.5f);
        closeRect.anchorMax = new Vector2(0.5f, 0.5f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.sizeDelta = new Vector2(96f, 96f);

        RectTransform detailCanvasRect = canvasObject.GetComponent<RectTransform>();
        Vector3[] copyCorners = new Vector3[4];
        copyRect.GetWorldCorners(copyCorners);
        Vector3 closeWorld = copyCorners[2] + new Vector3(-18f, -18f, 0f);
        closeRect.anchoredPosition = detailCanvasRect.InverseTransformPoint(closeWorld);

        Image closeImage = closeObject.GetComponent<Image>();
        closeImage.color = Color.white;
        closeImage.preserveAspect = true;
        closeImage.raycastTarget = true;

        Sprite deleteSprite = FindSceneDeleteSprite();
        if (deleteSprite == null)
        {
            deleteSprite = Resources.Load<Sprite>("相册-delete");
        }

        if (deleteSprite != null)
        {
            closeImage.sprite = deleteSprite;
        }
        else
        {
            closeImage.color = new Color(0.72f, 0.12f, 0.12f, 0.95f);
        }

        Button closeButton = closeObject.GetComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.transition = Selectable.Transition.None;
        closeButton.onClick.RemoveAllListeners();
        closeButton.onClick.AddListener(DismissMiddleDetail);

        GameObject closeLabelObject = new GameObject(
            "X",
            typeof(RectTransform),
            typeof(Text));
        closeLabelObject.layer = 5;
        closeLabelObject.transform.SetParent(closeObject.transform, false);

        RectTransform closeLabelRect = closeLabelObject.GetComponent<RectTransform>();
        closeLabelRect.anchorMin = Vector2.zero;
        closeLabelRect.anchorMax = Vector2.one;
        closeLabelRect.offsetMin = Vector2.zero;
        closeLabelRect.offsetMax = Vector2.zero;

        Text closeLabel = closeLabelObject.GetComponent<Text>();
        closeLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        closeLabel.fontSize = 56;
        closeLabel.fontStyle = FontStyle.Bold;
        closeLabel.alignment = TextAnchor.MiddleCenter;
        closeLabel.color = Color.white;
        closeLabel.raycastTarget = false;
        closeLabel.text = deleteSprite != null ? string.Empty : "X";

        middleDetailRoot = canvasObject;
    }

    private void SetupMiddleOptions(GameObject copy)
    {
        middleOptionViews.Clear();
        if (middleCheckmark == null)
            middleCheckmark = LoadCheckmarkSprite();

        foreach (Transform candidate in copy.GetComponentsInChildren<Transform>(true))
        {
            if (!(candidate is RectTransform label) ||
                !candidate.name.StartsWith("middle", StringComparison.OrdinalIgnoreCase))
                continue;

            int number = GetPageNumber(candidate.name);
            Image labelImage = candidate.GetComponent<Image>();
            if (number < 1 || number > 5 || labelImage == null)
                continue;

            candidate.gameObject.SetActive(true);
            Rect row = GetVisibleRow(labelImage);

            // The hit area covers the printed row, including its transparent interior.
            var hit = new GameObject("MiddleRowHit" + number, typeof(Image)).GetComponent<Image>();
            hit.gameObject.layer = label.gameObject.layer;
            RectTransform hitRect = hit.rectTransform;
            hitRect.SetParent(label.parent, false);
            hitRect.sizeDelta = row.size;
            hitRect.position = label.TransformPoint(row.center);
            hitRect.rotation = label.rotation;
            hitRect.localScale = label.localScale;
            hit.color = Color.clear;
            hitRect.SetAsLastSibling();

            GameObject checkmark = CreateMiddleCheckmark(label, row, number);
            MiddleOptionView view = hit.gameObject.AddComponent<MiddleOptionView>();
            view.Initialize(this, number, label, row.center, checkmark);
            middleOptionViews.Add(view);
        }
    }

    private static Rect GetVisibleRow(Image image)
    {
        Rect bounds = image.GetPixelAdjustedRect();
        Sprite sprite = image.overrideSprite;
        if (sprite == null)
            return bounds;

        Vector4 padding = DataUtility.GetPadding(sprite);
        Vector2 scale = bounds.size / sprite.rect.size;
        return Rect.MinMaxRect(bounds.xMin + padding.x * scale.x, bounds.yMin + padding.y * scale.y,
            bounds.xMax - padding.z * scale.x, bounds.yMax - padding.w * scale.y);
    }

    private static Sprite LoadCheckmarkSprite()
    {
        Sprite source = Resources.Load<Sprite>("勾勾");
        if (source == null)
            return null;

        Rect bounds = source.rect;
        Vector4 padding = DataUtility.GetPadding(source);
        bounds.xMin += padding.x;
        bounds.yMin += padding.y;
        bounds.xMax -= padding.z;
        bounds.yMax -= padding.w;
        return Sprite.Create(source.texture, bounds, new Vector2(0.5f, 0.5f), source.pixelsPerUnit);
    }

    private GameObject CreateMiddleCheckmark(RectTransform label, Rect row, int number)
    {
        if (middleCheckmark == null)
            return null;

        var check = new GameObject("MiddleCheckmark" + number, typeof(Image)).GetComponent<Image>();
        check.gameObject.layer = label.gameObject.layer;
        RectTransform rect = check.rectTransform;
        rect.SetParent(label, false);
        rect.localPosition = new Vector2(row.xMin + row.width * 0.073f, row.center.y);
        rect.sizeDelta = Vector2.one * (row.height * 0.52f);
        check.sprite = middleCheckmark;
        check.preserveAspect = true;
        check.raycastTarget = false;
        check.gameObject.SetActive(false);
        return check.gameObject;
    }

    public void SelectMiddleFromDetail(int number)
    {
        if (middleDetailRoot == null || SelectedMiddleNumber != 0 || tutorial?.IsInspectingMiddle == true)
            return;

        SelectedMiddleNumber = number;
        foreach (MiddleOptionView view in middleOptionViews)
            view.SetSelected(view.Number == number);

        pendingOwnerConfirmation = StartCoroutine(ConfirmMiddleSelectionAfterLift(number));
    }

    private IEnumerator ConfirmMiddleSelectionAfterLift(int number)
    {
        yield return new WaitForSecondsRealtime(0.22f);
        pendingOwnerConfirmation = null;
        MiddleOptionChosen?.Invoke(number);
    }

    public void ClearMiddleSelection()
    {
        if (pendingOwnerConfirmation != null)
        {
            StopCoroutine(pendingOwnerConfirmation);
            pendingOwnerConfirmation = null;
        }

        SelectedMiddleNumber = 0;
        foreach (MiddleOptionView view in middleOptionViews)
        {
            view.SetSelected(false);
        }
    }

    public void HideMiddleForResult()
    {
        ClearMiddleSelection();

        if (middle != null)
        {
            middle.SetActive(false);
        }
    }

    public void CloseMiddleDetail()
    {
        ClearMiddleSelection();
        if (middleDetailRoot != null)
        {
            Destroy(middleDetailRoot);
            middleDetailRoot = null;
        }

        middleOptionViews.Clear();
    }

    private void OnDestroy()
    {
        if (middleCheckmark != null)
            Destroy(middleCheckmark);
    }

    private void DismissMiddleDetail()
    {
        CloseMiddleDetail();
        MiddleDetailDismissed?.Invoke();
    }


    private void AttachMiddleLabels()
    {
        if (middle == null)
        {
            return;
        }

        Transform middleTransform = middle.transform;
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in all)
        {
            if (candidate == middleTransform || candidate.IsChildOf(middleTransform))
            {
                continue;
            }

            string lower = candidate.name.ToLowerInvariant();
            if (lower == "middle" || !lower.StartsWith("middle"))
            {
                continue;
            }

            // middle1..middle5 are text printed on the middle sheet. Keep their
            // current world placement while making them children of the sheet.
            candidate.SetParent(middleTransform, true);
            candidate.SetAsLastSibling();
        }
    }

    private void DisablePageRaycasts()
    {
        foreach (GameObject statement in statements)
        {
            DisableRaycasts(statement);
        }

        foreach (GameObject photo in photos)
        {
            DisableRaycasts(photo);
        }

        if (middle != null)
        {
            DisableRaycasts(middle);
        }

        if (lid != null)
        {
            DisableRaycasts(lid);
        }
    }

    private static void DisableRaycasts(GameObject pageObject)
    {
        Graphic[] graphics = pageObject.GetComponentsInChildren<Graphic>(true);
        foreach (Graphic graphic in graphics)
        {
            graphic.raycastTarget = false;
        }
    }

    private void CollectPageObjects()
    {
        Transform[] all = folderPanel.GetComponentsInChildren<Transform>(true);
        List<GameObject> foundStatements = new List<GameObject>();
        List<GameObject> foundPhotos = new List<GameObject>();
        GameObject foundMiddle = null;
        GameObject foundLid = null;

        foreach (Transform candidate in all)
        {
            if (candidate == folderPanel)
            {
                continue;
            }

            string lower = candidate.name.ToLowerInvariant();

            if (lower == "middle")
            {
                foundMiddle = candidate.gameObject;
                continue;
            }

            if (lower == "lid")
            {
                foundLid = candidate.gameObject;
                continue;
            }

            if (lower.StartsWith("statement"))
            {
                foundStatements.Add(candidate.gameObject);
            }
            else if (lower.StartsWith("photo"))
            {
                foundPhotos.Add(candidate.gameObject);
            }
        }

        // Fallback: the user may have placed the pages next to the folder
        // instead of inside it. Reparent while keeping their world position.
        if (foundStatements.Count == 0 || foundPhotos.Count == 0 || foundMiddle == null || foundLid == null)
        {
            Transform[] sceneTransforms = FindObjectsByType<Transform>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (Transform candidate in sceneTransforms)
            {
                if (candidate == folderPanel || candidate.IsChildOf(folderPanel))
                {
                    continue;
                }

                string lower = candidate.name.ToLowerInvariant();

                if (foundMiddle == null && lower == "middle")
                {
                    candidate.SetParent(folderPanel, true);
                    foundMiddle = candidate.gameObject;
                }
                else if (foundLid == null && lower == "lid")
                {
                    candidate.SetParent(folderPanel, true);
                    foundLid = candidate.gameObject;
                }
                else if (lower.StartsWith("statement"))
                {
                    candidate.SetParent(folderPanel, true);
                    foundStatements.Add(candidate.gameObject);
                }
                else if (lower.StartsWith("photo"))
                {
                    candidate.SetParent(folderPanel, true);
                    foundPhotos.Add(candidate.gameObject);
                }
            }
        }

        statements.Clear();
        photos.Clear();
        statements.AddRange(foundStatements);
        photos.AddRange(foundPhotos);
        statements.Sort(CompareByPageNumber);
        photos.Sort(CompareByPageNumber);
        middle = foundMiddle;
        lid = foundLid;
    }

    private static int CompareByPageNumber(GameObject a, GameObject b)
    {
        return GetPageNumber(a.name).CompareTo(GetPageNumber(b.name));
    }

    private static int GetPageNumber(string objectName)
    {
        string digits = string.Empty;
        for (int i = objectName.Length - 1; i >= 0; i--)
        {
            if (char.IsDigit(objectName[i]))
            {
                digits = objectName[i] + digits;
            }
            else if (digits.Length > 0)
            {
                break;
            }
        }

        return int.TryParse(digits, out int page) ? page : 0;
    }

    private void OrderLayers()
    {
        // The folder image is the parent and therefore always the bottom layer.
        foreach (GameObject statement in statements)
        {
            statement.transform.SetAsLastSibling();
        }

        if (middle != null)
        {
            middle.transform.SetAsLastSibling();
        }

        foreach (GameObject photo in photos)
        {
            photo.transform.SetAsLastSibling();
        }

        if (lid != null)
        {
            lid.transform.SetAsLastSibling();
        }
    }

    private void SetupPageButtons()
    {
        nextButton = FindSceneButton("next");
        backButton = FindSceneButton("back2");

        SetupNavigationButton(nextButton, true);
        SetupNavigationButton(backButton, false);
    }

    private GameObject FindSceneButton(string objectName)
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        string wanted = objectName.ToLowerInvariant();
        foreach (Transform candidate in all)
        {
            if (candidate.name.ToLowerInvariant() == wanted)
            {
                return candidate.gameObject;
            }
        }

        Debug.LogWarning("FolderPageController: '" + objectName + "' button was not found.");
        return null;
    }

    private void SetupNavigationButton(GameObject buttonObject, bool next)
    {
        if (buttonObject == null)
        {
            return;
        }

        // Use the UI that is already placed in the scene. Keeping it under the
        // folder makes it slide with the folder and appear above the pages.
        buttonObject.transform.SetParent(folderPanel, true);
        buttonObject.transform.SetAsLastSibling();

        Image image = buttonObject.GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = true;
            if (image.sprite != null &&
                image.sprite.texture != null &&
                image.sprite.texture.isReadable)
            {
                image.alphaHitTestMinimumThreshold = 0.1f;
            }
        }

        Button button = buttonObject.GetComponent<Button>();
        if (button == null)
        {
            button = buttonObject.AddComponent<Button>();
        }

        if (image != null)
        {
            button.targetGraphic = image;
        }

        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        if (next)
        {
            button.onClick.AddListener(NextPage);
        }
        else
        {
            button.onClick.AddListener(PreviousPage);
        }
    }

    private static Sprite FindSceneDeleteSprite()
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in all)
        {
            string name = candidate.name.ToLowerInvariant();
            if (name != "delete" && !name.StartsWith("delete "))
            {
                continue;
            }

            Image image = candidate.GetComponent<Image>();
            if (image == null || image.sprite == null)
            {
                continue;
            }

            Sprite source = image.sprite;
            Texture2D texture = source.texture;
            if (texture != null && texture.isReadable)
            {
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

                if (maxX >= minX && maxY >= minY)
                {
                    Rect rect = new Rect(
                        minX,
                        minY,
                        maxX - minX + 1,
                        maxY - minY + 1);
                    Sprite cropped = Sprite.Create(
                        texture,
                        rect,
                        new Vector2(0.5f, 0.5f),
                        100f);
                    cropped.name = "MiddleDeleteIcon";
                    candidate.gameObject.SetActive(false);
                    return cropped;
                }
            }

            candidate.gameObject.SetActive(false);
            return source;
        }

        return null;
    }

    internal AudioSource PageTurnSound { get; set; }
    internal AudioSource OwnerListSound { get; set; }
    internal AudioSource BackSound { get; set; }

    private void NextPage()
    {
        int pageCount = Mathf.Min(statements.Count, photos.Count);
        if (currentPage + 1 >= pageCount || (tutorial != null && !tutorial.CanTurnFolderPage(true)))
        {
            return;
        }

        ShowPage(currentPage + 1);
        PageTurnSound?.Play();
        tutorial?.OnFolderPageTurned(true, null, middle != null ? middle.transform as RectTransform : null);
    }

    private void PreviousPage()
    {
        if (currentPage <= 0 || (tutorial != null && !tutorial.CanTurnFolderPage(false)))
        {
            return;
        }

        ShowPage(currentPage - 1);
        BackSound?.Play();
        tutorial?.OnFolderPageTurned(false, nextButton != null ? nextButton.transform as RectTransform : null, null);
    }

    private void ShowPage(int page)
    {
        int pageCount = Mathf.Min(statements.Count, photos.Count);
        if (pageCount <= 0)
        {
            currentPage = 0;
            if (nextButton != null) nextButton.SetActive(false);
            if (backButton != null) backButton.SetActive(false);
            if (middle != null) middle.SetActive(true);
            if (lid != null) lid.SetActive(true);
            return;
        }

        currentPage = Mathf.Clamp(page, 0, pageCount - 1);

        for (int i = 0; i < statements.Count; i++)
        {
            statements[i].SetActive(i == currentPage);
        }

        for (int i = 0; i < photos.Count; i++)
        {
            photos[i].SetActive(i == currentPage);
        }

        if (middle != null)
        {
            middle.SetActive(true);
        }

        if (lid != null)
        {
            lid.SetActive(true);
        }

        if (nextButton != null)
        {
            nextButton.SetActive(currentPage < pageCount - 1);
        }

        if (backButton != null)
        {
            backButton.SetActive(currentPage > 0);
        }
    }
}
