using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Persists each level's clues, attempts and photo tracking for the current run.</summary>
public static class LevelRunState
{
    [Serializable]
    private sealed class Progress
    {
        public int failures;
        public List<string> clues = new List<string>();
        public List<string> photos = new List<string>();
    }

    private static readonly Dictionary<int, Progress> Loaded = new Dictionary<int, Progress>();
    private static int trackedLevel = -1;
    private static string Key(int level) => $"Progress.Level{level}.Run";
    internal static string DeskKey(int level) => $"Progress.Level{level}.Desk";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        Loaded.Clear();
        trackedLevel = -1;
    }

    internal static void BeginNewRun()
    {
        ResetSession();
        for (int level = 1; level <= 5; level++)
        {
            PlayerPrefs.DeleteKey(Key(level));
            PlayerPrefs.DeleteKey(DeskKey(level));
        }
    }

    public static void BeginLevel(int level) => trackedLevel = level;

    internal static bool TryStartClue(string clue)
    {
        int level = LevelProgress.SelectedLevel;
        Progress state = Get(level);
        if (state.clues.Contains(clue))
            return false;
        state.clues.Add(clue);
        Save(level, state);
        return true;
    }

    internal static bool HasStartedClue(string clue) => Get(LevelProgress.SelectedLevel).clues.Contains(clue);

    public static void RegisterPhoto(string path)
    {
        if (string.IsNullOrEmpty(path))
            return;
        int level = LevelProgress.SelectedLevel;
        Progress state = Get(level);
        if (!state.photos.Contains(path))
        {
            state.photos.Add(path);
            Save(level, state);
        }
    }

    public static void ClearCurrentLevelPhotos()
    {
        if (trackedLevel < 1)
            return;
        Progress state = Get(trackedLevel);
        state.photos.RemoveAll(PhotoStorage.Delete);
        Save(trackedLevel, state);
    }

    public static void ResetPhotoTracking()
    {
        if (trackedLevel < 1)
            return;
        Progress state = Get(trackedLevel);
        state.photos.Clear();
        Save(trackedLevel, state);
        trackedLevel = -1;
    }

    public static int IncrementFailure(int level)
    {
        Progress state = Get(level);
        state.failures++;
        Save(level, state);
        return state.failures;
    }

    public static void ResetFailure(int level)
    {
        Progress state = Get(level);
        state.failures = 0;
        Save(level, state);
    }

    public static void ResetAllFailures()
    {
        for (int level = 1; level <= 5; level++)
            ResetFailure(level);
    }

    private static Progress Get(int level)
    {
        if (Loaded.TryGetValue(level, out Progress state))
            return state;

        string data = PlayerPrefs.GetString(Key(level));
        if (!string.IsNullOrEmpty(data))
        {
            try
            {
                state = JsonUtility.FromJson<Progress>(data);
            }
            catch (ArgumentException)
            {
                Debug.LogWarning($"Could not read saved clues for Level {level}.");
            }
        }
        state ??= new Progress();
        state.clues ??= new List<string>();
        state.photos ??= new List<string>();
        Loaded.Add(level, state);
        return state;
    }

    private static void Save(int level, Progress state)
    {
        PlayerPrefs.SetString(Key(level), JsonUtility.ToJson(state));
        PlayerPrefs.Save();
    }
}
