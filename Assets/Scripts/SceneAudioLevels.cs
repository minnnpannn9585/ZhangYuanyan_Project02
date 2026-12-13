using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)]
[AddComponentMenu("Audio/Scene Audio Levels")]
public sealed class SceneAudioLevels : MonoBehaviour
{
    [Serializable]
    private sealed class Channel
    {
        public AudioSource source;
        [Range(0f, 1f)] public float volume = 1f;
        [NonSerialized] public float envelope = 1f;

        public void Apply()
        {
            float effective = volume * envelope;
            if (source != null && !Mathf.Approximately(source.volume, effective))
                source.volume = effective;
        }
    }

    [SerializeField] private Channel[] channels = Array.Empty<Channel>();
    private static readonly Dictionary<AudioSource, Channel> ChannelsBySource = new Dictionary<AudioSource, Channel>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetChannels() => ChannelsBySource.Clear();

    private void Awake()
    {
        foreach (Channel channel in channels)
        {
            if (channel.source == null)
                continue;
            channel.envelope = 1f;
            ChannelsBySource[channel.source] = channel;
            channel.Apply();
        }
    }

    private void LateUpdate()
    {
        foreach (Channel channel in channels)
            channel.Apply();
    }

    private void OnDestroy()
    {
        foreach (Channel channel in channels)
        {
            if (!ReferenceEquals(channel.source, null) && ChannelsBySource.TryGetValue(channel.source, out Channel registered) &&
                registered == channel)
                ChannelsBySource.Remove(channel.source);
        }
    }

    internal static void SetEnvelope(AudioSource source, float amount)
    {
        if (source == null)
            return;

        if (ChannelsBySource.TryGetValue(source, out Channel channel))
        {
            channel.envelope = Mathf.Clamp01(amount);
            channel.Apply();
        }
        else
        {
            source.volume = amount;
        }
    }

    internal static void ReplaceSource(AudioSource placeholder, AudioSource playingSource, float envelope)
    {
        if (!ChannelsBySource.TryGetValue(placeholder, out Channel channel))
            return;

        ChannelsBySource.Remove(placeholder);
        channel.source = playingSource;
        channel.envelope = envelope;
        ChannelsBySource[playingSource] = channel;
        channel.Apply();
    }
}
