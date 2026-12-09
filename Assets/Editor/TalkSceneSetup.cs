using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Optional one-click starter UI for TalkScene. You can ignore it and build
/// your own UI; TalkSceneController works with any assigned Images/Texts/Button.
/// Menu: Tools > Talk Scene > Create Dialogue UI and Asset
/// </summary>
public static class TalkSceneSetup
{
    [MenuItem("Tools/Talk Scene/Open Next Day Talk")]
    private static void OpenNextDayTalk()
    {
        const string scenePath = "Assets/Scenes/NextDayTalkSence.unity";
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (scene.path != scenePath)
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath);
        }

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.GetComponent<TalkSceneController>() == null)
                continue;
            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
            break;
        }
    }

    [MenuItem("Tools/Talk Scene/Create Dialogue UI and Asset")]
    public static void CreateTalkUi()
    {
        CreateTalkUiInternal();
    }

    [MenuItem("GameObject/Talk Scene/Create Dialogue UI and Asset", false, 10)]
    public static void CreateTalkUiFromGameObject()
    {
        CreateTalkUiInternal();
    }

    private static void CreateTalkUiInternal()
    {
        if (GameObject.Find("TalkDialogueUI") != null)
        {
            Selection.activeGameObject = GameObject.Find("TalkDialogueUI");
            EditorUtility.DisplayDialog("Talk Scene", "TalkDialogueUI already exists in this scene.", "OK");
            return;
        }

        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObject = new GameObject(
                "TalkCanvas",
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        TalkDialogue asset = LoadOrCreateDialogueAsset();

        GameObject uiRoot = CreateRectObject("TalkDialogueUI", canvas.transform);
        RectTransform uiRect = uiRoot.GetComponent<RectTransform>();
        Stretch(uiRect);

        GameObject bgObject = CreateRectObject("Background", uiRoot.transform);
        Stretch(bgObject.GetComponent<RectTransform>());
        Image bg = bgObject.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.1f, 1f);
        bg.raycastTarget = false;

        GameObject characterObject = CreateRectObject("Character", uiRoot.transform);
        RectTransform characterRect = characterObject.GetComponent<RectTransform>();
        characterRect.anchorMin = new Vector2(0.5f, 0f);
        characterRect.anchorMax = new Vector2(0.5f, 0f);
        characterRect.pivot = new Vector2(0.5f, 0f);
        characterRect.anchoredPosition = new Vector2(0f, 80f);
        characterRect.sizeDelta = new Vector2(760f, 900f);
        Image character = characterObject.AddComponent<Image>();
        character.preserveAspect = true;
        character.raycastTarget = false;

        GameObject panelObject = CreateRectObject("DialoguePanel", uiRoot.transform);
        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(1f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(0f, 320f);
        Image panel = panelObject.AddComponent<Image>();
        panel.color = new Color(0.03f, 0.03f, 0.04f, 0.78f);
        panel.raycastTarget = false;

        GameObject speakerObject = CreateRectObject("SpeakerName", panelObject.transform);
        RectTransform speakerRect = speakerObject.GetComponent<RectTransform>();
        speakerRect.anchorMin = new Vector2(0f, 1f);
        speakerRect.anchorMax = new Vector2(0f, 1f);
        speakerRect.pivot = new Vector2(0f, 1f);
        speakerRect.anchoredPosition = new Vector2(44f, -18f);
        speakerRect.sizeDelta = new Vector2(700f, 56f);
        Text speaker = speakerObject.AddComponent<Text>();
        speaker.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        speaker.fontSize = 32;
        speaker.fontStyle = FontStyle.Bold;
        speaker.color = new Color(1f, 0.88f, 0.55f);
        speaker.alignment = TextAnchor.MiddleLeft;
        speaker.raycastTarget = false;

        GameObject contentObject = CreateRectObject("DialogueText", panelObject.transform);
        RectTransform contentRect = contentObject.GetComponent<RectTransform>();
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = new Vector2(44f, 38f);
        contentRect.offsetMax = new Vector2(-220f, -78f);
        Text content = contentObject.AddComponent<Text>();
        content.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        content.fontSize = 28;
        content.color = Color.white;
        content.alignment = TextAnchor.UpperLeft;
        content.horizontalOverflow = HorizontalWrapMode.Wrap;
        content.verticalOverflow = VerticalWrapMode.Overflow;
        content.raycastTarget = false;

        GameObject nextObject = CreateRectObject("NextButton", panelObject.transform);
        RectTransform nextRect = nextObject.GetComponent<RectTransform>();
        nextRect.anchorMin = new Vector2(1f, 0f);
        nextRect.anchorMax = new Vector2(1f, 0f);
        nextRect.pivot = new Vector2(1f, 0f);
        nextRect.anchoredPosition = new Vector2(-40f, 30f);
        nextRect.sizeDelta = new Vector2(170f, 58f);
        Image nextImage = nextObject.AddComponent<Image>();
        nextImage.color = new Color(0.72f, 0.52f, 0.24f, 0.95f);
        Button nextButton = nextObject.AddComponent<Button>();
        nextButton.targetGraphic = nextImage;

        GameObject nextLabelObject = CreateRectObject("Label", nextObject.transform);
        Stretch(nextLabelObject.GetComponent<RectTransform>());
        Text nextLabel = nextLabelObject.AddComponent<Text>();
        nextLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        nextLabel.fontSize = 26;
        nextLabel.fontStyle = FontStyle.Bold;
        nextLabel.color = Color.white;
        nextLabel.alignment = TextAnchor.MiddleCenter;
        nextLabel.raycastTarget = false;
        nextLabel.text = "NEXT >";

        TalkSceneController controller = uiRoot.AddComponent<TalkSceneController>();
        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("dialogue").objectReferenceValue = asset;
        serialized.FindProperty("backgroundImage").objectReferenceValue = bg;
        serialized.FindProperty("characterImage").objectReferenceValue = character;
        serialized.FindProperty("characterRoot").objectReferenceValue = characterObject;
        serialized.FindProperty("speakerText").objectReferenceValue = speaker;
        serialized.FindProperty("contentText").objectReferenceValue = content;
        serialized.FindProperty("nextButton").objectReferenceValue = nextButton;
        serialized.FindProperty("nextSceneName").stringValue = LevelProgress.LevelSelectSceneName;
        serialized.FindProperty("advanceWithSpace").boolValue = true;
        serialized.FindProperty("advanceWithClick").boolValue = true;

        Font dialogueFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BrandonGrotesque-Black.ttf");
        if (dialogueFont != null)
        {
            serialized.FindProperty("dialogueFont").objectReferenceValue = dialogueFont;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = uiRoot;
        EditorGUIUtility.PingObject(asset);
    }

    private static TalkDialogue LoadOrCreateDialogueAsset()
    {
        const string folder = "Assets/Dialogues";
        const string path = folder + "/TalkDialogue.asset";

        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets", "Dialogues");
        }

        TalkDialogue asset = AssetDatabase.LoadAssetAtPath<TalkDialogue>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<TalkDialogue>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
        }

        return asset;
    }

    private static GameObject CreateRectObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
