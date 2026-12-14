using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class EndingTimeline : MonoBehaviour
{
    [SerializeField] private Font font;
    [SerializeField] private Sprite familyPhoto;
    [SerializeField] private Sprite debtNote;
    [SerializeField] private Sprite foldedCalendar;
    [SerializeField] private Shader localizedPaperShader;
    [SerializeField] private Font paperFont;
    [SerializeField] private Sprite deathCertificate;
    [SerializeField] private Sprite readingGlasses;
    [SerializeField] private Sprite ledgerCover;
    [SerializeField] private Sprite openLedger;
    [SerializeField] private Sprite vanScrapForm;
    [SerializeField] private Sprite vanPhoto;
    [SerializeField] private Sprite coinPurse;
    [SerializeField] private Sprite trainTicket;
    [SerializeField] private Sprite newspaper;
    [SerializeField] private Sprite closedLocket;
    [SerializeField] private Sprite openLocket;
    [SerializeField] private Sprite locketFront;
    [SerializeField] private Sprite locketBack;
    [SerializeField] private Sprite[] numberedBackgrounds;
    [SerializeField] private Sprite station;
    [SerializeField] private AudioSource clueConnectionSound;
    [SerializeField] private string closingTalkScene = "EndingTalkSence";

    private const int StationBackground = -1;
    private const int SubtitleSize = 39;
    private const float WordTurn = 1.00f;
    private const float WordDelay = 0.047f;
    private const float DustTime = 1.09f;
    private static readonly Vector2 MarkerOnScreen = new Vector2(0f, -172f);
    private static readonly Vector2 DrawingOffset = new Vector2(0f, 139f);
    private static readonly Rect LocketPortraitCrop = Rect.MinMaxRect(0.426f, 0.152f, 0.709f, 0.715f);
    private static readonly Color Gold = new Color(1f, 0.78f, 0.43f);
    private static readonly Color BackInk = new Color(0.55f, 0.56f, 0.59f);
    private static readonly Color Cord = new Color(0.88f, 0.9f, 0.92f, 0.9f);
    private static readonly Vector2[] CaptionWinds =
    {
        new Vector2(0.95f, 0.32f),
        new Vector2(-0.93f, -0.45f),
        new Vector2(0.42f, -0.9f),
        new Vector2(-0.8f, 0.62f)
    };

    private readonly struct Caption
    {
        internal readonly string Text;
        internal readonly int Background;
        internal readonly bool FadeOnly;

        internal Caption(string text, int background = 0, bool fadeOnly = false)
        {
            Text = text;
            Background = background;
            FadeOnly = fadeOnly;
        }

        public static implicit operator Caption(string text) => new Caption(text, 0);
    }

    // A date shares the caption that follows its line break.
    private static readonly Caption[][] Script =
    {
        new Caption[] {
            new Caption("March 1995\nI was born in a valley in the mountains. My parents were farmers. I had two older sisters.", 1),
            new Caption("No one came to see me when I was born. Mom brought me home.", 2),
            "She said...",
            "“As long as we still have each other, there's hope.”",
            new Caption("Hope?", fadeOnly: true)
        },
        new Caption[] {
            new Caption("June 1995\nDad went to the tavern for a drink. He'd had too much by the time the owner pressured him into gambling.", 3),
            "They falsely accused him of cheating. He lost every yuan he had.",
            "The owner demanded an IOU.",
            "He was scared. So he signed.",
            "Then they threw him out.",
            "Dad sobered up at home, and panic set in. He knew the tavern owner was a thug. If he didn't pay up, they'd cripple him.",
            "What would happen to his family? Who'd do the work? Who'd feed us?",
            "When he told Mom, she was furious. She still said the same thing.",
            "“As long as we still have each other, there's hope.”",
            "But Dad was already thinking about the baby girl, still asleep in her blankets...",
            "He had a plan for her. She was only three months old."
        },
        new Caption[] {
            "June 14, 1995\nDad called the nurse who'd delivered me. She was already selling children. She lined up a driver and a couple to buy me. They became my adoptive parents. Then she quietly changed my birth record and got away with a ridiculous lie."
        },
        new Caption[] {
            "The owner of the van service was in charge of getting me there. That's what the 600 yuan was for.",
            "At first, he said the money wasn't enough to take on that kind of risk. If anything went wrong, he'd be finished too.",
            new Caption("Night of June 15, 1995\nThey went through with it.", 6),
            "They took me to the old waterworks dormitory. My adoptive parents were waiting there.",
            "1,200 yuan. That was my price."
        },
        new Caption[] {
            "2008\nA nationwide crackdown on the trafficking of women and children began.",
            "The owner of the van service got scared and applied to have the van scrapped. It didn't even look that old.",
            "His son was the one who came to the police station for the bag.",
            "That night in 1995, Mom never heard the crying she'd grown used to before dawn. All she saw was...",
            "Dad pushing open the door. He stood there, staring at her with empty eyes.",
            "Mom understood everything.",
            "She'd never stood up to him before. That night, she slapped him for the first time."
        },
        new Caption[] {
            new Caption("Mom said a new official came to the village later on. She helped people find work and learn new trades.", 4)
        },
        new Caption[] {
            "The family started making tofu and finally earned a little more. Life got easier.",
            "Dad still drank, though he'd settled down a lot. He helped out at the tofu shop."
        },
        new Caption[] {
            new Caption("Once things got a little better at home, Mom had money of her own. She went from place to place, asking where I was and how I was doing.", 7)
        },
        new Caption[] {
            "She found out I'd been sold to a family in a nearby city. She and my adoptive mother learned about each other."
        },
        new Caption[] {
            "All those years, she knew about me. She just never came to see me.",
            "She never told me the truth.",
            "Until today..."
        },
        new Caption[] {
            new Caption("Oh, and they had a son later. He was the boy who came to the station with her.", StationBackground),
            "His eyes look just like mine..."
        }
    };

    private sealed class Beat
    {
        public Vector2 Position;
        public CanvasGroup Visibility;
        public CanvasGroup Evidence;
        public Image Halo;
        public Image Center;
        public Image[] Outline;
        public float SubtitleX;
        public RectTransform Dust;
        public Vector2 ScreenPosition;
        public EndingLineDrawing Drawing;
        public RectTransform Marker;
        public Image Cover;
        public RectTransform TurningLeaf;
        public CanvasGroup Opened;
        public CanvasGroup Details;
        public Image Portrait;
    }

    private RectTransform stage;
    private RectTransform world;
    private EndingTimelineLine line;
    private Image visibleBackdrop;
    private Image standbyBackdrop;
    private Material foldedCalendarMaterial;
    private Sprite softDot;
    private EndingEvidenceInteraction evidenceInteraction;
    private readonly List<Sprite> croppedClues = new List<Sprite>();

    private IEnumerator Start()
    {
        BuildStage();
        evidenceInteraction = gameObject.AddComponent<EndingEvidenceInteraction>();
        evidenceInteraction.Initialize(stage);
        var beats = new[] {
            CreateBeat(new Vector2(0, 0), false, familyPhoto),
            CreateDebtBeat(),
            CreateCertificateBeat(),
            CreateLedgerBeat(),
            CreateBeat(new Vector2(2540, -1300), false, newspaper, pictureSize: new Vector2(2137.6f, 1315.2f) * 0.85f),
            CreateBeat(new Vector2(1330, -1480), false, null, drawing: EndingLineDrawing.Subject.Lesson),
            CreateBeat(new Vector2(145, -1320), false, null, drawing: EndingLineDrawing.Subject.Shop),
            CreateBeat(new Vector2(-1060, -1560), false, coinPurse, trainTicket, EndingLineDrawing.Subject.Train),
            CreateLocketBeat(),
            CreateBeat(new Vector2(-3440, -1320), false, null, drawing: EndingLineDrawing.Subject.Hearts),
            CreateBeat(new Vector2(-4620, -1490), false, null, drawing: EndingLineDrawing.Subject.Eyes)
        };
        beats[0].ScreenPosition = Vector2.zero;
        beats[0].SubtitleX = -620f;
        world.anchoredPosition = beats[0].ScreenPosition - beats[0].Position;
        SetMarker(beats[0], 0.68f);
        yield return new WaitForSecondsRealtime(0.65f);

        for (int i = 0; i < beats.Length; i++)
        {
            bool last = i == beats.Length - 1;
            if (i > 0)
                yield return Travel(beats[i - 1], beats[i]);
            Beat beat = beats[i];
            Caption[] captions = Script[i];
            ShowBackground(captions[0].Background);
            yield return Reveal(beat, last, i == 0);
            if (beat.Opened != null)
                yield return UnfoldEvidence(beat);
            if (i == 0)
                yield return evidenceInteraction.StageFamily(familyPhoto, beat.Evidence);
            Coroutine illustrationMotion = null;
            for (int j = 0; j < captions.Length; j++)
            {
                Caption caption = captions[j];
                if (j > 0)
                    ShowBackground(caption.Background);
                if (beat.Drawing != null && j == 0)
                {
                    if (last)
                    {
                        yield return PlayEyeEntrance(beat.Drawing);
                    }
                    else
                    {
                        illustrationMotion = StartCoroutine(PlayIllustration(beat.Drawing));
                        yield return new WaitForSecondsRealtime(0.32f);
                    }
                }
                Vector2 wind = CaptionWinds[i % CaptionWinds.Length];
                Vector2 exit = new Vector2(-wind.x, Mathf.Abs(wind.y) + 0.42f);
                yield return PlayCaption(caption, beat.SubtitleX, wind, exit, i == 0);
                IEnumerator interaction = InteractionAfterCaption(i, j, beat);
                if (interaction != null)
                    yield return interaction;
            }
            if (illustrationMotion != null)
                yield return illustrationMotion;
            if (last)
            {
                yield return new WaitForSecondsRealtime(0.22f);
                yield return Animate(0.52f, t => beat.Drawing.SetEye(1f - Mathf.SmoothStep(0f, 1f, t)));
                CanvasGroup evidenceBoard = world.gameObject.AddComponent<CanvasGroup>();
                yield return Animate(1.1f, t =>
                {
                    float alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
                    evidenceBoard.alpha = alpha;
                    visibleBackdrop.color = new Color(1f, 1f, 1f, alpha);
                });
                world.gameObject.SetActive(false);
                if (Application.CanStreamedLevelBeLoaded(closingTalkScene))
                {
                    Image room = AddImage("First-person room", stage, Vector2.zero, stage.rect.size, Color.white);
                    room.sprite = station;
                    room.preserveAspect = true;
                    room.enabled = station != null;
                    yield return EndingBlink.Play(stage, room,
                        () => SceneMusic.FadeOutForExit(1.55f, closingTalkScene));
                    EndingBlink.LoadAfterOpening(closingTalkScene);
                }
                else
                    Debug.LogError($"Ending dialogue scene '{closingTalkScene}' is missing from Build Settings.", this);
            }
            if (!last)
                yield return new WaitForSecondsRealtime(0.4f);
        }
    }

    private IEnumerator InteractionAfterCaption(int beatIndex, int captionIndex, Beat beat)
    {
        switch (beatIndex)
        {
            case 0 when captionIndex == 0:
                return evidenceInteraction.Family(beat.Evidence);
            case 1 when captionIndex == 2:
                return evidenceInteraction.Debt(debtNote, foldedCalendar, beat.Evidence);
            case 2 when captionIndex == 0:
                return evidenceInteraction.Certificate(deathCertificate, beat.Evidence);
            case 3 when captionIndex == 0:
                return evidenceInteraction.Ledger(openLedger, beat.Evidence);
            case 4 when captionIndex == 0:
                return evidenceInteraction.Newspaper(newspaper, beat.Evidence);
            case 8 when captionIndex == 0 && beat.Portrait != null && locketBack != null:
                return evidenceInteraction.Locket(beat.Portrait.sprite, CropClue(locketBack, LocketPortraitCrop),
                    beat.Portrait, beat.Evidence);
            default:
                return null;
        }
    }

    private static IEnumerator PlayIllustration(EndingLineDrawing drawing)
    {
        yield return Animate(3.75f, t => drawing.DrawTo(Mathf.SmoothStep(0f, 1f, t)));
        yield return new WaitForSecondsRealtime(0.2f);
        float duration = drawing.MotionDuration;
        yield return Animate(duration, t => drawing.SetMotion(t * duration));
    }

    private IEnumerator PlayEyeEntrance(EndingLineDrawing drawing)
    {
        yield return Animate(0.42f, t => drawing.SetEye(0.72f, Mathf.SmoothStep(0f, 1f, t)));
        yield return Animate(0.16f, t => drawing.SetEye(0.72f * (1f - Mathf.SmoothStep(0f, 1f, t))));
        yield return Animate(0.66f, t => drawing.SetEye(Mathf.SmoothStep(0f, 1f, t)));
    }

    private void BuildStage()
    {
        Image background = AddImage("Black background", transform, Vector2.zero, Vector2.zero, Color.black);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        stage = AddRect("Ending viewport", transform, Vector2.zero, new Vector2(1920, 1080));
        stage.gameObject.AddComponent<RectMask2D>();
        FitStage();

        var backgroundSize = new Vector2(1920f, 1080f);
        RectTransform backdropLayer = AddRect("Story backgrounds", stage, Vector2.zero, backgroundSize);
        visibleBackdrop = AddImage("Background A", backdropLayer, Vector2.zero, backgroundSize, Color.clear);
        standbyBackdrop = AddImage("Background B", backdropLayer, Vector2.zero, backgroundSize, Color.clear);
        visibleBackdrop.preserveAspect = standbyBackdrop.preserveAspect = true;
        AddImage("Background shade", stage, Vector2.zero, backgroundSize, new Color(0f, 0f, 0f, 0.95f));
        world = AddRect("Evidence board", stage, Vector2.zero, Vector2.zero);
        var lineRect = AddRect("Connecting line", world, Vector2.zero, new Vector2(14500, 6500));
        lineRect.gameObject.AddComponent<CanvasRenderer>();
        line = lineRect.gameObject.AddComponent<EndingTimelineLine>();
        line.color = Cord;
        line.raycastTarget = false;
        softDot = CreateSoftDot();
    }

    private void ShowBackground(int cue)
    {
        if (cue == 0)
            return;

        Sprite next = cue == StationBackground ? station
            : numberedBackgrounds != null && cue > 0 && cue <= numberedBackgrounds.Length
                ? numberedBackgrounds[cue - 1] : null;
        if (next != null && next != visibleBackdrop.sprite)
            StartCoroutine(CrossfadeBackground(next));
    }

    private IEnumerator CrossfadeBackground(Sprite next)
    {
        // Compositing the new opaque image over the old one keeps the dimmed background
        // at a steady brightness through the dissolve.
        standbyBackdrop.sprite = next;
        standbyBackdrop.transform.SetAsLastSibling();
        yield return Animate(0.95f, t =>
            standbyBackdrop.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t)));
        visibleBackdrop.color = Color.clear;
        visibleBackdrop.sprite = null;
        (visibleBackdrop, standbyBackdrop) = (standbyBackdrop, visibleBackdrop);
    }

    private void LateUpdate()
    {
        if (stage != null)
            FitStage();
    }

    private void FitStage()
    {
        Rect rect = ((RectTransform)transform).rect;
        float fit = Mathf.Min(rect.width / 1920f, rect.height / 1080f);
        if (fit > 0f)
            stage.localScale = Vector3.one * fit;
    }

    private Beat CreateDebtBeat()
    {
        Beat beat = CreateBeat(new Vector2(1050, -100), true, debtNote);
        if (beat.Evidence != null && foldedCalendar != null)
        {
            Image paper = AddClue(foldedCalendar, (RectTransform)beat.Evidence.transform,
                new Vector2(162f, -112f), Vector2.one * 224f);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -15f);
            foldedCalendarMaterial = CigaretteCaseClue.AddFoldedPaperEnglishInk(paper, localizedPaperShader, paperFont, 13);
        }
        return beat;
    }

    private Beat CreateCertificateBeat()
    {
        Beat beat = CreateBeat(new Vector2(2200, 90), true, deathCertificate);
        if (beat.Evidence != null && readingGlasses != null)
        {
            Image glasses = AddClue(readingGlasses, (RectTransform)beat.Evidence.transform,
                new Vector2(226f, -188f), Vector2.one * 259f);
            glasses.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 14f);
        }
        return beat;
    }

    private Beat CreateLedgerBeat()
    {
        bool canOpen = ledgerCover != null;
        Beat beat = CreateBeat(new Vector2(3460, -370), false, openLedger, composite: canOpen);
        if (beat.Evidence == null)
            return beat;

        var artwork = (RectTransform)beat.Evidence.transform;
        artwork.anchoredPosition = new Vector2(-72f, 34f);
        artwork.localScale = Vector3.one * 1.27f;
        if (canOpen)
            CreateFoldingEvidence(beat, ledgerCover, openLedger, new Vector2(668f, 411f), 0.5f);
        RectTransform documents = beat.Details != null ? (RectTransform)beat.Details.transform : artwork;
        if (vanScrapForm != null)
        {
            Image form = AddClue(vanScrapForm, documents, new Vector2(232f, -62f), new Vector2(418f, 482f));
            form.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -17f);
        }
        if (vanPhoto != null)
        {
            Image photo = AddClue(vanPhoto, documents, new Vector2(335f, -5f), new Vector2(190f, 131f));
            photo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f);
        }
        return beat;
    }

    private Beat CreateLocketBeat()
    {
        bool canOpen = closedLocket != null;
        Beat beat = CreateBeat(new Vector2(-2270, -1450), false, openLocket, composite: canOpen);
        if (beat.Evidence == null || !canOpen)
            return beat;

        CreateFoldingEvidence(beat, closedLocket, openLocket, Vector2.one * 510f, 0.48f);
        if (locketFront != null)
            beat.Portrait = AddClue(CropClue(locketFront, LocketPortraitCrop), (RectTransform)beat.Details.transform,
                new Vector2(116f, -36f), new Vector2(210f, 240f));
        return beat;
    }

    private void CreateFoldingEvidence(Beat beat, Sprite closed, Sprite opened, Vector2 bounds, float split)
    {
        var artwork = (RectTransform)beat.Evidence.transform;
        beat.Cover = AddClue(closed, artwork, Vector2.zero, bounds);
        RectTransform spread = AddRect("Open evidence", artwork, Vector2.zero, Vector2.zero);
        beat.Opened = spread.gameObject.AddComponent<CanvasGroup>();
        beat.Opened.alpha = 0f;
        Vector2 spriteSize = opened.rect.size;
        Vector2 size = spriteSize * Mathf.Min(bounds.x / spriteSize.x, bounds.y / spriteSize.y);
        float hinge = (split - 0.5f) * size.x;
        float rightWidth = size.x * (1f - split);
        AddClue(CropClue(opened, new Rect(split, 0f, 1f - split, 1f)), spread,
            new Vector2(hinge + rightWidth * 0.5f, 0f), new Vector2(rightWidth, size.y));
        beat.TurningLeaf = AddRect("Hinge", spread, new Vector2(hinge, 0f), Vector2.zero);
        float leftWidth = size.x * split;
        AddClue(CropClue(opened, new Rect(0f, 0f, split, 1f)), beat.TurningLeaf,
            new Vector2(-leftWidth * 0.5f, 0f), new Vector2(leftWidth, size.y));
        beat.Details = AddRect("Evidence details", artwork, Vector2.zero, Vector2.zero).gameObject.AddComponent<CanvasGroup>();
        beat.Details.alpha = 0f;
    }

    private Sprite CropClue(Sprite sprite, Rect region)
    {
        Sprite crop = DeskPropArt.Crop(sprite, region);
        crop.name = sprite.name;
        croppedClues.Add(crop);
        return crop;
    }

    private static IEnumerator UnfoldEvidence(Beat beat)
    {
        yield return new WaitForSecondsRealtime(0.30f);
        yield return Animate(0.95f, t =>
        {
            float opened = Mathf.SmoothStep(0f, 1f, t);
            beat.TurningLeaf.localRotation = Quaternion.Euler(0f, -89f * (1f - opened), 0f);
            beat.Opened.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.32f, t));
            beat.Cover.color = new Color(1f, 1f, 1f, 1f - beat.Opened.alpha);
            beat.Cover.rectTransform.localRotation = Quaternion.Euler(0f, 79f * Mathf.Min(1f, t * 2.8f), 0f);
            beat.Details.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 1f, t));
        });
        beat.Cover.gameObject.SetActive(false);
    }

    private Beat CreateBeat(Vector2 position, bool subtitleOnRight, Sprite picture, Sprite extra = null,
        EndingLineDrawing.Subject? drawing = null, bool composite = false, Vector2? pictureSize = null)
    {
        var node = AddRect("Evidence node", world, position, Vector2.zero);
        var beat = new Beat
        {
            Position = position,
            Visibility = node.gameObject.AddComponent<CanvasGroup>(),
            SubtitleX = subtitleOnRight ? 475f : -475f,
            ScreenPosition = picture != null || drawing.HasValue
                ? new Vector2(subtitleOnRight ? -335f : 335f, 72f)
                : MarkerOnScreen,
            Outline = new Image[4]
        };
        beat.Marker = AddRect("Connection marker", node, Vector2.zero, Vector2.zero);
        beat.Halo = AddImage("Soft halo", beat.Marker, Vector2.zero, Vector2.one * 106f, Gold);
        beat.Halo.sprite = softDot;
        Vector2[] corners = { Vector2.up * 18f, Vector2.right * 18f, Vector2.down * 18f, Vector2.left * 18f };
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 a = corners[i];
            Vector2 b = corners[(i + 1) % corners.Length];
            Image edge = AddImage("Diamond outline", beat.Marker, (a + b) * 0.5f,
                new Vector2(Vector2.Distance(a, b) + 0.8f, 1.5f), Color.white);
            Vector2 delta = b - a;
            edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            beat.Outline[i] = edge;
        }
        beat.Center = AddImage("Solid diamond", beat.Marker, Vector2.zero, Vector2.one * 11f, Color.white);
        beat.Center.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        SetMarker(beat, 0.28f, 0f);

        if (picture != null)
        {
            RectTransform artwork = AddRect("Clue artwork", node, Vector2.zero, Vector2.zero);
            beat.Evidence = artwork.gameObject.AddComponent<CanvasGroup>();
            beat.Evidence.alpha = 0f;
            if (drawing.HasValue && extra != null)
            {
                Image ticket = AddClue(extra, artwork, new Vector2(50f, 78f), new Vector2(715f, 358f));
                ticket.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -17f);
                ticket.color = new Color(0.78f, 0.83f, 0.94f, 0.29f);
                Image purse = AddClue(picture, artwork, new Vector2(-128f, 214f), new Vector2(442f, 290f));
                purse.color = new Color(0.88f, 0.89f, 0.97f, 0.34f);
            }
            else if (!composite)
            {
                AddClue(picture, artwork, Vector2.zero, pictureSize ?? new Vector2(668f, 411f));
            }
            beat.Dust = AddRect("Gold dust", node, Vector2.zero, Vector2.zero);
        }
        if (drawing.HasValue)
        {
            RectTransform drawingRect = AddRect(drawing.Value.ToString(), node, DrawingOffset, new Vector2(520, 320));
            drawingRect.gameObject.AddComponent<CanvasRenderer>();
            beat.Drawing = drawingRect.gameObject.AddComponent<EndingLineDrawing>();
            beat.Drawing.Configure(drawing.Value);
            beat.Drawing.color = Color.white;
            beat.Drawing.raycastTarget = false;
        }
        return beat;
    }

    private static Image AddClue(Sprite sprite, RectTransform parent, Vector2 position, Vector2 size)
    {
        Image image = AddImage(sprite.name, parent, position, size, Color.white);
        image.sprite = sprite;
        image.preserveAspect = true;
        return image;
    }

    private IEnumerator Travel(Beat source, Beat destination)
    {
        Vector2 startCamera = world.anchoredPosition;
        Vector2 endCamera = destination.ScreenPosition - destination.Position;
        bool movingRight = destination.Position.x >= source.Position.x;
        Vector2 incomingOffset = destination.Drawing == null ? Vector2.zero :
            DrawingOffset + destination.Drawing.Port(!movingRight);
        Vector2 origin = source.Position + (source.Drawing == null ? Vector2.zero :
            DrawingOffset + source.Drawing.Port(movingRight));
        Vector2 target = destination.Position + incomingOffset;
        Vector2 delta = target - origin;
        Vector2 controlA = origin + new Vector2(delta.x * 0.40f, Mathf.Min(-85f, delta.y * 0.4f));
        Vector2 controlB = target - new Vector2(delta.x * 0.30f, 92f);
        var route = new Vector2[49];
        for (int i = 0; i < route.Length; i++)
        {
            float t = i / (float)(route.Length - 1);
            Vector2 a = Vector2.Lerp(origin, controlA, t);
            Vector2 b = Vector2.Lerp(controlA, controlB, t);
            Vector2 c = Vector2.Lerp(controlB, target, t);
            route[i] = Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t);
        }

        destination.Marker.anchoredPosition = incomingOffset;
        yield return Animate(0.25f, t => SetMarker(destination, 0.53f, Mathf.SmoothStep(0f, 1f, t)));
        SceneAudioLevels.SetEnvelope(clueConnectionSound, 1f);
        clueConnectionSound?.Play();
        yield return Animate(1.70f, t =>
        {
            float fade = Mathf.SmoothStep(0f, 1f, t);
            if (t >= 0.86f)
                SceneAudioLevels.SetEnvelope(clueConnectionSound, Mathf.SmoothStep(1f, 0f, (t - 0.86f) / 0.14f));
            world.anchoredPosition = Vector2.Lerp(startCamera, endCamera, fade);
            source.Visibility.alpha = Mathf.Lerp(1f, 0.65f, fade);
            line.Trace(route, fade);
            SetMarker(destination, Mathf.Lerp(0.48f, 0.75f, fade));
        });
        clueConnectionSound?.Stop();
        line.Commit(route);
    }

    private IEnumerator Reveal(Beat beat, bool last, bool splitPhoto)
    {
        yield return new WaitForSecondsRealtime(0.12f);
        Image[] motes = beat.Dust == null ? Array.Empty<Image>() : new Image[22];
        for (int i = 0; i < motes.Length; i++)
        {
            motes[i] = AddImage("Light mote", beat.Dust, Vector2.zero, Vector2.one * (5 + i % 6), Gold);
            motes[i].sprite = softDot;
        }
        yield return Animate(last ? 1.32f : 1.18f, t =>
        {
            float reveal = Mathf.SmoothStep(0f, 1f, t);
            float shine = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI);
            SetMarker(beat, shine, beat.Evidence != null || beat.Drawing != null ? 1f - reveal : 1f);
            if (beat.Evidence != null && !splitPhoto)
                beat.Evidence.alpha = reveal;
            for (int i = 0; i < motes.Length; i++)
            {
                float angle = i * 2.39996f;
                float p = Mathf.InverseLerp(i % 5 * 0.055f, 1f, t);
                Vector2 rim = new Vector2(Mathf.Cos(angle) * 218f, Mathf.Sin(angle) * 133f);
                motes[i].rectTransform.anchoredPosition = rim + new Vector2(55 + i * 2, 32 + i % 8 * 9) * p;
                motes[i].color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Sin(p * Mathf.PI) * 0.8f);
            }
        });
        if (beat.Dust != null)
            beat.Dust.gameObject.SetActive(false);
    }

    private static void SetMarker(Beat beat, float amount, float opacity = 1f)
    {
        Color ink = Color.Lerp(new Color(0.41f, 0.48f, 0.54f), Color.white, amount);
        ink.a = opacity;
        beat.Center.color = ink;
        foreach (Image edge in beat.Outline)
            edge.color = ink;
        beat.Halo.color = new Color(Gold.r, Gold.g, Gold.b, amount * amount * 0.5f * opacity);
    }

    private IEnumerator PlayCaption(Caption line, float x, Vector2 wind, Vector2 exit, bool opening)
    {
        string caption = line.Text;
        int dateEnd = caption.IndexOf('\n');
        string date = dateEnd >= 0 ? caption.Substring(0, dateEnd) : null;
        if (dateEnd >= 0)
            caption = caption.Substring(dateEnd + 1);
        float columnWidth = opening ? 550f : 636f;
        const float rowHeight = 51f;
        const float space = 10f;
        var group = AddRect("Subtitle", stage, new Vector2(x - columnWidth / 2f, opening ? -90f : -12f), Vector2.zero);
        if (line.FadeOnly)
        {
            Text label = AddCaptionText("Quiet subtitle", group, caption);
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(columnWidth, rowHeight);
            yield return Animate(0.65f, t => label.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t)));
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Animate(0.75f, t => label.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, t)));
            Destroy(group.gameObject);
            yield break;
        }

        Text dateLabel = null;
        if (date != null)
        {
            dateLabel = AddCaptionText("Date", group, date);
            dateLabel.fontSize = 30;
            dateLabel.alignment = TextAnchor.MiddleLeft;
            dateLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
            dateLabel.rectTransform.anchoredPosition = new Vector2(0f, 58f);
            dateLabel.rectTransform.sizeDelta = new Vector2(columnWidth, rowHeight);
        }
        var words = new List<Text>();
        var dust = new List<InterludeWordDust>();
        var positions = new List<Vector2>();
        var letters = new List<Text>();
        var letterTargets = new List<Vector2>();
        var gustLayer = AddRect("Loose letters", group, Vector2.zero, Vector2.zero);
        float rowWidth = 0f;
        int row = 0;

        foreach (string word in caption.Split(' '))
        {
            Text label = AddCaptionText("Word", group, word);
            float width = label.preferredWidth;
            if (rowWidth > 0f && rowWidth + width > columnWidth)
            {
                rowWidth = 0f;
                row++;
            }
            label.rectTransform.sizeDelta = new Vector2(width + 2f, rowHeight);
            Vector2 wordCenter = new Vector2(rowWidth + width * 0.5f, -row * rowHeight);
            positions.Add(wordCenter);
            words.Add(label);
            var grains = label.gameObject.AddComponent<InterludeWordDust>();
            grains.SetDriftDirection(exit);
            dust.Add(grains);

            TextGenerationSettings settings = label.GetGenerationSettings(Vector2.zero);
            settings.scaleFactor = 1f;
            var measure = new TextGenerator();
            float advance = 0f;
            for (int i = 0; i < word.Length; i++)
            {
                Text letter = AddCaptionText("Letter", gustLayer, word[i].ToString());
                float next = i == word.Length - 1 ? width : measure.GetPreferredWidth(word.Substring(0, i + 1), settings);
                letter.rectTransform.sizeDelta = new Vector2(letter.preferredWidth + 2f, rowHeight);
                letters.Add(letter);
                letterTargets.Add(wordCenter + Vector2.right * (width * 0.5f - (advance + next) * 0.5f));
                advance = next;
            }
            rowWidth += width + space;
        }

        var random = new System.Random(caption.Length * 71 + caption[0]);
        var shuffled = new List<Vector2>(letterTargets);
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int swap = random.Next(i + 1);
            (shuffled[i], shuffled[swap]) = (shuffled[swap], shuffled[i]);
        }
        Vector2 crossWind = Vector2.Perpendicular(wind);
        var origins = new Vector2[letters.Count];
        var curls = new float[letters.Count];
        for (int i = 0; i < letters.Count; i++)
        {
            origins[i] = shuffled[i] - wind * random.Next(175, 365) + crossWind * random.Next(-105, 106);
            curls[i] = random.Next(-1, 2) * random.Next(14, 40);
        }
        yield return Animate(0.84f, t =>
        {
            if (dateLabel != null)
                dateLabel.color = new Color(0.88f, 0.88f, 0.90f, Mathf.SmoothStep(0f, 1f, t));
            for (int i = 0; i < letters.Count; i++)
            {
                float flight = Mathf.InverseLerp((i % 11) * 0.017f, 0.94f, t);
                float remaining = 1f - flight;
                float drift = remaining * remaining;
                Vector2 curl = crossWind * (Mathf.Sin(flight * Mathf.PI * 2f) * remaining * curls[i]);
                Text letter = letters[i];
                letter.rectTransform.anchoredPosition = Vector2.Lerp(letterTargets[i], origins[i], drift) + curl;
                letter.rectTransform.localRotation = Quaternion.Euler(0f, 180f, curls[i] * drift);
                Color ink = BackInk;
                ink.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, flight));
                letter.color = ink;
            }
        });
        gustLayer.gameObject.SetActive(false);
        Destroy(gustLayer.gameObject);
        yield return Animate(WordTurn + (words.Count - 1) * WordDelay, t =>
        {
            float elapsed = t * (WordTurn + (words.Count - 1) * WordDelay);
            for (int i = 0; i < words.Count; i++)
                PoseWord(words[i], positions[i], Mathf.Clamp01((elapsed - i * WordDelay) / WordTurn), 1f, i);
        });
        yield return new WaitForSecondsRealtime(Mathf.Clamp(1.05f + words.Count * 0.19f, 2.25f, 7.3f) - 1.3f);
        float duration = DustTime + (words.Count - 1) * 0.034f;
        yield return Animate(duration * 0.88f, t =>
        {
            if (dateLabel != null)
                dateLabel.color = new Color(0.88f, 0.88f, 0.90f, 1f - Mathf.SmoothStep(0f, 1f, t));
            for (int i = 0; i < dust.Count; i++)
                dust[i].SetProgress(Mathf.Clamp01((t * duration - (dust.Count - 1 - i) * 0.034f) / DustTime));
        });
        group.gameObject.SetActive(false);
        Destroy(group.gameObject);
    }

    private Text AddCaptionText(string objectName, Transform parent, string value)
    {
        var rect = AddRect(objectName, parent, Vector2.zero, Vector2.one);
        rect.gameObject.AddComponent<CanvasRenderer>();
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = SubtitleSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.text = value;
        label.color = Color.clear;
        return label;
    }

    private static void PoseWord(Text label, Vector2 position, float turn, float opacity, int index)
    {
        float angle = 180f * (1f - Mathf.SmoothStep(0f, 1f, turn));
        float tilt = Mathf.Sin(turn * Mathf.PI) * (index % 2 == 0 ? 3f : -3f);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.localRotation = Quaternion.Euler(0f, angle, tilt);
        Color color = Color.Lerp(BackInk, Color.white, Mathf.InverseLerp(84f, 16f, angle));
        color.a = Mathf.SmoothStep(0f, 1f, opacity);
        label.color = color;
    }

    private static RectTransform AddRect(string objectName, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image AddImage(string objectName, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        GameObject child = AddRect(objectName, parent, position, size).gameObject;
        child.AddComponent<CanvasRenderer>();
        var image = child.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Sprite CreateSoftDot()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        Vector2 center = Vector2.one * ((size - 1) * 0.5f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float falloff = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), center) / center.x);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * falloff * falloff));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
    }

    private void OnDestroy()
    {
        foreach (Sprite crop in croppedClues)
            Destroy(crop);
        if (foldedCalendarMaterial != null)
            Destroy(foldedCalendarMaterial);
        if (softDot == null)
            return;
        Destroy(softDot.texture);
        Destroy(softDot);
    }

    private static IEnumerator Animate(float duration, Action<float> apply)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            apply(elapsed / duration);
            yield return null;
        }
        apply(1f);
    }
}

