using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sets up the level-1 fold interaction:
/// - splits the screen into top/bottom RectMask2D areas at a red divider line
/// - keeps the original small props in the top area
/// - gives every prop a large lower copy in the bottom area
/// - dragging a prop past the divider reveals the large copy and hides the
///   small one at the fold line, like a paper fold.
/// </summary>
public class DragFoldScene : MonoBehaviour
{
    [SerializeField] private float dividerCanvasY = 230f;
    [SerializeField] private float largeScale = 2f;
    [SerializeField] private string levelOnePrefix = "Image关卡一";
    [SerializeField] private bool showDividerGuide = false;

    private bool initialized;

    public void Initialize()
    {
        if (initialized)
        {
            return;
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = GetComponentInParent<Canvas>();
        }

        RectTransform canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        if (canvasRect == null)
        {
            return;
        }

        initialized = true;

        RectTransform levelRoot = FindActiveLevelRoot(canvasRect);
        if (levelRoot == null)
        {
            levelRoot = canvasRect;
        }

        string prefix = GetPrefixForLevel(levelRoot.name);
        if (string.IsNullOrEmpty(prefix))
        {
            prefix = levelOnePrefix;
        }

        List<RectTransform> props = new List<RectTransform>();
        Dictionary<string, Image> imagesByName = new Dictionary<string, Image>();
        foreach (Image image in levelRoot.GetComponentsInChildren<Image>(true))
        {
            Transform child = image.transform;
            if (child == levelRoot)
            {
                continue;
            }

            props.Add(child as RectTransform);
            string key = child.name;
            if (!string.IsNullOrEmpty(key) && !imagesByName.ContainsKey(key))
            {
                imagesByName[key] = image;
            }
        }

        if (props.Count == 0)
        {
            Debug.LogWarning(
                "DragFoldScene: no Image props found under " + levelRoot.name +
                ". Put the level props inside the corresponding LevelRoot.");
            return;
        }

        int firstIndex = levelRoot.childCount;
        foreach (RectTransform prop in props)
        {
            if (prop.parent == levelRoot)
            {
                firstIndex = Mathf.Min(firstIndex, prop.GetSiblingIndex());
            }
        }

        float halfHeight = canvasRect.rect.height * 0.5f;
        float split = Mathf.InverseLerp(-halfHeight, halfHeight, dividerCanvasY);

        RectTransform topMask = CreateMask(
            "DragTopMask",
            levelRoot,
            firstIndex,
            split,
            true);
        RectTransform bottomMask = CreateMask(
            "DragBottomMask",
            levelRoot,
            firstIndex + 1,
            split,
            false);

        foreach (RectTransform prop in props)
        {
            prop.SetParent(topMask, true);

            Image image = prop.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = true;
            }

            Sprite largeSpriteOverride = null;
            if (image != null && prefix == levelOnePrefix && prop.name.Contains("毛巾"))
            {
                Sprite originalSprite = image.sprite;
                Sprite towel1 = Resources.Load<Sprite>("Stage1Towel1");
                Sprite towel2 = Resources.Load<Sprite>("Stage1Towel2");

                if (towel2 != null)
                {
                    image.sprite = towel2;
                }

                largeSpriteOverride = towel1 != null ? towel1 : originalSprite;
            }

            if (image != null && largeSpriteOverride == null)
            {
                // A prop with a "...1" partner (like the hospital workbook)
                // reveals the partner's large artwork below the fold instead
                // of its own small sprite scaled up.
                Image partner;
                if (imagesByName.TryGetValue(prop.name + "1", out partner) &&
                    partner != null)
                {
                    largeSpriteOverride = partner.sprite;
                }
            }

            DragFoldItem item = prop.GetComponent<DragFoldItem>();
            if (item == null)
            {
                item = prop.gameObject.AddComponent<DragFoldItem>();
            }

            item.Initialize(
                canvasRect,
                topMask,
                bottomMask,
                dividerCanvasY,
                largeScale,
                largeSpriteOverride);
        }

        if (showDividerGuide)
        {
            CreateDivider(canvasRect, split);
        }
    }

    private static RectTransform FindActiveLevelRoot(RectTransform canvasRect)
    {
        for (int level = 1; level <= 5; level++)
        {
            Transform root = canvasRect.Find("Level" + level + "Root");
            if (root != null && root.gameObject.activeSelf)
            {
                return root as RectTransform;
            }
        }

        return null;
    }

    private static string GetPrefixForLevel(string rootName)
    {
        switch (rootName)
        {
            case "Level1Root":
                return "Image关卡一";
            case "Level2Root":
                return "Image关卡二";
            case "Level3Root":
                return "Image关卡三";
            case "Level4Root":
                return "Image关卡四";
            case "Level5Root":
                return "Image关卡五";
            default:
                return null;
        }
    }

    private RectTransform CreateMask(
        string objectName,
        RectTransform parent,
        int siblingIndex,
        float split,
        bool top)
    {
        GameObject mask = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(RectMask2D));
        mask.layer = parent.gameObject.layer;
        mask.transform.SetParent(parent, false);
        mask.transform.SetSiblingIndex(siblingIndex);

        RectTransform rect = mask.GetComponent<RectTransform>();
        if (top)
        {
            rect.anchorMin = new Vector2(0f, split);
            rect.anchorMax = new Vector2(1f, 1f);
        }
        else
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, split);
        }

        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void CreateDivider(RectTransform canvasRect, float split)
    {
        int lineIndex = canvasRect.childCount;
        string[] iconNames = { "Image Album", "Image Camera", "Image File Foder" };
        foreach (string iconName in iconNames)
        {
            Transform icon = canvasRect.Find(iconName);
            if (icon != null)
            {
                lineIndex = Mathf.Min(lineIndex, icon.GetSiblingIndex());
            }
        }

        GameObject root = new GameObject("DragDivider", typeof(RectTransform));
        root.layer = canvasRect.gameObject.layer;
        root.transform.SetParent(canvasRect, false);
        root.transform.SetSiblingIndex(lineIndex);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = new Vector2(canvasRect.rect.width, 4f);
        rootRect.anchoredPosition = new Vector2(0f, dividerCanvasY);

        Color red = new Color(0.92f, 0.12f, 0.08f, 0.9f);
        CreateLineImage(
            rootRect,
            "Line",
            Vector2.zero,
            new Vector2(canvasRect.rect.width, 4f),
            0f,
            red);
        CreateLineImage(
            rootRect,
            "ArrowTop",
            new Vector2(canvasRect.rect.width * 0.5f - 18f, 7f),
            new Vector2(30f, 4f),
            30f,
            red);
        CreateLineImage(
            rootRect,
            "ArrowBottom",
            new Vector2(canvasRect.rect.width * 0.5f - 18f, -7f),
            new Vector2(30f, 4f),
            -30f,
            red);
    }

    private static void CreateLineImage(
        RectTransform parent,
        string objectName,
        Vector2 position,
        Vector2 size,
        float rotation,
        Color color)
    {
        GameObject part = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        part.layer = parent.gameObject.layer;
        part.transform.SetParent(parent, false);

        RectTransform rect = part.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);

        Image image = part.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
