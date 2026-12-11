// GENERATIVE AI DISCLOSURE: This file was drafted by Claude (Anthropic)
// at Phoenix Toon's request in Dec 2026. It was then tested in Unity
// by Phoenix Toon. Plays sound effects and background music.
using System.Collections.Generic;
using UnityEngine;

/// <summary>Every sound effect in the game. The clip for each one is Resources/Audio/&lt;file&gt;.</summary>
public enum Sfx
{
    CrossbowShot, Reload, Whip, Banish, Pickup, Wardlight,
    HagSwipe, HagSpit, HagGrowl, HagSlam, HagSlamHit, HagEnrage,
    MenuClick, Win, Lose
}

/// <summary>
/// Plays sound effects and music. It creates itself when the game starts, so there is nothing to
/// add to the scene. Clips are loaded from Assets/Venator/Resources/Audio. Call
/// AudioManager.Play(Sfx.X) for a flat sound or AudioManager.PlayAt(Sfx.X, position) for a sound in the world.
/// Music files are optional: Resources/Audio/music_menu and Resources/Audio/music_district (loop).
/// Master volume is saved and can be changed with AudioManager.MasterVolume.
/// </summary>
public class AudioManager : MonoBehaviour
{
    struct Def
    {
        public string file;
        public float volume;
        public float pitchJitter;
        public Def(string file, float volume, float pitchJitter = 0f)
        {
            this.file = file; this.volume = volume; this.pitchJitter = pitchJitter;
        }
    }

    static readonly Dictionary<Sfx, Def> defs = new Dictionary<Sfx, Def>
    {
        { Sfx.CrossbowShot, new Def("crossbow_shot", 0.8f, 0.06f) },
        { Sfx.Reload,       new Def("reload",        0.7f) },
        { Sfx.Whip,         new Def("whip",          0.9f, 0.05f) },
        { Sfx.Banish,       new Def("banish",        1.0f) },
        { Sfx.Pickup,       new Def("pickup",        0.8f, 0.08f) },
        { Sfx.Wardlight,    new Def("wardlight",     0.9f) },
        { Sfx.HagSwipe,     new Def("hag_swipe",     1.0f, 0.05f) },
        { Sfx.HagSpit,      new Def("hag_spit",      1.0f, 0.05f) },
        { Sfx.HagGrowl,     new Def("hag_growl",     1.0f, 0.05f) },
        { Sfx.HagSlam,      new Def("hag_slam",      1.0f) },
        { Sfx.HagSlamHit,   new Def("hag_slam_hit",  1.0f) },
        { Sfx.HagEnrage,    new Def("hag_enrage",    1.0f) },
        { Sfx.MenuClick,    new Def("menu_click",    0.9f) },
        { Sfx.Win,          new Def("win",           0.9f) },
        { Sfx.Lose,         new Def("lose",          0.9f) },
    };

    const string Folder = "Audio/";
    const string VolumeKey = "venator_volume";
    const int VoiceCount = 16;

    public static AudioManager Instance { get; private set; }

    /// <summary>0 to 1. Saved between runs.</summary>
    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 1f);
        set
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, value);
            AudioListener.volume = value;
        }
    }

    readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
    readonly HashSet<string> warned = new HashSet<string>();
    AudioSource[] voices;
    int nextVoice;

    AudioSource music;
    readonly Dictionary<string, AudioClip> musicCache = new Dictionary<string, AudioClip>();
    string wantedMusic = "";
    string playingMusic = "";
    float musicTarget;
    const float MusicVolume = 0.35f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        AudioListener.volume = MasterVolume;

        voices = new AudioSource[VoiceCount];
        for (int i = 0; i < VoiceCount; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.ignoreListenerPause = true;
            voices[i] = s;
        }

        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.loop = true;
        music.spatialBlend = 0f;
        music.volume = 0f;

        foreach (var kv in defs)
        {
            var clip = Resources.Load<AudioClip>(Folder + kv.Value.file);
            if (clip == null) Warn(kv.Value.file);
            else clips[kv.Key] = clip;
        }
    }

    void Warn(string file)
    {
        if (warned.Add(file)) Debug.LogWarning("AudioManager: missing clip Resources/" + Folder + file);
    }

    // ------------------------------------------------------------------ sound effects
    /// <summary>Plays a sound with no position (UI, the player's own weapons).</summary>
    public static void Play(Sfx sfx, float volume = 1f, float pitch = 1f)
    {
        if (Instance != null) Instance.PlayInternal(sfx, null, volume, pitch);
    }

    /// <summary>Plays a sound in the world, so it gets quieter with distance (the Brine Hag).</summary>
    public static void PlayAt(Sfx sfx, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        if (Instance != null) Instance.PlayInternal(sfx, position, volume, pitch);
    }

    void PlayInternal(Sfx sfx, Vector3? position, float volume, float pitch)
    {
        if (!clips.TryGetValue(sfx, out var clip)) return;
        var def = defs[sfx];

        var src = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        src.Stop();
        src.clip = clip;
        src.volume = def.volume * volume;
        src.pitch = pitch * (1f + Random.Range(-def.pitchJitter, def.pitchJitter));

        if (position.HasValue)
        {
            src.transform.position = position.Value;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 6f;
            src.maxDistance = 60f;
        }
        else
        {
            src.spatialBlend = 0f;
        }
        src.Play();
    }

    // ------------------------------------------------------------------ music
    /// <summary>
    /// "menu", "district", or "" for silence. Looks for Resources/Audio/music_&lt;name&gt; and falls back to
    /// music_ambient, so one track can play for everything. If the next track is the one already playing,
    /// it just keeps going (no restart). Does nothing if no music file exists.
    /// </summary>
    public static void SetMusic(string name)
    {
        if (Instance != null) Instance.wantedMusic = name ?? "";
    }

    AudioClip LoadMusic(string name)
    {
        if (musicCache.TryGetValue(name, out var cached)) return cached;
        var clip = Resources.Load<AudioClip>(Folder + "music_" + name);
        if (clip == null) clip = Resources.Load<AudioClip>(Folder + "music_ambient");
        if (clip == null) Warn("music_" + name);
        musicCache[name] = clip;
        return clip;
    }

    void Update()
    {
        if (wantedMusic != playingMusic)
        {
            AudioClip next = wantedMusic == "" ? null : LoadMusic(wantedMusic);
            if (next != null && next == music.clip && music.isPlaying)
            {
                playingMusic = wantedMusic; // same track: keep playing
            }
            else
            {
                music.volume = Mathf.MoveTowards(music.volume, 0f, Time.unscaledDeltaTime / 0.6f);
                if (music.volume <= 0.001f)
                {
                    music.Stop();
                    playingMusic = wantedMusic;
                    music.clip = next;
                    if (next != null) music.Play();
                }
            }
        }
        else
        {
            float target = music.isPlaying ? MusicVolume : 0f;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.unscaledDeltaTime / 1.0f);
        }
    }
}
