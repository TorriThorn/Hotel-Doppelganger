using System.Collections;
using UnityEngine;

// The game's background music. Put it on the Audio manager object in the scene and fill in the two slots:
//   Menu & Intro Music plays from the very start, under the main menu and the intro cutscene
//   Game Music fades in once the intro is over and loops while the player explores the hotel
// Other scripts or UnityEvents can call PlayMusic, PlayGameMusic, StopMusic or SetVolume, e.g. for a chase
[AddComponentMenu("Game/Audio/Audio Manager")]
public class Audiomanager : MonoBehaviour
{
    [Header("Music")]
    [DisplayAs("Menu & Intro Music")]
    [SerializeField] private AudioClip menuMusic;

    [DisplayAs("Game Music")]
    [SerializeField] private AudioClip gameMusic;

    [DisplayAs("Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float volume = 0.4f;

    // Plays once as the intro ends and the player takes control, e.g. a door creak or a low hit
    [Header("Game Start")]
    [DisplayAs("Game Start Sound (optional)")]
    [SerializeField] private AudioClip gameStartSound;

    [DisplayAs("Game Start Sound Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float gameStartVolume = 1f;

    // How long the music takes to fade in or out, so it never starts or stops with a jolt
    [DisplayAs("Fade Time (seconds)", Min = 0f)]
    [SerializeField] private float fadeTime = 2f;

    private AudioSource source;
    private AudioSource effects;
    private Coroutine fading;
    private bool introWasPlaying;

    // So any script can reach it with Audiomanager.Instance
    public static Audiomanager Instance { get; private set; }

    // For the Settings menu's Music Volume
    public float Volume => volume;

    private void Awake()
    {
        Instance = this;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f; // 2D, so it sounds the same wherever the player is
        source.volume = 0f;

        effects = gameObject.AddComponent<AudioSource>();
        effects.playOnAwake = false;
        effects.spatialBlend = 0f;
    }

    private void Start()
    {
        if (menuMusic != null) PlayMusic(menuMusic);
        else PlayGameMusic();
    }

    // Notices the intro cutscene ending and swaps to the game music
    private void Update()
    {
        bool introPlaying = IntroCutscene.IsPlaying;
        if (introWasPlaying && !introPlaying)
        {
            PlayGameMusic();
            if (gameStartSound != null) effects.PlayOneShot(gameStartSound, gameStartVolume);
        }
        introWasPlaying = introPlaying;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // For the intro's On Finished too, so skipping straight to the game still swaps the music
    public void PlayGameMusic()
    {
        if (gameMusic != null) PlayMusic(gameMusic);
    }

    // Swaps to another track, fading out the old one first
    public void PlayMusic(AudioClip clip)
    {
        if (clip == null) return;
        StartFade(FadeToClip(clip));
    }

    public void StopMusic()
    {
        StartFade(FadeTo(0f, true));
    }

    // For UnityEvents, e.g. turning the music down during a tense moment
    public void SetVolume(float newVolume)
    {
        volume = Mathf.Clamp01(newVolume);
        if (source.isPlaying) StartFade(FadeTo(volume, false));
    }

    private void StartFade(IEnumerator routine)
    {
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(routine);
    }

    private IEnumerator FadeToClip(AudioClip clip)
    {
        if (source.isPlaying && source.clip != clip) yield return FadeTo(0f, true);

        if (source.clip != clip || !source.isPlaying)
        {
            source.clip = clip;
            source.Play();
        }
        yield return FadeTo(volume, false);
    }

    private IEnumerator FadeTo(float target, bool stopAfter)
    {
        float start = source.volume;
        // Unscaled time, because the intro cutscene pauses the game and would freeze the fade
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            source.volume = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }
        source.volume = target;
        if (stopAfter) source.Stop();
    }
}