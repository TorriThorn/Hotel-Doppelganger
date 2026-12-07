using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using Random = UnityEngine.Random;

// Something carried around the room by an invisible hand, e.g. Carmela's floating wine bottle. Start it from any
// UnityEvent and it rises and drifts about at about the height someone would carry it. The moment the player looks
// straight at it, it drops. While the lights are out it keeps going, since nobody can see it properly. The player
// can't pick it up: it's held still whenever it isn't floating or falling. It goes around furniture the way a
// person carrying it would, following the NPCs' NavMesh
[AddComponentMenu("Game/Objects/Floating Bottle")]
[DisallowMultipleComponent]
public class FloatingBottle : MonoBehaviour
{
    private enum State
    {
        Resting,
        Rising,
        Drifting
    }

    private const float RiseSpeed = 1.2f;
    private const float ArriveDistance = 0.15f;
    private const float FloorProbe = 3f;
    private const float TurnSpeed = 2f;
    private const float SettleSpeed = 0.05f;
    private const float SettleTime = 0.5f;
    private const float NavMeshReach = 2f;
    private const float BumpRadius = 0.12f;
    private const int MaxGoalTries = 8;

    [Header("Floating")]
    // Visited in order and looped. Leave empty to wander around where it starts
    [DisplayAs("Floats Between (optional)")]
    [SerializeField] private List<Transform> route = new List<Transform>();

    [DisplayAs("Wander Distance (meters)", Min = 0.5f)]
    [SerializeField] private float wanderRadius = 4f;

    [DisplayAs("Height Off The Floor (meters)", Min = 0f)]
    [SerializeField] private float height = 1.1f;

    [DisplayAs("Speed", Min = 0.1f)]
    [SerializeField] private float speed = 1f;

    [DisplayAs("Bob (meters)", Min = 0f)]
    [SerializeField] private float bob = 0.06f;

    [DisplayAs("Sway (degrees)", Min = 0f)]
    [SerializeField] private float sway = 12f;

    [Header("Dropping")]
    // How close to the middle of the screen it has to be. Small means it can drift along at the edge of view
    [DisplayAs("Drops When Looked At Within (degrees)", Min = 0.5f, Max = 30f)]
    [SerializeField] private float lookAngle = 4f;

    [DisplayAs("Look Distance (meters)", Min = 1f)]
    [SerializeField] private float lookDistance = 15f;

    [DisplayAs("Drops Even With The Lights Out")]
    [SerializeField] private bool dropsInTheDark;

    // Said in turn each time it drops; the last one repeats
    [DisplayAs("Salem Thinks When It Drops")]
    [SerializeField] private List<string> dropThoughts = new List<string> { "What the?", "Again?" };

    [Foldout("Events")]
    public UnityEvent onStartedFloating;

    public UnityEvent onDropped;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Player (optional)")]
    [SerializeField] private FirstPersonController player;

    private Rigidbody body;
    private Collider shape;
    private PlayerDialogue dialogue;
    private Vector3 home;
    private Vector3 goal;
    private readonly List<Vector3> corners = new List<Vector3>();
    private int cornerIndex;
    private NavMeshPath path;
    private float bobTime;
    private int routeIndex;
    private int drops;
    private bool falling;
    private float stillFor;
    private State state;

