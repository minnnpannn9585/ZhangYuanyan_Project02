using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Adds a subtle hover "pop" to each OWNER LIST row. It only scales the row;
/// it does not change color, tint or selection state.
/// </summary>
public class OwnerListHoverController : MonoBehaviour
{
    private static readonly string[] OwnerNames =
    {
        "Fenglei Wang",
        "Xia Li",
        "Yaohui Huang",
        "Fulu Wu",
        "Yaozu Jiang"
    };

    public void Initialize()
    {
        Transform root = FindOwnerListRoot();
        if (root == null)
        {
            Debug.LogWarning("OwnerListHoverController: OWNER LIST was not found.");
            return;
        }

        HashSet<Transform> rows = new HashSet<Transform>();
        List<Transform> ownerTextTransforms = new List<Transform>();

        foreach (string ownerName in OwnerNames)
        {
            Transform row = FindRowByText(root, ownerName, ownerTextTransforms);
            if (row == null)
            {
                row = FindRowByName(root, ownerName);
            }

            if (row != null)
            {
                rows.Add(row);
            }
        }

        // The reliable path: find the common container of the five owner
        // texts, then attach hover to each direct row child. This prevents a
        // single parent/row from receiving every hover.
        Transform content = FindCommonAncestor(ownerTextTransforms);
        if (content == null)
        {
            content = root;
        }

        foreach (Transform child in content)
        {
            if (child is RectTransform && HasOwnerText(child))
            {
                rows.Add(child);
            }
        }

        if (rows.Count == 0)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.transform != root)
                {
                    rows.Add(button.transform);
                }
            }
        }

        foreach (Transform row in rows)
        {
            RowHoverLift lift = row.GetComponent<RowHoverLift>();
            if (lift == null)
            {
                lift = row.gameObject.AddComponent<RowHoverLift>();
            }

            lift.Initialize();
        }
    }

    private static Transform FindOwnerListRoot()
    {
        Text[] texts = FindObjectsByType<Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Text text in texts)
        {
            if (text.text != null &&
                text.text.ToUpperInvariant().Contains("OWNER LIST"))
            {
                return text.transform.parent != null
                    ? text.transform.parent
                    : text.transform;
            }
        }

        TMP_Text[] tmpTexts = FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (TMP_Text text in tmpTexts)
        {
            if (text.text != null &&
                text.text.ToUpperInvariant().Contains("OWNER LIST"))
            {
                return text.transform.parent != null
                    ? text.transform.parent
                    : text.transform;
            }
        }

        foreach (string ownerName in OwnerNames)
        {
            Transform row = FindRowByText(null, ownerName);
            if (row != null)
            {
                Transform current = row;
                while (current.parent != null &&
                       current.parent.GetComponent<Canvas>() == null)
                {
                    current = current.parent;
                }

                return current;
            }
        }

        return null;
    }

    private static Transform FindRowByText(
        Transform root,
        string ownerName,
        List<Transform> collected = null)
    {
        Text[] texts = FindObjectsByType<Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Text text in texts)
        {
            if (text.text == null ||
                !text.text.Trim().Equals(ownerName, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (root != null && !text.transform.IsChildOf(root))
            {
                continue;
            }

            if (collected != null)
            {
                collected.Add(text.transform);
            }

            return ClimbToRow(text.transform, root);
        }

        TMP_Text[] tmpTexts = FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (TMP_Text text in tmpTexts)
        {
            if (text.text == null ||
                !text.text.Trim().Equals(ownerName, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (root != null && !text.transform.IsChildOf(root))
            {
                continue;
            }

            if (collected != null)
            {
                collected.Add(text.transform);
            }

            return ClimbToRow(text.transform, root);
        }

        return null;
    }

    private static bool HasOwnerText(Transform row)
    {
        Text[] texts = row.GetComponentsInChildren<Text>(true);
        foreach (Text text in texts)
        {
            foreach (string ownerName in OwnerNames)
            {
                if (text.text != null &&
                    text.text.Trim().Equals(ownerName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        TMP_Text[] tmpTexts = row.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text text in tmpTexts)
        {
            foreach (string ownerName in OwnerNames)
            {
                if (text.text != null &&
                    text.text.Trim().Equals(ownerName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Transform FindCommonAncestor(List<Transform> transforms)
    {
        if (transforms == null || transforms.Count == 0)
        {
            return null;
        }

        Transform candidate = transforms[0];
        while (candidate != null)
        {
            bool all = true;
            foreach (Transform transform in transforms)
            {
                if (transform != null && transform != candidate &&
                    !transform.IsChildOf(candidate))
                {
                    all = false;
                    break;
                }
            }

            if (all)
            {
                return candidate;
            }

            candidate = candidate.parent;
        }

        return null;
    }

    private static Transform FindRowByName(Transform root, string ownerName)
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        string wanted = ownerName.Replace(" ", string.Empty).ToLowerInvariant();
        foreach (Transform candidate in all)
        {
            if (root != null && !candidate.IsChildOf(root))
            {
                continue;
            }

            string name = candidate.name.Replace(" ", string.Empty).ToLowerInvariant();
            if (name.Contains(wanted))
            {
                return ClimbToRow(candidate, root);
            }
        }

        return null;
    }

    private static Transform ClimbToRow(Transform start, Transform root)
    {
        Transform current = start;
        Transform fallback = start.parent != null ? start.parent : start;

        while (current != null && current != root)
        {
            if (current.GetComponent<Image>() != null ||
                current.GetComponent<Button>() != null ||
                current.GetComponent<Toggle>() != null)
            {
                // Use the lowest row-like ancestor, not the whole list panel.
                return current;
            }

            current = current.parent;
        }

        return fallback;
    }
}

/// <summary>Scales a row slightly while the pointer is over it.</summary>
public class RowHoverLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Vector3 baseScale;
    private float current = 1f;
    private bool hovered;

    public void Initialize()
    {
        baseScale = transform.localScale;

        Graphic graphic = GetComponent<Graphic>();
        if (graphic == null)
        {
            Image image = gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            graphic = image;
        }

        graphic.raycastTarget = true;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
    }

    private void Update()
    {
        float target = hovered ? 1.03f : 1f;
        current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * 6f);
        transform.localScale = baseScale * current;
    }
}
