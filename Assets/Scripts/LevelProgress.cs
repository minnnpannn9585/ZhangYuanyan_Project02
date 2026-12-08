using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small, centralized store for level completion state.
/// Progress is written to PlayerPrefs so it survives scene loads and restarts.
/// </summary>
public static class LevelProgress
{
    public const string LevelSelectSceneName = "LevelSelectScene";
    public const string Level1SceneName = "GameScene";

    /// <summary>The level selected from the bag carousel and loaded in GameScene.</summary>
    public static int SelectedLevel { get; private set; } = 1;

    public static void SetSelectedLevel(int levelNumber)
    {
        SelectedLevel = Mathf.Max(1, levelNumber);
    }

    private const string CompletedKeyPrefix = "Progress.Level";
    private const string CompletedKeySuffix = ".Completed";
    private const string Bag1IntroKey = "Progress.Bag1IntroPlayed";
    private const int HighestSupportedLevel = 50;

    public static bool IsCompleted(int levelNumber)
    {
        if (levelNumber <= 0)
        {
            return false;
        }

        return PlayerPrefs.GetInt(GetCompletedKey(levelNumber), 0) == 1;
    }

    public static bool IsLevel1Completed
    {
        get { return IsCompleted(1); }
    }

    public static void MarkCompleted(int levelNumber)
    {
        if (levelNumber <= 0)
        {
            return;
        }

        PlayerPrefs.SetInt(GetCompletedKey(levelNumber), 1);
        PlayerPrefs.Save();
    }

    public static void MarkLevel1Completed()
    {
        MarkCompleted(1);
    }

    public static bool IsBag1IntroPlayed
    {
        get { return PlayerPrefs.GetInt(Bag1IntroKey, 0) == 1; }
    }

    public static void MarkBag1IntroPlayed()
    {
        PlayerPrefs.SetInt(Bag1IntroKey, 1);
        PlayerPrefs.Save();
    }

    public static void ResetBag1Intro()
    {
        PlayerPrefs.DeleteKey(Bag1IntroKey);
        PlayerPrefs.Save();
    }

    public static void ResetLevel(int levelNumber)
    {
        if (levelNumber <= 0)
        {
            return;
        }

        PlayerPrefs.DeleteKey(GetCompletedKey(levelNumber));
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        FinalInvestigation.Reset();
        for (int levelNumber = 1; levelNumber <= HighestSupportedLevel; levelNumber++)
        {
            PlayerPrefs.DeleteKey(GetCompletedKey(levelNumber));
        }

        PlayerPrefs.Save();
    }

    internal static int[] CaptureCompletedLevels()
    {
        var completed = new List<int>();
        for (int level = 1; level <= HighestSupportedLevel; level++)
        {
            if (IsCompleted(level))
                completed.Add(level);
        }
        return completed.ToArray();
    }

    internal static void RestoreCompletedLevels(int[] completedLevels)
    {
        var completed = new HashSet<int>(completedLevels);
        for (int level = 1; level <= HighestSupportedLevel; level++)
        {
            string key = GetCompletedKey(level);
            if (completed.Contains(level))
                PlayerPrefs.SetInt(key, 1);
            else
                PlayerPrefs.DeleteKey(key);
        }
        PlayerPrefs.Save();
    }

    public static string GetLevelSceneName(int levelNumber)
    {
        if (levelNumber >= 1 && levelNumber <= 5)
        {
            return Level1SceneName;
        }

        return string.Empty;
    }

    private static string GetCompletedKey(int levelNumber)
    {
        return CompletedKeyPrefix + levelNumber + CompletedKeySuffix;
    }
}
