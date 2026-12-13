using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class DialogueTypingAudio : MonoBehaviour
{
    [SerializeField, Min(0f)] private float startOffset = 0.4f;

    private AudioSource source;
    private Component owner;

    internal static DialogueTypingAudio Find(Component dialogue)
    {
        foreach (GameObject root in dialogue.gameObject.scene.GetRootGameObjects())
        {
            if (root.name == "Scene Audio")
                return root.GetComponentInChildren<DialogueTypingAudio>();
        }

        return null;
    }

    internal void Begin(Component dialogue, string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        if (source == null)
            source = GetComponent<AudioSource>();
        if (source.clip == null || !source.isActiveAndEnabled)
            return;

        owner = dialogue;
        source.Stop();
        source.timeSamples = Mathf.Min(source.clip.samples - 1,
            Mathf.RoundToInt(startOffset * source.clip.frequency));
        source.Play();
    }

    internal void End(Component dialogue)
    {
        if (owner != dialogue)
            return;

        if (source != null)
            source.Stop();
        owner = null;
    }
}
