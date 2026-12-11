using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

// Walks an NPC between waypoints, around obstacles if it has a NavMeshAgent, otherwise in straight lines
[AddComponentMenu("Game/NPC/NPC Patrol")]
public class NPCPatrol : MonoBehaviour
{
    public enum PatrolMode
    {
        [InspectorName("Back And Forth  (A > B > A > B)")] PingPong,
        [InspectorName("Loop  (A > B > C > A)")] Loop,
        [InspectorName("Once  (A > B > C, then stop)")] Once
    }

    [Serializable]
    public class Waypoint
    {
        [DisplayAs("Spot")]
        public Transform point;

        [DisplayAs("Part Of Route")]
        public bool active = true;

        // Recorded once, so waypoints parented to the NPC don't move with it
        [NonSerialized]
        public Vector3 position;

        [NonSerialized]
        public bool cached;
    }

    [Serializable]
    public class Detour
    {
        [DisplayAs("When Going To")]
        public Transform stop;

        // Walked in order, without stopping, before the stop itself
        public List<Transform> passBy = new List<Transform>();

        // Off, it takes the detour every time it goes there
        [DisplayAs("Only The First Time")]
        public bool once = true;

        [NonSerialized]
        public bool used;
    }

    private const float MovingSpeedThreshold = 0.05f;
    private const float RetargetDistance = 0.75f;
    // WalkVia spots only need passing near, so the NPC rounds them instead of stopping dead on them
    private const float ViaPassDistance = 0.6f;
    private const float ViaSearchDistance = 2f;
    private const float StuckSpeedThreshold = 0.1f;
    private const float FlipDeadZone = 0.1f;
    // A new direction has to last this long before the sprite turns, so corners and bumps don't make it twitch
    private const float FlipHoldTime = 0.15f;

    private static readonly List<NPCPatrol> active = new List<NPCPatrol>();

    [Header("Route")]
    [SerializeField] private List<Waypoint> waypoints = new List<Waypoint>();

    [DisplayAs("Walk Pattern")]
    [SerializeField] private PatrolMode mode = PatrolMode.PingPong;

    [DisplayAs("Walk Speed", Min = 0f)]
    [SerializeField] private float walkSpeed = 1.5f;

    [Foldout("Waiting At Spots")]
    [DisplayAs("Wait At Each Spot (seconds)", HideIf = nameof(randomWait), Min = 0f)]
    [SerializeField] private float defaultWaitTime = 2f;

    [DisplayAs("Random Wait Time")]
    [SerializeField] private bool randomWait;

    [DisplayAs("Shortest Wait (seconds)", ShowIf = nameof(randomWait), Min = 0f)]
    [SerializeField] private float minRandomWait = 1f;

    [DisplayAs("Longest Wait (seconds)", ShowIf = nameof(randomWait), Min = 0f)]
    [SerializeField] private float maxRandomWait = 10f;

    // However it's sent there (any event, any script), heading to the stop goes past these spots first
    [Foldout("Detours")]
    [SerializeField] private List<Detour> detours = new List<Detour>();

    [Foldout("Stopping For The Player")]
    [DisplayAs("Stop When Player Is Close")]
    [SerializeField] private bool stopForPlayer = true;

    [DisplayAs("Stop Distance", ShowIf = nameof(stopForPlayer), Min = 0f)]
    [SerializeField] private float stopRange = 2f;

    [Foldout("Animation & Sprite")]
    [DisplayAs("Animator (optional)")]
    [SerializeField] private Animator animator;

    [DisplayAs("Walking Parameter Name")]
    [SerializeField] private string walkingBool = "IsWalking";

    [DisplayAs("Sprite (optional)")]
    [SerializeField] private SpriteRenderer sprite;

    [DisplayAs("Flip Sprite When Walking")]
    [SerializeField] private bool flipSpriteToWalkDirection = true;

    [DisplayAs("Artwork Faces Right", ShowIf = nameof(flipSpriteToWalkDirection))]
    [SerializeField] private bool spriteFacesRight = true;

