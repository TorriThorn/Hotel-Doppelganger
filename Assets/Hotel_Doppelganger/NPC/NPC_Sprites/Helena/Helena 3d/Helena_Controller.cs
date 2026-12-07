using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Put this on the 3D Helena model (the same object that has the Animator).
// - Turns Helena to face the player when the player is nearby.
// - Plays the Talking animation when the player LEFT-CLICKS on her (or presses I) while close.
// - Other scripts (like the dialogue system) can call StartTalking() / StopTalking().
public class HelenaAnimator : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Drag Salem_Player here. If left empty, it looks for an object named Salem_Player.")]
    public Transform player;

    [Header("Facing the player")]
    [Tooltip("How close the player must be before Helena turns to face them.")]
    public float lookDistance = 6f;
    [Tooltip("How fast she turns.")]
    public float turnSpeed = 4f;

    [Header("Talking")]
    [Tooltip("How close the player must be for a click (or I) to start the talk animation.")]
    public float talkDistance = 4f;
    [Tooltip("How directly the camera must point at Helena for a click to count (degrees). Bigger = easier.")]
    public float aimAngle = 20f;
    [Tooltip("Seconds the talk animation plays before going back to idle (0 = until player walks away).")]
    public float talkDuration = 6f;

    [Header("Testing")]
    [Tooltip("Prints a message in the Console every time you click, to help fix problems.")]
    public bool showDebugMessages = true;

    private Animator animator;
    private float talkTimer;
    private bool isTalking;

    void Start()
    {
        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        // Keep animating even if the dialogue pauses the game (Time.timeScale = 0).
        if (animator != null) animator.updateMode = AnimatorUpdateMode.UnscaledTime;

        // Always start the game standing idle, never talking.
        StopTalking();

        if (player == null)
        {
            GameObject found = GameObject.Find("Salem_Player");
            if (found != null) player = found.transform;
            else Debug.LogWarning("HelenaAnimator: drag the player into the Player slot.");
        }
    }

    void Update()
    {
        if (player == null) return;

        float distance = FlatDistance(transform.position, player.position);

        // 1. Face the player (turn left/right only, never tilt).
        if (distance < lookDistance)
        {
            Vector3 direction = player.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.unscaledDeltaTime);
            }
        }

        // 2. Click on her (or press I) while close to start talking.
        bool clicked = ClickPressed();
        if (clicked && showDebugMessages)
        {
            Debug.Log("Helena: click detected. Distance = " + distance.ToString("0.0") +
                      " (needs < " + talkDistance + "), aim angle = " + AimAngleNow().ToString("0") +
                      " (needs < " + aimAngle + ")");
        }

        if (distance < talkDistance)
        {
            if (KeyPressed() || (clicked && AimAngleNow() < aimAngle))
            {
                StartTalking();
            }
        }

        // 3. Stop talking when time runs out or the player walks away.
        if (isTalking)
        {
            if (talkDuration > 0f)
            {
                talkTimer -= Time.unscaledDeltaTime;
                if (talkTimer <= 0f) StopTalking();
            }
            if (distance > lookDistance) StopTalking();
        }
    }

    // How far (in degrees) the player's camera is pointing away from Helena. 0 = crosshair right on her.
    float AimAngleNow()
    {
        Camera cam = Camera.main;
        if (cam == null) return 0f; // no camera tagged MainCamera: allow the click anyway

        // Aim at her chest, not her feet.
        Vector3 helenaChest = transform.position + Vector3.up * 1.6f;
        Vector3 toHelena = helenaChest - cam.transform.position;
        return Vector3.Angle(cam.transform.forward, toHelena);
    }

    float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    bool ClickPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    bool KeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.I);
#endif
    }

    public void StartTalking()
    {
        isTalking = true;
        talkTimer = talkDuration;
        //if (showDebugMessages) 
            Debug.Log("Helena: StartTalking - talk animation should play now.");
        if (animator != null) animator.SetBool("IsTalking", true);
    }

    public void StopTalking()
    {
        isTalking = false;
        if (animator != null) animator.SetBool("IsTalking", false);
    }
}