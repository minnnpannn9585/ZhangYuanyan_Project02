using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class NightInterlude : MonoBehaviour
{
    [SerializeField] private Font font;
    [SerializeField, Min(1)] private int fontSize = 36;
    [SerializeField] private string firstLine = "That night... I barely slept at all...";
    [SerializeField] private string secondLine = "How could it all be such a coincidence... when I was least expecting it...";
    [SerializeField] private string thirdLine = "It happened...";
    [SerializeField] private string nextDay = "(The next day)";
    [SerializeField] private string nextSceneName = "NextDayTalkSence";

    private const float WordEntrance = 1.42f;
    private const float WordExit = 1.34f;
    private const float WordStagger = 0.068f;
    private const float ExitStagger = 0.085f;
    private const float LineGapSeconds = 2f;
    private static readonly Color Ink = Color.white;
    private static readonly Color BackInk = new Color(0.50f, 0.51f, 0.53f);

    private IEnumerator Start()
    {
        Image black = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.rectTransform.SetParent(transform, false);
        black.rectTransform.anchorMin = Vector2.zero;
        black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = black.rectTransform.offsetMax = Vector2.zero;
        black.color = Color.black;
        black.raycastTarget = false;

        yield return new WaitForSecondsRealtime(0.35f);
        yield return PlayWords(firstLine, 1.6f);
        yield return new WaitForSecondsRealtime(LineGapSeconds);
        yield return PlayWords(secondLine, 2f);
        yield return new WaitForSecondsRealtime(LineGapSeconds);
        yield return PlayWords(thirdLine, 1.35f);
        yield return new WaitForSecondsRealtime(3f);

        Text day = CreateText(nextDay, transform);
        day.rectTransform.sizeDelta = new Vector2(day.preferredWidth + 4f, fontSize * 1.5f);
        yield return Animate(0.85f, time => SetOpacity(day, Mathf.SmoothStep(0f, 1f, time / 0.85f)));
        yield return new WaitForSecondsRealtime(2.15f);
        yield return Animate(0.9f, time => SetOpacity(day, 1f - Mathf.SmoothStep(0f, 1f, time / 0.9f)));
        Destroy(day.gameObject);
        SceneFade.LoadScene(nextSceneName, 0f, 0f);
    }

    private IEnumerator PlayWords(string line, float readingTime)
    {
        string[] words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            yield break;

        var row = new GameObject("Interlude line", typeof(RectTransform)).GetComponent<RectTransform>();
        row.SetParent(transform, false);
        var labels = new Text[words.Length];
        var dust = new InterludeWordDust[words.Length];
        var centers = new Vector2[words.Length];
        float space = fontSize * 0.23f;
        float width = 0f;
        for (int i = 0; i < words.Length; i++)
        {
            Text label = CreateText(words[i], row);
            float wordWidth = label.preferredWidth;
            label.rectTransform.sizeDelta = new Vector2(wordWidth + 2f, fontSize * 1.5f);
            SetOpacity(label, 0f);
            labels[i] = label;
            dust[i] = label.gameObject.AddComponent<InterludeWordDust>();
            centers[i] = Vector2.right * (width + wordWidth * 0.5f);
            width += wordWidth + space;
        }
        width -= space;
        float fit = Mathf.Min(1f, ((RectTransform)transform).rect.width * 0.87f / Mathf.Max(1f, width));
        row.localScale = Vector3.one * fit;
        for (int i = 0; i < centers.Length; i++)
            centers[i].x -= width * 0.5f;

        yield return Animate(WordEntrance + WordStagger * (words.Length - 1), time =>
        {
            for (int i = 0; i < labels.Length; i++)
            {
                float t = Mathf.Clamp01((time - i * WordStagger) / WordEntrance);
                float side = i % 2 == 0 ? -1f : 1f;
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.96f, t));
                float yaw = 180f * (1f - turn);
                float remaining = 1f - t;
                float sway = Mathf.Sin(t * Mathf.PI) * remaining;
                labels[i].rectTransform.anchoredPosition = centers[i] +
                    new Vector2(side * (5f * remaining * remaining + 3f * sway), 4f * remaining + 2f * sway);
                labels[i].rectTransform.localRotation = Quaternion.Euler(
                    4f * sway, side * yaw, side * 5f * sway);
                Color face = Color.Lerp(BackInk, Ink, Mathf.InverseLerp(76f, 9f, Mathf.Abs(yaw)));
                face.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.14f, t));
                labels[i].color = face;
            }
        });

        yield return new WaitForSecondsRealtime(readingTime);
        yield return Animate(WordExit + ExitStagger * (words.Length - 1), time =>
        {
            for (int i = labels.Length - 1; i >= 0; i--)
            {
                float delay = (labels.Length - 1 - i) * ExitStagger;
                dust[i].SetProgress(Mathf.Clamp01((time - delay) / WordExit));
            }
        });
        row.gameObject.SetActive(false);
        Destroy(row.gameObject);
    }

    private Text CreateText(string value, Transform parent)
    {
        Text label = new GameObject(value, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(parent, false);
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.text = value;
        SetOpacity(label, 0f);
        return label;
    }

    private static void SetOpacity(Text label, float opacity) =>
        label.color = new Color(Ink.r, Ink.g, Ink.b, opacity);

    private static IEnumerator Animate(float duration, Action<float> apply)
    {
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            apply(time);
            yield return null;
        }
        apply(duration);
    }
}

