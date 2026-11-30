using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Pages through statement/photo pairs inside the file-folder panel.
/// Layer order (bottom to top): folder image, statements, middle, photos, lid.
/// Next is bottom-right; Back is bottom-left and appears only after page 0.
/// </summary>
public class FolderPageController : MonoBehaviour
{
    public event Action<int> MiddleOptionChosen;

    private RectTransform folderPanel;
    private readonly List<GameObject> statements = new List<GameObject>();
    private readonly List<GameObject> photos = new List<GameObject>();
    private readonly List<MiddleOptionView> middleOptionViews = new List<MiddleOptionView>();
    private GameObject middle;
    private GameObject lid;
    private GameObject nextButton;
    private GameObject backButton;
    private GameObject middleDetailRoot;
    private int currentPage;

    public int SelectedMiddleNumber { get; private set; }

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

    public void Initialize(RectTransform folder)
    {
        folderPanel = folder;
        if (folderPanel == null)
        {
            return;
        }

        CollectPageObjects();
        AttachMiddleLabels();
        OrderLayers();
        DisablePageRaycasts();
        SetupMiddleClick();
        CreatePageButtons();
        ShowPage(0);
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
        if (middle == null || middleDetailRoot != null)
        {
            return;
        }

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

        Sprite deleteSprite = Resources.Load<Sprite>("相册-delete");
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
        closeButton.onClick.AddListener(CloseMiddleDetail);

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

        Transform[] all = copy.GetComponentsInChildren<Transform>(true);
        foreach (Transform candidate in all)
        {
            if (candidate == copy.transform)
            {
                continue;
            }

            string lower = candidate.name.ToLowerInvariant();
            if (!lower.StartsWith("middle"))
            {
                continue;
            }

            int number = GetPageNumber(candidate.name);
            if (number < 1 || number > 5)
            {
                continue;
            }

            Graphic graphic = candidate.GetComponent<Graphic>();
            if (graphic == null)
            {
                graphic = candidate.GetComponentInChildren<Graphic>(true);
            }

            if (graphic == null)
            {
                continue;
            }

            graphic.raycastTarget = false;

            Image labelImage = graphic as Image;
            if (labelImage != null &&
                labelImage.sprite != null &&
                labelImage.sprite.texture != null &&
                labelImage.sprite.texture.isReadable)
            {
                labelImage.alphaHitTestMinimumThreshold = 0.1f;
            }

            RectTransform labelRect = candidate as RectTransform;
            if (labelRect == null)
            {
                continue;
            }

            // The hit area must NOT scale with the visual label, otherwise
            // growing it pushes the pointer out and causes enter/exit flicker.
            GameObject hitObject = new GameObject(
                "MiddleHoverHit" + number,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            hitObject.layer = 5;
            hitObject.transform.SetParent(labelRect.parent, false);

            RectTransform hitRect = hitObject.GetComponent<RectTransform>();
            hitRect.anchorMin = labelRect.anchorMin;
            hitRect.anchorMax = labelRect.anchorMax;
            hitRect.pivot = labelRect.pivot;
            hitRect.anchoredPosition = labelRect.anchoredPosition;
            hitRect.sizeDelta = labelRect.sizeDelta;
            hitRect.localRotation = labelRect.localRotation;
            hitRect.localScale = labelRect.localScale;

            Image hitImage = hitObject.GetComponent<Image>();
            hitImage.sprite = labelImage != null ? labelImage.sprite : null;
            hitImage.color = new Color(1f, 1f, 1f, 0f);
            hitImage.raycastTarget = true;

            if (hitImage.sprite != null &&
                hitImage.sprite.texture != null &&
                hitImage.sprite.texture.isReadable)
            {
                hitImage.alphaHitTestMinimumThreshold = 0.1f;
            }

            hitObject.transform.SetAsLastSibling();

            MiddleOptionView view = hitObject.GetComponent<MiddleOptionView>();
            if (view == null)
            {
                view = hitObject.AddComponent<MiddleOptionView>();
            }

            view.Initialize(this, number, graphic);
            middleOptionViews.Add(view);
        }
    }

    public void SelectMiddleFromDetail(int number)
    {
        SelectedMiddleNumber = number;

        foreach (MiddleOptionView view in middleOptionViews)
        {
            view.SetSelected(view.Number == number);
        }

        MiddleOptionChosen?.Invoke(number);

        // Direct fallback: do not depend only on the event subscription.
        LevelResultFlow flow = FindFirstObjectByType<LevelResultFlow>();
        if (flow != null)
        {
            flow.ShowSelectionBoxFor(number);
        }
    }

    public void ClearMiddleSelection()
    {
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
        if (middleDetailRoot != null)
        {
            Destroy(middleDetailRoot);
            middleDetailRoot = null;
        }

        middleOptionViews.Clear();
        SelectedMiddleNumber = 0;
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

    private void CreatePageButtons()
    {
        nextButton = CreateButton("FolderNextButton", true);
        backButton = CreateButton("FolderBackButton", false);
    }

    private GameObject CreateButton(string objectName, bool next)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        buttonObject.layer = 5;
        buttonObject.transform.SetParent(folderPanel, false);
        buttonObject.transform.SetAsLastSibling();

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = next
            ? new Vector2(-40f, 40f)
            : new Vector2(-442f, 40f);
        rect.sizeDelta = new Vector2(180f, 72f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.16f);
        image.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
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

        GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = label.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Text text = label.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 30;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        text.raycastTarget = false;
        text.text = next ? "NEXT  >" : "<  BACK";

        return buttonObject;
    }

    private void NextPage()
    {
        int pageCount = Mathf.Min(statements.Count, photos.Count);
        if (currentPage + 1 >= pageCount)
        {
            return;
        }

        ShowPage(currentPage + 1);
    }

    private void PreviousPage()
    {
        if (currentPage <= 0)
        {
            return;
        }

        ShowPage(currentPage - 1);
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
