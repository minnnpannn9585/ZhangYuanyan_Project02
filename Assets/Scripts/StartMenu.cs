using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public class StartMenu : MonoBehaviour
{
    public const string MenuSceneName = "StartMenu";
    internal const string CutsceneSceneName = "Cutscene";
    private const string LegacyLevelSelectSceneName = "SampleScene";
    private const string DefaultStartSceneName = CutsceneSceneName;
    internal const string SavedSceneKey = "MainMenu.LastScene";

    private const float MenuButtonLeft = 112f;
    private const float MenuButtonWidth = 500f;
    private const float MenuButtonHeight = 104f;
    private const float MenuButtonTopY = 140f;
    private const float MenuButtonSpacing = 140f;

    [SerializeField] private string newGameSceneName = DefaultStartSceneName;

    private Button startButton;
    private Button loadButton;
    private Font builtInFont;

    private void Awake()
    {
        builtInFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CacheButtons();
        DisableBackgroundRaycasts();
        ConfigureMenuButtons();
        gameObject.AddComponent<StartMenuAtmosphere>();
    }

    private void Start()
    {
        BindButtons();
        RefreshLoadButton();
    }

    private void CacheButtons()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        foreach (Button button in buttons)
        {
            switch (button.name)
            {
                case "StartButton":
                    startButton = button;
                    break;
                case "LoadBtn":
                    loadButton = button;
                    break;
            }
        }
    }

    /// <summary>
    /// The menu scene is assembled from several full-screen artwork images.
    /// They must not swallow clicks meant for the buttons on the left.
    /// </summary>
    private void DisableBackgroundRaycasts()
    {
        Image[] images = GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            if (image.GetComponent<Button>() != null)
            {
                continue;
            }

            image.raycastTarget = false;
        }
    }

    private void BindButtons()
    {
        if (startButton != null)
        {
            startButton.onClick.RemoveListener(StartNewGame);
            startButton.onClick.AddListener(StartNewGame);
        }

        if (loadButton != null)
        {
            loadButton.onClick.RemoveListener(LoadSavedGame);
            loadButton.onClick.AddListener(LoadSavedGame);
        }
    }

    private void ConfigureMenuButtons()
    {
        ConfigureMenuButton(startButton, "Start", 0);
        ConfigureMenuButton(loadButton, "Load", 1);
    }

    private void ConfigureMenuButton(Button button, string label, int verticalIndex)
    {
        if (button == null)
        {
            return;
        }

        RectTransform buttonRect = button.transform as RectTransform;
        if (buttonRect != null)
        {
            buttonRect.anchorMin = new Vector2(0f, 0.5f);
            buttonRect.anchorMax = new Vector2(0f, 0.5f);
            buttonRect.pivot = new Vector2(0f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(
                MenuButtonLeft,
                MenuButtonTopY - verticalIndex * MenuButtonSpacing);
            buttonRect.sizeDelta = new Vector2(MenuButtonWidth, MenuButtonHeight);
        }

        Image buttonImage = button.GetComponent<Image>();
        if (buttonImage != null)
        {
            buttonImage.color = new Color(0.71f, 0.52f, 0.23f, 0.96f);
            buttonImage.type = Image.Type.Sliced;
            buttonImage.raycastTarget = true;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 1f);
        colors.highlightedColor = new Color(1f, 0.95f, 0.85f, 1f);
        colors.pressedColor = new Color(0.85f, 0.8f, 0.72f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
        button.colors = colors;

        Text labelText = button.GetComponentInChildren<Text>(true);
        if (labelText == null)
        {
            labelText = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            labelText.rectTransform.SetParent(buttonRect, false);
        }

        RectTransform labelRect = labelText.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        labelText.font = builtInFont;
        labelText.fontSize = 34;
        labelText.fontStyle = FontStyle.Bold;
        labelText.alignment = TextAnchor.MiddleCenter;
        labelText.color = new Color(0.18f, 0.12f, 0.05f, 1f);
        labelText.text = label;
        labelText.raycastTarget = false;

        // The menu artwork contains full-screen photos; keep the buttons on top
        // so they render above the artwork and receive clicks.
        button.transform.SetAsLastSibling();
    }

    private void StartNewGame()
    {
        string sceneName = string.IsNullOrWhiteSpace(newGameSceneName)
            ? DefaultStartSceneName
            : newGameSceneName;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            bool hasExistingProgress = !string.IsNullOrEmpty(GetSavedSceneName()) ||
                                       LevelProgress.IsLevel1Completed || LevelProgress.IsBag1IntroPlayed;
            TutorialDialogueIntro.BeginNewGame(hasExistingProgress);
            LevelProgress.ResetBag1Intro();
            LevelProgress.ResetAll();
        }

        LoadScene(sceneName);
    }

    private void LoadSavedGame()
    {
        if (ManualSaveSlot.Read() != null)
        {
            SavedGameLoading.ReturnScene = MenuSceneName;
            LoadScene(SavedGameLoading.SceneName);
            return;
        }

        string savedSceneName = GetSavedSceneName();
        if (string.IsNullOrEmpty(savedSceneName))
        {
            RefreshLoadButton();
            return;
        }

        if (Application.CanStreamedLevelBeLoaded(savedSceneName))
            TutorialDialogueIntro.ResumeSavedGame();

        LoadScene(savedSceneName);
    }

    private void LoadScene(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene '{sceneName}' is not available in Build Settings.");

            if (sceneName == GetSavedSceneName())
            {
                PlayerPrefs.DeleteKey(SavedSceneKey);
                PlayerPrefs.Save();
                RefreshLoadButton();
            }

            return;
        }

        SaveLastScene(sceneName);
        SceneManager.LoadScene(sceneName);
    }

    private void RefreshLoadButton()
    {
        if (loadButton == null)
        {
            return;
        }

        string savedSceneName = GetSavedSceneName();
        loadButton.interactable = ManualSaveSlot.Read() != null ||
                                  (!string.IsNullOrEmpty(savedSceneName) &&
                                   Application.CanStreamedLevelBeLoaded(savedSceneName));
    }

    internal static string GetSavedSceneName()
    {
        if (!PlayerPrefs.HasKey(SavedSceneKey))
        {
            return string.Empty;
        }

        string savedSceneName = PlayerPrefs.GetString(SavedSceneKey, string.Empty);
        if (savedSceneName == LegacyLevelSelectSceneName ||
            savedSceneName == TutorialDialogueIntro.IntroTalkSceneName)
        {
            savedSceneName = LevelProgress.LevelSelectSceneName;
        }

        return IsResumableScene(savedSceneName) ? savedSceneName : string.Empty;
    }

    internal static bool IsResumableScene(string sceneName)
    {
        return !string.IsNullOrWhiteSpace(sceneName) &&
               sceneName != MenuSceneName &&
               sceneName != CutsceneSceneName &&
               sceneName != SavedGameLoading.SceneName &&
               Application.CanStreamedLevelBeLoaded(sceneName);
    }

    private static void SaveLastScene(string sceneName)
    {
        if (!IsResumableScene(sceneName))
        {
            return;
        }

        PlayerPrefs.SetString(SavedSceneKey, sceneName);
        PlayerPrefs.Save();
    }
}

public static class SceneResumeBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterCallbacks()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
    {
        if (StartMenu.IsResumableScene(scene.name) &&
            (scene.name != TutorialDialogueIntro.IntroTalkSceneName || !PlayerPrefs.HasKey(StartMenu.SavedSceneKey)))
        {
            PlayerPrefs.SetString(StartMenu.SavedSceneKey, scene.name);
            PlayerPrefs.Save();
        }
    }
}
