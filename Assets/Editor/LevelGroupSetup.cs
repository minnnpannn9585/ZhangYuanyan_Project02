using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates empty Level1Root..Level5Root groups under GameScene's Canvas and
/// moves the existing level-1 props into Level1Root. Run once from
/// Tools > Setup Level Prop Groups.
/// </summary>
public static class LevelGroupSetup
{
    private const string ScenePath = "Assets/Scenes/GameScene.unity";

    [MenuItem("Tools/Setup Level Prop Groups")]
    public static void Setup()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("LevelGroupSetup: Canvas was not found in GameScene.");
            return;
        }

        Transform canvasTransform = canvas.transform;
        GameObject[] roots = new GameObject[5];

        for (int i = 0; i < roots.Length; i++)
        {
            string rootName = "Level" + (i + 1) + "Root";
            Transform existing = canvasTransform.Find(rootName);
            GameObject root = existing != null
                ? existing.gameObject
                : new GameObject(rootName, typeof(RectTransform));

            root.layer = 5;
            root.transform.SetParent(canvasTransform, false);
            root.transform.SetSiblingIndex(1 + i);

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;

            root.SetActive(i == 0);
            roots[i] = root;
        }

        MoveLevelProps(canvasTransform, roots[0].transform, "Image关卡一");
        MoveLevelProps(canvasTransform, roots[4].transform, "Image关卡五");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("LevelGroupSetup: Level1Root..Level5Root created. Level1 props moved into Level1Root.");
    }

    private static void MoveLevelProps(Transform canvasTransform, Transform root, string prefix)
    {
        for (int i = canvasTransform.childCount - 1; i >= 0; i--)
        {
            Transform child = canvasTransform.GetChild(i);
            if (child == root || !child.name.StartsWith(prefix))
            {
                continue;
            }

            child.SetParent(root, true);
        }
    }
}