    // Off, it keeps facing the way it last walked. On, it turns back to the art as drawn whenever it stops
    [DisplayAs("Face Forward When Stopped", ShowIf = nameof(flipSpriteToWalkDirection))]
    [SerializeField] private bool faceForwardWhenStopped;

    [Foldout("Movement (advanced)")]
    [DisplayAs("Start On First Spot")]
    [SerializeField] private bool startAtFirstPoint = true;

    [DisplayAs("Speed Up / Slow Down", Min = 0f)]
    [SerializeField] private float acceleration = 4f;

    [DisplayAs("Arrival Distance", Min = 0f)]
    [SerializeField] private float arriveDistance = 0.1f;

    [DisplayAs("Stay At Own Height")]
    [SerializeField] private bool keepHeight = true;

    [DisplayAs("Walk Around Obstacles (NavMesh)")]
    [SerializeField] private bool useNavMesh = true;

    [DisplayAs("Give Up After (seconds)", ShowIf = nameof(useNavMesh), Min = 0f)]
    [SerializeField] private float giveUpTime = 4f;

    [DisplayAs("Add Collider If Missing", ShowIf = nameof(useNavMesh))]
    [SerializeField] private bool addColliderIfMissing = true;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Player (optional)")]
    [SerializeField] private Transform player;

    private readonly List<Waypoint> route = new List<Waypoint>();
    private CharacterController controller;
    private NavMeshAgent agent;
    private Transform cameraTransform;
    private float flipTimer;
    private bool wasTurnedRound;

    private Waypoint target;
    private int routeIndex;
    private int pingPongStep = 1;
    private float waitTimer;
    private float speed;
    private float stuckTimer;
    private bool destinationSet;
    private bool hasStarted;
    private bool isFinished;
    private bool isStopped;
    private bool stopOnArrival;
    private Waypoint movingSpot;
    private readonly List<Waypoint> viaQueued = new List<Waypoint>();
    private readonly List<Waypoint> stopsAhead = new List<Waypoint>();
    private readonly List<Waypoint> viaUsed = new List<Waypoint>();
    private int viaUsedFrame = -1;
    private bool warping;

    private int walkingHash;
    private bool hasWalkingBool;

    // For things like the Settings tuning pages that adjust every patrol at once
    public static IReadOnlyList<NPCPatrol> Active => active;

    public bool IsWalking { get; private set; }
    public SpriteRenderer BodySprite => sprite;
    public bool IsStopped => isStopped;

    // Holds the NPC in place, e.g. during a conversation
    public bool Paused { get; set; }

    // Passed on to the NavMeshAgent too, so a speed change from an event applies straight away
    public float WalkSpeed
    {
        get => walkSpeed;
        set
        {
            walkSpeed = Mathf.Max(0f, value);
            if (agent != null) agent.speed = walkSpeed;
        }
    }

    // Higher turns corners tightly instead of drifting wide, e.g. for running
    public float Acceleration
    {
        get => acceleration;
        set
        {
            acceleration = Mathf.Max(0f, value);
            if (agent != null) agent.acceleration = acceleration;
        }
    }

    public bool UseRandomWait { get => randomWait; set => randomWait = value; }
    public float WaitTime { get => defaultWaitTime; set => defaultWaitTime = Mathf.Max(0f, value); }
    public float ShortestWait { get => minRandomWait; set => minRandomWait = Mathf.Max(0f, value); }
    public float LongestWait { get => maxRandomWait; set => maxRandomWait = Mathf.Max(0f, value); }
    public bool StopForPlayer { get => stopForPlayer; set => stopForPlayer = value; }
    public float StopRange { get => stopRange; set => stopRange = Mathf.Max(0f, value); }

    private bool UsingAgent => agent != null && agent.enabled && agent.isOnNavMesh;

    private void OnEnable()
    {
        if (!active.Contains(this)) active.Add(this);
    }

