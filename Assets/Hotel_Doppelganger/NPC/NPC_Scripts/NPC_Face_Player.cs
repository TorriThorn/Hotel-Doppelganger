using UnityEngine;

// Turns an NPC to face the player's camera once they're close enough.
// While the NPC is walking or in a conversation it always faces the camera, so the sprite never turns edge-on.
// Works for 3D models too: with no sprite under it, it turns the model's front (+Z) toward the player.
// After walking or being moved to a new spot, it rests facing the way the player was when it got there, rather than
// the way it faced at its starting spot, so it doesn't stand edge-on
[AddComponentMenu("Game/NPC/NPC Face Player")]
public class NPCFacePlayer : MonoBehaviour
{
    private const float MinFacingDistanceSqr = 0.001f;

    // Moved further than this without walking, e.g. warped to a spot, counts as a new spot
    private const float NewSpotDistance = 0.5f;

    // Fast enough to be facing the camera before the conversation zoom lands
    private const float ConversationTurnSpeed = 10f;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Player (optional)")]
    [SerializeField] private Transform player;

    [Header("Facing")]
    [DisplayAs("Notice Distance", Min = 0f)]
    [SerializeField] private float noticeRange = 6f;

    [DisplayAs("Turn Speed", Min = 0f)]
    [SerializeField] private float turnSpeed = 4f;

    [DisplayAs("Turn Back When Player Leaves")]
    [SerializeField] private bool returnWhenFar = true;

    // A flat sprite looks the same from either side, so it only ever needs to turn the short way
    [DisplayAs("Flat Sprite (never turn more than 90\u00b0)")]
    [SerializeField] private bool flatSprite = true;

    private NPCPatrol patrol;
    private Transform viewer;
    private float startYaw;
    private float currentYaw;
    private bool isModel;
    private bool wasWalking;
    private Vector3 restPosition;

    public float NoticeRange { get => noticeRange; set => noticeRange = Mathf.Max(0f, value); }
    public float TurnSpeed { get => turnSpeed; set => turnSpeed = Mathf.Max(0f, value); }

    // Set by the dialogue while this NPC is being talked to
    public bool InConversation { get; set; }

    private void Start()
    {
        TryGetComponent(out patrol);
        isModel = GetComponentInChildren<SpriteRenderer>() == null && GetComponentInChildren<Renderer>() != null;
        startYaw = transform.eulerAngles.y;
        currentYaw = startYaw;
        restPosition = transform.position;

        if (player == null)
        {
            var firstPerson = FindAnyObjectByType<FirstPersonController>();
            if (firstPerson != null) player = firstPerson.transform;
        }

        FirstPersonController controller = player != null ? player.GetComponent<FirstPersonController>() : null;
        viewer = controller != null && controller.CameraTransform != null ? controller.CameraTransform : player;
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
    }

    private void Update()
    {
        if (viewer == null) return;
        UpdateRestFacing();
        if (!TryGetTargetYaw(out float targetYaw)) return;
        if (flatSprite && !isModel) targetYaw = ShortestFacing(currentYaw, targetYaw);

        float speed = InConversation ? Mathf.Max(turnSpeed, ConversationTurnSpeed) : turnSpeed;
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, speed * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
    }

    // Arriving somewhere new makes the facing toward the player there the one to turn back to
    private void UpdateRestFacing()
    {
        bool walking = patrol != null && patrol.IsWalking;
        bool arrived = wasWalking && !walking;
        bool moved = !walking && (transform.position - restPosition).sqrMagnitude > NewSpotDistance * NewSpotDistance;
        wasWalking = walking;
        if (!arrived && !moved) return;

        restPosition = transform.position;
        Vector3 toViewer = viewer.position - transform.position;
        toViewer.y = 0f;
        if (toViewer.sqrMagnitude > MinFacingDistanceSqr) startYaw = FacingYaw(toViewer);
    }

    // Sprites show their front toward -Z, so point +Z away from the camera. Models face +Z, so point it at the camera
    private float FacingYaw(Vector3 toViewer) =>
        isModel ? Mathf.Atan2(toViewer.x, toViewer.z) * Mathf.Rad2Deg : Mathf.Atan2(-toViewer.x, -toViewer.z) * Mathf.Rad2Deg;

    // Facing the player and facing directly away put the sprite in the same plane, so take whichever is closer
    private static float ShortestFacing(float from, float target)
    {
        float flipped = target + 180f;
        return Mathf.Abs(Mathf.DeltaAngle(from, target)) <= Mathf.Abs(Mathf.DeltaAngle(from, flipped)) ? target : flipped;
    }

    private bool TryGetTargetYaw(out float yaw)
    {
        Vector3 toViewer = viewer.position - transform.position;
        toViewer.y = 0f;
        float distanceSqr = toViewer.sqrMagnitude;

        bool alwaysFace = InConversation || (patrol != null && patrol.IsWalking);
        if ((alwaysFace || distanceSqr <= noticeRange * noticeRange) && distanceSqr > MinFacingDistanceSqr)
        {
            yaw = FacingYaw(toViewer);
            return true;
        }

        yaw = startYaw;
        return returnWhenFar;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, noticeRange);
    }
}