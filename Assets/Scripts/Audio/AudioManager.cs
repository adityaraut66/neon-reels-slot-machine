using UnityEngine;

namespace SlotGame.Audio
{
    /// <summary>
    /// Central audio hub: a rotating pool of one-shot AudioSources for effects, a looped source
    /// for the reel whirr and a quiet background music loop. Mute state is persisted in PlayerPrefs.
    /// Every script talks to this through <see cref="Instance"/> so no view needs clip references.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const string SoundPrefKey = "slot.sound";

        [Header("Effect clips")]
        public AudioClip reelLoop;
        public AudioClip reelStop;
        public AudioClip reelTick;
        public AudioClip leverPull;
        public AudioClip buttonClick;
        public AudioClip winSmall;
        public AudioClip winBig;
        public AudioClip jackpot;
        public AudioClip freeSpin;
        public AudioClip gambleWin;
        public AudioClip gambleLose;
        public AudioClip bailout;
        public AudioClip coinTick;
        public AudioClip whoosh;

        [Header("Music")]
        public AudioClip backgroundMusic;

        [Header("Mix (0..1)")]
        [Range(0f, 1f)] public float sfxVolume = 0.85f;
        [Range(0f, 1f)] public float loopVolume = 0.34f;
        [Range(0f, 1f)] public float musicVolume = 0.22f;

        private const int SfxVoices = 12;

        private AudioSource[] _voices;
        private AudioSource _reelLoopSource;
        private AudioSource _musicSource;
        private int _nextVoice;
        private bool _reelLoopWanted;
        private bool _musicWanted;

        public bool IsMuted { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            IsMuted = PlayerPrefs.GetInt(SoundPrefKey, 1) == 0;

            _voices = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++)
            {
                _voices[i] = CreateSource("SfxVoice" + i, false);
            }

            _reelLoopSource = CreateSource("ReelLoop", true);
            _reelLoopSource.clip = reelLoop;
            _reelLoopSource.volume = 0f;
            if (reelLoop != null)
            {
                // Start silent so the loop is already running when the first spin begins.
                _reelLoopSource.Play();
            }

            _musicSource = CreateSource("MusicLoop", true);
            _musicSource.clip = backgroundMusic;
            _musicSource.volume = 0f;
            _musicWanted = backgroundMusic != null;
            if (_musicWanted)
            {
                _musicSource.Play();
            }
        }

        private AudioSource CreateSource(string sourceName, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f; // 2D
            return source;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Fades the reel loop and music toward their current targets every frame.</summary>
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_reelLoopSource != null)
            {
                float loopTarget = _reelLoopWanted && !IsMuted ? loopVolume : 0f;
                _reelLoopSource.volume = Mathf.MoveTowards(_reelLoopSource.volume, loopTarget, dt * 2.4f);
            }

            if (_musicSource != null)
            {
                float musicTarget = _musicWanted && !IsMuted ? musicVolume : 0f;
                _musicSource.volume = Mathf.MoveTowards(_musicSource.volume, musicTarget, dt * 0.8f);
            }
        }

        // ---------------------------------------------------------------- settings

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            PlayerPrefs.SetInt(SoundPrefKey, muted ? 0 : 1);
            PlayerPrefs.Save();
        }

        public void ToggleMuted()
        {
            SetMuted(!IsMuted);
        }

        // ---------------------------------------------------------------- low level

        private void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null || IsMuted || sfxVolume <= 0f || _voices == null)
            {
                return;
            }

            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, Mathf.Clamp01(volume * sfxVolume));
        }

        // ---------------------------------------------------------------- named effects

        public void PlayButtonClick() => Play(buttonClick, 0.7f);
        public void PlayLever() => Play(leverPull, 0.9f);
        public void PlayWhoosh() => Play(whoosh, 0.55f);

        public void PlayReelLoop()
        {
            _reelLoopWanted = true;
        }

        public void StopReelLoop()
        {
            _reelLoopWanted = false;
        }

        /// <summary>Short click each time a slowing reel passes a symbol row; pitch rises per call.</summary>
        public void PlayReelTick(int index)
        {
            float pitch = 0.85f + 0.06f * Mathf.Clamp(index, 0, 6);
            Play(reelTick, 0.75f, pitch);
        }

        /// <summary>Mechanical "thunk" when a reel lands. Pitch differs per reel so they sound distinct.</summary>
        public void PlayReelStop(int reelIndex)
        {
            Play(reelStop, 0.95f, 1f - 0.06f * reelIndex);
        }

        public void PlayWin(bool big) => Play(big ? winBig : winSmall, 0.95f);

        public void PlayJackpot() => Play(jackpot, 1f);

        public void PlayFreeSpin() => Play(freeSpin, 0.95f);

        public void PlayGambleResult(bool won) => Play(won ? gambleWin : gambleLose, 0.95f);

        public void PlayBailout() => Play(bailout, 0.9f);

        public void PlayCoinTick() => Play(coinTick, 0.5f, Random.Range(0.9f, 1.15f));
    }
}
