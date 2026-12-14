using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

// NPCs talking among themselves, each line floating over the speaker. Out of earshot the words are blurred and
// faded, getting sharper as the player comes closer, so they can see there's something to catch. When hearing it sets something off, a thin bar under the crosshair
// fills as the player listens, so they know how long to stay
[AddComponentMenu("Game/NPC/Overheard Conversation")]
public class OverheardConversation : MonoBehaviour
{
    public enum StartMode
    {
        [InspectorName("Only When Play Is Called")] Manually,
        [InspectorName("When Scene Starts")] OnSceneStart
    }

    [Serializable]
    public class Line
    {
        [DisplayAs("Text", Lines = 2)]
        public string text = "...";

        [DisplayAs("Speaker")]
        public NPCDialogue speaker;

        [DisplayAs("Seconds On Screen (0 = auto)", Min = 0f)]
        public float seconds;

        [DisplayAs("Sound (optional)")]
        public AudioClip sound;
    }

    private const float PixelsPerMeter = 100f;
    private const float AutoBaseTime = 1.5f;
    private const float AutoTimePerLetter = 0.06f;
    private const float FallbackHeight = 2f;
    private const float FallbackLettersPerSecond = 40f;
    private const float EyeDrop = 0.2f;
    // Faint copies of the line spread out around it, which together read as a blur
    private const int BlurCopies = 8;
    private const float BlurCopyAlpha = 0.3f;
    private const float FarthestFade = 0.55f;
    private const float HopSpeed = 9f;
    private const float BarWidth = 110f;
    private const float BarHeight = 8f;
    private const float BarBelowCrosshair = 36f;
    private const float BarSpacing = 16f;
    private const float BarFillSpeed = 0.6f;
    private const float BarShowRange = 2f;
    private const int BarSortingOrder = 80;

    private static readonly List<OverheardConversation> Active = new List<OverheardConversation>();
    private static readonly List<OverheardConversation> ShowingBars = new List<OverheardConversation>();

    [Header("Lines")]
    [SerializeField] private List<Line> lines = new List<Line>();

    [Header("Playing")]
    [DisplayAs("Start")]
    [SerializeField] private StartMode startMode = StartMode.Manually;

    [DisplayAs("Wait Before Starting (seconds)", Min = 0f)]
    [SerializeField] private float startDelay;

    [DisplayAs("Hearing Distance (meters)", Min = 0f)]
    [SerializeField] private float hearingRange = 6f;

    // How far out the blurry words can still be seen, as a multiple of the hearing distance
    [DisplayAs("Blurry Words Seen Out To (x hearing distance)", Min = 1f)]
    [SerializeField] private float blurReach = 2.5f;

    // How spread out the words get at their blurriest, as a share of the text size
    [DisplayAs("Most Blur", Min = 0f, Max = 1f)]
    [SerializeField] private float blurStrength = 0.3f;

    // They stop talking while the player is this close and in plain sight. Hiding behind something, or the
    // lights being dim, lets the player creep closer
    [DisplayAs("Go Quiet If Player Within (meters, 0 = never)", Min = 0f)]
    [SerializeField] private float quietDistance;

    // For a conversation in the dark, e.g. James and Zain during the blackout. It won't start with the lights on, and
    // stops as soon as they come back
    [DisplayAs("Only While The Lights Are Out")]
    [SerializeField] private bool onlyInDark;

    [DisplayAs("Loop")]
    [SerializeField] private bool loop;

    [DisplayAs("Pause Between Loops (seconds)", ShowIf = nameof(loop), Min = 0f)]
    [SerializeField] private float loopPause = 8f;

    [Foldout("Speakers")]
    [DisplayAs("Speakers Stop Walking While Talking")]
    [SerializeField] private bool holdSpeakers = true;

    // Only works when the sprite is on a child of the NPC
    [DisplayAs("Speaker Hops While Talking")]
    [SerializeField] private bool hop = true;

    [DisplayAs("Hop Height (meters)", ShowIf = nameof(hop), Min = 0f)]
    [SerializeField] private float hopHeight = 0.12f;

