using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Drives the SampleScene level-select screen.
/// Only level 1 exists for now; the bag stays grey until the level is cleared.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Level Select")]
    [SerializeField] private GameObject levelSelectCanvas;
    [SerializeField] private TransitionImage transitionImage;
    [SerializeField] private Graphic backIcon;
    [SerializeField] private Graphic backLabel;
    [SerializeField] private Graphic albumIcon;
    [SerializeField] private AudioSource backSound;

    [Header("Scenes")]
    [SerializeField] private string level1SceneName = LevelProgress.Level1SceneName;

    private bool isLeavingLevelSelect;

    private void Awake()
    {
        if (levelSelectCanvas == null)
        {
            levelSelectCanvas = FindSceneObject("LevelSelectCanvas");
        }

        if (transitionImage == null)
        {
            transitionImage = FindFirstObjectByType<TransitionImage>(FindObjectsInactive.Include);
        }

        if (levelSelectCanvas != null)
        {
            levelSelectCanvas.SetActive(true);
        }
    }

    private void Start()
    {
        RefreshLevelSelect();
        BindNavigation(backIcon, ReturnToMenu);
        BindNavigation(backLabel, ReturnToMenu);
        BindNavigation(albumIcon, OpenAlbum);
    }

    private static void BindNavigation(Graphic graphic, UnityEngine.Events.UnityAction action)
    {
        if (graphic == null)
            return;

        Button button = graphic.GetComponent<Button>();
        if (button == null)
            button = graphic.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(action);
    }

    private void OpenAlbum()
    {
        if (!isLeavingLevelSelect && AlbumSceneController.TryOpenFromLevelSelect())
            isLeavingLevelSelect = true;
    }

    private void ReturnToMenu()
    {
        if (isLeavingLevelSelect || !SceneFade.TryLoadScene(StartMenu.MenuSceneName, 0.65f, 0.5f))
            return;

        backSound?.Play();
        isLeavingLevelSelect = true;
    }

    public void RefreshLevelSelect()
    {
        if (levelSelectCanvas != null)
        {
            levelSelectCanvas.SetActive(true);
        }
    }

    public void EnterLevel(int levelNumber)
    {
        if (isLeavingLevelSelect)
        {
            return;
        }

        string sceneName = GetSceneName(levelNumber);
        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene '{sceneName}' for level {levelNumber} is not available in Build Settings.");
            return;
        }

        isLeavingLevelSelect = true;
        LevelProgress.SetSelectedLevel(levelNumber);

        if (transitionImage != null)
        {
            transitionImage.PlayTransition(() => SceneManager.LoadScene(sceneName));
            return;
        }

        SceneFade.LoadScene(sceneName, 0f, 0f);
    }

    private string GetSceneName(int levelNumber)
    {
        if (levelNumber == 1)
        {
            return string.IsNullOrWhiteSpace(level1SceneName)
                ? LevelProgress.Level1SceneName
                : level1SceneName;
        }

        return LevelProgress.GetLevelSceneName(levelNumber);
    }

    private static GameObject FindSceneObject(string objectName)
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform sceneTransform in transforms)
        {
            if (sceneTransform.name == objectName)
            {
                return sceneTransform.gameObject;
            }
        }

        return null;
    }
}
