using System.Collections;
using UnityEngine;

// Plays a sound when the Light Flicker on the same object starts flickering.
// Add it next to a Light Flicker, drag in the sound, and set Wait Before Playing to the same number as the
// Light Flicker's "Wait Before Flickering", so the sound and the lights start together.
// It doesn't change the Light Flicker script itself, so it can't clash with anyone else's work on it
[AddComponentMenu("Game/Audio/Light Flicker Sound")]
[RequireComponent(typeof(LightFlicker))]
public class LightFlickerSound : MonoBehaviour
{
    [DisplayAs("Sound")]
    [SerializeField] private AudioClip sound;

    [DisplayAs("Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float volume = 1f;

    // Match the Light Flicker's "Wait Before Flickering"
    [DisplayAs("Wait Before Playing (seconds)", Min = 0f)]
    [SerializeField] private float delay;

    // On, the sound cuts off when the lights come back. Off, it plays to the end
    [DisplayAs("Stop When Flicker Ends")]
    [SerializeField] private bool stopWhenDone;

    private LightFlicker flicker;
    private AudioSource source;
    private bool wasRunning;

    private void Awake()
    {
        flicker = GetComponent<LightFlicker>();

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D, the whole room flickers so it's heard everywhere
    }

    private void Update()
    {
        bool running = flicker.IsRunning;

        if (running && !wasRunning && sound != null) StartCoroutine(PlayAfterDelay());
        if (!running && wasRunning && stopWhenDone) source.Stop();

        wasRunning = running;
    }

    private IEnumerator PlayAfterDelay()
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (!flicker.IsRunning) yield break;

        source.clip = sound;
        source.volume = volume;
        source.Play();
    }
}
