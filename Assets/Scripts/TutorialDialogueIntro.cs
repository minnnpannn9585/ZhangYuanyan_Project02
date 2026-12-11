using UnityEngine;
using UnityEngine.UI;

public sealed class TutorialDialogueIntro : MonoBehaviour
{
    private enum Step
    {
        Welcome,
        Camera,
        Viewfinder,
        Album,
        FolderEntry,
        FolderOpening,
        FolderBack,
        FolderNext,
        Confirmation,
        ClearCondition,
        Middle,
        MiddleDetail,
        AlbumShortcuts,
        WrapUp,
        WrapUpEnd,
        Complete
    }

    private enum SessionStep { Intro, Board, Folder, Complete }

    private const string FirstPlayStartedKey = "Tutorial.FirstPlayStarted";
    public const string IntroTalkSceneName = "TalkSence";

    private const string CameraLine =
        "The camera is on your left. Remember to photograph any evidence you think is important. This is an essential skill for a rookie officer.";
    private const string AlbumLine =
        "In the album, you can select one or more photos, delete them, or pin important clues to the whiteboard to help you analyze the case.";
    private const string FolderLine =
        "On the left, there's also a file folder. Click it to view personal information about the owner of each lost bag.";
    private const string ConfirmationLine =
        "Use the confirmation sheet in the file folder to select the person you believe owns each bag and return it to them.";
    private const string ClearConditionLine =
        "Returning the bag to its rightful owner is how you clear the level.";
    private const string AlbumShortcutsLine =
        "In the album, hold Shift and click to select multiple photos, click a selected photo again to deselect it, and press Delete to remove the selected photos.";
    private const string WrapUpLine1 =
        "Now you've learned all the basic features!";
    private const string WrapUpLine2 =
        "Now let's start the first level of your work today!";

    [SerializeField] private GameObject dialogueBox;
    [SerializeField] private GameObject portraitBox;
    [SerializeField] private Text subtitle;
    [SerializeField] private TutorialTip tip;
    [SerializeField] private RectTransform cameraIcon;
    [SerializeField] private RectTransform albumIcon;
    [SerializeField, Min(1f)] private float charactersPerSecond = 32f;

    private static SessionStep session;
    private Step step;
    private string line;
    private float elapsed;
    private int visibleCharacters;
    private GameObject cycle1;
    private GameObject cycle2;
    private RectTransform folderTipTarget;
    private GameObject inputShield;
    private CanvasGroup pulse;
    private float pulseBaseAlpha;
    private float pulseStartedAt;
    private RectTransform middleTarget;
    private DialogueAdvancePrompt advancePrompt;
    private StoryControls storyControls;
    private float autoAdvanceAt;

    public bool CanToggleCamera =>
        !TutorialInputShield.IsActive &&
        (step == Step.Complete || step == Step.Viewfinder || step == Step.Camera);

