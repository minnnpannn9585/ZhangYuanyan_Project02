using System.Collections.Generic;

/// <summary>
/// Runtime-only state for the current run: failure counts per level and the
/// photos captured in the current level (so Wrong2 can remove only those).
/// Nothing here is shown to the player and nothing writes UI metadata.
/// </summary>
public static class LevelRunState
{
    private static readonly Dictionary<int, int> FailureCounts = new Dictionary<int, int>();
    private static readonly List<string> CurrentLevelPhotos = new List<string>();
    private static int trackedLevel = -1;
    private static bool moneyClueStarted;

    public static void BeginLevel(int level)
    {
        if (trackedLevel == level)
        {
            return;
        }

        trackedLevel = level;
        CurrentLevelPhotos.Clear();
        moneyClueStarted = false;
    }

    public static bool TryStartMoneyClue()
    {
        if (moneyClueStarted)
            return false;

        moneyClueStarted = true;
        return true;
    }

    public static void RegisterPhoto(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        if (!CurrentLevelPhotos.Contains(path))
        {
            CurrentLevelPhotos.Add(path);
        }
    }

    public static void ClearCurrentLevelPhotos()
    {
        foreach (string path in CurrentLevelPhotos)
        {
            PhotoStorage.Delete(path);
        }

        CurrentLevelPhotos.Clear();
    }

    public static void ResetPhotoTracking()
    {
        CurrentLevelPhotos.Clear();
        trackedLevel = -1;
        moneyClueStarted = false;
    }

    public static int IncrementFailure(int level)
    {
        FailureCounts.TryGetValue(level, out int count);
        count++;
        FailureCounts[level] = count;
        return count;
    }

    public static void ResetFailure(int level)
    {
        FailureCounts.Remove(level);
    }

    public static void ResetAllFailures()
    {
        FailureCounts.Clear();
    }
}
