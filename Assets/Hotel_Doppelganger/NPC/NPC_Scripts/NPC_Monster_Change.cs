using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// Turns an NPC into their monster form, e.g. once they've been dragged to the fire: they shake as they dry out,
// scream, change, and run off. Getting close enough catches them, which opens the Caught Node and can
// swap in a handcuffed sprite
[AddComponentMenu("Game/NPC/NPC Monster Change")]
[DisallowMultipleComponent]
public class MonsterChange : MonoBehaviour
{
    private const float ShakeSpeed = 30f;
    private const float RunAwayDistance = 10f;
    private const float GetAwayDistance = 1.5f;
    // Chasing right behind him still lets the player catch him after this long
    private const float CatchableAfter = 1.5f;
    // Clicking him catches him from this many times the catch distance, if he's near the middle of the view
    private const float ClickReach = 2.5f;
    private const float ClickAngle = 20f;

    [Header("The Change")]
    // Plays the change by itself once the NPC Drag on this object reaches its target
    [DisplayAs("Change When Dragged There")]
    [SerializeField] private bool changeWhenDragged = true;

    [DisplayAs("Monster Sprite")]
    [SerializeField] private Sprite monsterSprite;

    [DisplayAs("Monster Dialogue Portrait (optional)")]
    [SerializeField] private Sprite monsterPortrait;

    [Foldout("Drying Out")]
    // After the drying bar fills, right before the change
    [DisplayAs("Shakes For (seconds)", Min = 0f)]
    [SerializeField] private float dryTime = 1.2f;

    [DisplayAs("Shake Amount (meters)", Min = 0f)]
    [SerializeField] private float shake = 0.06f;

    // e.g. the Overheard Conversation made with "Add Murray Screams"
    [DisplayAs("Scream (optional)")]
    [SerializeField] private OverheardConversation scream;

    [DisplayAs("Change Sound (optional)")]
    [SerializeField] private AudioClip changeSound;

    [Foldout("Running Away")]
    // Blank = straight away from the player
    [DisplayAs("Runs To (optional)")]
    [SerializeField] private Transform runTo;

    // The player walks at 5 and sprints at 8, so under 5 can be caught on foot and above it needs Shift
    [DisplayAs("Run Speed", Min = 0.1f)]
    [SerializeField] private float runSpeed = 6f;

    [DisplayAs("Salem Thinks (optional)", Lines = 2)]
    [SerializeField] private string chaseThought = "He's getting away!";

    [Foldout("Getting Caught")]
    [DisplayAs("Catch Distance (meters)", Min = 0.5f)]
    [SerializeField] private float catchDistance = 2f;

    [DisplayAs("Caught Node")]
    [SerializeField] private string caughtNode = "arrest";

    // e.g. the monster in handcuffs
    [DisplayAs("Caught Sprite (optional)")]
    [SerializeField] private Sprite caughtSprite;

    [DisplayAs("Caught Dialogue Portrait (optional)")]
    [SerializeField] private Sprite caughtPortrait;

    [Foldout("Events")]
    [DisplayAs("On Changed")]
    public UnityEvent onChanged;