    public bool CanOpenAlbum =>
        !TutorialInputShield.IsActive && (step == Step.Album || step == Step.Complete);
    private bool FolderTutorialInactive => step < Step.FolderEntry || step == Step.Complete;
    public bool CanOpenFolder =>
        !TutorialInputShield.IsActive && (FolderTutorialInactive || step == Step.FolderEntry);
    public bool CanCloseFolder =>
        FolderTutorialInactive || step == Step.AlbumShortcuts || step == Step.WrapUp || step == Step.WrapUpEnd;
    public bool CanOpenMiddle =>
        !TutorialInputShield.IsActive && (FolderTutorialInactive || step == Step.Middle);
    public bool IsInspectingMiddle => step == Step.MiddleDetail;
    public static bool WaitingForBoardReturn => session == SessionStep.Board;
    public static bool ShouldPlayIntroTalk => session == SessionStep.Intro;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        session = SessionStep.Complete;
    }

    public static void BeginNewGame(bool hasExistingProgress)
    {
        session = !hasExistingProgress && PlayerPrefs.GetInt(FirstPlayStartedKey, 0) == 0
            ? SessionStep.Intro
            : SessionStep.Complete;
        RecordFirstPlay();
    }

    public static void ResumeSavedGame()
    {
        session = SessionStep.Complete;
        RecordFirstPlay();
    }

    private static void RecordFirstPlay()
    {
        PlayerPrefs.SetInt(FirstPlayStartedKey, 1);
        PlayerPrefs.Save();
    }

    private void Awake()
    {
        cycle1 = portraitBox.transform.Find("cycle1")?.gameObject;
        cycle2 = portraitBox.transform.Find("cycle2")?.gameObject;
        tip.Hide();
        if (LevelProgress.SelectedLevel != 1)
        {
            session = SessionStep.Complete;
            HideDialogue();
            return;
        }

        if (session == SessionStep.Folder)
        {
            step = Step.FolderEntry;
            ShowPortrait(false);
            PlayLine(FolderLine);
        }
        else if (session != SessionStep.Intro)
        {
            HideDialogue();
            return;
        }
        else
        {
            PlayLine(subtitle.text);
        }
    }

    private void Update()
    {
        if (storyControls?.Leaving == true)
            return;

        if (pulse != null)
        {
            pulse.alpha = pulseBaseAlpha * TutorialTip.PulseAlpha(pulseStartedAt);
        }

        if (inputShield != null && inputShield.activeSelf)
        {
            UpdateTyping();
            if (visibleCharacters == line.Length)
            {
                TutorialInputShield.Hide(inputShield);
                OnLineFinished();
            }

            return;
        }

        if (storyControls?.IsPointerOverControl(Input.mousePosition) == true &&
            (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
            return;

        if ((Input.GetMouseButtonDown(0) && advancePrompt?.IsUnderPointer() != true) ||
            (StoryControls.AutoEnabled && advancePrompt?.isActiveAndEnabled == true &&
             Time.unscaledTime >= autoAdvanceAt))
            AdvanceDialogue();
    }

    private void AdvanceDialogue()
    {
        if (TutorialInputShield.IsActive || storyControls?.Leaving == true)
        {
            return;
        }

        switch (step)
        {
            case Step.Welcome:
                step = Step.Camera;
                PlayLine(CameraLine);
                break;
            case Step.Confirmation:
                step = Step.ClearCondition;
                ShowPortrait(false);
                PlayLine(ClearConditionLine);
                break;
            case Step.AlbumShortcuts:
                step = Step.WrapUp;
                PlayLine(WrapUpLine1);
                break;
            case Step.WrapUp:
                step = Step.WrapUpEnd;
                ShowPortrait(true);
                PlayLine(WrapUpLine2);
                break;
            case Step.WrapUpEnd:
                FinishTutorial();
                break;
        }
    }

    private void OnLineFinished()
    {
        switch (step)
        {
            case Step.Welcome:
            case Step.Confirmation:
            case Step.AlbumShortcuts:
            case Step.WrapUp:
            case Step.WrapUpEnd:
                if (advancePrompt == null)
                    advancePrompt = DialogueAdvancePrompt.Create((RectTransform)dialogueBox.transform,
                        AdvanceDialogue, DialogueAdvancePrompt.BoxCorner);
                advancePrompt.Show(true);
                ScheduleAutoAdvance();
                break;
        }

        if (step == Step.Camera)
        {
            tip.ShowAtUpperRight(cameraIcon);
        }
        else if (step == Step.Album)
        {
            tip.ShowAtUpperRight(albumIcon);
        }
        else if (step == Step.ClearCondition)
        {
            step = Step.Middle;
            SetPulse(middleTarget);
        }

        else if (step == Step.FolderEntry && folderTipTarget != null)
        {
            SetPulse(null);
            tip.ShowAtUpperRight(folderTipTarget);
            folderTipTarget = null;
        }
    }

    public void OnCameraOpened()
    {
        if (step != Step.Camera)
        {
            return;
        }

        step = Step.Viewfinder;
        SetDialogueVisible(false);
        tip.Hide();
    }

    public void OnCameraClosed()
    {
        if (step != Step.Viewfinder)
        {
            return;
        }

        SetDialogueVisible(true);
        step = Step.Album;
        PlayLine(AlbumLine);
    }

    public void OnAlbumOpened()
    {
        if (step == Step.Album)
        {
            session = SessionStep.Board;
        }
        HideDialogue();
    }

    public static void OnBoardTutorialFinished()
    {
        if (WaitingForBoardReturn)
        {
            session = SessionStep.Folder;
        }
    }

    public void GuideFolderEntry(RectTransform trigger)
    {
        if (step != Step.FolderEntry || trigger == null)
        {
            return;
        }

        folderTipTarget = trigger;
    }

    public bool BeginFolderTutorial()
    {
        if (step != Step.FolderEntry)
        {
            return false;
        }

        step = Step.FolderOpening;
        folderTipTarget = null;
        SetDialogueVisible(false);
        tip.Hide();
        return true;
    }

    public void OnFolderOpened(RectTransform back)
    {
        if (step == Step.FolderOpening)
        {
            step = Step.FolderBack;
            SetPulse(back);
        }
    }

    public bool CanTurnFolderPage(bool next) =>
        !TutorialInputShield.IsActive &&
        (FolderTutorialInactive || (next ? step == Step.FolderNext : step == Step.FolderBack));

    public void OnFolderPageTurned(bool next, RectTransform nextButton, RectTransform middle)
    {
        if (!next && step == Step.FolderBack)
        {
            step = Step.FolderNext;
            SetPulse(nextButton);
        }
        else if (next && step == Step.FolderNext)
        {
            step = Step.Confirmation;
            middleTarget = middle;
            SetPulse(null);
            ShowPortrait(true);
            PlayLine(ConfirmationLine);
        }
    }

    public void OnMiddleOpened()
    {
        if (step == Step.Middle)
        {
            step = Step.MiddleDetail;
            SetDialogueVisible(false);
            SetPulse(null);
        }
    }

    public bool FinishAfterMiddle()
    {
        if (step != Step.MiddleDetail)
        {
            return false;
        }

        step = Step.AlbumShortcuts;
        ShowPortrait(false);
        PlayLine(AlbumShortcutsLine);
        return true;
    }

    private void FinishTutorial()
    {
        storyControls?.StopAuto();
        session = SessionStep.Complete;
        HideDialogue();
    }

    private void HideDialogue()
    {
        step = Step.Complete;
        SetDialogueVisible(false);
        SetPulse(null);
        TutorialInputShield.Hide(inputShield);
        tip.Hide();
    }

    private void ShowPortrait(bool alternate)
    {
        if (cycle1 != null) cycle1.SetActive(!alternate || cycle2 == null);
        if (cycle2 != null) cycle2.SetActive(alternate);
        SetDialogueVisible(true);
        dialogueBox.transform.SetAsLastSibling();
        portraitBox.transform.SetAsLastSibling();
    }

    private void SetPulse(RectTransform target)
    {
        if (pulse != null)
        {
            pulse.alpha = pulseBaseAlpha;
        }

        pulse = null;
        if (target != null)
        {
            if (!target.TryGetComponent(out pulse))
            {
                pulse = target.gameObject.AddComponent<CanvasGroup>();
            }
            pulseBaseAlpha = pulse.alpha;
            pulseStartedAt = Time.unscaledTime;
        }
    }

    private void SetDialogueVisible(bool visible)
    {
        if (!visible)
            advancePrompt?.Show(false);
        if (storyControls != null)
            storyControls.gameObject.SetActive(visible);
        dialogueBox.SetActive(visible);
        portraitBox.SetActive(visible);
    }

    private void PlayLine(string text)
    {
        if (storyControls == null)
        {
            Canvas canvas = dialogueBox.GetComponentInParent<Canvas>();
            storyControls = StoryControls.Attach((RectTransform)canvas.transform,
                () => !TutorialInputShield.IsActive, ScheduleAutoAdvance);
        }
        storyControls.transform.SetAsLastSibling();
        advancePrompt?.Show(false);
        line = text ?? string.Empty;
        elapsed = 0f;
        visibleCharacters = 0;
        subtitle.text = string.Empty;
        TutorialInputShield.Show(ref inputShield, transform);
    }

    private void ScheduleAutoAdvance()
    {
        autoAdvanceAt = Time.unscaledTime + Mathf.Clamp(0.55f + line.Length / 32f, 1.25f, 4.5f);
    }

    private void UpdateTyping()
    {
        if (visibleCharacters == line.Length)
        {
            return;
        }

        elapsed += Time.unscaledDeltaTime;
        int count = Mathf.Min(line.Length, Mathf.FloorToInt(elapsed * charactersPerSecond));
        if (count != visibleCharacters)
        {
            visibleCharacters = count;
            subtitle.text = line.Substring(0, count);
        }
    }
}
