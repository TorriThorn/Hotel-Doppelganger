using UnityEngine;

// Sound for a Floating Bottle on the same object. The sound comes from the bottle itself, so it gets louder as
// the player walks up to it and fades away as they walk off:
//   Floating Sound plays on repeat while the bottle is drifting around, e.g. an eerie hum or a creepy whisper
//   Land Sound (optional) plays once when it drops and hits the floor, e.g. glass clinking
// It doesn't change the Floating Bottle script itself, so it can't clash with anyone else's work on it
[AddComponentMenu("Game/Audio/Floating Bottle Sound")]
[RequireComponent(typeof(FloatingBottle))]
public class FloatingBottleSound : MonoBehaviour
{
    [Header("While Floating")]
    [DisplayAs("Floating Sound")]
    [SerializeField] private AudioClip floatingSound;

    [DisplayAs("Floating Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float floatingVolume = 0.8f;

    [Header("Landing")]
    [DisplayAs("Land Sound (optional)")]
    [SerializeField] private AudioClip landSound;

    [DisplayAs("Land Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float landVolume = 1f;

    // The player hears it at full volume this close, then it fades out
    [Header("Hearing")]
    [DisplayAs("Full Volume Within (meters)", Min = 0.1f)]
    [SerializeField] private float fullVolumeDistance = 2f;

    // Further away than this, it can't be heard at all
    [DisplayAs("Silent Beyond (meters)", Min = 0.2f)]
    [SerializeField] private float silentDistance = 12f;

    // How quickly the floating sound fades in when it starts and out when it stops
    [DisplayAs("Fade Time (seconds)", Min = 0f)]
    [SerializeField] private float fadeTime = 0.5f;

    private FloatingBottle bottle;
    private AudioSource loopAudio;
    private AudioSource landAudio;
    private bool wasFloating;

    private void Awake()
    {
        bottle = GetComponent<FloatingBottle>();
        loopAudio = MakeSource(true);
        landAudio = MakeSource(false);
    }

    // 3D, on the bottle, so it moves with it and gets quieter with distance
    private AudioSource MakeSource(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = fullVolumeDistance;
        source.maxDistance = Mathf.Max(fullVolumeDistance + 0.1f, silentDistance);
        source.dopplerLevel = 0f;
        return source;
    }

    private void Update()
    {
        bool floating = bottle.IsFloating;

        if (floating && !wasFloating && floatingSound != null)
        {
            loopAudio.clip = floatingSound;
            loopAudio.volume = 0f;
            loopAudio.Play();
        }
        if (!floating && wasFloating && landSound != null) landAudio.PlayOneShot(landSound, landVolume);
        wasFloating = floating;

        // Fade in while floating, fade out once it has landed
        if (loopAudio.isPlaying)
        {
            float target = floating ? floatingVolume : 0f;
            float step = fadeTime > 0f ? floatingVolume * Time.deltaTime / fadeTime : 1f;
            loopAudio.volume = Mathf.MoveTowards(loopAudio.volume, target, step);
            if (!floating && loopAudio.volume <= 0f) loopAudio.Stop();
        }
    }
}