    [DisplayAs("On Caught")]
    public UnityEvent onCaught;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("NPC Patrol (optional)")]
    [SerializeField] private NPCPatrol patrol;

    [DisplayAs("NPC Dialogue (optional)")]
    [SerializeField] private NPCDialogue npc;

    [DisplayAs("Sprite (optional)")]
    [SerializeField] private SpriteRenderer body;

    [DisplayAs("Player (optional)")]
    [SerializeField] private FirstPersonController player;

    private NPCSpriteSwap swap;
    private Animator animator;
    private Coroutine changing;
    private bool running;
    private bool gotAway;
    private float runTime;

    private static readonly System.Collections.Generic.List<MonsterChange> all = new System.Collections.Generic.List<MonsterChange>();

    public bool HasChanged { get; private set; }

    private void Awake()
    {
        // Works whether this sits on the NPC itself or on one of its children
        if (patrol == null) patrol = GetComponentInParent<NPCPatrol>();
        if (patrol == null) patrol = GetComponentInChildren<NPCPatrol>();
        Transform root = patrol != null ? patrol.transform : transform;
        if (npc == null) npc = root.GetComponentInChildren<NPCDialogue>();
        if (body == null && patrol != null) body = patrol.BodySprite;
        if (body == null) body = root.GetComponentInChildren<SpriteRenderer>();
        if (player == null) player = FindAnyObjectByType<FirstPersonController>();

        swap = root.GetComponentInChildren<NPCSpriteSwap>();
        animator = root.GetComponentInChildren<Animator>();

        if (!all.Contains(this)) all.Add(this);
    }

    private void OnDestroy() => all.Remove(this);

    // The one belonging to this NPC, wherever it was put, or the only one in the scene
    public static MonsterChange For(NPCPatrol npcPatrol, Transform from)
    {
        foreach (MonsterChange change in all)
        {
            if (change == null) continue;
            if (npcPatrol != null && change.patrol == npcPatrol) return change;
            if (from != null && (change.transform.IsChildOf(from) || from.IsChildOf(change.transform))) return change;
        }
        return all.Count == 1 ? all[0] : null;
    }

    private void Update()
    {
        if (!running || player == null) return;

        Vector3 gap = player.transform.position - (patrol != null ? patrol.transform.position : transform.position);
        gap.y = 0f;
        float distance = gap.magnitude;

        // The player is right beside him when he changes, so he needs a moment or some distance first
        runTime += Time.deltaTime;
        if (!gotAway) gotAway = distance > catchDistance + GetAwayDistance || runTime >= CatchableAfter;
        if (!gotAway) return;

        if (distance <= catchDistance || ClickedOn(distance)) Caught();
    }

    // A click while looking at him, so the player isn't stuck if he stops somewhere awkward, e.g. at the door
    private bool ClickedOn(float distance)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || distance > catchDistance * ClickReach) return false;

        Transform view = player.CameraTransform != null ? player.CameraTransform : player.transform;
        Vector3 toHim = (patrol != null ? patrol.transform.position : transform.position) - view.position;
        Vector3 forward = view.forward;
        toHim.y = 0f;
        forward.y = 0f;
        return Vector3.Angle(forward, toHim) <= ClickAngle;
    }

    // Called by NPC Drag once the bar fills
    public void ChangeFromDrag()
    {
        if (changeWhenDragged) Change();
    }

    // For UnityEvents, e.g. a dialogue choice, if it isn't started by the drag
    public void Change()
    {
        if (HasChanged || changing != null) return;
        changing = StartCoroutine(ChangeRoutine());
    }

    // Skips straight to being caught, e.g. for the chapter skip
    public void CatchNow()
    {
        if (changing != null) StopCoroutine(changing);
        changing = null;
        if (!HasChanged) ShowMonster();
        Caught();
    }

    private IEnumerator ChangeRoutine()
    {
        // No talking or walking off while it happens
        if (npc != null) npc.enabled = false;
        if (patrol != null) patrol.StopPatrol();

        if (scream != null && !scream.IsPlaying) scream.Play();

        Transform shaking = body != null ? body.transform : null;
        Vector3 rest = shaking != null ? shaking.localPosition : Vector3.zero;

        for (float time = 0f; time < dryTime; time += Time.deltaTime)
        {
            if (shaking != null)
            {
                // Builds up as they dry out
                float strength = shake * Mathf.Lerp(0.3f, 1f, time / dryTime);
                float t = Time.time * ShakeSpeed;
                shaking.localPosition = rest + new Vector3(Mathf.Sin(t) * strength, Mathf.Abs(Mathf.Cos(t * 1.3f)) * strength * 0.5f, 0f);
            }
            yield return null;
        }

        if (shaking != null) shaking.localPosition = rest;

        if (changeSound != null) AudioSource.PlayClipAtPoint(changeSound, transform.position);
        ShowMonster();
        onChanged?.Invoke();

        RunAway();
        changing = null;
    }

    private void ShowMonster()
    {
        HasChanged = true;
        SetBodySprite(monsterSprite);

        if (npc == null) return;

        // The human talking sprites would cover the monster up
        npc.IdleSprite = null;
        npc.TalkingSprite = null;
        if (monsterPortrait != null)
        {
            npc.DialoguePortrait = monsterPortrait;
            npc.DialoguePortraitTalking = null;
        }
    }

    private void RunAway()
    {
        if (patrol == null) return;

        Vector3 spot;
        if (runTo != null) spot = runTo.position;
        else
        {
            Vector3 away = player != null ? transform.position - player.transform.position : -transform.forward;
            away.y = 0f;
            spot = transform.position + away.normalized * RunAwayDistance;
        }

        patrol.StopForPlayer = false;
        patrol.WalkSpeed = runSpeed;
        patrol.WalkTowards(spot);
        gotAway = false;
        runTime = 0f;
        running = true;

        if (!string.IsNullOrWhiteSpace(chaseThought)) DetectiveThoughts.Get().Say(chaseThought);
    }

    private void Caught()
    {
        running = false;
        if (patrol != null) patrol.StopPatrol();

        if (caughtSprite != null) SetBodySprite(caughtSprite);
        if (npc != null && caughtPortrait != null)
        {
            npc.DialoguePortrait = caughtPortrait;
            npc.DialoguePortraitTalking = null;
        }

        onCaught?.Invoke();

        if (npc == null || string.IsNullOrWhiteSpace(caughtNode)) return;
        npc.enabled = true;
        npc.SetStartNode(caughtNode);
        npc.TalkToPlayerAt(caughtNode);
    }

    // An Animator would put the human walk cycle straight back, so it's switched off
    private void SetBodySprite(Sprite sprite)
    {
        if (sprite == null) return;

        if (swap != null)
        {
            swap.SetSprite(sprite);
            return;
        }

        if (animator != null) animator.enabled = false;
        if (body != null) body.sprite = sprite;
    }

