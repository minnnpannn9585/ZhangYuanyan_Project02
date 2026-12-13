using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>Navigation and playback controls for the story scene.</summary>
public sealed class StoryControls : MonoBehaviour
{
    private const KeyCode AutoKey = KeyCode.Tab;
    private const KeyCode LoadKey = KeyCode.S;
    private const KeyCode BackKey = KeyCode.A;

    private readonly List<Image> controls = new List<Image>();
    private Canvas canvas;
    private Image autoOff;
    private Image autoOn;
    private bool leaving;
    private Func<bool> inputAllowed;
    private Action autoChanged;
    private RectTransform viewport;
    private AudioSource clickSound;
    private AudioSource backSound;

    public static bool AutoEnabled { get; private set; }
    internal bool Leaving => leaving;
    private bool CanUse => !leaving && (inputAllowed?.Invoke() ?? true);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        AutoEnabled = false;
    }

    internal static StoryControls Attach(RectTransform parent, Func<bool> inputAllowed = null, Action autoChanged = null)
    {
        var prefab = Resources.Load<GameObject>("StoryControls");
        var viewport = parent.GetComponentInParent<Canvas>()?.rootCanvas.transform as RectTransform ?? parent;
        var controls = Instantiate(prefab, viewport, false).GetComponent<StoryControls>();
        controls.viewport = viewport;
        controls.inputAllowed = inputAllowed;
        controls.autoChanged = autoChanged;
        controls.Initialize();
        return controls;
    }

    private void Initialize()
    {
        canvas = GetComponentInParent<Canvas>();
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (root.name != "Scene Audio")
                continue;

            clickSound = root.transform.Find("SFX - Story Controls Click")?.GetComponent<AudioSource>();
            backSound = root.transform.Find("SFX - Back")?.GetComponent<AudioSource>();
            break;
        }
        FitToViewport();
        Image back = Bind("menu", ReturnToLevelSelect, true, playClickSound: false);
        ReplaceKeyLabel(back, "A", 1341f / 1920f, 23f);
        Bind("load", SaveAndOpen, true);
        autoOff = Bind("auto1", ToggleAuto, false);
        autoOn = Bind("auto2", ToggleAuto, false);
        ReplaceKeyLabel(autoOff, "TAB", 1290f / 1920f, 12f);
        ReplaceKeyLabel(autoOn, "TAB", 1290f / 1920f, 12f);
        RefreshAutoArtwork();
    }

    private void Update()
    {
        if (viewport == null)
            return;
        FitToViewport();
        if (!CanUse)
            return;
        if (Input.GetKeyDown(BackKey))
            ReturnToLevelSelect();
        else if (Input.GetKeyDown(LoadKey))
            SaveAndOpen();
        else if (Input.GetKeyDown(AutoKey))
            ToggleAuto();
    }

    private void FitToViewport()
    {
        Vector2 size = viewport.rect.size;
        Vector3 scale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
        if (transform.localScale != scale)
            transform.localScale = scale;
    }

    private void ReturnToLevelSelect()
    {
        if (Navigate(LevelProgress.LevelSelectSceneName))
            backSound?.Play();
    }

    // The original sprites include keycaps. Replace their lettering in the UI.
    private static void ReplaceKeyLabel(Image image, string key, float anchorX, float width)
    {
        if (image == null)
            return;
        var labelObject = new GameObject("Shortcut " + key, typeof(RectTransform), typeof(Image));
        var plate = labelObject.GetComponent<Image>();
        plate.raycastTarget = false;
        plate.rectTransform.SetParent(image.transform, false);
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = new Vector2(anchorX, 375f / 1080f);
        plate.rectTransform.sizeDelta = new Vector2(width, 10f);

        var glyphObject = new GameObject("Key", typeof(RectTransform), typeof(Text));
        var label = glyphObject.GetComponent<Text>();
        label.raycastTarget = false;
        label.rectTransform.SetParent(plate.transform, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = key == "TAB" ? 6 : 9;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.color = new Color32(48, 48, 48, 255);
        label.text = key;
    }

    private Image Bind(string controlName, UnityEngine.Events.UnityAction click, bool dimOnPress, bool playClickSound = true)
    {
        Image image = transform.Find(controlName)?.GetComponent<Image>();
        if (image == null)
            return null;

        image.raycastTarget = true;
        Sprite sprite = image.overrideSprite;
        if (sprite != null)
        {
            Vector4 padding = DataUtility.GetPadding(sprite);
            Vector2 scale = image.rectTransform.rect.size / sprite.rect.size;
            image.raycastPadding = new Vector4(
                padding.x * scale.x, padding.y * scale.y, padding.z * scale.x, padding.w * scale.y);
        }

        Button button = image.GetComponent<Button>();
        if (button == null)
            button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = dimOnPress ? Selectable.Transition.ColorTint : Selectable.Transition.None;
        if (dimOnPress)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.fadeDuration = 0.04f;
            button.colors = colors;
        }
        button.onClick.AddListener(() =>
        {
            if (!CanUse)
                return;

            if (playClickSound && clickSound != null && clickSound.clip != null)
                clickSound.PlayOneShot(clickSound.clip);
            click();
        });
        image.transform.SetAsLastSibling();
        controls.Add(image);
        return image;
    }

    public bool IsPointerOverControl(Vector2 point)
    {
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        foreach (Image image in controls)
        {
            if (image.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(
                    image.rectTransform, point, eventCamera, image.raycastPadding))
                return true;
        }
        return false;
    }

    private void ToggleAuto()
    {
        if (!CanUse)
            return;

        AutoEnabled = !AutoEnabled;
        RefreshAutoArtwork();
        autoChanged?.Invoke();
    }

    private void RefreshAutoArtwork()
    {
        if (autoOff != null) autoOff.gameObject.SetActive(!AutoEnabled);
        if (autoOn != null) autoOn.gameObject.SetActive(AutoEnabled);
    }

    private void SaveAndOpen()
    {
        if (Navigate(SavedGameLoading.SceneName))
        {
            ManualSaveSlot.SaveCurrentProgress();
            SavedGameLoading.ReturnScene = LevelProgress.LevelSelectSceneName;
        }
    }

    private bool Navigate(string sceneName)
    {
        if (!CanUse || !SceneFade.TryLoadScene(sceneName, 0.25f, 0.25f))
            return false;

        leaving = true;
        ResetSession();
        return true;
    }

    public void StopAuto()
    {
        ResetSession();
        RefreshAutoArtwork();
    }
}
