using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main level resolution flow: middle selection, selection box, win/wrong
/// feedback, retry/end-game, failure counting and per-run photo cleanup.
/// UI is discovered by normalized object names and, as a fallback, by sprite
/// names so lowercase/space/hyphen differences do not matter.
/// </summary>
public class LevelResultFlow : MonoBehaviour
{
    private FolderPageController folderPages;
    private int level;

    private Transform selectionRoot;
    private Transform yesOption;
    private Transform thinkOption;
    private Transform selectionDot;

    private Transform winRoot;
    private Text winText;
    private Transform wrong1Root;
    private Transform wrong1Retry;
    private Transform wrong1End;
    private Transform wrongChoose;
    private Transform wrong2Root;
    private GameObject wrong2ClickCatcher;

    private bool isResolving;
    private Vector3 dotInitialWorld;
    private Vector3 dotOffsetFromYes;

    public void Initialize(FolderPageController pages)
    {
        folderPages = pages;
        level = Mathf.Max(1, LevelProgress.SelectedLevel);
        LevelRunState.BeginLevel(level);

        FindUi();
        SetupSelection();
        SetupWinAndWrong();
        HideAllResults();

        if (folderPages != null)
        {
            folderPages.MiddleOptionChosen += OnMiddleOptionChosen;
        }

        HideDebugCompleteButton();
    }

    private void OnDestroy()
    {
        if (folderPages != null)
        {
            folderPages.MiddleOptionChosen -= OnMiddleOptionChosen;
        }
    }

    private void FindUi()
    {
        Transform yes = FindNamed("selectionbox1", "selectionbox-1", "selection1", "selection-1", "yes");
        Transform think = FindNamed("selectionbox2", "selectionbox-2", "selection2", "selection-2", "thinkagain", "think again");
        Transform dot = FindNamed("selectionbox3", "selectionbox-3", "selection3", "selection-3", "圆点");

        if (yes == null)
        {
            yes = FindBySprite("物归原主选择框yes", "yes");
        }

        if (think == null)
        {
            think = FindBySprite("物归原主选择框think again", "think again");
        }

        if (dot == null)
        {
            dot = FindBySprite("物归原主选择框圆点", "圆点");
        }

        yesOption = yes;
        thinkOption = think;
        selectionDot = dot;

        Transform root = FindNamed("selectionbox", "selection");
        if (root == null)
        {
            root = FindCommonAncestor(yes, think, dot);
        }

        if (root == null && yes != null)
        {
            root = yes.parent;
        }

        if (IsProtectedRoot(root))
        {
            Transform safeRoot = yes != null ? yes.parent : null;
            if (safeRoot != null && !IsProtectedRoot(safeRoot))
            {
                root = safeRoot;
            }
            else
            {
                root = yes;
            }
        }

        selectionRoot = root;

        winRoot = FindNamed("win1", "win", "胜利", "赢");
        Transform winTextTransform = FindNamed("win1-1", "win1_1", "win11", "win1文字");
        if (winRoot == null)
        {
            Transform spriteWin = FindBySprite("win反馈", "win");
            if (spriteWin != null)
            {
                winRoot = spriteWin.parent != null ? spriteWin.parent : spriteWin;
            }
        }

        if (winRoot != null)
        {
            if (winTextTransform == null)
            {
                winTextTransform = winRoot.GetComponentInChildren<Text>(true)?.transform;
            }

            if (winTextTransform != null)
            {
                winText = winTextTransform.GetComponent<Text>();
            }
        }

        wrong1Root = FindNamed("wrong1", "wrong", "错一次", "错一次反馈");
        wrong1Retry = FindNamed("wrong1-1", "wrong1_1", "wrong11", "retry", "重试");
        wrong1End = FindNamed("wrong1-2", "wrong1_2", "wrong12", "endgame", "end game", "结束");
        wrongChoose = FindNamed("wrongchoose", "wrongchoose1", "wrongchoose2", "选择框", "frame");
        wrong2Root = FindNamed("wrong2", "错两次", "错两次反馈");

        if (wrong1Root == null)
        {
            Transform spriteWrong1 = FindBySprite("错一次反馈");
            if (spriteWrong1 != null)
            {
                wrong1Root = spriteWrong1.parent != null ? spriteWrong1.parent : spriteWrong1;
            }
        }

        if (wrong2Root == null)
        {
            Transform spriteWrong2 = FindBySprite("错两次反馈");
            if (spriteWrong2 != null)
            {
                wrong2Root = spriteWrong2.parent != null ? spriteWrong2.parent : spriteWrong2;
            }
        }

        if (IsProtectedRoot(winRoot))
        {
            winRoot = FindBySprite("win反馈") ?? winTextTransform;
        }

        if (IsProtectedRoot(wrong1Root))
        {
            wrong1Root = FindBySprite("错一次反馈") ?? wrong1Retry;
        }

        if (IsProtectedRoot(wrong2Root))
        {
            wrong2Root = FindBySprite("错两次反馈");
        }

        if (IsProtectedRoot(wrongChoose))
        {
            wrongChoose = null;
        }

        if (wrongChoose == null)
        {
            Transform spriteChoose = FindBySpriteExact("选择框");
            if (spriteChoose != null)
            {
                wrongChoose = spriteChoose;
            }
        }
    }

