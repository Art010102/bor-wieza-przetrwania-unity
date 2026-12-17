using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Central sound-effects player. The clips are small synthesized WAVs
/// shipped in Assets/Resources/Audio, loaded once via Resources.Load, so
/// no scene wiring or serialized references are needed: any script plays
/// a sound with AudioManager.Play("chop").
///
/// Master volume and the mute flag live in PlayerPrefs
/// ("Bor.MasterVolume", "Bor.Muted") and are applied to AudioListener.
/// Playback gets a small random pitch shift so repeated hits do not
/// sound identical. At scene start the manager also hooks a soft UI
/// click onto every Button that exists (single choke point for UI
/// sounds instead of wiring each button by hand).
///
/// Created by SceneBuilder on its own GameObject; also creates itself
/// lazily if Play is called before the scene object exists.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const string VolumeKey = "Bor.MasterVolume";
    private const string MutedKey = "Bor.Muted";

    private static readonly string[] ClipNames =
    {
        "chop", "build", "place", "hit", "wolf_hit", "catapult", "splash",
        "catch", "craft", "click", "levelup", "eat", "hurt", "day_chime",
    };

    private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private AudioSource _source;

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 0.9f);
        set
        {
            PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            ApplyVolume();
        }
    }

    public static bool Muted
    {
        get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyVolume();
        }
    }

    public static void ToggleMute() => Muted = !Muted;

    private static void ApplyVolume()
    {
        AudioListener.volume = Muted ? 0f : MasterVolume;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f; // 2D UI/world feedback sounds

        ApplyVolume();
        foreach (string name in ClipNames)
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/" + name);
            if (clip != null) _clips[name] = clip;
        }
    }

    private void Start()
    {
        // One choke point for UI clicks: every button present at scene start.
        foreach (Button button in FindObjectsByType<Button>())
            button.onClick.AddListener(PlayClick);
    }

    /// <summary>Static entry point so SceneBuilder-built buttons and UI code share one click sound.</summary>
    public static void PlayClick() => Play("click");

    /// <summary>Play a clip by file name (without extension). Unknown or missing clips are ignored.</summary>
    public static void Play(string clipName)
    {
        EnsureInstance();
        if (Instance == null || Instance._source == null) return;
        if (!Instance._clips.TryGetValue(clipName, out AudioClip clip) || clip == null) return;
        Instance._source.pitch = Random.Range(0.94f, 1.06f);
        Instance._source.PlayOneShot(clip);
    }

    private static void EnsureInstance()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("AudioManager");
        go.AddComponent<AudioManager>();
    }
}
