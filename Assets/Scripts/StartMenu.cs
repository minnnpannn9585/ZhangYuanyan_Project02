using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StartMenu : MonoBehaviour
{
    public const string MenuSceneName = "StartMenu";
    internal const string CutsceneSceneName = "Cutscene";
    private const string SavedSceneKey = "MainMenu.LastScene";
    private const string SavedLevelKey = "MainMenu.LastLevel";
    private static readonly Vector2 ArtworkSize = new Vector2(1360f, 764f);
    private static readonly Color ButtonRed = new Color32(198, 0, 0, 255);

    [SerializeField] private string newGameSceneName = CutsceneSceneName;
    [SerializeField] private Sprite titleArt;
    [SerializeField] private Sprite startArt;
    [SerializeField] private Sprite continueArt;
    [SerializeField] private Sprite exitArt;
    [SerializeField] private AudioSource menuClick;
    [SerializeField, Min(0f)] private float menuClickStartTime;
    [SerializeField, Range(0f, 1f)] private float hoverVolume = 0.65f;

    private RectTransform menuLayer;
    private readonly List<(Image Text, Image Glow)> buttonGlows = new List<(Image, Image)>();
    private Material glowMaterial;
    private bool leaving;

    private void Awake()
    {
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        foreach (Button legacyButton in GetComponentsInChildren<Button>(true))
            legacyButton.gameObject.SetActive(false);

        menuLayer = new GameObject("Main Menu Artwork", typeof(RectTransform)).GetComponent<RectTransform>();
        menuLayer.SetParent(transform, false);
        menuLayer.sizeDelta = ArtworkSize;
        Shader glowShader = Resources.Load<Shader>("StartMenuDepth");
        if (glowShader != null && glowShader.isSupported)
        {
            glowMaterial = new Material(glowShader);
            glowMaterial.SetFloat("_Blur", 3.6f);
        }
        PlaceArtwork("Title", titleArt, new Rect(83f, 101f, 415f, 327f));
        AddButton("Start", startArt, new Rect(79f, 536f, 96f, 33f), StartNewGame);
        Button resume = AddButton("Continue", continueArt, new Rect(79f, 598f, 127f, 33f), ContinueGame);
        resume.interactable = GetSavedScene() != null || ManualSaveSlot.Read() != null;
        AddButton("Exit", exitArt, new Rect(79f, 661f, 79f, 32f), ExitGame);
        gameObject.AddComponent<StartMenuAtmosphere>();
        LateUpdate();
    }

    private void LateUpdate()
    {
        Rect canvas = ((RectTransform)transform).rect;
        float scale = Mathf.Min(canvas.width / ArtworkSize.x, canvas.height / ArtworkSize.y);
        menuLayer.localScale = Vector3.one * scale;
        foreach (var pair in buttonGlows)
        {
            // Follow the Button's own color transition, including keyboard focus.
            float amount = Mathf.Clamp01((1f - pair.Text.canvasRenderer.GetColor().g) / (1f - ButtonRed.g));
            pair.Glow.canvasRenderer.SetAlpha(amount * 0.30f);
        }
    }

    private Image PlaceArtwork(string label, Sprite sprite, Rect placement)
    {
        Image image = new GameObject(label, typeof(Image)).GetComponent<Image>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(menuLayer, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.sizeDelta = placement.size;
        rect.anchoredPosition = new Vector2(placement.center.x, -placement.center.y);
        if (sprite != null)
        {
            // Each source is exported as a full-screen transparent layer.
            // Crop the visible region so only the text and its margin are clickable.
            Rect source = sprite.rect;
            Vector2 scale = source.size / ArtworkSize;
            image.sprite = Sprite.Create(sprite.texture, new Rect(
                source.x + placement.x * scale.x,
                source.y + (ArtworkSize.y - placement.yMax) * scale.y,
                placement.width * scale.x, placement.height * scale.y),
                Vector2.one * 0.5f, sprite.pixelsPerUnit);
        }
        image.raycastTarget = false;
        return image;
    }

    private Button AddButton(string label, Sprite sprite, Rect placement, UnityEngine.Events.UnityAction action)
    {
        Image glow = null;
        if (glowMaterial != null && sprite != null)
        {
            const float margin = 8f;
            Rect haloBounds = Rect.MinMaxRect(placement.xMin - margin, placement.yMin - margin,
                placement.xMax + margin, placement.yMax + margin);
            glow = PlaceArtwork(label + " Glow", sprite, haloBounds);
            glow.material = glowMaterial;
            glow.color = ButtonRed;
            glow.canvasRenderer.SetAlpha(0f);
        }
        Image image = PlaceArtwork(label, sprite, placement);
        image.raycastTarget = true;
        image.raycastPadding = new Vector4(-12f, -10f, -12f, -10f);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = colors.selectedColor = ButtonRed;
        colors.pressedColor = new Color32(162, 0, 0, 255);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.42f);
        colors.fadeDuration = 0.14f;
        button.colors = colors;
        button.onClick.AddListener(action);
        var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        hover.callback.AddListener(_ =>
        {
            if (!leaving)
                PlayMenuSound(hoverVolume);
        });
        image.gameObject.AddComponent<EventTrigger>().triggers.Add(hover);
        if (glow != null)
            buttonGlows.Add((image, glow));
        return button;
    }

    private void StartNewGame()
    {
        string sceneName = string.IsNullOrWhiteSpace(newGameSceneName) ? CutsceneSceneName : newGameSceneName;
        if (leaving || !Application.CanStreamedLevelBeLoaded(sceneName))
            return;

        leaving = true;
        TutorialDialogueIntro.BeginNewGame();
        LevelProgress.ResetBag1Intro();
        LevelProgress.ResetAll();
        LevelProgress.SetSelectedLevel(1);
        LevelRunState.BeginNewRun();
        AlbumBoardController.BeginNewBoard();
        AlbumSceneController.ClearPhotoTextureCache();
        PhotoStorage.BeginNewAlbum();
        ManualSaveSlot.Clear();
        SaveCheckpoint(sceneName);
        StartCoroutine(AfterMenuClick(() => SceneFade.LoadScene(sceneName, 0f, 0f)));
    }

    private void ContinueGame()
    {
        if (leaving)
            return;

        string sceneName = GetSavedScene();
        ManualSaveSlot olderSave = sceneName == null || !PlayerPrefs.HasKey(SavedLevelKey)
            ? ManualSaveSlot.Read() : null;
        if (sceneName == null && olderSave == null)
            return;

        leaving = true;
        if (sceneName == null)
        {
            olderSave.RestoreProgress();
            sceneName = LevelProgress.GetLevelSceneName(olderSave.selectedLevel);
        }
        else
        {
            int level = PlayerPrefs.GetInt(SavedLevelKey, LegacyLevel(olderSave));
            LevelProgress.SetSelectedLevel(Mathf.Clamp(level, 1, 5));
        }

        TutorialDialogueIntro.ResumeSavedGame();
        StartCoroutine(AfterMenuClick(() => SceneFade.LoadScene(sceneName, 0f, 0f)));
    }

    private static int LegacyLevel(ManualSaveSlot olderSave)
    {
        if (olderSave != null)
            return olderSave.selectedLevel;

        int level = 1;
        while (level < 5 && LevelProgress.IsCompleted(level))
            level++;
        return level;
    }

    private void ExitGame()
    {
        if (leaving)
            return;
        leaving = true;
        PlayerPrefs.Save();
        StartCoroutine(AfterMenuClick(Quit));
    }

    private IEnumerator AfterMenuClick(System.Action action)
    {
        float remaining = PlayMenuSound(1f);
        if (remaining > 0f)
            yield return new WaitForSecondsRealtime(Mathf.Min(0.15f, remaining));
        action();
    }

    private float PlayMenuSound(float volumeScale)
    {
        if (menuClick == null || menuClick.clip == null)
            return 0f;

        float startTime = menuClickStartTime < menuClick.clip.length ? menuClickStartTime : 0f;
        menuClick.Stop();
        SceneAudioLevels.SetEnvelope(menuClick, volumeScale);
        menuClick.time = startTime;
        menuClick.Play();
        return menuClick.clip.length - startTime;
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static string GetSavedScene()
    {
        string name = PlayerPrefs.GetString(SavedSceneKey);
        if (name == "SampleScene")
            name = LevelProgress.LevelSelectSceneName;
        return !string.IsNullOrEmpty(name) && name != MenuSceneName && name != SavedGameLoading.SceneName &&
               Application.CanStreamedLevelBeLoaded(name) ? name : null;
    }

    internal static void SaveCheckpoint(string sceneName)
    {
        if (sceneName == MenuSceneName || sceneName == SavedGameLoading.SceneName)
            return;

        PlayerPrefs.SetString(SavedSceneKey, sceneName);
        PlayerPrefs.SetInt(SavedLevelKey, LevelProgress.SelectedLevel);
        PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (glowMaterial != null)
            Destroy(glowMaterial);
        if (menuLayer == null)
            return;
        foreach (Image image in menuLayer.GetComponentsInChildren<Image>())
            Destroy(image.sprite);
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

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        string checkpoint = scene.name == AlbumSceneController.SceneName && AlbumSceneController.OpenedFromLevelSelect
            ? LevelProgress.LevelSelectSceneName
            : scene.name;
        StartMenu.SaveCheckpoint(checkpoint);
    }
}