    [DisplayAs("Sound Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float soundVolume = 1f;

    // For a looping conversation, so things like showing an item don't happen again every loop
    [Foldout("Events")]
    [DisplayAs("Events Only Fire Once")]
    [SerializeField] private bool eventsOnce;

    // Off, catching any line counts. On, the player has to have heard every line, over as many loops as it takes
    [DisplayAs("Player Must Hear Every Line")]
    [SerializeField] private bool needEveryLine;

    // On, they pause mid-line whenever the player is further than the hearing distance
    [DisplayAs("Only Talk While In Earshot")]
    [SerializeField] private bool needNear;

    // On, they pause mid-line whenever the player looks away, and a line only counts as heard while being watched
    [DisplayAs("Only Talk While Watched")]
    [SerializeField] private bool needWatching;

    // How far from the middle of the view the speaker can be and still count as watched
    [DisplayAs("Watched Within (degrees)", ShowIf = nameof(needWatching), Min = 5f, Max = 90f)]
    [SerializeField] private float watchAngle = 40f;

    // Only shows when On Finished, Player Heard It has something in it
    [DisplayAs("Show Listening Bar")]
    [SerializeField] private bool showProgress = true;

    [DisplayAs("Listening Bar Color", ShowIf = nameof(showProgress))]
    [SerializeField] private Color progressColor = new Color(0.45f, 0.85f, 1f);

    [DisplayAs("On Finished, Player Heard It")]
    public UnityEvent onHeard;

    [DisplayAs("On Finished, Player Missed It")]
    public UnityEvent onMissed;

    [Foldout("Look")]
    [DisplayAs("Text Color")]
    [SerializeField] private Color textColor = new Color(0.95f, 0.93f, 0.88f);

    [DisplayAs("Text Shadow Color")]
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.9f);

    [DisplayAs("Text Size", Min = 1f)]
    [SerializeField] private int textSize = 36;

    [DisplayAs("Size In The World", Min = 0.1f, Max = 3f)]
    [SerializeField] private float worldSize = 0.6f;

    [DisplayAs("Height Above Head")]
    [SerializeField] private float heightAboveHead = 0.6f;

    private Transform viewer;
    private Transform playerRoot;
    private PlayerDialogue dialogue;
    private Canvas bubble;
    private Text bubbleText;
    private readonly List<Text> blurCopies = new List<Text>();
    private Shadow bubbleShadow;
    private Canvas barCanvas;
    private RectTransform bar;
    private RectTransform barFill;
    private Image barFillImage;
    private Image barBack;
    private float barShown;
    private int lineIndex;
    private int lineCount;
    private float waitElapsed;
    private float waitLength;
    private Coroutine playing;
    private NPCDialogue currentSpeaker;
    private Renderer currentBody;
    private string currentLine;
    private bool heardAny;
    private Line currentEntry;
    private readonly HashSet<Line> heardLines = new HashSet<Line>();
    private Transform hopping;
    private Vector3 hopRest;
    private bool noticed;
    private bool unwatched;
    private bool heardFired;
    private bool missedFired;
    private readonly RaycastHit[] sightHits = new RaycastHit[16];
    private VoicePlayer voice;
    private int voiceLine;
    private float talkTime;

    public bool IsPlaying => playing != null;

    private void OnValidate()
    {
        if (bubble != null) ApplyLook();
    }

    private void OnEnable() => Active.Add(this);

    private void OnDisable()
    {
        Active.Remove(this);
        ShowingBars.Remove(this);
        if (barCanvas != null) barCanvas.gameObject.SetActive(false);
        Stop();
    }

    private void Start()
    {
        var player = FindAnyObjectByType<FirstPersonController>();
        if (player != null)
        {
            viewer = player.CameraTransform != null ? player.CameraTransform : player.transform;
            playerRoot = player.transform;
        }
        dialogue = FindAnyObjectByType<PlayerDialogue>();
        voice = new VoicePlayer(this, true);

        BuildBubble();
        if (startMode == StartMode.OnSceneStart) Play();
    }

    private void OnDestroy()
    {
        ShowingBars.Remove(this);
        if (barCanvas != null) Destroy(barCanvas.gameObject);
        if (bubble != null) Destroy(bubble.gameObject);
    }

    private void LateUpdate()
    {
        if (onlyInDark && IsPlaying && !LightFlicker.AnyDim)
        {
            Stop();
            return;
        }

        if (hopping != null) hopping.localPosition = hopRest + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * HopSpeed)) * hopHeight);

        noticed = IsPlaying && PlayerNoticed();
        unwatched = IsPlaying && ((needWatching && !Watched()) || (needNear && !InEarshot()));
        UpdateBar();

        bool show = currentSpeaker != null && viewer != null && !noticed && (dialogue == null || !dialogue.IsTalking);
        if (bubble.gameObject.activeSelf != show) bubble.gameObject.SetActive(show);
        UpdateVoice(show);
        if (!show) return;

        Vector3 top = HeadPosition();
        bool inEarshot = (top - viewer.position).sqrMagnitude <= hearingRange * hearingRange;
        if (inEarshot && !unwatched)
        {
            heardAny = true;
            if (currentEntry != null) heardLines.Add(currentEntry);
        }

        float distance = (top - viewer.position).magnitude;
        float clarity = inEarshot ? 1f : 1f - Mathf.Clamp01((distance - hearingRange) / Mathf.Max(0.01f, hearingRange * (blurReach - 1f)));
        ShowBlurred(currentLine, clarity);

        bubble.transform.SetPositionAndRotation(top + Vector3.up * heightAboveHead, viewer.rotation);
    }

    // From the speaker's head, faint out where the words are blurred and clear within hearing distance. Quiet while
    // they're paused, e.g. when the player looks away
    private void UpdateVoice(bool show)
    {
        bool talking = show && !unwatched && waitElapsed < talkTime;
        if (show) voice.Transform.position = HeadPosition();
        voice.SetHearing(hearingRange * 0.5f, hearingRange * blurReach);
        voice.Talk(talking ? currentSpeaker.npcName : null, voiceLine);
    }

    private bool InEarshot() =>
        viewer != null && (ListenPoint() - viewer.position).sqrMagnitude <= hearingRange * hearingRange;

    // Whoever is talking, or the first speaker between lines, close enough to the middle of the player's view
    private bool Watched()
    {
        if (viewer == null) return false;
        return Vector3.Angle(viewer.forward, ListenPoint() - viewer.position) <= watchAngle;
    }

    // Sharp in earshot. Further out, faint copies spread around the words so they smear, and the line fades a little.
    // It changes smoothly with distance, so nothing jumps while the player walks
    private void ShowBlurred(string line, float clarity)
    {
        if (line == null) line = string.Empty;
        if (bubbleText.text != line) bubbleText.text = line;

        float blur = 1f - clarity;
        float fade = Mathf.Lerp(FarthestFade, 1f, clarity);
        bubbleText.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * fade * Mathf.Lerp(1f, 0.2f, blur));
        bubbleShadow.effectColor = new Color(shadowColor.r, shadowColor.g, shadowColor.b, shadowColor.a * fade * clarity);

        bool blurred = blur > 0.001f;
        float spread = blur * blurStrength * textSize;
        Color copyColor = new Color(textColor.r, textColor.g, textColor.b, textColor.a * fade * blur * BlurCopyAlpha);

        for (int i = 0; i < blurCopies.Count; i++)
        {
            Text copy = blurCopies[i];
            if (copy.gameObject.activeSelf != blurred) copy.gameObject.SetActive(blurred);
            if (!blurred) continue;

            if (copy.text != line) copy.text = line;
            copy.fontSize = textSize;
            copy.color = copyColor;

            float angle = i * Mathf.PI * 2f / blurCopies.Count;
            copy.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spread;
        }
    }

    // So the new dialogue marker can make way for the speech bubble
    public static bool IsSpeaking(NPCDialogue npc)
    {
        if (npc == null) return false;

        foreach (OverheardConversation conversation in Active)
        {
            if (conversation.currentSpeaker == npc && conversation.bubble != null && conversation.bubble.gameObject.activeSelf) return true;
        }
        return false;
    }

    public void Play()
    {
        if (playing != null || lines.Count == 0 || !isActiveAndEnabled) return;
        if (onlyInDark && !LightFlicker.AnyDim) return;
        playing = StartCoroutine(PlayRoutine());
    }

    // Stopped partway, it still counts as heard if the player caught any of it
    public void Stop()
    {
        if (playing != null)
        {
            StopCoroutine(playing);
            if (CountsAsHeard()) FireHeard();
        }
        playing = null;
        heardAny = false;
        voice?.Silence();
        HoldSpeakers(false);
        SetHopping(null);
        currentSpeaker = null;
        if (bubble != null) bubble.gameObject.SetActive(false);
    }

    private IEnumerator PlayRoutine()
    {
        if (startDelay > 0f) yield return Wait(startDelay);

        do
        {
            heardAny = false;
            HoldSpeakers(true);
            lineIndex = -1;
            lineCount = lines.FindAll(IsSpoken).Count;

            foreach (Line line in lines)
            {
                if (!IsSpoken(line)) continue;

                lineIndex++;
                currentSpeaker = line.speaker;
                currentEntry = line;
                currentBody = FindBody(line.speaker);
                SetHopping(hop ? HopTarget(line.speaker, currentBody) : null);
                if (line.sound != null) AudioSource.PlayClipAtPoint(line.sound, line.speaker.transform.position, soundVolume);

                // Floating text is plain, so highlight markers are dropped
                currentLine = line.text.Replace("*", string.Empty).Trim();

                float seconds = line.seconds > 0f ? line.seconds : AutoBaseTime + currentLine.Length * AutoTimePerLetter;

                // Talks for as long as the line would take to type in the dialogue box
                voiceLine++;
                float lettersPerSecond = dialogue != null ? dialogue.LettersPerSecond : FallbackLettersPerSecond;
                talkTime = Mathf.Min(seconds, currentLine.Length / Mathf.Max(1f, lettersPerSecond));
                yield return Wait(seconds);
            }

            currentSpeaker = null;
            SetHopping(null);
            bubble.gameObject.SetActive(false);
            HoldSpeakers(false);

            if (CountsAsHeard()) FireHeard();
            else FireMissed();

            if (loop) yield return Wait(loopPause);
        }
        while (loop);

        playing = null;
    }

    // Stands still while the player is in a conversation of their own
    private IEnumerator Wait(float seconds)
    {
        waitLength = seconds;
        for (waitElapsed = 0f; waitElapsed < seconds;)
        {
            if (!noticed && !unwatched && (dialogue == null || !dialogue.IsTalking)) waitElapsed += Time.deltaTime;
            yield return null;
        }
    }

    private static bool IsSpoken(Line line) => line != null && line.speaker != null && !string.IsNullOrWhiteSpace(line.text);

    // Stays up for as long as the conversation runs and the player is nearby, in one spot under the crosshair.
    // It fills with how far through hearing it the player is: every line so far, or, when any line will do, this
    // time through
    private void UpdateBar()
    {
        bool near = viewer != null && lineCount > 0
                    && (ListenPoint() - viewer.position).sqrMagnitude <= Square(hearingRange * BarShowRange);
        bool busy = (dialogue != null && dialogue.IsTalking) || IntroCutscene.IsPlaying;
        bool wanted = showProgress && IsPlaying && near && !busy && onHeard.GetPersistentEventCount() > 0 && !(eventsOnce && heardFired);
        if (!wanted)
        {
            ShowingBars.Remove(this);
            if (barCanvas != null && barCanvas.gameObject.activeSelf) barCanvas.gameObject.SetActive(false);
            return;
        }

        if (barCanvas == null) BuildBar();
        if (!ShowingBars.Contains(this)) ShowingBars.Add(this);
        if (!barCanvas.gameObject.activeSelf) barCanvas.gameObject.SetActive(true);

        // Faded while the player can't actually hear it
        bool inEarshot = !noticed && currentSpeaker != null && (HeadPosition() - viewer.position).sqrMagnitude <= Square(hearingRange);
        float alpha = inEarshot ? 1f : 0.35f;
        barBack.color = new Color(0f, 0f, 0f, 0.45f * alpha);
        barFillImage.color = new Color(progressColor.r, progressColor.g, progressColor.b, progressColor.a * alpha);
        bar.anchoredPosition = new Vector2(0f, -BarBelowCrosshair - ShowingBars.IndexOf(this) * BarSpacing);

        // Glides up rather than jumping a line at a time; only starting over snaps back
        float target = Mathf.Clamp01(HeardSoFar());
        barShown = target < barShown - 0.05f ? target : Mathf.MoveTowards(barShown, target, BarFillSpeed * Time.deltaTime);
        barFill.anchorMax = new Vector2(barShown, 1f);
    }

    private float HeardSoFar()
    {
        float thisLine = currentSpeaker != null && waitLength > 0f ? Mathf.Clamp01(waitElapsed / waitLength) : 0f;
        if (needEveryLine)
        {
            bool hearingNow = currentEntry != null && currentSpeaker != null && heardLines.Contains(currentEntry);
            int before = heardLines.Count - (hearingNow ? 1 : 0);
            return (before + (hearingNow ? thisLine : 0f)) / CountSpoken();
        }

        if (!heardAny) return 0f;
        return currentSpeaker == null ? 1f : (lineIndex + thisLine) / lineCount;
    }

    // Whoever is talking, or between loops, whoever speaks first
    private Vector3 ListenPoint()
    {
        if (currentSpeaker != null) return HeadPosition();

        foreach (Line line in lines)
        {
            if (IsSpoken(line)) return line.speaker.transform.position;
        }
        return transform.position;
    }

    private static float Square(float value) => value * value;

    private void BuildBar()
    {
        barCanvas = RuntimeUI.CreateCanvas(name + " Listening UI", BarSortingOrder);
        barBack = RuntimeUI.CreateImage("Bar", barCanvas.transform, new Color(0f, 0f, 0f, 0.45f));
        bar = barBack.rectTransform;
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0.5f);
        bar.sizeDelta = new Vector2(BarWidth, BarHeight);

        barFillImage = RuntimeUI.CreateImage("Fill", bar, progressColor);
        barFill = barFillImage.rectTransform;
        barFill.anchorMin = Vector2.zero;
        barFill.anchorMax = new Vector2(0f, 1f);
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
    }

    private int CountSpoken()
    {
        int count = 0;
        foreach (Line line in lines)
        {
            if (IsSpoken(line)) count++;
        }
        return Mathf.Max(1, count);
    }

    private bool CountsAsHeard()
    {
        if (!needEveryLine) return heardAny;

        foreach (Line line in lines)
        {
            if (line == null || line.speaker == null || string.IsNullOrWhiteSpace(line.text)) continue;
            if (!heardLines.Contains(line)) return false;
        }
        return true;
    }

    private void FireHeard()
    {
        if (eventsOnce && heardFired) return;
        heardFired = true;
        onHeard?.Invoke();
    }

    private void FireMissed()
    {
        if (eventsOnce && missedFired) return;
        missedFired = true;
        onMissed?.Invoke();
    }

    // Close, lights up, and nothing in the way
    private bool PlayerNoticed()
    {
        if (quietDistance <= 0f || viewer == null || LightFlicker.AnyDim) return false;

        foreach (Line line in lines)
        {
            if (line == null || line.speaker == null) continue;

            // Measured along the floor, so height differences don't matter
            Transform root = NpcRoot(line.speaker);
            Vector3 offset = viewer.position - root.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > quietDistance * quietDistance) continue;

            Vector3 eyes = line.speaker.HeadPosition(FindBody(line.speaker), FallbackHeight) + Vector3.down * EyeDrop;
            if (CanSee(eyes)) return true;
        }
        return false;
    }

    // Only walls and furniture count as cover: the speakers themselves and the player don't
    private bool CanSee(Vector3 eyes)
    {
        Vector3 toViewer = viewer.position - eyes;
        int count = Physics.RaycastNonAlloc(eyes, toViewer.normalized, sightHits, toViewer.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Transform blocker = sightHits[i].transform;
            if (playerRoot != null && blocker.IsChildOf(playerRoot)) continue;
            if (IsSpeakerPart(blocker)) continue;
            return false;
        }
        return true;
    }

    private bool IsSpeakerPart(Transform part)
    {
        foreach (Line line in lines)
        {
            if (line != null && line.speaker != null && part.IsChildOf(NpcRoot(line.speaker))) return true;
        }
        return false;
    }

    // Moving the NPC object itself would fight its walking
    private static Transform HopTarget(NPCDialogue speaker, Renderer body)
    {
        if (body == null) return null;

        return body.transform != NpcRoot(speaker) ? body.transform : null;
    }

    private void SetHopping(Transform body)
    {
        if (hopping == body) return;

        if (hopping != null) hopping.localPosition = hopRest;
        hopping = body;
        if (hopping != null) hopRest = hopping.localPosition;
    }

    private Vector3 HeadPosition() => currentSpeaker.HeadPosition(currentBody, FallbackHeight);

    private static Renderer FindBody(NPCDialogue speaker)
    {
        Transform root = NpcRoot(speaker);
        Renderer body = root.GetComponentInChildren<SpriteRenderer>();
        return body != null ? body : root.GetComponentInChildren<Renderer>();
    }

    private static Transform NpcRoot(NPCDialogue speaker)
    {
        NPCPatrol patrol = speaker.GetComponentInParent<NPCPatrol>();
        return patrol != null ? patrol.transform : speaker.transform;
    }

    private void HoldSpeakers(bool hold)
    {
        if (!holdSpeakers) return;

        foreach (Line line in lines)
        {
            if (line == null || line.speaker == null) continue;

            NPCPatrol patrol = line.speaker.GetComponentInParent<NPCPatrol>();
            if (patrol != null) patrol.Paused = hold;
        }
    }

    private void BuildBubble()
    {
        bubble = new GameObject(name + " Speech").AddComponent<Canvas>();
        bubble.renderMode = RenderMode.WorldSpace;
        RectTransform rect = bubble.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(700f, 200f);
        rect.pivot = new Vector2(0.5f, 0f);

        // Made first, so they sit behind the line
        for (int i = 0; i < BlurCopies; i++)
        {
            Text copy = RuntimeUI.CreateText("Blur", bubble.transform, null, textSize, textColor, TextAnchor.LowerCenter, Color.clear, out Shadow copyShadow);
            if (copyShadow != null) Destroy(copyShadow);
            RuntimeUI.Stretch(copy.rectTransform);
            copy.verticalOverflow = VerticalWrapMode.Overflow;
            copy.gameObject.SetActive(false);
            blurCopies.Add(copy);
        }

        bubbleText = RuntimeUI.CreateText("Line", bubble.transform, null, textSize, textColor, TextAnchor.LowerCenter, shadowColor, out bubbleShadow);
        RuntimeUI.Stretch(bubbleText.rectTransform);
        bubbleText.verticalOverflow = VerticalWrapMode.Overflow;


        ApplyLook();
        bubble.gameObject.SetActive(false);
    }

    private void ApplyLook()
    {
        bubble.transform.localScale = Vector3.one * (worldSize / PixelsPerMeter);
        bubbleText.color = textColor;
        bubbleText.fontSize = textSize;
        bubbleShadow.effectColor = shadowColor;
        if (barFillImage != null) barFillImage.color = progressColor;
    }

    private void OnDrawGizmosSelected()
    {
        foreach (Line line in lines)
        {
            if (line == null || line.speaker == null) continue;

            Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireSphere(line.speaker.transform.position, hearingRange);
            if (quietDistance <= 0f) continue;

            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(line.speaker.transform.position, quietDistance);
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Add Level 1 Fireplace Argument")]
    private void AddFireplaceArgument()
    {
        NPCDialogue carmela = FindNpc("Carmela");
        NPCDialogue yaroslava = FindNpc("Yaroslava");

        UnityEditor.Undo.RecordObject(this, "Add Level 1 Fireplace Argument");
        lines.Add(new Line { speaker = carmela, text = "Leave me alone, you hag!" });
        lines.Add(new Line { speaker = yaroslava, text = "You're the hag, with your fake credentials and fake tonics?" });
        lines.Add(new Line { speaker = carmela, text = "Fake?! Look who's talking, miss \"poison master\"! There's a reason the society rebuked your application." });
        lines.Add(new Line { speaker = yaroslava, text = "Those ancient kooks can tell the difference between useful and pointless! They only care about \"not damaging the reputation\" and other bullshit." });
        lines.Add(new Line { speaker = carmela, text = "Do you hear yourself? You will never get a certification with that attitude!" });
        lines.Add(new Line { speaker = yaroslava, text = "And you will never know true hard work and appreciation for the craft!" });
        lines.Add(new Line { speaker = carmela, text = "Keep your thoughts to yourself!" });
        lines.Add(new Line { speaker = yaroslava, text = "And what's that you're keeping behind your back, missy?" });

        loop = true;
        loopPause = 2f;
        hop = true;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Add James Blocks Zain Whispering")]
    private void AddJamesBlocksZain()
    {
        NPCDialogue zain = FindNpc("Zain");
        NPCDialogue james = FindNpc("James");

        UnityEditor.Undo.RecordObject(this, "Add James Blocks Zain Whispering");
        lines.Add(new Line { speaker = zain, text = "Move! Let me through, please!" });
        lines.Add(new Line { speaker = james, text = "You think I'll let one of my prized employees go?" });
        lines.Add(new Line { speaker = zain, text = "Prized? I was dying in there, bro!" });
        lines.Add(new Line { speaker = james, text = "Stop exaggerating. And I'm not your bro. Stop shoving past!" });
        lines.Add(new Line { speaker = zain, text = "Listen! I'll come back, I swear, but I can't right now!" });
        lines.Add(new Line { speaker = james, text = "Are you that scared of them? Just use your-" });
        lines.Add(new Line { speaker = zain, text = "No, never again! And it doesn't matter anyway: He'll send goon after goon!" });
        lines.Add(new Line { speaker = james, text = "They wouldn't dare touch my property." });
        lines.Add(new Line { speaker = zain, text = "Then you don't know them well enough!" });

        loop = true;
        loopPause = 2f;
        hop = false;
        hearingRange = 6f;
        quietDistance = 4f;
        needEveryLine = true;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Add Zain Yells")]
    private void AddZainYells()
    {
        UnityEditor.Undo.RecordObject(this, "Add Zain Yells");
        lines.Add(new Line { speaker = FindNpc("Zain"), text = "AH!", seconds = 1.5f });

        loop = false;
        hearingRange = 30f;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    // Murray going on about fish packaging while Yaroslava sneaks up behind him
    [ContextMenu("Add Murray Fish Lecture")]
    private void AddMurrayFishLecture()
    {
        NPCDialogue murray = FindNpc("Murray");

        UnityEditor.Undo.RecordObject(this, "Add Murray Fish Lecture");
        lines.Add(new Line { speaker = murray, text = "First, you catch them at dawn, when the water's coldest." });
        lines.Add(new Line { speaker = murray, text = "Straight onto the ice. Never let the ice touch the skin directly, mind you." });
        lines.Add(new Line { speaker = murray, text = "The brine is a family recipe. Three kinds of salt and a pinch of sugar." });
        lines.Add(new Line { speaker = murray, text = "And the seal! A good seal is everything. Air is the enemy of freshness." });

        loop = true;
        loopPause = 1f;
        hop = false;
        hearingRange = 10f;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Add Murray Screams")]
    private void AddMurrayScreams()
    {
        UnityEditor.Undo.RecordObject(this, "Add Murray Screams");
        lines.Add(new Line { speaker = FindNpc("Murray"), text = "AAH!", seconds = 1.5f });

        loop = false;
        hearingRange = 30f;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static NPCDialogue FindNpc(string npcName)
    {
        foreach (NPCDialogue npc in FindObjectsByType<NPCDialogue>(FindObjectsInactive.Include))
        {
            if (string.Equals(npc.npcName?.Trim(), npcName, StringComparison.OrdinalIgnoreCase)) return npc;
        }
        return null;
    }
#endif
}