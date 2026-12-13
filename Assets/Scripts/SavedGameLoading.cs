using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SavedGameLoading : MonoBehaviour
{
    internal const string SceneName = "LoadingSence";
    private static readonly Color32 BackgroundColor = new Color32(29, 23, 20, 255);
    private static readonly Color32 PanelColor = new Color32(55, 43, 36, 255);
    private static readonly Color32 InkColor = new Color32(244, 228, 197, 255);
    private static readonly Color32 ButtonColor = new Color32(111, 77, 45, 255);

    internal static string ReturnScene { get; set; } = LevelProgress.LevelSelectSceneName;
    [SerializeField] private AudioSource backSound;
    private Font font;
    private bool leaving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        ReturnScene = LevelProgress.LevelSelectSceneName;
    }

    private void Start()
    {
        if (Camera.allCamerasCount == 0)
        {
            var cameraObject = new GameObject("Save Screen Camera", typeof(Camera));
            cameraObject.transform.SetParent(transform, false);
            Camera camera = cameraObject.GetComponent<Camera>();
            if (FindFirstObjectByType<AudioListener>() == null)
                cameraObject.AddComponent<AudioListener>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;
            camera.cullingMask = 0;
        }

        var canvasObject = new GameObject("Saved Game Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        if (EventSystem.current == null)
        {
            var events = new GameObject("Save Screen Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(transform, false);
        }

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Image background = CreateImage(canvas.transform, "Background", Vector2.zero, Vector2.zero, BackgroundColor);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        background.rectTransform.offsetMin = background.rectTransform.offsetMax = Vector2.zero;

        Image panel = CreateImage(background.transform, "Save Slot", new Vector2(720f, 430f), Vector2.zero, PanelColor);
        Label(panel.transform, "Title", "Saved Game", new Vector2(0f, 145f), new Vector2(620f, 56f), 38);

        ManualSaveSlot slot = ManualSaveSlot.Read();
        if (slot != null)
        {
            string date = DateTimeOffset.FromUnixTimeSeconds(slot.savedAt).ToLocalTime().ToString("yyyy-MM-dd  HH:mm");
            Label(panel.transform, "Progress", $"Level {slot.selectedLevel}  ·  {slot.completedLevels.Length} cleared",
                new Vector2(0f, 57f), new Vector2(620f, 42f), 27);
            Label(panel.transform, "Saved At", date, new Vector2(0f, 10f), new Vector2(620f, 38f), 22);
            CreateButton(panel.transform, "Continue", new Vector2(115f, -117f), () => Restore(slot));
            CreateButton(panel.transform, "Back", new Vector2(-115f, -117f), GoBack);
        }
        else
        {
            Label(panel.transform, "Empty Slot", "No saved game", new Vector2(0f, 35f), new Vector2(620f, 48f), 27);
            CreateButton(panel.transform, "Back", new Vector2(0f, -117f), GoBack);
        }
    }

    private void Restore(ManualSaveSlot slot)
    {
        if (leaving || !SceneFade.TryLoadScene(LevelProgress.LevelSelectSceneName, 0.25f, 0.25f))
            return;

        leaving = true;
        slot.RestoreProgress();
        TutorialDialogueIntro.ResumeSavedGame();
    }

    private void GoBack()
    {
        if (leaving || !SceneFade.TryLoadScene(ReturnScene, 0.25f, 0.25f))
            return;

        leaving = true;
        backSound?.Play();
    }

    private void CreateButton(Transform parent, string title, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        Vector2 size = new Vector2(206f, 56f);
        Image image = CreateImage(parent, title, size, position, ButtonColor);
        image.raycastTarget = true;
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        button.colors = colors;
        button.onClick.AddListener(action);
        Label(image.transform, "Label", title, Vector2.zero, size, 24);
    }

    private static Image CreateImage(Transform parent, string objectName, Vector2 size, Vector2 position, Color color)
    {
        var image = new GameObject(objectName, typeof(Image)).GetComponent<Image>();
        Place(image.rectTransform, parent, size, position);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void Label(Transform parent, string objectName, string value, Vector2 position, Vector2 size, int fontSize)
    {
        var label = new GameObject(objectName, typeof(Text)).GetComponent<Text>();
        Place(label.rectTransform, parent, size, position);
        label.font = font;
        label.fontSize = fontSize;
        label.text = value;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = InkColor;
        label.raycastTarget = false;
    }

    private static void Place(RectTransform rect, Transform parent, Vector2 size, Vector2 position)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}

[Serializable]
internal sealed class ManualSaveSlot
{
    private const string SlotKey = "Progress.ManualSave";
    private static int restoredLevel;

    internal static void Clear()
    {
        restoredLevel = 0;
        PlayerPrefs.DeleteKey(SlotKey);
    }
    public int selectedLevel;
    public int[] completedLevels;
    public long savedAt;

    internal static void SaveCurrentProgress()
    {
        var slot = new ManualSaveSlot
        {
            selectedLevel = LevelProgress.SelectedLevel,
            completedLevels = LevelProgress.CaptureCompletedLevels(),
            savedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        };
        PlayerPrefs.SetString(SlotKey, JsonUtility.ToJson(slot));
        PlayerPrefs.Save();
    }

    internal static ManualSaveSlot Read()
    {
        string data = PlayerPrefs.GetString(SlotKey);
        if (string.IsNullOrEmpty(data))
            return null;

        try
        {
            var slot = JsonUtility.FromJson<ManualSaveSlot>(data);
            return slot != null && slot.completedLevels != null &&
                   !string.IsNullOrEmpty(LevelProgress.GetLevelSceneName(slot.selectedLevel)) ? slot : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal void RestoreProgress()
    {
        LevelProgress.RestoreCompletedLevels(completedLevels);
        LevelProgress.SetSelectedLevel(selectedLevel);
        restoredLevel = selectedLevel;
    }

    internal static int ConsumeRestoredLevel()
    {
        int level = restoredLevel;
        restoredLevel = 0;
        return level;
    }
}
