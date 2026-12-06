using System;
using UnityEngine;

namespace Aetherlands.Audio
{
    /// <summary>
    /// Scene-attachable or singleton procedural audio manager for retro RPG SFX and looping zone BGM.
    /// Safe in headless, batchmode, and EditMode tests; disposes all procedural clips cleanly in OnDestroy.
    /// </summary>
    public sealed class CoastalAudioManager : MonoBehaviour
    {
        public static CoastalAudioManager Instance { get; private set; }

        [Header("Volumes")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.45f;
        [SerializeField] private bool startMuted;

        private ProceduralAudioClips _clips;
        private AudioSource _sfxSource;
        private AudioSource _bgmSource;
        private AudioListener _fallbackListener;
        private bool _initialized;
        private bool _isMuted;
        private BgmTrack? _currentBgm;

        public event Action<bool> OnMuteChanged;

        public bool IsMuted => _isMuted;
        public BgmTrack? CurrentBgm => _currentBgm;

        public float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                ApplyVolumes();
            }
        }

        public float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                ApplyVolumes();
            }
        }

        public float BgmVolume
        {
            get => bgmVolume;
            set
            {
                bgmVolume = Mathf.Clamp01(value);
                ApplyVolumes();
            }
        }

        public static CoastalAudioManager EnsureInstance()
        {
            if (Instance != null)
            {
                Instance.EnsureInitialized();
                return Instance;
            }

            CoastalAudioManager existing = FindFirstObjectByType<CoastalAudioManager>();
            if (existing != null)
            {
                Instance = existing;
                existing.EnsureInitialized();
                return existing;
            }

            var go = new GameObject("CoastalAudioManager");
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(go);
            }

            CoastalAudioManager created = go.AddComponent<CoastalAudioManager>();
            created.EnsureInitialized();
            return created;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_sfxSource != null)
            {
                _sfxSource.Stop();
            }

            if (_bgmSource != null)
            {
                _bgmSource.Stop();
                _bgmSource.clip = null;
            }

            if (_clips != null)
            {
                _clips.Dispose();
                _clips = null;
            }

            _currentBgm = null;
            _initialized = false;
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _isMuted = startMuted;
            _clips = new ProceduralAudioClips();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;

            EnsureAudioListenerPresent();
            ApplyVolumes();
        }

        private void EnsureAudioListenerPresent()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_fallbackListener != null && _fallbackListener.enabled)
            {
                return;
            }

            if (FindFirstObjectByType<AudioListener>() == null)
            {
                _fallbackListener = GetComponent<AudioListener>();
                if (_fallbackListener == null)
                {
                    _fallbackListener = gameObject.AddComponent<AudioListener>();
                }
            }
        }

        public void PlaySfx(SfxKind kind, float volumeScale = 1f)
        {
            EnsureInitialized();
            if (_isMuted || masterVolume <= 0f || sfxVolume <= 0f || volumeScale <= 0f)
            {
                return;
            }

            AudioClip clip = _clips != null ? _clips.GetSfx(kind) : null;
            if (clip == null || _sfxSource == null || !_sfxSource.isActiveAndEnabled)
            {
                return;
            }

            float finalVolume = Mathf.Clamp01(masterVolume * sfxVolume * volumeScale);
            if (Application.isPlaying)
            {
                EnsureAudioListenerPresent();
                _sfxSource.PlayOneShot(clip, finalVolume);
            }
        }

        public void PlayBgm(BgmTrack track)
        {
            EnsureInitialized();
            if (_currentBgm.HasValue && _currentBgm.Value == track && _bgmSource != null && _bgmSource.isPlaying)
            {
                return;
            }

            AudioClip clip = _clips != null ? _clips.GetBgm(track) : null;
            _currentBgm = track;

            if (clip == null || _bgmSource == null)
            {
                return;
            }

            _bgmSource.clip = clip;
            ApplyVolumes();

            if (Application.isPlaying && _bgmSource.isActiveAndEnabled && !_isMuted)
            {
                EnsureAudioListenerPresent();
                _bgmSource.Play();
            }
        }

        public void StopBgm()
        {
            _currentBgm = null;
            if (_bgmSource != null)
            {
                _bgmSource.Stop();
                _bgmSource.clip = null;
            }
        }

        public void SetMuted(bool muted)
        {
            EnsureInitialized();
            if (_isMuted == muted)
            {
                return;
            }

            _isMuted = muted;
            ApplyVolumes();

            if (!_isMuted && _currentBgm.HasValue && _bgmSource != null && _bgmSource.clip != null &&
                Application.isPlaying && _bgmSource.isActiveAndEnabled && !_bgmSource.isPlaying)
            {
                _bgmSource.Play();
            }

            OnMuteChanged?.Invoke(_isMuted);
        }

        public void ToggleMute()
        {
            SetMuted(!_isMuted);
        }

        private void ApplyVolumes()
        {
            if (_sfxSource != null)
            {
                _sfxSource.mute = _isMuted;
                _sfxSource.volume = Mathf.Clamp01(masterVolume * sfxVolume);
            }

            if (_bgmSource != null)
            {
                _bgmSource.mute = _isMuted;
                _bgmSource.volume = Mathf.Clamp01(masterVolume * bgmVolume);
            }
        }
    }
}
