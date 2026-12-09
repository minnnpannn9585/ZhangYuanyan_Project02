using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class FinalInvestigation
{
    internal const string MiddleScene = "MiddleTalkSence";
    internal const string EndingScene = "FinalTalkSence";
    internal const int MaxPhotos = 12;
    internal const int MaxThreads = 7;
    internal const int MaxAttempts = 4;
    private const string StageKey = "FinalInvestigation.Stage";
    private const string AttemptsKey = "FinalInvestigation.Attempts";
    private const string ConfirmSeenKey = "FinalInvestigation.ConfirmAnimationPlayed";
    private const string ThreadResetKey = "FinalInvestigation.ThreadResetRequired";
    private const int InProgress = 1;
    private const int Failed = 2;
    private const int Passed = 3;

    private static readonly (int Level, string Name)[] Expected =
    {
        (1, PhotoEvidence.FamilyPhoto),
        (2, PhotoEvidence.Calendar),
        (3, PhotoEvidence.Certificate),
        (3, PhotoEvidence.Newspaper),
        (4, PhotoEvidence.Ledger),
        (5, PhotoEvidence.Purse),
        (5, PhotoEvidence.Locket),
        (5, PhotoEvidence.Ticket)
    };

    private static readonly string[] MiddleLines =
    {
        "I finally finished today's work!",
        "...",
        "But something feels off about the people who lost those bags today.",
        "That family photo... the purple cloth... the name so close to mine... and that photo in the locket...",
        "I need to take a closer look at the album, then connect the clues on the display board. Something doesn't add up."
    };

    internal static bool Active => LevelProgress.IsCompleted(5) && PlayerPrefs.GetInt(StageKey) == InProgress;
    internal static bool IsFailed => LevelProgress.IsCompleted(5) && PlayerPrefs.GetInt(StageKey) == Failed;
    internal static bool RequiresThreadReset => PlayerPrefs.GetInt(ThreadResetKey) != 0;

    internal static void Begin()
    {
        if (PlayerPrefs.GetInt(StageKey) == 0)
            SetStage(InProgress);
    }

    internal static void Reset()
    {
        PlayerPrefs.DeleteKey(StageKey);
        PlayerPrefs.DeleteKey(AttemptsKey);
        PlayerPrefs.DeleteKey(ConfirmSeenKey);
        PlayerPrefs.DeleteKey(ThreadResetKey);
    }

    internal static void SetThreadResetRequired(bool required)
    {
        PlayerPrefs.SetInt(ThreadResetKey, required ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal static bool MarkConfirmSeen()
    {
        if (PlayerPrefs.GetInt(ConfirmSeenKey) != 0)
            return false;

        PlayerPrefs.SetInt(ConfirmSeenKey, 1);
        PlayerPrefs.Save();
        return true;
    }

    internal static bool RecordWrongAttempt()
    {
        int attempts = PlayerPrefs.GetInt(AttemptsKey) + 1;
        PlayerPrefs.SetInt(AttemptsKey, attempts);
        PlayerPrefs.Save();
        return attempts >= MaxAttempts;
    }

    internal static void Finish(bool success) => SetStage(success ? Passed : Failed);

    private static void SetStage(int stage)
    {
        PlayerPrefs.SetInt(StageKey, stage);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterMiddleScene()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != MiddleScene)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            TalkSceneController box = root.GetComponentInChildren<TalkSceneController>();
            if (box != null)
            {
                box.ConfigureRuntime("Me", MiddleLines, "AlbumScene", null, 0.72f);
                return;
            }
        }
    }

    internal static void PlayDialogue(Transform parent, string[] lines, string nextScene, Action finished)
    {
        var prefab = Resources.Load<GameObject>("FinalDialogueBox");
        TalkSceneController box = UnityEngine.Object.Instantiate(prefab, parent, false)
            .GetComponent<TalkSceneController>();
        box.name = "DialogueBox";
        box.transform.SetAsLastSibling();
        RectTransform layout = (RectTransform)box.transform;
        Vector2 viewport = ((RectTransform)parent).rect.size;
        Vector2 design = layout.rect.size;
        layout.localScale = Vector3.one * Mathf.Min(1f, viewport.x / design.x, viewport.y / design.y);
        box.ConfigureRuntime("Me", lines, nextScene, () =>
        {
            if (string.IsNullOrEmpty(nextScene))
                UnityEngine.Object.Destroy(box.gameObject);
            finished?.Invoke();
        }, 0f);
    }

    internal static string Check(IReadOnlyList<(string From, string To)> links, out bool orderOnly)
    {
        orderOnly = false;
        var photos = new List<string>();
        var evidence = new Dictionary<string, PhotoEvidence>();
        foreach (var link in links)
        {
            AddPhoto(link.From);
            AddPhoto(link.To);
        }

        // First match the set of photos to distinct clues regardless of link order.
        // A single frame containing two clues still only occupies one photo slot.
        var assigned = new int[Expected.Length];
        for (int i = 0; i < assigned.Length; i++)
            assigned[i] = -1;

        var wrongPhotos = new List<int>();
        for (int i = 0; i < photos.Count; i++)
        {
            if (!Match(i, new bool[Expected.Length]))
                wrongPhotos.Add(i + 1);
        }
        if (wrongPhotos.Count != 0)
            return "Something seems off. " + Describe(wrongPhotos, "photo");
        if (photos.Count < Expected.Length)
            return "Something seems off. I only linked " + photos.Count + " different photos. I need eight.";

        var wrongThreads = new List<int>();
        for (int i = 0; i < links.Count; i++)
        {
            var link = links[i];
            if (!Matches(link.From, i) || !Matches(link.To, i + 1) ||
                (i > 0 && links[i - 1].To != link.From))
                wrongThreads.Add(i + 1);
        }
        orderOnly = wrongThreads.Count != 0;
        return orderOnly ? "Something seems off. " + Describe(wrongThreads, "thread") : null;

        void AddPhoto(string path)
        {
            if (!evidence.ContainsKey(path))
            {
                photos.Add(path);
                evidence.Add(path, PhotoStorage.ReadEvidence(path));
            }
        }

        bool Matches(string path, int clue) => evidence[path]?.HasClue(Expected[clue].Level, Expected[clue].Name) == true;

        bool Match(int photo, bool[] visited)
        {
            for (int i = 0; i < Expected.Length; i++)
            {
                if (visited[i] || !Matches(photos[photo], i))
                    continue;
                visited[i] = true;
                if (assigned[i] < 0 || Match(assigned[i], visited))
                {
                    assigned[i] = photo;
                    return true;
                }
            }
            return false;
        }
    }

    private static string Describe(List<int> numbers, string kind)
    {
        if (numbers.Count == 1)
            return "Could it be " + kind + " " + numbers[0] + "?";
        string last = numbers[numbers.Count - 1].ToString();
        numbers.RemoveAt(numbers.Count - 1);
        return "Could it be " + kind + "s " + string.Join(", ", numbers) + " and " + last + "?";
    }
}
