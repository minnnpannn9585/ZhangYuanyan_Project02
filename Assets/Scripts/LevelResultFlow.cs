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
    private Transform selectionDotYes;
    private Transform selectionDotThink;

    private Transform winRoot;
    private Text winText;
    private Transform win1TextTransform;
    private Transform ellipsis1;
    private Transform ellipsis2;
    private Transform ellipsis3;
    private Transform wrong1Root;
    private Transform wrong1Retry;
    private Transform wrong1End;
    private Transform wrongChooseRetry;
    private Transform wrongChooseEnd;
    private Transform wrong2Root;
    private Transform wrong2Text;
    private GameObject wrong2ClickCatcher;
    private Material wrongChoiceGlow;
    private Image glowingWrongChoice;
    private Material originalWrongChoiceMaterial;

    private bool isResolving;
    private bool isWrongChoiceResolving;
    private bool isLeavingLevel;
    private GameObject selectionOverlayCanvas;
    private Transform selectionGroup;

    internal AudioSource Wrong1Sound { private get; set; }
    internal AudioSource Wrong2Sound { private get; set; }
    internal AudioSource WrongChoiceHover { private get; set; }
    internal AudioSource WrongChoiceClick { private get; set; }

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
        ClearWrongChoiceGlow();
        if (wrongChoiceGlow != null)
            Destroy(wrongChoiceGlow);

        if (folderPages != null)
        {
            folderPages.MiddleOptionChosen -= OnMiddleOptionChosen;
        }
    }

    private void FindUi()
    {
        Transform yes = FindBySprite("yes");
        if (yes == null)
        {
            yes = FindNamed("selectionbox1", "selectionbox-1", "selection1", "selection-1", "yes");
        }

        Transform think = FindBySprite("think again", "thinkagain");
        if (think == null)
        {
            think = FindNamed("selectionbox2", "selectionbox-2", "selection2", "selection-2", "thinkagain", "think again");
        }

        Transform dotYes = FindNamed("selectionbox3", "selectionbox-3", "selection3", "selection-3");
        Transform dotThink = FindNamed(
            "selectionbox31",
            "selectionbox-3(1)",
            "selection31",
            "selection-3(1)",
            "selection3(1)");

        yesOption = yes;
        thinkOption = think;
        selectionDotYes = dotYes;
        selectionDotThink = dotThink != null ? dotThink : dotYes;

        if (dotYes != null && dotThink == null)
        {
            Debug.LogWarning("LevelResultFlow: selectionbox-3 (1) was not found; think-again dot falls back to the yes dot.");
        }

        Transform root = FindNamed("selectionbox", "selection");
        if (root == null)
        {
            root = FindCommonAncestor(yes, think, dotYes, dotThink);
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

        winRoot = FindNamed("win1", "win");
        win1TextTransform = FindNamed("win1-1", "win1_1", "win11", "win1text");
        if (winRoot != null && win1TextTransform == null)
        {
            win1TextTransform = winRoot.GetComponentInChildren<Text>(true)?.transform;
        }

        if (win1TextTransform != null)
        {
            winText = win1TextTransform.GetComponent<Text>();
        }

        ellipsis1 = FindImageBySpriteName("\u7701\u7565\u53f71");
        ellipsis2 = FindImageBySpriteName("\u7701\u7565\u53f72");
        ellipsis3 = FindImageBySpriteName("\u7701\u7565\u53f73");

        if (ellipsis1 == null) ellipsis1 = FindByRawName("...1", "\u20261");
        if (ellipsis2 == null) ellipsis2 = FindByRawName("...2", "\u20262");
        if (ellipsis3 == null) ellipsis3 = FindByRawName("...3", "\u20263");

        wrong1Root = FindNamed("wrong1");
        wrong1Retry = FindNamed("wrong1-1", "wrong1_1", "wrong11", "retry");
        wrong1End = FindNamed("wrong1-2", "wrong1_2", "wrong12", "endgame");
        wrongChooseRetry = FindNamed("wrongchoose", "wrong-choose");
        wrongChooseEnd = FindNamed(
            "wrongchoose1",
            "wrongchoose(1)",
            "wrong-choose(1)",
            "wrong-choose 1");
        wrong2Root = FindNamed("wrong2");
        wrong2Text = FindNamed("wrong2-1", "wrong2_1", "wrong21");

        if (wrongChooseRetry == null)
        {
            Debug.LogWarning("LevelResultFlow: wrong-choose was not found.");
        }

        if (wrongChooseEnd == null)
        {
            Debug.LogWarning("LevelResultFlow: wrong-choose (1) was not found.");
        }

        if (IsProtectedRoot(winRoot))
        {
            winRoot = win1TextTransform;
        }

        if (IsProtectedRoot(wrong1Root))
        {
            wrong1Root = wrong1Retry;
        }

        if (IsProtectedRoot(wrong2Root))
        {
            wrong2Root = null;
        }

        if (IsProtectedRoot(wrongChooseRetry))
        {
            wrongChooseRetry = null;
        }

        if (IsProtectedRoot(wrongChooseEnd))
        {
            wrongChooseEnd = null;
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

        EnsureSelectionOverlay();

        GameObject groupObject = new GameObject(
            "SelectionBoxGroup",
            typeof(RectTransform));
        groupObject.layer = 5;
        groupObject.transform.SetParent(selectionOverlayCanvas.transform, false);
        RectTransform groupRect = groupObject.GetComponent<RectTransform>();
        groupRect.anchorMin = Vector2.zero;
        groupRect.anchorMax = Vector2.one;
        groupRect.offsetMin = Vector2.zero;
        groupRect.offsetMax = Vector2.zero;
        groupObject.AddComponent<Image>().color = Color.clear;
        selectionGroup = groupObject.transform;

        selectionRoot.SetParent(selectionGroup, true);
        if (yesOption != null) yesOption.SetParent(selectionGroup, true);
        if (thinkOption != null) thinkOption.SetParent(selectionGroup, true);
        if (selectionDotYes != null) selectionDotYes.SetParent(selectionGroup, true);
        if (selectionDotThink != null) selectionDotThink.SetParent(selectionGroup, true);

        SetDotRaycastOff(selectionDotYes);
        SetDotRaycastOff(selectionDotThink);

        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(false);
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(false);

        SetupClickable(yesOption, Rect.MinMaxRect(0.385f, 0.502f, 0.453f, 0.562f), OnYes);
        SetupClickable(thinkOption, Rect.MinMaxRect(0.514f, 0.502f, 0.615f, 0.562f), OnThink);
        selectionGroup.gameObject.SetActive(false);
    }

    private static void SetDotRaycastOff(Transform dot)
    {
        if (dot == null)
        {
            return;
        }

        Graphic graphic = dot.GetComponent<Graphic>();
        if (graphic != null)
        {
            graphic.raycastTarget = false;
        }
    }

    private void EnsureSelectionOverlay()
    {
        if (selectionOverlayCanvas != null)
        {
            return;
        }

        selectionOverlayCanvas = new GameObject(
            "SelectionOverlayCanvas",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        Canvas canvas = selectionOverlayCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32710;

        CanvasScaler scaler = selectionOverlayCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    private void HideSelectionPieces()
    {
        if (yesOption != null) yesOption.gameObject.SetActive(false);
        if (thinkOption != null) thinkOption.gameObject.SetActive(false);
        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(false);
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(false);

        Transform background = FindBySpriteExact("物归原主选择框");
        if (background != null && !IsProtectedRoot(background))
        {
            background.gameObject.SetActive(false);
        }
    }

    private void SetupWinAndWrong()
    {
        if (winRoot != null) winRoot.gameObject.SetActive(false);
        if (win1TextTransform != null) win1TextTransform.gameObject.SetActive(false);
        if (wrong1Root != null) wrong1Root.gameObject.SetActive(false);
        if (wrong1Retry != null) wrong1Retry.gameObject.SetActive(false);
        if (wrong1End != null) wrong1End.gameObject.SetActive(false);
        if (wrongChooseRetry != null) wrongChooseRetry.gameObject.SetActive(false);
        if (wrongChooseEnd != null) wrongChooseEnd.gameObject.SetActive(false);
        if (wrong2Root != null) wrong2Root.gameObject.SetActive(false);
        if (wrong2Text != null) wrong2Text.gameObject.SetActive(false);

        // Each PNG spans the canvas, but the printed button occupies this rectangle.
        SetupArtworkButton(wrong1Retry, Rect.MinMaxRect(0.381f, 0.251f, 0.621f, 0.324f), OnSelectWrongRetry);
        SetupArtworkButton(wrong1End, Rect.MinMaxRect(0.381f, 0.138f, 0.621f, 0.211f), OnSelectWrongEnd);
        BindWrongChoiceHover(wrong1Retry);
        BindWrongChoiceHover(wrong1End);
        SetupClickable(wrongChooseRetry, OnRetry);
        SetupClickable(wrongChooseEnd, OnEndGame);

        if (wrong2Root != null)
        {
            CreateWrong2Catcher();
        }

        HideEllipsisDots();
    }

    private void HideEllipsisDots()
    {
        if (ellipsis1 != null) ellipsis1.gameObject.SetActive(false);
        if (ellipsis2 != null) ellipsis2.gameObject.SetActive(false);
        if (ellipsis3 != null) ellipsis3.gameObject.SetActive(false);
    }

    private void ShowEllipsisDot(Transform dot)
    {
        if (dot == null)
        {
            return;
        }

        // Cumulative: previous dots stay visible while the next one appears.
        dot.gameObject.SetActive(true);
        dot.SetAsLastSibling();

        Graphic graphic = dot.GetComponent<Graphic>();
        if (graphic != null)
        {
            graphic.raycastTarget = false;
        }
    }

    private void SetupClickable(Transform option, Rect hitArea, UnityEngine.Events.UnityAction action)
    {
        if (option == null)
        {
            return;
        }

        foreach (Graphic graphic in option.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        Image target = new GameObject("Option Hit Area", typeof(Image)).GetComponent<Image>();
        target.gameObject.layer = option.gameObject.layer;
        target.rectTransform.SetParent(option, false);
        target.rectTransform.anchorMin = hitArea.min;
        target.rectTransform.anchorMax = hitArea.max;
        target.rectTransform.offsetMin = target.rectTransform.offsetMax = Vector2.zero;
        target.color = Color.clear;
        BindButton(option, target, action);
    }

    private void SetupClickable(Transform option, UnityEngine.Events.UnityAction action)
    {
        if (option == null)
            return;

        Graphic graphic = option.GetComponent<Graphic>() ?? option.GetComponentInChildren<Graphic>(true);
        if (graphic == null)
        {
            graphic = option.gameObject.AddComponent<Image>();
            graphic.color = Color.clear;
        }

        graphic.raycastTarget = true;
        if (graphic is Image image && image.sprite != null && image.sprite.texture.isReadable)
            image.alphaHitTestMinimumThreshold = 0.1f;
        BindButton(option, graphic, action);
    }

    private void SetupArtworkButton(Transform option, Rect bounds, UnityEngine.Events.UnityAction action)
    {
        Image image = option != null ? option.GetComponent<Image>() : null;
        if (image == null)
        {
            SetupClickable(option, bounds, action);
            return;
        }

        Vector2 size = image.rectTransform.rect.size;
        image.alphaHitTestMinimumThreshold = 0f;
        image.raycastPadding = new Vector4(bounds.xMin * size.x, bounds.yMin * size.y,
            (1f - bounds.xMax) * size.x, (1f - bounds.yMax) * size.y);
        image.raycastTarget = true;
        BindButton(option, image, action);
    }

    private static void BindButton(Transform option, Graphic target, UnityEngine.Events.UnityAction action)
    {
        Button button = option.GetComponent<Button>();
        if (button == null)
        {
            button = option.gameObject.AddComponent<Button>();
        }

        button.targetGraphic = target;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    private void BindWrongChoiceHover(Transform option)
    {
        if (option == null)
            return;

        Image artwork = option.GetComponent<Image>();
        if (wrongChoiceGlow == null && artwork != null)
        {
            Shader shader = Resources.Load<Shader>("ResultChoiceGlow");
            if (shader != null)
                wrongChoiceGlow = new Material(shader);
        }

        EventTrigger trigger = option.GetComponent<EventTrigger>() ?? option.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ =>
        {
            if (isWrongChoiceResolving || isLeavingLevel)
                return;

            WrongChoiceHover?.Play();
            ClearWrongChoiceGlow();
            if (artwork != null && wrongChoiceGlow != null)
            {
                glowingWrongChoice = artwork;
                originalWrongChoiceMaterial = artwork.material;
                artwork.material = wrongChoiceGlow;
            }
        });
        trigger.triggers.Add(enter);

        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ =>
        {
            if (glowingWrongChoice == artwork)
                ClearWrongChoiceGlow();
        });
        trigger.triggers.Add(exit);
    }

    private void ClearWrongChoiceGlow()
    {
        if (glowingWrongChoice != null)
            glowingWrongChoice.material = originalWrongChoiceMaterial;
        glowingWrongChoice = null;
        originalWrongChoiceMaterial = null;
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
        Transform catcherParent = wrong2Root.parent != null ? wrong2Root.parent : wrong2Root;
        catcher.transform.SetParent(catcherParent, false);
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
        ShowSelectionBoxFor(number);
    }

    public void ShowSelectionBoxFor(int number)
    {
        if (isResolving || selectionGroup == null)
        {
            Debug.LogWarning("LevelResultFlow: selection group is not available. number=" + number);
            return;
        }

        selectionGroup.gameObject.SetActive(true);

        if (selectionRoot != null)
        {
            selectionRoot.gameObject.SetActive(true);
        }

        if (yesOption != null)
        {
            yesOption.gameObject.SetActive(true);
        }

        if (thinkOption != null)
        {
            thinkOption.gameObject.SetActive(true);
        }

        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(false);
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(false);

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
        ShowThinkDot();
        StartCoroutine(ThinkAfterDelay());
    }

    private IEnumerator ThinkAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.18f);

        if (selectionGroup != null)
        {
            selectionGroup.gameObject.SetActive(false);
        }

        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(false);
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(false);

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
        ShowYesDot();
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
            yield break;
        }

        int failures = LevelRunState.IncrementFailure(level);
        if (failures >= 2)
        {
            ShowWrong2();
        }
        else
        {
            ShowWrong1();
        }

        isResolving = false;
    }

    private static bool IsCorrect(int middleNumber, int currentLevel, int statementNumber)
    {
        switch (currentLevel)
        {
            case 1: return middleNumber == 3;
            case 2: return middleNumber == 4;
            case 3: return middleNumber == 1;
            case 4: return middleNumber == 5;
            case 5: return middleNumber == 2;
            default: return false;
        }
    }

    private void ShowYesDot()
    {
        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(true);
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(false);
    }

    private void ShowThinkDot()
    {
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(true);
        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(false);
    }

    private void HideSelection()
    {
        if (selectionGroup != null)
        {
            selectionGroup.gameObject.SetActive(false);
        }

        if (selectionDotYes != null) selectionDotYes.gameObject.SetActive(false);
        if (selectionDotThink != null) selectionDotThink.gameObject.SetActive(false);
    }

    internal AudioSource WinSound { get; set; }

    private void ShowWin()
    {
        WinSound?.Play();
        if (winRoot == null)
        {
            Debug.LogWarning("LevelResultFlow: win feedback UI was not found.");
            StartCoroutine(WinSequence());
            return;
        }

        winRoot.gameObject.SetActive(true);
        winRoot.SetAsLastSibling();

        if (win1TextTransform != null)
        {
            win1TextTransform.gameObject.SetActive(true);
            win1TextTransform.SetAsLastSibling();
        }

        StartCoroutine(WinSequence());
    }

    private IEnumerator WinSequence()
    {
        HideEllipsisDots();
        yield return new WaitForSecondsRealtime(0.3f);

        if (ellipsis1 == null || ellipsis2 == null || ellipsis3 == null)
        {
            Debug.LogWarning("LevelResultFlow: ellipsis UI (...1 / ...2 / ...3) was not found.");
            GoToNextLevel();
            yield break;
        }

        for (int loop = 0; loop < 2; loop++)
        {
            HideEllipsisDots();

            ShowEllipsisDot(ellipsis1);
            yield return new WaitForSecondsRealtime(0.3f);

            ShowEllipsisDot(ellipsis2);
            yield return new WaitForSecondsRealtime(0.3f);

            ShowEllipsisDot(ellipsis3);
            yield return new WaitForSecondsRealtime(0.35f);

            HideEllipsisDots();
            yield return new WaitForSecondsRealtime(0.15f);
        }

        yield return new WaitForSecondsRealtime(0.1f);
        GoToNextLevel();
    }

    private void GoToNextLevel()
    {
        if (level == 5)
        {
            if (SceneFade.TryLoadScene(FinalInvestigation.MiddleScene, 0.65f, 0.75f))
            {
                LevelProgress.MarkCompleted(level);
                LevelRunState.ResetFailure(level);
                LevelRunState.ResetPhotoTracking();
                FinalInvestigation.Begin();
            }
            else
            {
                isResolving = false;
            }
            return;
        }

        int nextLevel = Mathf.Min(level + 1, 5);
        string nextScene = LevelProgress.GetLevelSceneName(nextLevel);
        if (string.IsNullOrEmpty(nextScene) || !Application.CanStreamedLevelBeLoaded(nextScene))
        {
            Debug.LogError($"LevelResultFlow: could not advance to scene '{nextScene}'.");
            isResolving = false;
            return;
        }

        SceneFadeOverlay.FadeOutAndLoad(nextScene, 0.2f, () =>
        {
            LevelProgress.MarkCompleted(level);
            LevelRunState.ResetFailure(level);
            LevelRunState.ResetPhotoTracking();
            LevelProgress.SetSelectedLevel(nextLevel);
        });
    }

    private void ShowWrong1()
    {
        if (wrong1Root == null)
        {
            Debug.LogWarning("LevelResultFlow: wrong1 feedback UI was not found.");
            return;
        }

        if (winRoot != null) winRoot.gameObject.SetActive(false);
        if (win1TextTransform != null) win1TextTransform.gameObject.SetActive(false);
        if (wrong2Root != null) wrong2Root.gameObject.SetActive(false);
        if (wrong2Text != null) wrong2Text.gameObject.SetActive(false);
        if (wrongChooseRetry != null) wrongChooseRetry.gameObject.SetActive(false);
        if (wrongChooseEnd != null) wrongChooseEnd.gameObject.SetActive(false);

        wrong1Root.gameObject.SetActive(true);
        wrong1Root.SetAsLastSibling();
        if (Wrong1Sound != null && Wrong1Sound.clip != null)
        {
            SceneMusic.DuckForResult();
            Wrong1Sound.Play();
        }

        if (wrong1Retry != null)
        {
            wrong1Retry.gameObject.SetActive(true);
            wrong1Retry.SetAsLastSibling();
        }

        if (wrong1End != null)
        {
            wrong1End.gameObject.SetActive(true);
            wrong1End.SetAsLastSibling();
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

        if (wrong1Root != null) wrong1Root.gameObject.SetActive(false);
        if (wrong1Retry != null) wrong1Retry.gameObject.SetActive(false);
        if (wrong1End != null) wrong1End.gameObject.SetActive(false);
        if (wrongChooseRetry != null) wrongChooseRetry.gameObject.SetActive(false);
        if (wrongChooseEnd != null) wrongChooseEnd.gameObject.SetActive(false);

        wrong2Root.gameObject.SetActive(true);
        wrong2Root.SetAsLastSibling();
        if (Wrong2Sound != null && Wrong2Sound.clip != null)
        {
            SceneMusic.DuckForResult();
            Wrong2Sound.Play();
        }

        if (wrong2Text != null)
        {
            wrong2Text.gameObject.SetActive(true);
            wrong2Text.SetAsLastSibling();
        }

        if (wrong2ClickCatcher != null)
        {
            wrong2ClickCatcher.SetActive(true);
            wrong2ClickCatcher.transform.SetAsLastSibling();
        }
    }

    private void OnSelectWrongRetry()
    {
        if (isWrongChoiceResolving || isLeavingLevel)
        {
            return;
        }

        isWrongChoiceResolving = true;
        ClearWrongChoiceGlow();
        WrongChoiceClick?.Play();
        if (wrongChooseEnd != null) wrongChooseEnd.gameObject.SetActive(false);

        if (wrongChooseRetry != null)
        {
            wrongChooseRetry.gameObject.SetActive(true);
            wrongChooseRetry.SetAsLastSibling();
        }

        StartCoroutine(ConfirmWrongChoice(true));
    }

    private void OnSelectWrongEnd()
    {
        if (isWrongChoiceResolving || isLeavingLevel)
        {
            return;
        }

        isWrongChoiceResolving = true;
        ClearWrongChoiceGlow();
        WrongChoiceClick?.Play();
        if (wrongChooseRetry != null) wrongChooseRetry.gameObject.SetActive(false);

        if (wrongChooseEnd != null)
        {
            wrongChooseEnd.gameObject.SetActive(true);
            wrongChooseEnd.SetAsLastSibling();
        }

        StartCoroutine(ConfirmWrongChoice(false));
    }

    private IEnumerator ConfirmWrongChoice(bool retry)
    {
        yield return new WaitForSecondsRealtime(0.55f);

        if (retry)
        {
            OnRetry();
        }
        else
        {
            OnEndGame();
        }
    }

    private void OnRetry()
    {
        if (isLeavingLevel)
        {
            return;
        }

        isLeavingLevel = true;
        // Retry returns to the start of this level and keeps the photos taken
        // in this level plus the failure count.
        LevelRunState.BeginLevel(level);
        GetComponent<DragFoldScene>()?.DiscardDesk();
        SceneFadeOverlay.FadeOutAndLoad(
            LevelProgress.GetLevelSceneName(level), 0.2f);
    }

    private void OnEndGame()
    {
        if (isLeavingLevel)
        {
            return;
        }

        isLeavingLevel = true;
        GetComponent<DragFoldScene>()?.DiscardDesk();
        LevelRunState.ClearCurrentLevelPhotos();
        LevelRunState.ResetFailure(level);
        LevelRunState.ResetPhotoTracking();
        SceneFadeOverlay.FadeOutAndLoad("StartMenu", 0.2f);
    }

    private void OnWrong2Acknowledge()
    {
        GetComponent<DragFoldScene>()?.DiscardDesk();
        LevelRunState.ClearCurrentLevelPhotos();
        LevelRunState.ResetFailure(level);
        LevelRunState.ResetPhotoTracking();
        SceneFadeOverlay.FadeOutAndLoad("StartMenu", 0.2f);
    }

    private void HideAllResults()
    {
        ClearWrongChoiceGlow();
        HideEllipsisDots();
        if (winRoot != null && !IsProtectedRoot(winRoot)) winRoot.gameObject.SetActive(false);
        if (win1TextTransform != null) win1TextTransform.gameObject.SetActive(false);
        if (wrong1Root != null && !IsProtectedRoot(wrong1Root)) wrong1Root.gameObject.SetActive(false);
        if (wrong1Retry != null) wrong1Retry.gameObject.SetActive(false);
        if (wrong1End != null) wrong1End.gameObject.SetActive(false);
        if (wrongChooseRetry != null) wrongChooseRetry.gameObject.SetActive(false);
        if (wrongChooseEnd != null) wrongChooseEnd.gameObject.SetActive(false);
        if (wrong2Root != null && !IsProtectedRoot(wrong2Root)) wrong2Root.gameObject.SetActive(false);
        if (wrong2Text != null) wrong2Text.gameObject.SetActive(false);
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

    private static Transform FindImageBySpriteName(string normalizedSpriteName)
    {
        string wanted = Normalize(normalizedSpriteName);
        Image[] images = FindObjectsByType<Image>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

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

        return null;
    }

    private static Transform FindByRawName(params string[] names)
    {
        Transform[] all = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (string raw in names)
        {
            foreach (Transform candidate in all)
            {
                if (candidate.name.IndexOf(raw, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return candidate;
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