internal sealed class EndingBlink : MaskableGraphic
{
    private static readonly int FocusMip = Shader.PropertyToID("_FocusMip");
    private static string openedForScene;
    private float opening;
    private RawImage focusImage;
    private Material focusMaterial;
    private RenderTexture focusTexture;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOpening() => openedForScene = null;

    internal static void LoadAfterOpening(string scene)
    {
        openedForScene = scene;
        SceneManager.LoadScene(scene);
    }

    internal static bool ConsumeOpening(string scene)
    {
        if (openedForScene != scene)
            return false;
        openedForScene = null;
        return true;
    }

    private void SetOpening(float amount)
    {
        opening = Mathf.Clamp01(amount);
        SetVerticesDirty();
    }

    internal static IEnumerator Play(RectTransform canvas, Image room, Action onFinalOpening = null)
    {
        var overlay = new GameObject("First-person eyelids", typeof(RectTransform), typeof(CanvasRenderer), typeof(EndingBlink));
        var rect = (RectTransform)overlay.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var lids = overlay.GetComponent<EndingBlink>();
        lids.raycastTarget = false;
        lids.SetOpening(0f);
        lids.PrepareFocus(room);
        lids.SetFocus(5.5f);

        yield return new WaitForSecondsRealtime(0.08f);
        yield return lids.Move(0f, 0.80f, 1.05f, 5.5f, 4.8f);
        yield return new WaitForSecondsRealtime(0.30f);
        yield return lids.Move(0.80f, 0f, 0.32f, 4.8f, 4.1f);
        yield return new WaitForSecondsRealtime(0.09f);
        yield return lids.Move(0f, 0.91f, 0.78f, 4.1f, 3.4f);
        yield return new WaitForSecondsRealtime(0.39f);
        yield return lids.Move(0.91f, 0f, 0.30f, 3.4f, 3.2f);
        yield return new WaitForSecondsRealtime(0.08f);
        onFinalOpening?.Invoke();
        yield return lids.Move(0f, 1f, 1.16f, 3.2f, 1.4f);
        yield return lids.Move(1f, 1f, 0.42f, 1.4f, 0f);
        yield return new WaitForSecondsRealtime(0.14f);
        Destroy(overlay);
    }

