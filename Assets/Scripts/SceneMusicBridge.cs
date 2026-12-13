using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class SceneMusicBridge : MonoBehaviour
{
    internal static void Play()
    {
        GameObject prefab = Resources.Load<GameObject>("SceneMusicBridge");
        if (prefab == null)
            return;

        GameObject cue = Instantiate(prefab);
        cue.name = "Scene Music Bridge";
        DontDestroyOnLoad(cue);
    }

    private IEnumerator Start()
    {
        AudioSource source = GetComponent<AudioSource>();
        if (source.clip != null)
        {
            source.Play();
            yield return new WaitForSecondsRealtime(source.clip.length / Mathf.Max(0.01f, source.pitch));
        }
        Destroy(gameObject);
    }
}
