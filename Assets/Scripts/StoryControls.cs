using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>Navigation and playback controls shared by the story and level select.</summary>
public sealed class StoryControls : MonoBehaviour
{
    internal const string SettingsSceneName = "SettingSence";
    private readonly List<Image> controls = new List<Image>();
    private Canvas canvas;
    private Image autoOff;
    private Image autoOn;
    private bool inStory;
    private bool leaving;

    public static bool AutoEnabled { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        AutoEnabled = false;
    }

    private void Start()
    {
        canvas = GetComponent<Canvas>();
        inStory = gameObject.scene.name == TutorialDialogueIntro.IntroTalkSceneName;
        Bind("setting", () => Navigate(SettingsSceneName), true);
        Bind("menu", () => Navigate(StartMenu.MenuSceneName), true);
        Bind("load", SaveAndOpen, true);
        autoOff = Bind("auto1", ToggleAuto, false);
        autoOn = Bind("auto2", ToggleAuto, false);
        RefreshAutoArtwork();
    }

    private Image Bind(string controlName, UnityEngine.Events.UnityAction click, bool dimOnPress)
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
        button.onClick.AddListener(click);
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
        if (leaving)
            return;

        if (inStory)
        {
            AutoEnabled = !AutoEnabled;
            RefreshAutoArtwork();
        }
        else if (SceneFade.TryLoadScene(TutorialDialogueIntro.IntroTalkSceneName, 0.25f, 0.25f))
        {
            AutoEnabled = true;
            RefreshAutoArtwork();
            leaving = true;
        }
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
        if (leaving || !SceneFade.TryLoadScene(sceneName, 0.25f, 0.25f))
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
