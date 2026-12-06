using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public sealed class TutorialTip : MonoBehaviour
{
    private const float CycleSeconds = 1.65f;
    private const float BumpSeconds = 0.7f;

    private RectTransform rect;
    private Vector3 baseScale;
    private float shownAt;

    public static float PulseAlpha(float startedAt)
    {
        float phase = Mathf.Repeat((Time.unscaledTime - startedAt) / 1.2f, 1f);
        return Mathf.Lerp(0.3f, 1f, 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * phase));
    }

    /// <summary>
    /// Squared sine bump in [0, 1] that repeats with the same cycle as the
    /// tip bounce, so highlighted targets can "move" together with the tip.
    /// </summary>
    public static float PulseBump(float startedAt)
    {
        float cycleTime = Mathf.Repeat(Time.unscaledTime - startedAt, CycleSeconds);
        float bump = Mathf.Sin(Mathf.PI * Mathf.Clamp01(cycleTime / BumpSeconds));
        return bump * bump;
    }

    private void Awake()
    {
        rect = (RectTransform)transform;
        baseScale = rect.localScale;
    }

    public void Show(Vector2 position)
    {
        gameObject.SetActive(true);
        rect.anchoredPosition = position;
        rect.localScale = baseScale;
        rect.SetAsLastSibling();
        shownAt = Time.unscaledTime;
    }

    public void ShowBeside(RectTransform target)
    {
        Vector3 corner = target.TransformPoint(target.rect.max);
        Vector2 position = transform.parent.InverseTransformPoint(corner);
        Show(position + new Vector2(8f, 8f));
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        rect.localScale = baseScale * (1f + 0.2f * PulseBump(shownAt));
    }
}
