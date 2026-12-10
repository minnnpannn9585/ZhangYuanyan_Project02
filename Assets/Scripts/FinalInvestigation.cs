using System;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class FinalInvestigation
{
    internal const string MiddleScene = "MiddleTalkSence";
    internal const string EndingScene = "FinalTalkSence";
    private const string StageKey = "FinalInvestigation.Stage";
    private const string AttemptsKey = "FinalInvestigation.Attempts";
    private const string ConfirmSeenKey = "FinalInvestigation.ConfirmAnimationPlayed";
    private const string ThreadResetKey = "FinalInvestigation.ThreadResetRequired";
    private const int InProgress = 1;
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

    internal static bool Active => LevelProgress.IsCompleted(5) && PlayerPrefs.GetInt(StageKey) != Passed;
    internal static int ClueCount => Expected.Length;

    internal static void Begin()
    {
        if (PlayerPrefs.GetInt(StageKey) != Passed)
            SetStage(InProgress);
    }

    internal static void Reset()
    {
        PlayerPrefs.DeleteKey(StageKey);
        PlayerPrefs.DeleteKey(AttemptsKey);
        PlayerPrefs.DeleteKey(ConfirmSeenKey);
        PlayerPrefs.DeleteKey(ThreadResetKey);
    }

    internal static bool MarkConfirmSeen()
    {
        if (PlayerPrefs.GetInt(ConfirmSeenKey) != 0)
            return false;

        PlayerPrefs.SetInt(ConfirmSeenKey, 1);
        PlayerPrefs.Save();
        return true;
    }

    internal static void ResetConfirmCue() => PlayerPrefs.DeleteKey(ConfirmSeenKey);

    internal static void Finish() => SetStage(Passed);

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

    internal static bool Matches(PhotoEvidence evidence, int step)
    {
        var expected = Expected[step];
        if (evidence?.Level != expected.Level)
            return false;
        return evidence.HasClue(expected.Level, expected.Name) ||
            (expected.Name == PhotoEvidence.Ticket && evidence.Objects?.Contains(PhotoEvidence.Ticket) == true);
    }

    internal static bool ShowsTarget(PhotoEvidence evidence, int step)
    {
        var expected = Expected[step];
        return evidence?.Level == expected.Level &&
            (evidence.Objects?.Contains(expected.Name) == true ||
                (expected.Name == PhotoEvidence.Locket &&
                 evidence.Objects?.Contains(PhotoEvidence.LocketPhotograph) == true));
    }

    internal static bool MatchesAnotherClue(PhotoEvidence evidence, int step)
    {
        for (int i = 0; i < Expected.Length; i++)
        {
            if (i != step && Matches(evidence, i))
                return true;
        }
        return false;
    }
}
