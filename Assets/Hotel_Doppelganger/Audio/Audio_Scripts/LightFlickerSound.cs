using System.Collections;
using UnityEngine;

// Sounds for the Light Flicker on the same object:
//   Flicker Sound plays when the lights start flickering
//   Power Off Sound plays the moment every light goes out
//   Power On Sound (optional) plays when the lights come back
//   Voice-Over (optional) plays as Salem's thought appears afterwards
// Set Wait Before Playing to the same number as the Light Flicker's "Wait Before Flickering", so the
// flicker sound and the lights start together.
// It doesn't change the Light Flicker script itself, so it can't clash with anyone else's work on it
[AddComponentMenu("Game/Audio/Light Flicker Sound")]
[RequireComponent(typeof(LightFlicker))]
public class LightFlickerSound : MonoBehaviour
{
    [Header("Flickering")]
    [DisplayAs("Flicker Sound")]
    [SerializeField] private AudioClip sound;

    [DisplayAs("Flicker Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float volume = 1f;

    // Match the Light Flicker's "Wait Before Flickering"
    [DisplayAs("Wait Before Playing (seconds)", Min = 0f)]
    [SerializeField] private float delay;

    [Header("Lights Out")]
    [DisplayAs("Power Off Sound (optional)")]
    [SerializeField] private AudioClip powerOffSound;

    [DisplayAs("Power Off Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float powerOffVolume = 1f;

    // On, the buzzing stops the moment the power cuts, which sounds more like a real outage
    [DisplayAs("Stop Flicker Sound When Power Goes Off")]
    [SerializeField] private bool stopAtPowerOff = true;

    [Header("Lights Back On")]
    [DisplayAs("Power On Sound (optional)")]
    [SerializeField] private AudioClip powerOnSound;

    [DisplayAs("Power On Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float powerOnVolume = 1f;

    // Salem saying his thought out loud, e.g. "It's going to be an interesting night."
    [Header("Salem's Voice-Over")]
    [DisplayAs("Voice-Over (optional)")]
    [SerializeField] private AudioClip voiceOver;

    [DisplayAs("Voice-Over Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float voiceVolume = 1f;

    // Match the Light Flicker's "Wait Before Salem Thinks", so the voice starts as the words appear
    [DisplayAs("Wait Before Voice-Over (seconds)", Min = 0f)]
    [SerializeField] private float voiceDelay = 1f;

    private LightFlicker flicker;
    private AudioSource flickerAudio;
    private AudioSource powerAudio;
    private bool wasRunning;

    private void Awake()
    {
        flicker = GetComponent<LightFlicker>();

        // 2D, the whole room flickers so it's heard everywhere
        flickerAudio = gameObject.AddComponent<AudioSource>();
        flickerAudio.playOnAwake = false;
        flickerAudio.spatialBlend = 0f;

        powerAudio = gameObject.AddComponent<AudioSource>();
        powerAudio.playOnAwake = false;
        powerAudio.spatialBlend = 0f;
    }

    // Listens to the Light Flicker's own events, so the sounds land exactly when the lights change
    private void OnEnable()
    {
        flicker.onDark.AddListener(PowerOff);
        flicker.onFinished.AddListener(Finished);
        flicker.onRestored.AddListener(PowerOn);
    }

    private void OnDisable()
    {
        flicker.onDark.RemoveListener(PowerOff);
        flicker.onFinished.RemoveListener(Finished);
        flicker.onRestored.RemoveListener(PowerOn);
    }

    private void Update()
    {
        bool running = flicker.IsRunning;
        if (running && !wasRunning && sound != null) StartCoroutine(PlayAfterDelay());
        wasRunning = running;
    }

    private IEnumerator PlayAfterDelay()
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (!flicker.IsRunning) yield break;

        flickerAudio.clip = sound;
        flickerAudio.volume = volume;
        flickerAudio.Play();
    }

    private void PowerOff()
    {
        if (stopAtPowerOff) flickerAudio.Stop();
        if (powerOffSound != null) powerAudio.PlayOneShot(powerOffSound, powerOffVolume);
    }

    // When the flicker ends the lights are either back on, or stay dim until something restores them
    private void Finished()
    {
        if (!flicker.IsDim) PowerOn();
        if (voiceOver != null) StartCoroutine(VoiceAfterDelay());
    }

    private IEnumerator VoiceAfterDelay()
    {
        if (voiceDelay > 0f) yield return new WaitForSeconds(voiceDelay);
        powerAudio.PlayOneShot(voiceOver, voiceVolume);
    }

    private void PowerOn()
    {
        if (powerOnSound != null) powerAudio.PlayOneShot(powerOnSound, powerOnVolume);
    }
}
