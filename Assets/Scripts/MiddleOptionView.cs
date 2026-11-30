using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One of the middle1..middle5 labels in the enlarged middle view.
/// Hover raises/darkens it; click selects it for the yes/think-again box.
/// </summary>
public class MiddleOptionView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public int Number { get; private set; }

    private FolderPageController owner;
    private Graphic target;
    private Color baseColor;
    private Vector3 baseScale;
    private bool selected;

    public void Initialize(FolderPageController pageOwner, int number, Graphic graphic)
    {
        owner = pageOwner;
        Number = number;
        target = graphic;
        baseColor = graphic.color;
        baseScale = graphic.transform.localScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Apply(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Apply(selected);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        owner.SelectMiddleFromDetail(Number);
    }

    public void SetSelected(bool value)
    {
        selected = value;
        Apply(selected);
    }

    private void Apply(bool highlighted)
    {
        if (target == null)
        {
            return;
        }

        target.transform.localScale = baseScale * (highlighted ? 1.08f : 1f);
        target.color = highlighted
            ? Color.Lerp(baseColor, Color.black, 0.22f)
            : baseColor;
    }
}
