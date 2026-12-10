using System.Collections.Generic;
using UnityEngine;

// Footstep sounds for the player. Put it on Salem_Player (the object with the Character Controller) and drag in a
// few single footstep sounds, or one long Walking Loop: it picks one at random each step and nudges the pitch, so walking never sounds like the same
// clip on repeat. Steps come faster when sprinting, and stop when standing still, in the air or in a conversation.
// It doesn't change the player's movement script, so it can't clash with anyone else's work on it
[AddComponentMenu("Game/Audio/Player Footsteps")]
[RequireComponent(typeof(CharacterController))]
public class PlayerFootsteps : MonoBehaviour
{
    [Header("Sounds")]
    // Two to four different steps sound most natural
    [DisplayAs("Footstep Sounds")]
    [SerializeField] private List<AudioClip> steps = new List<AudioClip>();

    // Or one long recording of walking instead of single steps: it loops while Salem moves and pauses when he
    // stops, and plays a little faster while sprinting. Used in place of the Footstep Sounds when filled in
    [DisplayAs("Walking Loop (optional)")]
    [SerializeField] private AudioClip walkingLoop;

    [DisplayAs("Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float volume = 0.5f;

    // How much each step's pitch can drift up or down, so no two sound exactly alike
    [DisplayAs("Pitch Variation", Min = 0f, Max = 0.5f)]
    [SerializeField] private float pitchVariation = 0.08f;

    [Header("Timing")]
    [DisplayAs("Seconds Between Steps (walking)", Min = 0.1f)]
    [SerializeField] private float walkInterval = 0.5f;

    [DisplayAs("Seconds Between Steps (sprinting)", Min = 0.1f)]
    [SerializeField] private float sprintInterval = 0.33f;

    // Moving faster than this counts as sprinting
    [DisplayAs("Sprint Above (meters per second)", Min = 0f)]
    [SerializeField] private float sprintSpeed = 6.5f;

    // Slower than this counts as standing still, so tiny nudges don't make a step
    [DisplayAs("Silent Below (meters per second)", Min = 0f)]
    [SerializeField] private float minSpeed = 0.5f;

    private CharacterController controller;
    private AudioSource source;
    private AudioSource loopSource;
    private float timer;
    private float lastGrounded;
    private int lastStep = -1;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D, they're the player's own feet

        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.playOnAwake = false;
        loopSource.spatialBlend = 0f;
        loopSource.loop = true;
    }

    private void Update()
    {
        Vector3 velocity = controller.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;

        // Grounded can flicker for a frame on slopes and stairs, so count a moment ago as still on the floor
        if (controller.isGrounded) lastGrounded = Time.time;
        bool onFloor = Time.time - lastGrounded < 0.2f;

        if (walkingLoop != null)
        {
            UpdateLoop(onFloor && speed >= minSpeed && Time.timeScale > 0f, speed);
            return;
        }

        if (steps.Count == 0 || Time.timeScale == 0f) return;

        if (!onFloor || speed < minSpeed)
        {
            // The first step lands soon after starting to move again
            timer = 0.1f;
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        PlayStep();
        timer = speed >= sprintSpeed ? sprintInterval : walkInterval;
    }

    // Keeps its place in the recording, so stopping and starting doesn't restart it from the top
    private void UpdateLoop(bool moving, float speed)
    {
        if (!moving)
        {
            if (loopSource.isPlaying) loopSource.Pause();
            return;
        }

        loopSource.volume = volume;
        loopSource.pitch = speed >= sprintSpeed ? 1.25f : 1f;
        if (loopSource.clip != walkingLoop)
        {
            loopSource.clip = walkingLoop;
            loopSource.Play();
        }
        else if (!loopSource.isPlaying) loopSource.UnPause();
    }

    private void PlayStep()
    {
        // A different clip from last time, when there's more than one
        int index = Random.Range(0, steps.Count);
        if (steps.Count > 1 && index == lastStep) index = (index + 1) % steps.Count;
        lastStep = index;

        if (steps[index] == null) return;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(steps[index], volume);
    }
}
