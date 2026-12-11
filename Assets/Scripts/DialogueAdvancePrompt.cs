using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class DialogueAdvancePrompt : MaskableGraphic, IPointerClickHandler
{
    internal static readonly Vector2 BoxCorner = new Vector2(0.944f, 0.065f);
    private UnityAction advance;
    private float shownAt;

    internal static DialogueAdvancePrompt Create(RectTransform parent, UnityAction advance, Vector2 anchor)
    {
        var promptObject = new GameObject("Continue Dialogue", typeof(RectTransform), typeof(DialogueAdvancePrompt));
        promptObject.SetActive(false);
        promptObject.layer = parent.gameObject.layer;
        var prompt = promptObject.GetComponent<DialogueAdvancePrompt>();
        prompt.advance = advance;
        prompt.rectTransform.SetParent(parent, false);
        prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = anchor;
        prompt.rectTransform.sizeDelta = new Vector2(52f, 40f);
        return prompt;
    }

    internal void Show(bool visible)
    {
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }

    internal bool IsUnderPointer()
    {
        if (!isActiveAndEnabled || canvas == null)
            return false;
        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint(rectTransform, Input.mousePosition, eventCamera);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && isActiveAndEnabled)
            advance?.Invoke();
    }

    protected override void OnEnable()
    {
        shownAt = Time.unscaledTime;
        base.OnEnable();
    }

    private void Update() => SetVerticesDirty();

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float cycle = Mathf.Repeat((Time.unscaledTime - shownAt) / 0.92f, 1f);
        float lift = 7f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(cycle / 0.72f));
        Vector2 center = rectTransform.rect.center + Vector2.up * lift;
        mesh.AddVert(center + new Vector2(-11f, 6f), Color.white, Vector2.zero);
        mesh.AddVert(center + new Vector2(11f, 6f), Color.white, Vector2.zero);
        mesh.AddVert(center + new Vector2(0f, -7f), Color.white, Vector2.zero);
        mesh.AddTriangle(0, 1, 2);
    }
}