    private void SetupSelection()
    {
        if (selectionRoot == null)
        {
            HideSelectionPieces();
            return;
        }

        if (IsProtectedRoot(selectionRoot))
        {
            Debug.LogWarning("LevelResultFlow: refusing to use a Canvas as the selection box root.");
            selectionRoot = null;
            HideSelectionPieces();
            return;
        }

        Canvas canvas = selectionRoot.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = selectionRoot.gameObject.AddComponent<Canvas>();
        }

        canvas.overrideSorting = true;
        canvas.sortingOrder = 32710;

        if (selectionRoot.GetComponent<GraphicRaycaster>() == null)
        {
            selectionRoot.gameObject.AddComponent<GraphicRaycaster>();
        }

        if (selectionDot != null)
        {
            dotInitialWorld = selectionDot.position;
            if (yesOption != null)
            {
                dotOffsetFromYes = dotInitialWorld - yesOption.position;
            }

            selectionDot.gameObject.SetActive(false);
        }

        SetupClickable(yesOption, OnYes);
        SetupClickable(thinkOption, OnThink);
        selectionRoot.gameObject.SetActive(false);
    }

    private void HideSelectionPieces()
    {
        if (yesOption != null) yesOption.gameObject.SetActive(false);
        if (thinkOption != null) thinkOption.gameObject.SetActive(false);
        if (selectionDot != null) selectionDot.gameObject.SetActive(false);

        Transform background = FindBySpriteExact("物归原主选择框");
        if (background != null && !IsProtectedRoot(background))
        {
            background.gameObject.SetActive(false);
        }
    }

    private void SetupWinAndWrong()
    {
        if (winRoot != null)
        {
            winRoot.gameObject.SetActive(false);
        }

        if (wrong1Root != null)
        {
            wrong1Root.gameObject.SetActive(false);
        }

        if (wrong2Root != null)
        {
            wrong2Root.gameObject.SetActive(false);
        }

        if (wrongChoose != null)
        {
            Image frameImage = wrongChoose.GetComponent<Image>();
            if (frameImage != null)
            {
                frameImage.raycastTarget = false;
            }

            wrongChoose.gameObject.SetActive(false);
        }

        SetupClickable(wrong1Retry, OnRetry);
        SetupClickable(wrong1End, OnEndGame);

        AddHover(wrong1Retry, wrong1Retry);
        AddHover(wrong1End, wrong1End);

        if (wrong2Root != null)
        {
            CreateWrong2Catcher();
        }
    }

    private void SetupClickable(Transform option, UnityEngine.Events.UnityAction action)
    {
        if (option == null)
        {
            return;
        }

        Graphic graphic = option.GetComponent<Graphic>();
        if (graphic == null)
        {
            graphic = option.GetComponentInChildren<Graphic>(true);
        }

        if (graphic == null)
        {
            Image image = option.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            graphic = image;
        }

        graphic.raycastTarget = true;

        Button button = option.GetComponent<Button>();
        if (button == null)
        {
            button = option.gameObject.AddComponent<Button>();
        }

        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    private void AddHover(Transform option, Transform target)
    {
        if (option == null)
        {
            return;
        }

        WrongOptionHover hover = option.GetComponent<WrongOptionHover>();
        if (hover == null)
        {
            hover = option.gameObject.AddComponent<WrongOptionHover>();
        }

        hover.Initialize(this, target);
    }

    private void CreateWrong2Catcher()
    {
        GameObject catcher = new GameObject(
            "Wrong2Anywhere",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        catcher.layer = 5;
        catcher.transform.SetParent(wrong2Root, false);
        catcher.transform.SetAsLastSibling();

        RectTransform rect = catcher.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = catcher.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = true;

        Button button = catcher.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnWrong2Acknowledge);

        catcher.SetActive(false);
        wrong2ClickCatcher = catcher;
    }

    private void OnMiddleOptionChosen(int number)
    {
        if (isResolving || selectionRoot == null)
        {
            return;
        }

        selectionRoot.gameObject.SetActive(true);
        if (selectionDot != null)
        {
            selectionDot.gameObject.SetActive(false);
        }

        Button yesButton = yesOption != null ? yesOption.GetComponent<Button>() : null;
        Button thinkButton = thinkOption != null ? thinkOption.GetComponent<Button>() : null;
        if (yesButton != null) yesButton.interactable = true;
        if (thinkButton != null) thinkButton.interactable = true;
    }

    private void OnThink()
    {
        if (isResolving)
        {
            return;
        }

        isResolving = true;
        ShowDotAt(thinkOption);
        StartCoroutine(ThinkAfterDelay());
    }

    private IEnumerator ThinkAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.18f);

        if (selectionRoot != null)
        {
            selectionRoot.gameObject.SetActive(false);
        }

        if (selectionDot != null)
        {
            selectionDot.gameObject.SetActive(false);
        }

        if (folderPages != null)
        {
            folderPages.ClearMiddleSelection();
        }

        isResolving = false;
    }

    private void OnYes()
    {
        if (isResolving)
        {
            return;
        }

        isResolving = true;
        ShowDotAt(yesOption);
        StartCoroutine(ResolveAfterDelay());
    }

    private IEnumerator ResolveAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.18f);

        int statementNumber = folderPages != null ? folderPages.CurrentStatementNumber : 0;
        int middleNumber = folderPages != null ? folderPages.SelectedMiddleNumber : 0;
        bool correct = IsCorrect(middleNumber, level, statementNumber);

        HideSelection();
        if (folderPages != null)
        {
            folderPages.CloseMiddleDetail();
            folderPages.HideMiddleForResult();
        }

        HideAllResults();

        if (correct)
        {
            ShowWin();
        }
        else
        {
            int failures = LevelRunState.IncrementFailure(level);
            if (failures >= 2)
            {
                ShowWrong2();
            }
            else
            {
                ShowWrong1();
            }
        }

        isResolving = false;
    }

    private static bool IsCorrect(int middleNumber, int currentLevel, int statementNumber)
    {
        switch (middleNumber)
        {
            case 1: return currentLevel == 3 && statementNumber == 1;
            case 2: return currentLevel == 5 && statementNumber == 2;
            case 3: return currentLevel == 1 && statementNumber == 3;
            case 4: return currentLevel == 2 && statementNumber == 4;
            case 5: return currentLevel == 4 && statementNumber == 5;
            default: return false;
        }
    }

    private void ShowDotAt(Transform option)
    {
        if (selectionDot == null || option == null)
        {
            return;
        }

        selectionDot.position = option.position + dotOffsetFromYes;
        selectionDot.gameObject.SetActive(true);
    }

    private void HideSelection()
    {
        if (selectionRoot != null)
        {
            selectionRoot.gameObject.SetActive(false);
        }

        if (selectionDot != null)
        {
            selectionDot.gameObject.SetActive(false);
        }
    }

    private void ShowWin()
    {
        if (winRoot == null)
        {
            Debug.LogWarning("LevelResultFlow: win feedback UI was not found.");
            StartCoroutine(WinSequence());
            return;
        }

        winRoot.gameObject.SetActive(true);
        winRoot.SetAsLastSibling();
        StartCoroutine(WinSequence());
    }

    private IEnumerator WinSequence()
    {
        string baseText = null;
        if (winText != null)
        {
            baseText = winText.text.TrimEnd('.', '。', '…', ' ');
        }

        for (int loop = 0; loop < 2; loop++)
        {
            for (int dots = 1; dots <= 3; dots++)
            {
                if (winText != null && baseText != null)
                {
                    winText.text = baseText + new string('.', dots);
                }

                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        yield return new WaitForSecondsRealtime(0.1f);
        GoToNextLevel();
    }

    private void GoToNextLevel()
    {
        LevelProgress.MarkCompleted(level);
        LevelRunState.ResetFailure(level);
        LevelRunState.ResetPhotoTracking();

        if (level < 5)
        {
            LevelProgress.SetSelectedLevel(level + 1);
            SceneFadeOverlay.FadeOutAndLoad(
                LevelProgress.GetLevelSceneName(level + 1), 0.2f);
        }
        else
        {
            LevelProgress.SetSelectedLevel(5);
            SceneFadeOverlay.FadeOutAndLoad(
                LevelProgress.LevelSelectSceneName, 0.2f);
        }
    }

    private void ShowWrong1()
    {
        if (wrong1Root == null)
        {
            Debug.LogWarning("LevelResultFlow: wrong1 feedback UI was not found.");
            return;
        }

        wrong1Root.gameObject.SetActive(true);
        wrong1Root.SetAsLastSibling();
        if (wrongChoose != null)
        {
            wrongChoose.gameObject.SetActive(false);
        }

        if (wrong2ClickCatcher != null)
        {
            wrong2ClickCatcher.SetActive(false);
        }
    }

    private void ShowWrong2()
    {
        if (wrong2Root == null)
        {
            Debug.LogWarning("LevelResultFlow: wrong2 feedback UI was not found.");
            return;
        }

        wrong2Root.gameObject.SetActive(true);
        wrong2Root.SetAsLastSibling();
        if (wrongChoose != null)
        {
            wrongChoose.gameObject.SetActive(false);
        }

        if (wrong2ClickCatcher != null)
        {
            wrong2ClickCatcher.SetActive(true);
        }
    }

    private void ShowWrongFrame(Transform target)
    {
        if (wrongChoose == null || target == null)
        {
            return;
        }

        RectTransform frameRect = wrongChoose as RectTransform;
        RectTransform targetRect = target as RectTransform;
        if (frameRect == null || targetRect == null)
        {
            return;
        }

        frameRect.SetParent(targetRect.parent, true);
        frameRect.position = targetRect.position;
        frameRect.rotation = targetRect.rotation;
        frameRect.sizeDelta = targetRect.rect.size;
        frameRect.localScale = Vector3.one;
        frameRect.SetAsLastSibling();
        wrongChoose.gameObject.SetActive(true);
    }

    private void HideWrongFrame()
    {
        if (wrongChoose != null)
        {
            wrongChoose.gameObject.SetActive(false);
        }
    }

    public void ShowWrongFrameFor(Transform target)
    {
        ShowWrongFrame(target);
    }

    public void HideWrongFrameFor()
    {
        HideWrongFrame();
    }

    private void OnRetry()
    {
        // Retry keeps the current run's photos and the failure count.
        LevelRunState.BeginLevel(level);
        SceneFadeOverlay.FadeOutAndLoad(
            SceneManager.GetActiveScene().name, 0.2f);
    }

    private void OnEndGame()
    {
        LevelRunState.ResetFailure(level);
        LevelRunState.ResetPhotoTracking();
        SceneFadeOverlay.FadeOutAndLoad("StartMenu", 0.2f);
    }

    private void OnWrong2Acknowledge()
    {
        LevelRunState.ClearCurrentLevelPhotos();
        LevelRunState.ResetFailure(level);
        LevelRunState.ResetPhotoTracking();
        SceneFadeOverlay.FadeOutAndLoad("StartMenu", 0.2f);
    }

    private void HideAllResults()
    {
        if (winRoot != null && !IsProtectedRoot(winRoot)) winRoot.gameObject.SetActive(false);
        if (wrong1Root != null && !IsProtectedRoot(wrong1Root)) wrong1Root.gameObject.SetActive(false);
        if (wrong2Root != null && !IsProtectedRoot(wrong2Root)) wrong2Root.gameObject.SetActive(false);
        if (wrongChoose != null && !IsProtectedRoot(wrongChoose)) wrongChoose.gameObject.SetActive(false);
        if (wrong2ClickCatcher != null) wrong2ClickCatcher.SetActive(false);
    }

    private bool IsProtectedRoot(Transform target)
    {
        if (target == null)
        {
            return false;
        }

        if (target.GetComponent<Canvas>() != null ||
            target.GetComponent<LevelSceneController>() != null)
        {
            return true;
        }

        if (target.root == target)
        {
            return true;
        }

        Transform folderRoot = folderPages != null ? folderPages.FolderRoot : null;
        if (folderRoot != null &&
            (target == folderRoot || folderRoot.IsChildOf(target)))
        {
            return true;
        }

        return false;
    }

    private void HideDebugCompleteButton()
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Transform candidate in all)
        {
            if (Normalize(candidate.name).Contains("completelevel"))
            {
                candidate.gameObject.SetActive(false);
            }
        }
    }

    private static Transform FindNamed(params string[] names)
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (string name in names)
        {
            string wanted = Normalize(name);
            foreach (Transform candidate in all)
            {
                if (Normalize(candidate.name) == wanted)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static Transform FindBySprite(params string[] spriteNames)
    {
        Image[] images = FindObjectsByType<Image>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (string spriteName in spriteNames)
        {
            string wanted = Normalize(spriteName);
            foreach (Image image in images)
            {
                if (image.sprite == null)
                {
                    continue;
                }

                string actual = Normalize(image.sprite.name);
                if (actual.Contains(wanted))
                {
                    return image.transform;
                }
            }
        }

        return null;
    }

    private static Transform FindBySpriteExact(params string[] spriteNames)
    {
        Image[] images = FindObjectsByType<Image>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (string spriteName in spriteNames)
        {
            string wanted = Normalize(spriteName);
            foreach (Image image in images)
            {
                if (image.sprite == null)
                {
                    continue;
                }

                if (Normalize(image.sprite.name) == wanted)
                {
                    return image.transform;
                }
            }
        }

        return null;
    }

    private static Transform FindCommonAncestor(params Transform[] targets)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null)
            {
                continue;
            }

            Transform current = targets[i];
            while (current != null)
            {
                bool containsAll = true;
                for (int j = 0; j < targets.Length; j++)
                {
                    if (targets[j] != null && targets[j] != current &&
                        !targets[j].IsChildOf(current))
                    {
                        containsAll = false;
                        break;
                    }
                }

                if (containsAll)
                {
                    return current;
                }

                current = current.parent;
            }
        }

        return null;
    }

    private static string Normalize(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        StringBuilder builder = new StringBuilder(value.Length);
        foreach (char c in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}

/// <summary>Moves the wrong-choose frame onto the hovered option.</summary>
public class WrongOptionHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private LevelResultFlow owner;
    private Transform target;

    public void Initialize(LevelResultFlow flow, Transform option)
    {
        owner = flow;
        target = option;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner != null)
        {
            owner.ShowWrongFrameFor(target);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null)
        {
            owner.HideWrongFrameFor();
        }
    }
}
