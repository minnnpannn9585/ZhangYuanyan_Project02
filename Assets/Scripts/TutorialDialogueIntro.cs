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
        WrapUp,
        WrapUpEnd,
        Complete
    }

    private enum SessionStep { Intro, Board, Folder, Complete }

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
    private int stepStartedFrame;
    private GameObject cycle1;
    private GameObject cycle2;
    private RectTransform folderTipTarget;
    private RectTransform folderEntryTrigger;
    private Vector3 folderEntryBaseScale;
    private CanvasGroup pulse;
    private float pulseBaseAlpha;
    private float pulseStartedAt;
    private RectTransform middleTarget;

    public bool CanToggleCamera =>
        step == Step.Complete || step == Step.Viewfinder ||
        (step == Step.Camera && Time.frameCount != stepStartedFrame);

    public bool CanOpenAlbum => step == Step.Album || step == Step.Complete;
    private bool FolderTutorialInactive => step < Step.FolderEntry || step == Step.Complete;
    public bool CanOpenFolder => FolderTutorialInactive || step == Step.FolderEntry;
    public bool CanCloseFolder =>
        FolderTutorialInactive || step == Step.WrapUp || step == Step.WrapUpEnd;
    public bool CanOpenMiddle => FolderTutorialInactive || step == Step.Middle;
    public bool IsInspectingMiddle => step == Step.MiddleDetail;
    public static bool WaitingForBoardReturn => session == SessionStep.Intro || session == SessionStep.Board;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        session = SessionStep.Intro;
    }

    private void Awake()
    {
        cycle1 = portraitBox.transform.Find("cycle1")?.gameObject;
        cycle2 = portraitBox.transform.Find("cycle2")?.gameObject;
        tip.Hide();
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
        if (folderEntryTrigger != null)
        {
            // Highlight the folder itself while the entry prompt is active:
            // a repeating scale bump so it "moves", on top of the SetPulse
            // alpha flash so it "blinks".
            float bump = TutorialTip.PulseBump(pulseStartedAt);
            folderEntryTrigger.localScale = folderEntryBaseScale * (1f + 0.18f * bump);
        }

        if (pulse != null)
        {
            pulse.alpha = pulseBaseAlpha * TutorialTip.PulseAlpha(pulseStartedAt);
        }

        if (step == Step.Welcome && Input.GetMouseButtonUp(0))
        {
            step = Step.Camera;
            stepStartedFrame = Time.frameCount;
            PlayLine(CameraLine);
            ShowTip(cameraIcon, -40f);
        }

        if (step == Step.Confirmation && Time.frameCount != stepStartedFrame && Input.GetMouseButtonUp(0))
        {
            if (visibleCharacters < line.Length)
            {
                visibleCharacters = line.Length;
                subtitle.text = line;
            }
            else
            {
                step = Step.ClearCondition;
                ShowPortrait(false);
                PlayLine(ClearConditionLine);
            }
        }

        if ((step == Step.WrapUp || step == Step.WrapUpEnd) &&
            Time.frameCount != stepStartedFrame && Input.GetMouseButtonUp(0))
        {
            if (visibleCharacters < line.Length)
            {
                visibleCharacters = line.Length;
                subtitle.text = line;
            }
            else if (step == Step.WrapUp)
            {
                // First wrap-up line done: swap the portrait to cycle2 and
                // show the second line.
                step = Step.WrapUpEnd;
                stepStartedFrame = Time.frameCount;
                ShowPortrait(true);
                PlayLine(WrapUpLine2);
            }
            else
            {
                FinishTutorial();
            }
        }

        if (step == Step.Welcome || step == Step.Camera || step == Step.Album ||
            step == Step.FolderEntry || step == Step.Confirmation || step == Step.ClearCondition ||
            step == Step.WrapUp || step == Step.WrapUpEnd)
        {
            UpdateTyping();
        }

        if (step == Step.ClearCondition && visibleCharacters == line.Length)
        {
            step = Step.Middle;
            SetPulse(middleTarget);
        }

        if (step == Step.FolderEntry && folderTipTarget != null && visibleCharacters == line.Length)
        {
            tip.ShowBeside(folderTipTarget);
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

    public void OnCameraClosed(bool usedCameraButton)
    {
        if (step != Step.Viewfinder)
        {
            return;
        }

        SetDialogueVisible(true);
        if (usedCameraButton)
        {
            step = Step.Album;
            PlayLine(AlbumLine);
            ShowTip(albumIcon, 40f);
        }
        else
        {
            step = Step.Camera;
            ShowTip(cameraIcon, -40f);
        }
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
        folderEntryTrigger = trigger;
        folderEntryBaseScale = trigger.localScale;
        SetPulse(trigger);
    }

    public bool BeginFolderTutorial()
    {
        if (step != Step.FolderEntry)
        {
            return false;
        }

        step = Step.FolderOpening;
        folderTipTarget = null;
        StopFolderEntryPulse();
        SetDialogueVisible(false);
        tip.Hide();
        return true;
    }

    public void OnFolderOpened(RectTransform back)
    {
        if (step == Step.FolderOpening)
        {
            step = Step.FolderBack;
            StopFolderEntryPulse();
            SetPulse(back);
        }
    }

    public bool CanTurnFolderPage(bool next) =>
        FolderTutorialInactive || (next ? step == Step.FolderNext : step == Step.FolderBack);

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
            stepStartedFrame = Time.frameCount;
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

        // The file-folder part of the tutorial is over. Show the wrap-up
        // dialogue before freeing the scene for normal play.
        step = Step.WrapUp;
        stepStartedFrame = Time.frameCount;
        ShowPortrait(false);
        PlayLine(WrapUpLine1);
        return true;
    }

    private void FinishTutorial()
    {
        session = SessionStep.Complete;
        HideDialogue();
    }

    private void HideDialogue()
    {
        step = Step.Complete;
        SetDialogueVisible(false);
        StopFolderEntryPulse();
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

    /// <summary>
    /// Ends the folder-entry highlight: restores the icon's scale and stops
    /// the alpha pulse started in <see cref="GuideFolderEntry"/>.
    /// </summary>
    private void StopFolderEntryPulse()
    {
        if (folderEntryTrigger != null)
        {
            folderEntryTrigger.localScale = folderEntryBaseScale;
            folderEntryTrigger = null;
        }

        SetPulse(null);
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
        dialogueBox.SetActive(visible);
        portraitBox.SetActive(visible);
    }

    private void ShowTip(RectTransform icon, float horizontalOffset)
    {
        tip.Show(icon.anchoredPosition + new Vector2(horizontalOffset, 43f));
    }

    private void PlayLine(string text)
    {
        line = text;
        elapsed = 0f;
        visibleCharacters = 0;
        subtitle.text = string.Empty;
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
