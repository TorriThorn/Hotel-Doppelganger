using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

// Lets the player haul an NPC somewhere like an object: aim at them, hold the left mouse button and walk.
// They resist, moving slower than the player and edging back when let go. Near the target a bar fills,
// draining again if they get away, and On Reached fires once it's full. Talking to them is off while it runs
[AddComponentMenu("Game/NPC/NPC Drag")]
[DisallowMultipleComponent]
public class NPCDrag : MonoBehaviour
{
    private const float HoldDistance = 1.4f;
    private const float RepathInterval = 0.15f;
    private const float BackAwayStep = 1.5f;
    private const float LetGoDistance = 4f;
    private const float StruggleSpeed = 22f;
    private const int SortingOrder = 80;
    private const float MarkerSize = 26f;
    private const float EdgeMargin = 60f;
    private const float PulseSpeed = 6f;
    private const float BarWidth = 110f;
    private const float BarHeight = 8f;
    private const float HeatShake = 2f;

    [Header("Dragging")]
    [DisplayAs("Drag Them To")]
    [SerializeField] private Transform target;

    [DisplayAs("Close Enough (meters)", Min = 0.1f)]
    [SerializeField] private float closeEnough = 1.5f;

    // How long they need near the target, e.g. drying out by the fire
    [DisplayAs("Seconds At Target To Finish", Min = 0f)]
    [SerializeField] private float holdTime = 0.75f;

    // How quickly the bar empties again while they're away from the target, 1 = as fast as it filled
    [DisplayAs("Bar Drains When Away (speed)", Min = 0f)]
    [SerializeField] private float drainSpeed = 0.5f;

    [DisplayAs("Salem Thinks When It Starts", Lines = 2)]
    [SerializeField] private string startThought = "If I grab him and pull, I can drag him over to the fire.";

    [Foldout("Struggling")]
    [DisplayAs("Grab Reach (meters)", Min = 0.5f)]
    [SerializeField] private float reach = 3f;

    [DisplayAs("Pull Speed", Min = 0.1f)]
    [SerializeField] private float pullSpeed = 1.6f;

    // How fast they edge back away from the target when let go, 0 = they stay put
    [DisplayAs("Backs Away When Let Go (speed)", Min = 0f)]
    [SerializeField] private float backAwaySpeed = 0.8f;

    [DisplayAs("Shake While Held (meters)", Min = 0f)]
    [SerializeField] private float shake = 0.03f;

    // Optional, e.g. an Overheard Conversation of them yelling, played the first time they're grabbed
    [DisplayAs("Yells When Grabbed (optional)")]
    [SerializeField] private OverheardConversation yells;

    [Foldout("On Screen")]
    [DisplayAs("Show What To Do")]
    [SerializeField] private bool showGuide = true;

    // Shown over the target, and used for {target} in the lines below
    [DisplayAs("Target Name", ShowIf = nameof(showGuide))]
    [SerializeField] private string targetName = "the fire";

    // {name} is the NPC's name and {target} the Target Name
    [DisplayAs("Before Grabbing", ShowIf = nameof(showGuide))]
    [SerializeField] private string lookLine = "Look at {name} and hold Left Click to grab";

    [DisplayAs("Looking At Them", ShowIf = nameof(showGuide))]
    [SerializeField] private string grabLine = "Hold Left Click to grab {name}";

    [DisplayAs("While Dragging", ShowIf = nameof(showGuide))]
    [SerializeField] private string pullLine = "Keep holding and walk to {target}";

    [DisplayAs("At The Target", ShowIf = nameof(showGuide))]
    [SerializeField] private string holdLine = "Hold {name} there...";

    [DisplayAs("After Letting Go", ShowIf = nameof(showGuide))]
    [SerializeField] private string escapeLine = "{name} is getting away! Hold Left Click to grab";

