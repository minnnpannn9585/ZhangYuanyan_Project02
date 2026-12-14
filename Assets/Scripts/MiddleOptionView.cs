using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Animates an owner row without moving its pointer target.</summary>
public class MiddleOptionView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public int Number { get; private set; }

    private FolderPageController owner;
    private RectTransform artwork;
    private GameObject checkmark;
    private Shadow rowShadow;
    private Vector3 restScale;
    private Vector3 restPosition;
    private Vector3 centerOffset;
    private float emphasis;
    private bool hovered;
    private bool selected;

    public void Initialize(FolderPageController pageOwner, int number, RectTransform rowArtwork,
        Vector2 rowCenter, GameObject check)
    {
        owner = pageOwner;
        Number = number;
        artwork = rowArtwork;
        checkmark = check;
        restScale = artwork.localScale;
        restPosition = artwork.localPosition;
        centerOffset = artwork.localRotation * Vector3.Scale(rowCenter, restScale);
        rowShadow = artwork.gameObject.AddComponent<Shadow>();
        rowShadow.effectDistance = new Vector2(0f, -1.6f);
        rowShadow.enabled = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            owner.SelectMiddleFromDetail(Number);
    }

    public void SetSelected(bool value)
    {
        selected = value;
        if (checkmark != null)
            checkmark.SetActive(value);
    }

    private void Update()
    {
        float target = selected ? 1f : hovered ? 0.7f : 0f;
        if (emphasis == target)
            return;

        emphasis = Mathf.MoveTowards(emphasis, target, Time.unscaledDeltaTime * 6f);
        float lift = Mathf.SmoothStep(0f, 1f, emphasis);
        float scale = 1f + 0.026f * lift;
        artwork.localScale = restScale * scale;
        artwork.localPosition = restPosition + centerOffset * (1f - scale) + Vector3.up * (2f * lift);
        rowShadow.effectColor = new Color(0.14f, 0.08f, 0.05f, 0.32f * lift);
        rowShadow.enabled = lift > 0f;
    }
}
