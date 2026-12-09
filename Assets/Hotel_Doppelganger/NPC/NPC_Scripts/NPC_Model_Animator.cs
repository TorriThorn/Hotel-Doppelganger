using UnityEngine;

// For an NPC that's a 3D model rather than a sprite: plays the Animator's talking animation while they're
// speaking, in a conversation or an overheard one. Facing the player is left to NPC Face Player, and
// clicking to talk to the NPC Dialogue, the same as every other NPC
[AddComponentMenu("Game/NPC/NPC Model Animator")]
[DisallowMultipleComponent]
public class NPCModelAnimator : MonoBehaviour
{
    public enum TalkWhen
    {
        WhileTheirLineTypes,
        WholeConversation
    }

    [Header("Talking")]
    [DisplayAs("Talking Parameter Name")]
    [SerializeField] private string talkingBool = "IsTalking";

    [DisplayAs("Talk Animation Plays")]
    [SerializeField] private TalkWhen talkWhen = TalkWhen.WhileTheirLineTypes;

    // So a short line doesn't flick straight back to idle
    [DisplayAs("Keep Talking After A Line (seconds)", Min = 0f)]
    [SerializeField] private float holdAfterLine = 0.6f;

    // Keeps her animating while the dialogue or a menu has the game paused
    [DisplayAs("Animate While Paused")]
    [SerializeField] private bool animateWhilePaused = true;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Animator (optional)")]
    [SerializeField] private Animator animator;

    [DisplayAs("NPC Dialogue (optional)")]
    [SerializeField] private NPCDialogue npc;

    private PlayerDialogue dialogue;
    private int talkingHash;
    private bool hasTalkingBool;
    private float holdTimer;
    private bool talking;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (npc == null) npc = GetComponentInParent<NPCDialogue>();
        if (npc == null) npc = GetComponentInChildren<NPCDialogue>();
    }

    private void Start()
    {
        dialogue = FindAnyObjectByType<PlayerDialogue>();
        if (animator == null) return;

        if (animateWhilePaused) animator.updateMode = AnimatorUpdateMode.UnscaledTime;

        talkingHash = Animator.StringToHash(talkingBool);
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == talkingHash && parameter.type == AnimatorControllerParameterType.Bool) hasTalkingBool = true;
        }

        SetTalking(false);
    }

    private void Update()
    {
        if (!hasTalkingBool) return;

        if (IsSpeakingNow()) holdTimer = holdAfterLine;
        else holdTimer -= Time.unscaledDeltaTime;

        SetTalking(holdTimer > 0f);
    }

    // For UnityEvents, e.g. a cutscene. A conversation takes over again once it starts
    public void StartTalking() => holdTimer = Mathf.Max(holdTimer, holdAfterLine);

    public void StopTalking() => holdTimer = 0f;

    private bool IsSpeakingNow()
    {
        if (npc == null) return false;
        if (OverheardConversation.IsSpeaking(npc)) return true;
        if (dialogue == null || dialogue.CurrentNpc != npc) return false;

        return talkWhen == TalkWhen.WholeConversation || dialogue.NpcIsSpeaking;
    }

    private void SetTalking(bool value)
    {
        if (talking == value && animator.GetBool(talkingHash) == value) return;

        talking = value;
        animator.SetBool(talkingHash, value);
    }
}