    private void PrepareFocus(Image room)
    {
        Sprite sprite = room != null ? room.sprite : null;
        Shader shader = Resources.Load<Shader>("EndingFocus");
        if (sprite == null || shader == null || !shader.isSupported || sprite.packingRotation != SpritePackingRotation.None)
            return;

        Texture2D source = sprite.texture;
        Vector4 spriteUv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
        Vector2 offset = new Vector2(spriteUv.x, spriteUv.y);
        Vector2 scale = new Vector2(spriteUv.z, spriteUv.w) - offset;
        focusTexture = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(scale.x * source.width)),
            Mathf.Max(1, Mathf.RoundToInt(scale.y * source.height)), 0, RenderTextureFormat.ARGB32)
        {
            name = "Ending room focus",
            useMipMap = true,
            autoGenerateMips = false,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        if (!focusTexture.Create())
            return;

        Graphics.Blit(source, focusTexture, scale, offset);
        focusTexture.GenerateMips();

        var focusObject = new GameObject("Defocused room", typeof(RectTransform), typeof(RawImage));
        focusObject.transform.SetParent(room.rectTransform, false);
        focusImage = focusObject.GetComponent<RawImage>();
        focusImage.raycastTarget = false;
        focusImage.texture = focusTexture;
        focusMaterial = new Material(shader);
        focusImage.material = focusMaterial;

        if (room.preserveAspect)
        {
            var aspect = focusObject.AddComponent<AspectRatioFitter>();
            aspect.aspectRatio = sprite.rect.width / sprite.rect.height;
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        }
        else
        {
            focusImage.rectTransform.anchorMin = Vector2.zero;
            focusImage.rectTransform.anchorMax = Vector2.one;
            focusImage.rectTransform.offsetMin = focusImage.rectTransform.offsetMax = Vector2.zero;
        }
    }

    private void SetFocus(float mip)
    {
        if (focusImage == null)
            return;

        focusMaterial.SetFloat(FocusMip, mip);
        focusImage.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(mip)));
    }

    protected override void OnDestroy()
    {
        if (focusImage != null)
            Destroy(focusImage.gameObject);
        if (focusMaterial != null)
            Destroy(focusMaterial);
        if (focusTexture != null)
        {
            focusTexture.Release();
            Destroy(focusTexture);
        }
        base.OnDestroy();
    }

    private IEnumerator Move(float from, float to, float duration, float focusFrom, float focusTo)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            if (from != to)
            {
                float lidTime = from < to ? 1f - Mathf.Pow(1f - t, 1.65f) : t * t;
                SetOpening(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, lidTime)));
            }
            SetFocus(Mathf.SmoothStep(focusFrom, focusTo, t));
            yield return null;
        }
        SetOpening(to);
        SetFocus(focusTo);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (opening >= 1f)
            return;

        Rect bounds = rectTransform.rect;
        Color32 opaque = new Color32(0, 0, 0, 255);
        Color32 clear = new Color32(0, 0, 0, 0);
        if (opening <= 0f)
        {
            AddStrip(mesh, bounds.xMin, bounds.xMax, bounds.yMin, bounds.yMin, bounds.yMax, bounds.yMax, opaque, opaque);
            return;
        }

        float openPastEdges = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, opening));
        float center = bounds.center.y + Mathf.Lerp(-0.055f, 0f, opening) * bounds.height;
        float lowerLid = Mathf.Lerp(0.68f, 0.96f, opening);
        const int slices = 64;
        for (int i = 0; i < slices; i++)
        {
            float a = i / (float)slices;
            float b = (i + 1) / (float)slices;
            float x0 = Mathf.Lerp(bounds.xMin, bounds.xMax, a);
            float x1 = Mathf.Lerp(bounds.xMin, bounds.xMax, b);
            float gap0 = Gap(a, openPastEdges) * bounds.height;
            float gap1 = Gap(b, openPastEdges) * bounds.height;
            float upper0 = center + gap0 * 1.18f, upper1 = center + gap1 * 1.18f;
            float lower0 = center - gap0 * lowerLid, lower1 = center - gap1 * lowerLid;
            float feather0 = Mathf.Min(45f, gap0 * 0.82f);
            float feather1 = Mathf.Min(45f, gap1 * 0.82f);

            // Preserve a narrow crease at the corners as the rest of the eye opens.
            AddStrip(mesh, x0, x1, upper0, upper1, bounds.yMax, bounds.yMax, opaque, opaque);
            AddStrip(mesh, x0, x1, upper0 - feather0, upper1 - feather1, upper0, upper1, clear, opaque);
            AddStrip(mesh, x0, x1, bounds.yMin, bounds.yMin, lower0, lower1, opaque, opaque);
            AddStrip(mesh, x0, x1, lower0, lower1, lower0 + feather0, lower1 + feather1, opaque, clear);
        }
    }

    private float Gap(float across, float openPastEdges)
    {
        float x = across * 2f - 1f;
        float curve = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x));
        return opening * (0.025f + 0.39f * curve) + 0.65f * openPastEdges;
    }

    private static void AddStrip(VertexHelper mesh, float x0, float x1, float bottom0, float bottom1,
        float top0, float top1, Color32 bottomColor, Color32 topColor)
    {
        if (bottom0 >= top0 && bottom1 >= top1)
            return;
        int first = mesh.currentVertCount;
        mesh.AddVert(new Vector2(x0, Mathf.Min(bottom0, top0)), bottomColor, Vector2.zero);
        mesh.AddVert(new Vector2(x1, Mathf.Min(bottom1, top1)), bottomColor, Vector2.zero);
        mesh.AddVert(new Vector2(x1, top1), topColor, Vector2.zero);
        mesh.AddVert(new Vector2(x0, top0), topColor, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}

internal sealed class EndingTimelineLine : MaskableGraphic
{
    private readonly List<Vector2[]> completed = new List<Vector2[]>();
    private Vector2[] active;
    private float progress;

    public void Trace(Vector2[] route, float amount)
    {
        active = route;
        progress = amount;
        SetVerticesDirty();
    }

    public void Commit(Vector2[] route)
    {
        completed.Add(route);
        active = null;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        foreach (Vector2[] route in completed)
            AddRoute(mesh, route, 1f);
        if (active != null)
            AddRoute(mesh, active, progress);
    }

    private void AddRoute(VertexHelper mesh, Vector2[] points, float amount)
    {
        float visible = amount * (points.Length - 1);
        for (int i = 0; i < visible; i++)
        {
            Vector2 a = points[i];
            Vector2 b = Vector2.Lerp(a, points[i + 1], Mathf.Min(1f, visible - i));
            Vector2 side = Vector2.Perpendicular((b - a).normalized) * 0.95f;
            int first = mesh.currentVertCount;
            mesh.AddVert(a - side, color, Vector2.zero);
            mesh.AddVert(a + side, color, Vector2.zero);
            mesh.AddVert(b + side, color, Vector2.zero);
            mesh.AddVert(b - side, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