#if UNITY_EDITOR
    [ContextMenu("Check Setup")]
    private void CheckSetup()
    {
        var problems = new System.Text.StringBuilder();
        System.Action<string> Problem = line => problems.AppendLine("• " + line);

        NPCPatrol foundPatrol = patrol != null ? patrol : GetComponentInParent<NPCPatrol>();
        if (foundPatrol == null) foundPatrol = GetComponentInChildren<NPCPatrol>();
        Transform root = foundPatrol != null ? foundPatrol.transform : transform;
        NPCDialogue foundNpc = npc != null ? npc : root.GetComponentInChildren<NPCDialogue>(true);
        NPCDrag foundDrag = root.GetComponentInChildren<NPCDrag>(true);

        if (!enabled) Problem("This component's checkbox is off.");
        if (foundPatrol == null) Problem("No NPC Patrol on this object or its parents, so he can't run.");
        if (foundNpc == null) Problem("No NPC Dialogue found, so catching him can't start the arrest.");
        if (monsterSprite == null) Problem("Monster Sprite is empty.");
        if (root.GetComponentInChildren<NPCSpriteSwap>(true) == null && root.GetComponentInChildren<Animator>(true) != null)
            Problem("No NPC Sprite Swap. It will still turn the Animator off, but adding one is safer.");

        if (!changeWhenDragged) Problem("Change When Dragged There is off.");
        if (foundDrag == null) Problem("No NPC Drag on " + root.name + " or its children, so the drag can't trigger the change.");
        else
        {
            var serialized = new UnityEditor.SerializedObject(foundDrag);
            if (serialized.FindProperty("target").objectReferenceValue == null) Problem("NPC Drag's Drag Them To is empty.");
            if (!foundDrag.enabled) Problem("NPC Drag's checkbox is off.");
        }

        if (foundNpc != null && !string.IsNullOrWhiteSpace(caughtNode) && foundNpc.GetNode(caughtNode.Trim()) == null)
            Problem("NPC Dialogue has no node called \"" + caughtNode + "\". Run Add Final Sequence Lines.");

        int copies = FindObjectsByType<MonsterChange>(FindObjectsInactive.Include).Length;
        if (copies > 1) Problem("There are " + copies + " NPC Monster Change components in the scene.");

        string result = problems.Length == 0 ? "Everything looks set up." : problems.ToString();
        UnityEditor.EditorUtility.DisplayDialog("NPC Monster Change on " + root.name, result, "OK");
    }

    [ContextMenu("Test: Finish The Drag (Play Mode)")]
    private void TestFinishDrag()
    {
        if (!PlayModeOnly()) return;

        Transform root = patrol != null ? patrol.transform : transform;
        NPCDrag foundDrag = root.GetComponentInChildren<NPCDrag>(true);
        if (foundDrag == null) foundDrag = root.GetComponentInParent<NPCDrag>();
        if (foundDrag == null)
        {
            NPCDrag[] drags = FindObjectsByType<NPCDrag>(FindObjectsInactive.Include);
            if (drags.Length == 1) foundDrag = drags[0];
        }

        if (foundDrag != null) foundDrag.FinishNow();
        else UnityEditor.EditorUtility.DisplayDialog("Test", "No NPC Drag found on " + root.name + ".", "OK");
    }

    [ContextMenu("Test: Change Now (Play Mode)")]
    private void TestChange()
    {
        if (PlayModeOnly()) Change();
    }

    [ContextMenu("Test: Catch Now (Play Mode)")]
    private void TestCatch()
    {
        if (PlayModeOnly()) CatchNow();
    }

    private static bool PlayModeOnly()
    {
        if (Application.isPlaying) return true;
        UnityEditor.EditorUtility.DisplayDialog("Test", "Press Play first, then use this.", "OK");
        return false;
    }
#endif
}