    [DisplayAs("Highlight Color", ShowIf = nameof(showGuide))]
    [SerializeField] private Color accentColor = new Color(1f, 0.62f, 0.2f);

    [Foldout("Events")]
    [DisplayAs("On Grabbed")]
    public UnityEvent onGrabbed;

    [DisplayAs("On Reached")]
    public UnityEvent onReached;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("NPC Patrol (optional)")]
    [SerializeField] private NPCPatrol patrol;

    [DisplayAs("NPC Dialogue (optional)")]
    [SerializeField] private NPCDialogue npc;

    [DisplayAs("Player (optional)")]
    [SerializeField] private FirstPersonController player;

    private PlayerDialogue dialogue;
    private Transform body;
    private Vector3 bodyRest;
    private float usualSpeed;
    private bool usualStopForPlayer;
    private float repathTimer;
    private float timeThere;
    private bool grabbedOnce;
    private bool aimed;

    private Canvas canvas;
    private Text prompt;
    private RectTransform progressBack;
    private RectTransform progressFill;
    private RectTransform marker;
    private Image markerIcon;
    private Text markerLabel;

    public bool IsActive { get; private set; }
    public bool IsHeld { get; private set; }
    public float Progress => holdTime > 0f ? Mathf.Clamp01(timeThere / holdTime) : 0f;

    private void Awake()
    {
        if (patrol == null) patrol = GetComponentInParent<NPCPatrol>();
        if (npc == null) npc = GetComponentInChildren<NPCDialogue>();
        if (player == null) player = FindAnyObjectByType<FirstPersonController>();
        dialogue = FindAnyObjectByType<PlayerDialogue>();

        SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null)
        {
            body = sprite.transform;
            bodyRest = body.localPosition;
        }
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Update()
    {
        bool paused = IntroCutscene.IsPlaying || (player != null && player.InputLocked) || (dialogue != null && dialogue.IsBusy) || Journal.Get().IsOpen;
        ShowGuide(IsActive && !paused);

        if (!IsActive || patrol == null || player == null || paused) return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        aimed = !IsHeld && AimedAt();
        if (!IsHeld && mouse.leftButton.wasPressedThisFrame && aimed) Grab();
        if (IsHeld && (!mouse.leftButton.isPressed || FlatDistance(player.transform.position) > LetGoDistance)) LetGo();

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = RepathInterval;
            if (IsHeld) PullTowardPlayer();
            else BackAway();
        }

        Struggle();
        CheckReached();
    }

    // For UnityEvents, e.g. the last choice of an accusation
    public void Begin()
    {
        if (IsActive || patrol == null) return;

        IsActive = true;
        timeThere = 0f;
        usualSpeed = patrol.WalkSpeed;
        usualStopForPlayer = patrol.StopForPlayer;
        patrol.StopForPlayer = false;
        patrol.StopPatrol();

        // Clicking them now means grabbing, not talking
        if (npc != null) npc.enabled = false;
        if (!string.IsNullOrWhiteSpace(startThought)) DetectiveThoughts.Get().Say(startThought);
    }

    // Ends it without counting as reached
    public void Stop()
    {
        if (!IsActive) return;

        IsActive = false;
        LetGo();
        patrol.WalkSpeed = usualSpeed;
        patrol.StopForPlayer = usualStopForPlayer;
        patrol.StopPatrol();
        if (npc != null) npc.enabled = true;
    }

    private void Grab()
    {
        IsHeld = true;
        repathTimer = 0f;
        patrol.WalkSpeed = pullSpeed;
        onGrabbed?.Invoke();

        if (grabbedOnce) return;
        grabbedOnce = true;
        if (yells != null && !yells.IsPlaying) yells.Play();
    }

    private void LetGo()
    {
        IsHeld = false;
        if (body != null) body.localPosition = bodyRest;
    }

    // Toward a spot just in front of the player, so they trail along as the player walks
    private void PullTowardPlayer()
    {
        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        Vector3 spot = player.transform.position + forward.normalized * HoldDistance;
        patrol.WalkTowards(spot);
    }

    // A few steps straight away from the target, so leaving them alone loses ground
    private void BackAway()
    {
        if (backAwaySpeed <= 0f || target == null) return;

        Vector3 away = transform.position - target.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) return;

        patrol.WalkSpeed = backAwaySpeed;
        patrol.WalkTowards(transform.position + away.normalized * BackAwayStep);
    }

    // Struggles while held, and trembles harder the fuller the bar gets
    private void Struggle()
    {
        if (body == null) return;

        float amount = (IsHeld ? shake : 0f) + shake * HeatShake * Progress;
        if (amount <= 0f)
        {
            body.localPosition = bodyRest;
            return;
        }

        float t = Time.time * StruggleSpeed;
        body.localPosition = bodyRest + new Vector3(Mathf.Sin(t) * amount, Mathf.Abs(Mathf.Sin(t * 1.3f)) * amount * 0.5f, 0f);
    }

    private void CheckReached()
    {
        if (target == null) return;

        bool there = FlatDistance(target.position) <= closeEnough;
        timeThere = there ? timeThere + Time.deltaTime : Mathf.Max(0f, timeThere - Time.deltaTime * drainSpeed);
        if (timeThere < holdTime) return;

        Finish();
    }

    // Skips the dragging, e.g. from the Monster Change's test menu
    public void FinishNow()
    {
        if (!IsActive) Begin();
        Finish();
    }

    private void Finish()
    {
        timeThere = 0f;
        Stop();
        if (body != null) body.localPosition = bodyRest;
        ShowGuide(false);

        // A monster NPC changes here, without needing a row in On Reached. Done first, so a broken row can't stop it
        MonsterChange change = MonsterChange.For(patrol, transform);
        if (change != null) change.ChangeFromDrag();

        onReached?.Invoke();
    }

    private void ShowGuide(bool show)
    {
        show &= showGuide;
        if (!show)
        {
            if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
            return;
        }

        if (canvas == null) BuildGuide();
        if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);

        bool there = target != null && FlatDistance(target.position) <= closeEnough;
        prompt.text = Fill(CurrentLine(there));

        // Fills while they're kept at the target, glowing brighter while it's filling, and stays up while it drains
        bool counting = holdTime > 0f && timeThere > 0f;
        progressBack.gameObject.SetActive(counting);
        if (counting)
        {
            progressFill.anchorMax = new Vector2(Progress, 1f);
            Color cool = new Color(accentColor.r * 0.6f, accentColor.g * 0.6f, accentColor.b * 0.6f, 1f);
            Color hot = Color.Lerp(accentColor, Color.white, there ? 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.time * PulseSpeed * 2f)) : 0f);
            progressFill.GetComponent<Image>().color = there ? hot : cool;
        }

        PlaceMarker(there);
    }

    private string CurrentLine(bool there)
    {
        if (IsHeld) return there ? holdLine : pullLine;
        if (aimed) return grabLine;
        return grabbedOnce ? escapeLine : lookLine;
    }

    private string Fill(string line)
    {
        string name = npc != null && !string.IsNullOrWhiteSpace(npc.npcName) ? npc.npcName.Trim() : gameObject.name;
        return (line ?? string.Empty).Replace("{name}", name).Replace("{target}", targetName);
    }

    // Over the target while it's on screen, otherwise pinned to the edge on its side
    private void PlaceMarker(bool there)
    {
        Camera view = Camera.main;
        bool show = target != null && view != null;
        marker.gameObject.SetActive(show);
        if (!show) return;

        Vector3 point = view.WorldToScreenPoint(target.position);
        Vector2 size = new Vector2(Screen.width, Screen.height);
        Vector2 center = size * 0.5f;
        Vector2 offset = (Vector2)point - center;
        if (point.z < 0f) offset = -offset;

        float margin = EdgeMargin * canvas.scaleFactor;
        Vector2 half = center - Vector2.one * margin;
        bool offScreen = point.z < 0f || Mathf.Abs(offset.x) > half.x || Mathf.Abs(offset.y) > half.y;
        if (offScreen && offset.sqrMagnitude > 0.01f)
        {
            float scale = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(offset.x), 0.01f), half.y / Mathf.Max(Mathf.Abs(offset.y), 0.01f));
            offset *= scale;
        }

        marker.anchoredPosition = (center + offset) / canvas.scaleFactor;
        markerLabel.text = targetName;

        // Pulses once they're close enough
        float pulse = there ? 1f + 0.2f * Mathf.Sin(Time.unscaledTime * PulseSpeed) : 1f;
        markerIcon.rectTransform.localScale = Vector3.one * pulse;
    }

    private void BuildGuide()
    {
        canvas = RuntimeUI.CreateCanvas("NPC Drag UI", SortingOrder);
        Font font = dialogue != null ? dialogue.BoxFont : null;
        Color shadow = new Color(0f, 0f, 0f, 0.8f);

        // Just under the middle of the screen, where the player is already looking
        prompt = RuntimeUI.CreateText("Prompt", canvas.transform, font, 30, Color.white, TextAnchor.MiddleCenter, shadow, out _);
        RectTransform promptRect = prompt.rectTransform;
        promptRect.anchorMin = promptRect.anchorMax = promptRect.pivot = new Vector2(0.5f, 0.5f);
        promptRect.sizeDelta = new Vector2(900f, 44f);
        promptRect.anchoredPosition = new Vector2(0f, -90f);

        // Just under the crosshair, like the scale's drying bar
        progressBack = RuntimeUI.CreateImage("Progress", canvas.transform, new Color(0f, 0f, 0f, 0.45f)).rectTransform;
        progressBack.anchorMin = progressBack.anchorMax = progressBack.pivot = new Vector2(0.5f, 0.5f);
        progressBack.sizeDelta = new Vector2(BarWidth, BarHeight);
        progressBack.anchoredPosition = new Vector2(0f, -36f);

        progressFill = RuntimeUI.CreateImage("Fill", progressBack, accentColor).rectTransform;
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(0f, 1f);
        progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;

        marker = RuntimeUI.CreateRect("Target", canvas.transform);
        marker.anchorMin = marker.anchorMax = Vector2.zero;
        marker.sizeDelta = new Vector2(MarkerSize, MarkerSize);

        // A square turned on its corner
        markerIcon = RuntimeUI.CreateImage("Icon", marker, accentColor);
        markerIcon.rectTransform.sizeDelta = new Vector2(MarkerSize, MarkerSize);
        markerIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        markerIcon.gameObject.AddComponent<Outline>().effectColor = shadow;

        markerLabel = RuntimeUI.CreateText("Label", marker, font, 24, accentColor, TextAnchor.UpperCenter, shadow, out _);
        RectTransform labelRect = markerLabel.rectTransform;
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.sizeDelta = new Vector2(300f, 30f);
        labelRect.anchoredPosition = new Vector2(0f, -12f);

        canvas.gameObject.SetActive(false);
    }

    // Looking at them within reach, with nothing solid in between
    private bool AimedAt()
    {
        Transform view = player.CameraTransform != null ? player.CameraTransform : player.transform;
        RaycastHit[] hits = Physics.RaycastAll(view.position, view.forward, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        bool onThem = false;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(player.transform) || hit.distance >= nearest) continue;

            nearest = hit.distance;
            onThem = hit.transform.IsChildOf(transform);
        }
        return onThem;
    }

    private float FlatDistance(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }

    private void OnDrawGizmosSelected()
    {
        if (target == null) return;
        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.6f);
        Gizmos.DrawWireSphere(target.position, closeEnough);
    }
}