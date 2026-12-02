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
    private GameObject checkmark;
    private Vector3 baseScale;
    private bool selected;

    public void Initialize(FolderPageController pageOwner, int number, Graphic graphic, GameObject check)
    {
        owner = pageOwner;
        Number = number;
        target = graphic;
        checkmark = check;
        baseScale = graphic.transform.localScale;

        if (checkmark != null)
        {
            checkmark.SetActive(false);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (checkmark != null)
        {
            checkmark.SetActive(true);
        }

        Apply(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (checkmark != null)
        {
            checkmark.SetActive(false);
        }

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

        target.transform.localScale = baseScale * (highlighted ? 1.05f : 1f);
    }
}
