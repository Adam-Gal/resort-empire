using UnityEngine;

// Background music of the game. Plays its tracks one after another and starts again from the first,
// so they take turns for as long as the game runs. Each change crossfades into the next track.
// Makes its own two AudioSources, one fades out while the other fades in.
// Runs on unscaled time, so a paused or sped up game doesn't change the music.
// The player sets the music level in the menu, it scales the volume and is kept between sessions.
public class BackgroundMusic : MonoBehaviour
{
    private const string LevelKey = "music_level";

    public static BackgroundMusic Instance { get; private set; }

    //Tracks in the order they are played, the first one starts the game
    [SerializeField] private AudioClip[] tracks;

    //Volume of the music at the full level the player can set, kept low as it plays under the game
    [SerializeField, Range(0f, 1f)] private float volume = .15f;

    //Seconds one track fades into the next
    [SerializeField, Min(0f)] private float crossfadeSeconds = 3f;

    //Seconds the first track takes to fade in when the game starts
    [SerializeField, Min(0f)] private float fadeInSeconds = 2f;

    private AudioSource current;
    private AudioSource previous;
    private int trackIndex = -1;
    private float fadeTime;
    private float fadeLength;
    private float level = 1f;

    // Music level the player set, 0 is silent and 1 plays at the full volume.
    public float Level
    {
        get => level;
        set
        {
            level = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(LevelKey, level);
            ApplyVolume();
        }
    }

    private void Awake()
    {
        Instance = this;
        level = Mathf.Clamp01(PlayerPrefs.GetFloat(LevelKey, 1f));
        current = CreateSource();
        previous = CreateSource();
    }

    private void Start()
    {
        if (HasTracks())
            PlayNext(fadeInSeconds);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        PlayerPrefs.Save();
    }

    private void Update()
    {
        if (current.clip == null)
            return;

        Fade();

        // Start the next track early enough to crossfade into it, or right away when a clip stopped on its own.
        float remaining = current.clip.length - current.time;
        bool stopped = !current.isPlaying && current.time <= 0f && Application.isFocused;
        if (remaining <= crossfadeSeconds || stopped)
            PlayNext(crossfadeSeconds);
    }

    private void PlayNext(float fadeSeconds)
    {
        trackIndex = NextIndex();

        (current, previous) = (previous, current);
        current.clip = tracks[trackIndex];
        current.volume = 0f;
        current.Play();

        fadeLength = fadeSeconds;
        fadeTime = 0f;
        if (fadeLength <= 0f)
            Fade();
    }

    private void Fade()
    {
        fadeTime += Time.unscaledDeltaTime;
        ApplyVolume();
        if (fadeTime >= fadeLength && previous.isPlaying)
            previous.Stop();
    }

    private void ApplyVolume()
    {
        if (current == null) return;
        float t = fadeLength > 0f ? Mathf.Clamp01(fadeTime / fadeLength) : 1f;
        current.volume = volume * level * t;
        previous.volume = volume * level * (1f - t);
    }

    private int NextIndex()
    {
        for (int step = 1; step <= tracks.Length; step++)
        {
            int index = (trackIndex + step) % tracks.Length;
            if (tracks[index] != null)
                return index;
        }
        return trackIndex;
    }

    private bool HasTracks()
    {
        if (tracks == null)
            return false;
        foreach (var track in tracks)
            if (track != null)
                return true;
        return false;
    }

    private AudioSource CreateSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.priority = 0;
        source.volume = 0f;
        return source;
    }
}