internal sealed class InterludeWordDust : BaseMeshEffect
{
    private const int Columns = 5;
    private const int Rows = 6;
    private readonly List<UIVertex> source = new List<UIVertex>();
    private readonly UIVertex[] grain = new UIVertex[4];
    private float progress;
    private Quaternion driftRotation = Quaternion.identity;

    public void SetDriftDirection(Vector2 direction)
    {
        float angle = Vector2.SignedAngle(new Vector2(1f, 0.48f), direction);
        driftRotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void SetProgress(float value)
    {
        if (progress == value)
            return;
        progress = value;
        graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || progress <= 0f)
            return;
        if (progress >= 1f)
        {
            mesh.Clear();
            return;
        }

        source.Clear();
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            var vertex = new UIVertex();
            mesh.PopulateUIVertex(ref vertex, i);
            source.Add(vertex);
        }
        mesh.Clear();

        for (int i = 0; i + 3 < source.Count; i += 4)
        {
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
                AddGrain(mesh, i, x, y);
        }
    }

    private void AddGrain(VertexHelper mesh, int letter, int x, int y)
    {
        int seed = letter * 73 + x * 17 + y * 37;
        float variation = Hash(seed);
        float travel = Mathf.Clamp01((progress - variation * 0.28f) / 0.72f);
        if (travel >= 1f)
            return;

        float move = Mathf.SmoothStep(0f, 1f, travel);
        float rise = move * (1f - 0.2f * move);
        float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 1f, travel));
        Vector3 drift = driftRotation *
            new Vector3((48f + 83f * variation) * move, (19f + 46f * Hash(seed + 5)) * rise);
        float shrink = Mathf.Lerp(1f, 0.24f, Mathf.SmoothStep(0f, 1f, travel));
        Vector3 center = Sample(letter, (x + 0.5f) / Columns, (y + 0.5f) / Rows).position;
        grain[0] = Sample(letter, x / (float)Columns, y / (float)Rows);
        grain[1] = Sample(letter, (x + 1f) / Columns, y / (float)Rows);
        grain[2] = Sample(letter, (x + 1f) / Columns, (y + 1f) / Rows);
        grain[3] = Sample(letter, x / (float)Columns, (y + 1f) / Rows);
        for (int i = 0; i < grain.Length; i++)
        {
            grain[i].position = center + (grain[i].position - center) * shrink + drift;
            var color = grain[i].color;
            color.a = (byte)Mathf.RoundToInt(color.a * opacity);
            grain[i].color = color;
        }
        mesh.AddUIVertexQuad(grain);
    }

    private UIVertex Sample(int letter, float x, float y)
    {
        UIVertex a = source[letter], b = source[letter + 1], c = source[letter + 2], d = source[letter + 3];
        a.position = Vector3.Lerp(Vector3.Lerp(a.position, b.position, x), Vector3.Lerp(d.position, c.position, x), y);
        a.uv0 = Vector4.Lerp(Vector4.Lerp(a.uv0, b.uv0, x), Vector4.Lerp(d.uv0, c.uv0, x), y);
        return a;
    }

    private static float Hash(int seed) => ((seed * 61 + 19) % 103) / 102f;
}