    public bool IsFloating => state != State.Resting;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        shape = GetComponentInChildren<Collider>();
        if (player == null) player = FindAnyObjectByType<FirstPersonController>();
        dialogue = FindAnyObjectByType<PlayerDialogue>();
        home = transform.position;
        path = new NavMeshPath();
        Hold();
    }

    private void Update()
    {
        if (state == State.Resting)
        {
            if (falling) Settle();
            return;
        }

        bobTime += Time.deltaTime;
        if (state == State.Rising) Rise();
        else Drift();

        if (CanDrop() && IsLookedAt()) Drop();
    }

    // For UnityEvents, e.g. a dialogue choice's On Chosen or the lights coming back on
    public void StartFloating()
    {
        if (state != State.Resting) return;

        Hold();
        routeIndex = 0;
        goal = FloatPoint(transform.position);
        state = State.Rising;
        onStartedFloating?.Invoke();
    }

    // Lets it fall without counting as being caught, e.g. when a scene moves on
    public void StopFloating()
    {
        if (state == State.Resting) return;
        Fall();
    }

    private void Drop()
    {
        Fall();

        if (dropThoughts.Count > 0)
        {
            string thought = dropThoughts[Mathf.Min(drops, dropThoughts.Count - 1)];
            if (!string.IsNullOrWhiteSpace(thought)) DetectiveThoughts.Get().Say(thought);
        }
        drops++;
        onDropped?.Invoke();
    }

    private void Fall()
    {
        state = State.Resting;
        if (body == null) return;

        body.isKinematic = false;
        body.useGravity = true;
        body.linearVelocity = Vector3.down * 0.5f;
        falling = true;
        stillFor = 0f;
    }

    // Once it's come to rest it's held there again, so the player can't carry it off
    private void Settle()
    {
        stillFor = body.linearVelocity.magnitude < SettleSpeed ? stillFor + Time.deltaTime : 0f;
        if (stillFor >= SettleTime) Hold();
    }

    // Kinematic bodies can't be grabbed
    private void Hold()
    {
        falling = false;
        if (body == null) return;

        body.useGravity = false;
        body.isKinematic = true;
    }

    private void Rise()
    {
        transform.position = Vector3.MoveTowards(transform.position, goal, RiseSpeed * Time.deltaTime);
        if (Vector3.Distance(transform.position, goal) > ArriveDistance) return;

        PlanRoute();
        state = State.Drifting;
    }

    // Glides toward the next spot with a gentle bob and a tilt into the direction it's carried
    private void Drift()
    {
        Vector3 position = transform.position;
        Vector3 step = Vector3.MoveTowards(new Vector3(position.x, goal.y, position.z), goal, speed * Time.deltaTime);

        // Something in the way after all: turn and head somewhere else
        if (Blocked(position, step))
        {
            PlanRoute();
            return;
        }
        step.y = goal.y + Mathf.Sin(bobTime * 2.2f) * bob;
        Vector3 moved = step - position;
        transform.position = step;

        moved.y = 0f;
        if (moved.sqrMagnitude > 0.000001f)
        {
            Vector3 side = Vector3.Cross(Vector3.up, moved.normalized);
            Quaternion lean = Quaternion.AngleAxis(sway * Mathf.Sin(bobTime * 1.3f), side);
            transform.rotation = Quaternion.Slerp(transform.rotation, lean, TurnSpeed * Time.deltaTime);
        }

        Vector3 flat = new Vector3(step.x - goal.x, 0f, step.z - goal.z);
        if (flat.magnitude > ArriveDistance) return;

        // Next bend in the path, or somewhere new once it's there
        cornerIndex++;
        if (cornerIndex < corners.Count) goal = corners[cornerIndex];
        else PlanRoute();
    }

    // Picks the next spot and a way there around the furniture, at carrying height
    private void PlanRoute()
    {
        corners.Clear();
        cornerIndex = 0;

        for (int attempt = 0; attempt < MaxGoalTries && corners.Count == 0; attempt++)
        {
            Vector3 destination = NextGoal();
            if (!NavMesh.SamplePosition(Floor(transform.position), out NavMeshHit from, NavMeshReach, NavMesh.AllAreas)) break;
            if (!NavMesh.SamplePosition(Floor(destination), out NavMeshHit to, NavMeshReach, NavMesh.AllAreas)) continue;
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;

            foreach (Vector3 corner in path.corners) corners.Add(corner + Vector3.up * height);
        }

        // No NavMesh nearby: straight there, as before
        if (corners.Count == 0) corners.Add(NextGoal());
        goal = corners[0];
    }

    private Vector3 Floor(Vector3 point) => FloatPoint(point) - Vector3.up * height;

    private Vector3 NextGoal()
    {
        var points = route.FindAll(point => point != null);
        if (points.Count > 0)
        {
            Transform next = points[routeIndex % points.Count];
            routeIndex++;
            return FloatPoint(next.position);
        }

        Vector2 offset = Random.insideUnitCircle * wanderRadius;
        return FloatPoint(home + new Vector3(offset.x, 0f, offset.y));
    }

    // Carry height above whatever floor is under the spot
    private Vector3 FloatPoint(Vector3 spot)
    {
        Vector3 from = new Vector3(spot.x, spot.y + FloorProbe * 0.5f, spot.z);
        float floor = spot.y;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, FloorProbe * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform)) continue;
            floor = hit.point.y;
            break;
        }
        return new Vector3(spot.x, floor + height, spot.z);
    }

    private bool Blocked(Vector3 from, Vector3 to)
    {
        Vector3 move = to - from;
        float distance = move.magnitude;
        if (distance < 0.0001f) return false;

        foreach (RaycastHit hit in Physics.SphereCastAll(from, BumpRadius, move / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.distance <= 0f) continue;
            if (player != null && hit.transform.IsChildOf(player.transform)) continue;
            if (hit.collider.GetComponentInParent<NPCPatrol>() != null) continue;
            return true;
        }
        return false;
    }

    private bool CanDrop()
    {
        if (state != State.Drifting || player == null || player.InputLocked) return false;
        if (IntroCutscene.IsPlaying || (dialogue != null && dialogue.IsBusy)) return false;
        return dropsInTheDark || !LightFlicker.AnyDim;
    }

    // Close to the middle of the view, within range, and not behind anything
    private bool IsLookedAt()
    {
        Transform view = player.CameraTransform != null ? player.CameraTransform : player.transform;
        Vector3 toBottle = transform.position - view.position;
        float distance = toBottle.magnitude;
        if (distance > lookDistance || Vector3.Angle(view.forward, toBottle) > lookAngle) return false;
        if (shape == null) return true;

        foreach (RaycastHit hit in Physics.RaycastAll(view.position, toBottle / distance, distance + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(player.transform)) continue;
            if (hit.transform.IsChildOf(transform)) return true;
            if (hit.distance < distance - 0.3f) return false;
        }
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.2f, 0.8f, 0.6f);
        var points = route.FindAll(point => point != null);
        if (points.Count == 0)
        {
            Vector3 center = UnityEngine.Application.isPlaying ? home : transform.position;
            Gizmos.DrawWireSphere(center, wanderRadius);
            return;
        }

        for (int i = 0; i < points.Count; i++) Gizmos.DrawLine(points[i].position, points[(i + 1) % points.Count].position);
    }
}