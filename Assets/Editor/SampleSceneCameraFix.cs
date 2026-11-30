using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps SampleScene renderable. If the Main Camera is missing, disabled, or
/// on the wrong display, this restores/creates one. Runs automatically after
/// a script compile and when SampleScene is opened, and is also available from
/// Tools > Fix SampleScene Camera.
/// </summary>
[InitializeOnLoad]
public static class SampleSceneCameraFix
{
    private const string SceneName = "SampleScene";

    static SampleSceneCameraFix()
    {
        EditorApplication.delayCall += EnsureCamera;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += EnsureCamera;
        }
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        EditorApplication.delayCall += EnsureCamera;
    }

    [MenuItem("Tools/Fix SampleScene Camera")]
    private static void EnsureCamera()
    {
        if (Application.isPlaying)
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != SceneName)
        {
            return;
        }

        Camera[] cameras = Object.FindObjectsByType<Camera>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        Camera main = null;
        foreach (Camera camera in cameras)
        {
            if (camera != null && camera.CompareTag("MainCamera"))
            {
                main = camera;
                break;
            }
        }

        if (main == null && cameras.Length > 0)
        {
            main = cameras[0];
        }

        if (main != null)
        {
            if (!main.gameObject.activeSelf)
            {
                main.gameObject.SetActive(true);
            }

            if (!main.enabled)
            {
                main.enabled = true;
            }

            main.targetDisplay = 0;

            if (!main.CompareTag("MainCamera"))
            {
                main.tag = "MainCamera";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return;
        }

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);

        Camera created = cameraObject.AddComponent<Camera>();
        created.clearFlags = CameraClearFlags.SolidColor;
        created.backgroundColor = new Color(0.192f, 0.302f, 0.475f, 1f);
        created.targetDisplay = 0;

        if (Object.FindObjectOfType<AudioListener>() == null)
        {
            cameraObject.AddComponent<AudioListener>();
        }

        Undo.RegisterCreatedObjectUndo(cameraObject, "Restore SampleScene Main Camera");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = cameraObject;

        Debug.Log("SampleSceneCameraFix: Main Camera restored in SampleScene.");
    }
}
