using System;
using System.Collections.Generic;
using UnityEngine;

// Everyone's talking voice. Put it on the Audio manager object and drag each character's voice clip in beside their
// name (or use "Fill In Voice Clips From Project" in the ⋮ menu). The voice plays while a line types out, in the
// dialogue box and the intro, and stops as soon as the words are all out. In overheard conversations it comes from
// the speaker, so it's quieter the further away the player is.
// Names are matched to whoever is speaking, capitals ignored, and part of a name is enough, e.g. "Chief" for "Police Chief"
[AddComponentMenu("Game/Audio/Character Voices")]
public class CharacterVoices : MonoBehaviour
{
    [Serializable]
    public class Voice
    {
        [DisplayAs("Name")]
        public string name;

        [DisplayAs("Voice Clip")]
        public AudioClip clip;

        // Louder or quieter than the others, on top of the overall Volume below. Can't go past full volume
        [DisplayAs("Volume", Min = 0f, Max = 1.5f)]
        public float volume = 1f;

        // Above 1 sounds higher, below 1 lower
        [DisplayAs("Pitch", Min = 0.5f, Max = 2f)]
        public float pitch = 1f;

        public Voice() { }

        public Voice(string name) => this.name = name;
    }

    [Header("Voices")]
    [SerializeField]
    private List<Voice> voices = new List<Voice>
    {
        new Voice("Salem"),
        new Voice("Police Chief"),
        new Voice("Helena"),
        new Voice("James"),
        new Voice("Carmela"),
        new Voice("Murray"),
        new Voice("Zain"),
        new Voice("Yaroslava")
    };

    [Header("Sound")]
    [DisplayAs("Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float volume = 0.7f;

    // How much each line's pitch can drift, so the same voice doesn't sound identical every time
    [DisplayAs("Pitch Variation", Min = 0f, Max = 0.3f)]
    [SerializeField] private float pitchVariation = 0.05f;

    // Off, each line plays the clip once from the start instead
    [DisplayAs("Repeat Until The Line Is Typed")]
    [SerializeField] private bool repeat = true;

    [Header("Overheard Conversations")]
    [DisplayAs("Overheard Volume", Min = 0f, Max = 1f)]
    [SerializeField] private float overheardVolume = 0.8f;

    public static CharacterVoices Instance { get; private set; }

    // Also set by the Settings menu's Voice Volume
    public float Volume { get => volume; set => volume = Mathf.Clamp01(value); }
    public float OverheardVolume => overheardVolume;
    public float PitchVariation => pitchVariation;
    public bool Repeats => repeat;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // The exact name first, then a name that's part of the other
    public Voice Find(string speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker)) return null;
        string key = speaker.Trim();

        foreach (Voice voice in voices)
        {
            if (voice != null && string.Equals(voice.name?.Trim(), key, StringComparison.OrdinalIgnoreCase)) return voice;
        }

        foreach (Voice voice in voices)
        {
            string name = voice?.name?.Trim();
            if (string.IsNullOrEmpty(name)) continue;
            if (key.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return voice;
        }
        return null;
    }

#if UNITY_EDITOR
    // Finds clips named like "Helena_Voice" for every name without a clip yet. Uses the last word, so "Police Chief" finds "Chief_Voice"
    [ContextMenu("Fill In Voice Clips From Project")]
    private void FillInClips()
    {
        UnityEditor.Undo.RecordObject(this, "Fill In Voice Clips");

        foreach (Voice voice in voices)
        {
            if (voice == null || voice.clip != null || string.IsNullOrWhiteSpace(voice.name)) continue;

            string[] words = voice.name.Trim().Split(' ');
            string fileName = words[words.Length - 1] + "_Voice";
            string[] found = UnityEditor.AssetDatabase.FindAssets(fileName + " t:AudioClip");
            if (found == null) continue;

            foreach (string guid in found)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (!System.IO.Path.GetFileNameWithoutExtension(path).EndsWith(fileName, StringComparison.OrdinalIgnoreCase)) continue;

                voice.clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                break;
            }
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}

// Plays one character's voice while their line is being said. Each text box owns one and tells it every frame who
// is talking, so the voice stops the moment the typing does, or when the game pauses the line
public sealed class VoicePlayer
{
    private const float FadeTime = 0.08f;

    private readonly AudioSource source;
    private readonly bool fromSpeaker;
    private int line = -1;
    private bool paused;

    // From Speaker, the sound sits in the world and gets quieter with distance; otherwise it's heard the same everywhere
    public VoicePlayer(UnityEngine.Component owner, bool fromSpeaker)
    {
        this.fromSpeaker = fromSpeaker;

        var holder = new GameObject("Voice");
        holder.transform.SetParent(owner.transform, false);
        source = holder.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = fromSpeaker ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
    }

    public Transform Transform => source.transform;

    public void SetHearing(float fullVolumeWithin, float silentBeyond)
    {
        source.minDistance = Mathf.Max(0.01f, fullVolumeWithin);
        source.maxDistance = Mathf.Max(source.minDistance + 0.1f, silentBeyond);
    }

    // Who is talking right now, or null for nobody. A new line number starts the voice afresh
    public void Talk(string speaker, int lineNumber)
    {
        CharacterVoices voices = CharacterVoices.Instance;
        CharacterVoices.Voice voice = voices != null ? voices.Find(speaker) : null;
        bool talking = voice != null && voice.clip != null;
        float loudness = voices == null ? 1f : fromSpeaker ? voices.Volume * voices.OverheardVolume : voices.Volume;
        if (voice != null) loudness = Mathf.Min(1f, loudness * voice.volume);

        if (talking && (lineNumber != line || source.clip != voice.clip)) Begin(voice, voices, lineNumber, loudness);
        else if (talking && paused)
        {
            source.UnPause();
            paused = false;
        }

        float goal = talking ? loudness : 0f;
        source.volume = Mathf.MoveTowards(source.volume, goal, loudness * Time.unscaledDeltaTime / FadeTime);

        if (!talking && !paused && source.isPlaying && source.volume <= 0f)
        {
            source.Pause();
            paused = true;
        }
    }

    // Cuts it off straight away, e.g. when the conversation is switched off
    public void Silence()
    {
        source.Stop();
        paused = false;
    }

    // Repeating voices start somewhere random in the clip, so lines don't all begin on the same sound
    private void Begin(CharacterVoices.Voice voice, CharacterVoices voices, int lineNumber, float loudness)
    {
        line = lineNumber;
        paused = false;

        source.Stop();
        source.clip = voice.clip;
        source.loop = voices.Repeats;
        source.pitch = voice.pitch * (1f + UnityEngine.Random.Range(-voices.PitchVariation, voices.PitchVariation));
        source.volume = loudness;
        source.time = voices.Repeats ? UnityEngine.Random.Range(0f, voice.clip.length * 0.9f) : 0f;
        source.Play();
    }
}