    private void OnDisable() => active.Remove(this);

    private void Start()
    {
        TryGetComponent(out controller);
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();

        if (player == null)
        {
            var firstPerson = FindAnyObjectByType<FirstPersonController>();
            if (firstPerson != null) player = firstPerson.transform;
        }

        ConfigureAgent();
        CacheWalkingParameter();

        foreach (Waypoint waypoint in waypoints) CachePosition(waypoint);

        hasStarted = true;
        BuildRoute();

        if (route.Count == 0 || !startAtFirstPoint) return;

        Teleport(UsingAgent ? route[0].position : Flatten(route[0].position));
        routeIndex = 0;
        waitTimer = NextWaitTime();
        Advance();
    }

    private void Update()
    {
        if (faceForwardWhenStopped && !IsWalking) FaceForward();

        bool hasDestination = target != null && !isFinished && (route.Count > 0 || stopOnArrival);
        if (isStopped || !hasDestination)
        {
            SetWalking(false);
            return;
        }

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            speed = 0f;
            SetWalking(false);
            return;
        }

        if (UsingAgent) UpdateWithAgent();
        else UpdateStraightLine();
    }

    // A waypoint that isn't in the list yet goes on the end of the route
    public void AddWaypoint(Transform point)
    {
        if (point == null) return;

        Waypoint waypoint = FindWaypoint(point);
        if (waypoint == null)
        {
            waypoint = new Waypoint { point = point };
            waypoints.Add(waypoint);
        }

        waypoint.active = true;
        if (hasStarted) CachePosition(waypoint);
        BuildRoute();
    }

    // Keeps its place in the list so AddWaypoint can bring it back
    public void RemoveWaypoint(Transform point)
    {
        Waypoint waypoint = FindWaypoint(point);
        if (waypoint == null) return;

        waypoint.active = false;
        BuildRoute();
    }

    public void ToggleWaypoint(Transform point)
    {
        Waypoint waypoint = FindWaypoint(point);
        if (waypoint != null && waypoint.active) RemoveWaypoint(point);
        else AddWaypoint(point);
    }

    public void StopPatrol()
    {
        ClearVia();
        isStopped = true;
        stopOnArrival = false;
        waitTimer = 0f;
        speed = 0f;
        StopAgent();
        SetWalking(false);
    }

    // Walks there and stays until ResumePatrol
    public void StopAtWaypoint(Transform point)
    {
        if (point == null)
        {
            StopPatrol();
            return;
        }

        Waypoint waypoint = FindWaypoint(point) ?? new Waypoint { point = point };
        waypoint.position = point.position;
        waypoint.cached = true;

        // Asked again for the stop it's already heading to, e.g. by a second event: keeps any WalkVia spots on the way
        bool sameStop = !isStopped && stopOnArrival && stopsAhead.Count > 0 && stopsAhead[stopsAhead.Count - 1].point == point;
        if (sameStop && viaQueued.Count == 0) return;

        // Another Stop At Waypoint in the same event as the WalkVia: the spots still come first
        if (viaQueued.Count == 0 && viaUsedFrame == Time.frameCount) viaQueued.AddRange(viaUsed);
        if (viaQueued.Count == 0 && !warping) QueueDetour(point);

        // Any spots queued with WalkVia come first, then this one
        stopsAhead.Clear();
        if (viaQueued.Count > 0)
        {
            viaUsed.Clear();
            viaUsed.AddRange(viaQueued);
            viaUsedFrame = Time.frameCount;

            target = viaQueued[0];
            for (int i = 1; i < viaQueued.Count; i++) stopsAhead.Add(viaQueued[i]);
            stopsAhead.Add(waypoint);
            viaQueued.Clear();
        }
        else target = waypoint;

        isStopped = false;
        stopOnArrival = true;
        isFinished = false;
        waitTimer = 0f;
        StopAgent();
    }

    // Moves there at once and stays until ResumePatrol, e.g. while the lights are out
    public void WarpTo(Transform point)
    {
        if (point == null) return;

        ClearVia();
        Teleport(UsingAgent ? point.position : Flatten(point.position));
        warping = true;
        StopAtWaypoint(point);
        warping = false;
    }

    // Skips the rest of a walk to a stopping spot, e.g. when testing jumps straight to a chapter
    public void ArriveNow()
    {
        if (target == null || isStopped || !stopOnArrival) return;

        if (stopsAhead.Count > 0) target = stopsAhead[stopsAhead.Count - 1];
        stopsAhead.Clear();
        Vector3 spot = target.cached || target.point == null ? target.position : target.point.position;
        Teleport(UsingAgent ? spot : Flatten(spot));
    }

    // Walks toward a spot that can keep moving, e.g. near the player, and stands there on arrival.
    // Small changes are ignored so the NPC isn't constantly re-planning
    public void WalkTowards(Vector3 position)
    {
        if (movingSpot == null) movingSpot = new Waypoint { cached = true };

        float retarget = RetargetDistance * RetargetDistance;
        bool sameSpot = target == movingSpot && (movingSpot.position - position).sqrMagnitude < retarget;
        if (sameSpot && !isStopped) return;

        Vector3 gap = position - transform.position;
        gap.y = 0f;
        if (isStopped && gap.sqrMagnitude < retarget) return;

        ClearVia();
        movingSpot.position = position;
        target = movingSpot;
        isStopped = false;
        stopOnArrival = true;
        isFinished = false;
        waitTimer = 0f;
        destinationSet = false;
    }

    // Passes by this spot on the way to the next Stop At Waypoint, e.g. to steer round furniture. Call it just before
    // Stop At Waypoint in the same event (several in a row are walked in order), or while already heading to a stop
    public void WalkVia(Transform point)
    {
        if (point == null) return;

        var via = new Waypoint { point = point, position = OnNavMesh(point.position), cached = true };
        bool headingToStop = target != null && stopOnArrival && !isStopped;
        if (!headingToStop)
        {
            viaQueued.Add(via);
            return;
        }

        // Remembered, in case a later entry in the same event sends it to another stop
        if (viaUsedFrame != Time.frameCount) viaUsed.Clear();
        viaUsed.Add(via);
        viaUsedFrame = Time.frameCount;

        if (stopsAhead.Count == 0)
        {
            stopsAhead.Add(target);
            target = via;
            StopAgent();
        }
        else stopsAhead.Insert(stopsAhead.Count - 1, via);
    }

    public void ResumePatrol()
    {
        ClearVia();
        isStopped = false;
        stopOnArrival = false;
        target = null;
        routeIndex = 0;
        BuildRoute();
    }

    private float ArriveDistanceNow => stopsAhead.Count > 0 ? Mathf.Max(arriveDistance, ViaPassDistance) : arriveDistance;

    private void QueueDetour(Transform stop)
    {
        foreach (Detour detour in detours)
        {
            if (detour == null || detour.stop != stop || (detour.once && detour.used)) continue;

            detour.used = true;
            foreach (Transform spot in detour.passBy)
            {
                if (spot != null) viaQueued.Add(new Waypoint { point = spot, position = OnNavMesh(spot.position), cached = true });
            }
            return;
        }
    }

    // A spot a little above the floor or inside a rug still counts, instead of being skipped as unreachable
    private Vector3 OnNavMesh(Vector3 position)
    {
        if (UsingAgent && NavMesh.SamplePosition(position, out NavMeshHit hit, ViaSearchDistance, NavMesh.AllAreas)) return hit.position;
        return position;
    }

    private void ClearVia()
    {
        viaQueued.Clear();
        stopsAhead.Clear();
    }

    private void ConfigureAgent()
    {
        if (!useNavMesh || !TryGetComponent(out agent)) return;

        agent.speed = walkSpeed;
        agent.acceleration = acceleration;
        agent.stoppingDistance = 0f;
        agent.autoBraking = true;
        agent.updateRotation = false;

        // Without a collider the player can't aim at the NPC to talk
        if (addColliderIfMissing && GetComponentInChildren<Collider>() == null)
        {
            var capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = agent.radius;
            capsule.height = agent.height;
            capsule.center = new Vector3(0f, agent.height * 0.5f - agent.baseOffset, 0f);
        }
    }

    // Retried until the Animator is ready: one on a child object may not have set itself up yet when this first runs
    private void CacheWalkingParameter()
    {
        if (hasWalkingBool) return;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(walkingBool)) return;

        walkingHash = Animator.StringToHash(walkingBool);
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash != walkingHash || parameter.type != AnimatorControllerParameterType.Bool) continue;

            hasWalkingBool = true;
            animator.SetBool(walkingHash, IsWalking);
            break;
        }
    }

    private Waypoint FindWaypoint(Transform point)
    {
        foreach (Waypoint waypoint in waypoints)
        {
            if (waypoint != null && waypoint.point == point) return waypoint;
        }

        return null;
    }

    private static void CachePosition(Waypoint waypoint)
    {
        if (waypoint == null || waypoint.point == null || waypoint.cached) return;

        waypoint.position = waypoint.point.position;
        waypoint.cached = true;
    }

    private void BuildRoute()
    {
        if (!hasStarted) return;

        Waypoint previousTarget = target;
        int previousIndex = routeIndex;

        route.Clear();
        foreach (Waypoint waypoint in waypoints)
        {
            if (waypoint != null && waypoint.active && waypoint.point != null && waypoint.cached) route.Add(waypoint);
        }

        // While stopped, keep the new route for later but don't redirect
        if (isStopped || stopOnArrival) return;

        if (route.Count == 0)
        {
            target = null;
            isFinished = true;
            StopAgent();
            return;
        }

        if (mode != PatrolMode.Once) isFinished = false;

        int keptIndex = previousTarget != null ? route.IndexOf(previousTarget) : -1;
        if (keptIndex >= 0)
        {
            routeIndex = keptIndex;
        }
        else
        {
            // Its target was removed, so head for whatever now sits in that slot
            routeIndex = Mathf.Clamp(previousIndex, 0, route.Count - 1);
            destinationSet = false;
            if (waitTimer <= 0f) StopAgent();
        }

        if (mode == PatrolMode.PingPong)
        {
            if (routeIndex >= route.Count - 1) pingPongStep = -1;
            else if (routeIndex <= 0) pingPongStep = 1;
        }

        target = route[routeIndex];
    }

    private float NextWaitTime()
    {
        if (!randomWait) return defaultWaitTime;
        return Random.Range(Mathf.Min(minRandomWait, maxRandomWait), Mathf.Max(minRandomWait, maxRandomWait));
    }

    private void Arrive()
    {
        // Passing a WalkVia spot: straight on to the next, keeping up speed
        if (stopOnArrival && stopsAhead.Count > 0)
        {
            target = stopsAhead[0];
            stopsAhead.RemoveAt(0);
            destinationSet = false;
            stuckTimer = 0f;
            return;
        }

        speed = 0f;
        stuckTimer = 0f;
        StopAgent();

        if (stopOnArrival)
        {
            stopOnArrival = false;
            isStopped = true;
            SetWalking(false);
            return;
        }

        waitTimer = NextWaitTime();
        Advance();
    }

    private void Advance()
    {
        int count = route.Count;
        if (count < 2)
        {
            isFinished = true;
            return;
        }

        switch (mode)
        {
            case PatrolMode.Loop:
                routeIndex = (routeIndex + 1) % count;
                break;

            case PatrolMode.PingPong:
                int next = routeIndex + pingPongStep;
                if (next >= count || next < 0) pingPongStep = -pingPongStep;
                routeIndex += pingPongStep;
                break;

            case PatrolMode.Once:
                if (routeIndex >= count - 1) isFinished = true;
                else routeIndex++;
                break;
        }

        target = route[routeIndex];
        destinationSet = false;
    }

    private void UpdateWithAgent()
    {
        if (!destinationSet)
        {
            agent.SetDestination(target.position);
            destinationSet = true;
            stuckTimer = 0f;
        }

        bool blocked = Paused || IsPlayerNearby();
        agent.isStopped = blocked;
        agent.autoBraking = stopsAhead.Count == 0;
        agent.speed = walkSpeed;
        agent.acceleration = acceleration;

        // An unreachable point is skipped; a partial path counts as arriving
        if (!agent.pathPending && (agent.pathStatus == NavMeshPathStatus.PathInvalid || agent.remainingDistance <= ArriveDistanceNow))
        {
            Arrive();
            return;
        }

        Vector3 velocity = agent.velocity;
        velocity.y = 0f;
        float currentSpeed = velocity.magnitude;
        bool moving = currentSpeed > MovingSpeedThreshold;
        bool justStarted = moving && !IsWalking;

        SetWalking(moving);
        if (moving)
        {
            // Where it's heading, not where it's being pushed this frame
            Vector3 heading = agent.desiredVelocity;
            heading.y = 0f;
            UpdateSpriteFlip(heading.sqrMagnitude > 0.0001f ? heading.normalized : velocity / currentSpeed, justStarted);
        }

        // Not blocked but not moving, so give up on this point
        if (!blocked && !agent.pathPending && currentSpeed < StuckSpeedThreshold)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= giveUpTime) Arrive();
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    private void UpdateStraightLine()
    {
        Vector3 toTarget = Flatten(target.position) - transform.position;
        if (keepHeight) toTarget.y = 0f;
        float distance = toTarget.magnitude;

        if (distance <= ArriveDistanceNow)
        {
            Arrive();
            return;
        }

        float desiredSpeed = Paused || IsPlayerNearby() ? 0f : walkSpeed;
        if (stopsAhead.Count == 0) desiredSpeed = Mathf.Min(desiredSpeed, Mathf.Sqrt(2f * acceleration * distance));
        speed = Mathf.MoveTowards(speed, desiredSpeed, acceleration * Time.deltaTime);

        Vector3 direction = toTarget / distance;
        Vector3 delta = direction * Mathf.Min(speed * Time.deltaTime, distance);

        if (controller != null && controller.enabled) controller.Move(delta);
        else transform.position += delta;

        bool moving = speed > MovingSpeedThreshold;
        bool justStarted = moving && !IsWalking;
        SetWalking(moving);
        if (moving) UpdateSpriteFlip(direction, justStarted);
    }

    private void StopAgent()
    {
        destinationSet = false;
        if (UsingAgent) agent.ResetPath();
    }

    private void Teleport(Vector3 position)
    {
        if (UsingAgent)
        {
            agent.Warp(position);
            return;
        }

        // A CharacterController ignores position changes unless it's briefly turned off
        bool hadController = controller != null && controller.enabled;
        if (hadController) controller.enabled = false;
        transform.position = position;
        if (hadController) controller.enabled = true;
    }

    private bool IsPlayerNearby()
    {
        if (!stopForPlayer || player == null) return false;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        return toPlayer.sqrMagnitude <= stopRange * stopRange;
    }

    private Vector3 Flatten(Vector3 point)
    {
        if (keepHeight) point.y = transform.position.y;
        return point;
    }

    private void SetWalking(bool walking)
    {
        if (!hasWalkingBool) CacheWalkingParameter();
        if (walking == IsWalking) return;

        IsWalking = walking;
        if (hasWalkingBool) animator.SetBool(walkingHash, walking);
    }

    // Back to the art as drawn. Seen from behind (NPC Face Player turned them round) that needs the flip on
    private void FaceForward()
    {
        if (sprite == null) return;

        if (cameraTransform == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            cameraTransform = cam.transform;
        }

        Vector3 facing = transform.forward;
        facing.y = 0f;
        Vector3 looking = cameraTransform.forward;
        looking.y = 0f;
        bool turnedRound = Vector3.Dot(facing, looking) < 0f;
        if (sprite.flipX != turnedRound) sprite.flipX = turnedRound;
    }

    // Left or right as the player sees it. Turns straight away when they set off, and only waits on changes mid-walk
    private void UpdateSpriteFlip(Vector3 direction, bool instant)
    {
        if (!flipSpriteToWalkDirection || sprite == null) return;

        if (cameraTransform == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            cameraTransform = cam.transform;
        }

        float side = Vector3.Dot(direction, cameraTransform.right);
        if (Mathf.Abs(side) < FlipDeadZone)
        {
            flipTimer = 0f;
            return;
        }

        // NPC Face Player sometimes turns them the other way round to reach the camera sooner, and from that side
        // the sprite is seen mirrored, so the flip has to swap too. That swap happens straight away
        Vector3 facing = transform.forward;
        facing.y = 0f;
        Vector3 looking = cameraTransform.forward;
        looking.y = 0f;
        bool turnedRound = Vector3.Dot(facing, looking) < 0f;
        if (turnedRound != wasTurnedRound) instant = true;
        wasTurnedRound = turnedRound;

        bool wantFlip = (spriteFacesRight ? side < 0f : side > 0f) != turnedRound;
        if (wantFlip == sprite.flipX)
        {
            flipTimer = 0f;
            return;
        }

        flipTimer += Time.deltaTime;
        if (!instant && flipTimer < FlipHoldTime) return;

        flipTimer = 0f;
        sprite.flipX = wantFlip;
    }

    // Green: route. Cyan: NavMesh path. Magenta: a trip to a stop, through any WalkVia spots. Orange: player stop range
    private void OnDrawGizmosSelected()
    {
        DrawRouteGizmos();
        DrawTripGizmos();

        if (UnityEngine.Application.isPlaying && UsingAgent && agent.hasPath)
        {
            Gizmos.color = Color.cyan;
            Vector3[] corners = agent.path.corners;
            for (int i = 1; i < corners.Length; i++) Gizmos.DrawLine(corners[i - 1], corners[i]);
        }

        if (stopForPlayer)
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, stopRange);
        }
    }

    private void DrawTripGizmos()
    {
        if (!UnityEngine.Application.isPlaying || target == null || isStopped || !stopOnArrival) return;

        Gizmos.color = Color.magenta;
        Vector3 previous = transform.position;
        Gizmos.DrawLine(previous, target.position);
        Gizmos.DrawWireSphere(target.position, 0.2f);
        previous = target.position;

        foreach (Waypoint spot in stopsAhead)
        {
            Gizmos.DrawLine(previous, spot.position);
            Gizmos.DrawWireSphere(spot.position, 0.2f);
            previous = spot.position;
        }
    }

    private void DrawRouteGizmos()
    {
        const float pointRadius = 0.15f;
        var activeColor = new Color(0.3f, 1f, 0.5f);
        var inactiveColor = new Color(0.3f, 1f, 0.5f, 0.25f);

        Vector3 first = Vector3.zero;
        Vector3 previous = Vector3.zero;
        int activeCount = 0;

        foreach (Waypoint waypoint in waypoints)
        {
            if (waypoint == null || waypoint.point == null) continue;

            Vector3 position = UnityEngine.Application.isPlaying && waypoint.cached ? waypoint.position : waypoint.point.position;

            Gizmos.color = waypoint.active ? activeColor : inactiveColor;
            Gizmos.DrawWireSphere(position, pointRadius);
            if (!waypoint.active) continue;

            if (activeCount == 0) first = position;
            else Gizmos.DrawLine(previous, position);

            previous = position;
            activeCount++;
        }

        if (mode == PatrolMode.Loop && activeCount > 2)
        {
            Gizmos.color = activeColor;
            Gizmos.DrawLine(previous, first);
        }
    }
}