using UnityEngine;
using UnityEngine.UI;

internal static class TutorialInputShield
{
    private static GameObject activeShield;

    public static bool IsActive => activeShield != null && activeShield.activeInHierarchy;

    public static void Show(ref GameObject shield, Transform parent)
    {
        if (shield == null)
        {
            shield = new GameObject("Tutorial Input Shield", typeof(RectTransform),
                typeof(Canvas), typeof(GraphicRaycaster));
            shield.transform.SetParent(parent, false);
            Stretch((RectTransform)shield.transform);

            Canvas canvas = shield.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32690;
            var hitArea = new GameObject("Pointer Blocker", typeof(RectTransform), typeof(Image));
            hitArea.transform.SetParent(shield.transform, false);
            Stretch((RectTransform)hitArea.transform);
            hitArea.GetComponent<Image>().color = Color.clear;
        }

        activeShield = shield;
        shield.SetActive(true);
    }

    public static void Hide(GameObject shield)
    {
        if (shield != null)
        {
            shield.SetActive(false);
        }
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
