using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Controls the UV beam on the large, draggable copy of the pen.</summary>
public sealed class CounterfeitPenLight : MonoBehaviour, IPointerClickHandler
{
    private GameObject beam;
    private Sprite beamSprite;
    private Texture2D beamTexture;
    private Action onLit;
    private AudioSource toggleSound;
    internal bool IsLit
    {
        get => beam.activeSelf;
        set => beam.SetActive(value);
    }

    public void Initialize(Action onLit, AudioSource lightSound = null)
    {
        this.onLit = onLit;
        toggleSound = lightSound;
        beam = new GameObject("UV Beam", typeof(RectTransform), typeof(Image));
        beam.layer = gameObject.layer;
        var rect = (RectTransform)beam.transform;
        rect.SetParent(transform, false);
        rect.SetAsFirstSibling();
        // The emitter is the silver cap at the bottom of the pen artwork.
        rect.anchorMin = rect.anchorMax = new Vector2(0.42f, 0.069f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(54f, 52f);

        beamTexture = CreateBeamTexture();
        beamSprite = Sprite.Create(beamTexture, new Rect(0f, 0f, beamTexture.width, beamTexture.height),
            new Vector2(0.5f, 0.5f));
        Image image = beam.GetComponent<Image>();
        image.sprite = beamSprite;
        image.raycastTarget = false;
        beam.SetActive(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (beam == null || eventData.button != PointerEventData.InputButton.Left ||
            eventData.dragging || TutorialInputShield.IsActive)
            return;

        bool turnOn = !beam.activeSelf;
        beam.SetActive(turnOn);
        toggleSound?.Play();
        if (turnOn)
            onLit?.Invoke();
    }

    private void OnDisable()
    {
        if (beam != null)
            beam.SetActive(false);
    }

    private void OnDestroy()
    {
        if (beamSprite != null)
            Destroy(beamSprite);
        if (beamTexture != null)
            Destroy(beamTexture);
    }

    private static Texture2D CreateBeamTexture()
    {
        const int width = 48;
        const int height = 64;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float distance = 1f - y / (height - 1f);
            float spread = Mathf.Lerp(0.14f, 0.96f, distance);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, distance);
            for (int x = 0; x < width; x++)
            {
                float side = Mathf.Abs(2f * x / (width - 1f) - 1f) / spread;
                float edge = 1f - Mathf.SmoothStep(0.22f, 1f, side);
                float core = Mathf.Exp(-6f * side * side - 3f * distance);
                pixels[y * width + x] = new Color(
                    Mathf.Lerp(0.60f, 0.91f, core),
                    Mathf.Lerp(0.29f, 0.78f, core),
                    1f,
                    fade * edge * Mathf.Lerp(0.50f, 0.93f, core));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
