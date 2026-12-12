using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SceneAudioLevels))]
public sealed class SceneAudioLevelsInspector : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty channels = serializedObject.FindProperty("channels");
        if (channels.arraySize == 0)
            EditorGUILayout.HelpBox("This scene has no audio sources.", MessageType.Info);

        for (int i = 0; i < channels.arraySize; i++)
        {
            SerializedProperty channel = channels.GetArrayElementAtIndex(i);
            SerializedProperty source = channel.FindPropertyRelative("source");
            SerializedProperty volume = channel.FindPropertyRelative("volume");
            string label = source.objectReferenceValue != null ? source.objectReferenceValue.name : "Unassigned";
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.Slider(volume, 0f, 1f, GUIContent.none);
        }

        serializedObject.ApplyModifiedProperties();
        if (EditorApplication.isPlaying && channels.arraySize > 0)
            EditorGUILayout.HelpBox("Play Mode adjustments are temporary. Set the saved levels in Edit Mode.", MessageType.None);
    }
}
