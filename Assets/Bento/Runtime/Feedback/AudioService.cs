using UnityEngine;

namespace Bento.Runtime.Feedback
{
    public enum BentoSfx
    {
        Pickup,
        PlacePop,
        Rotate,
        Blocked,
        Undo,
        Win,
        UiClick,
        PopupOpen,
        CoinTick,
        PurchaseSuccess,
        BoxUnlock,
        StarPop
    }

    public sealed class AudioService : MonoBehaviour
    {
        [SerializeField] private AudioLibraryConfig library;
        private AudioSource _sfxSource;
        private AudioSource _bgmSource;
        private float _sfxVolume = 0.85f;
        private float _musicVolume = 0.55f;
        private bool _muted;
        private bool _adSuspended;

        public float SfxVolume => _sfxVolume;
        public float MusicVolume => _musicVolume;
        public bool IsMuted => _muted;
        public bool IsAdSuspended => _adSuspended;
        public AudioLibraryConfig Library => library;

        public void Initialize(AudioLibraryConfig config, float initialSfxVolume, float initialMusicVolume = 0.55f)
        {
            library = config;
            _sfxVolume = Mathf.Clamp01(initialSfxVolume);
            _musicVolume = Mathf.Clamp01(initialMusicVolume);

            var sources = GetComponents<AudioSource>();
            _sfxSource = sources.Length > 0 ? sources[0] : gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;

            _bgmSource = sources.Length > 1 ? sources[1] : gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;

            StartBgmIfAvailable();
        }

        public void StartBgmIfAvailable()
        {
            if (library == null || library.BgmMain == null || _bgmSource == null) return;
            if (_bgmSource.clip != library.BgmMain)
                _bgmSource.clip = library.BgmMain;
            UpdateBgmSourceVolume();
            if (!_bgmSource.isPlaying && !_muted && _musicVolume > 0.001f)
                _bgmSource.Play();
        }

        public void SetSfxVolume(float volume)
        {
            _sfxVolume = Mathf.Clamp01(volume);
        }

        public void SetMusicVolume(float volume)
        {
            _musicVolume = Mathf.Clamp01(volume);
            UpdateBgmSourceVolume();
            if (_bgmSource != null && _bgmSource.clip != null)
            {
                if (_musicVolume > 0.001f && !_muted && !_bgmSource.isPlaying)
                    _bgmSource.Play();
                else if ((_musicVolume <= 0.001f || _muted) && _bgmSource.isPlaying)
                    _bgmSource.Pause();
            }
        }

        public void SetMuted(bool muted)
        {
            _muted = muted;
            UpdateBgmSourceVolume();
            if (_bgmSource != null)
            {
                if (_muted && _bgmSource.isPlaying) _bgmSource.Pause();
                else if (!_muted && _musicVolume > 0.001f && _bgmSource.clip != null && !_bgmSource.isPlaying) _bgmSource.Play();
            }
        }

        public void SetAdAudioSuspended(bool suspended)
        {
            _adSuspended = suspended;
            UpdateBgmSourceVolume();
            if (_bgmSource != null)
            {
                if ((_adSuspended || _muted) && _bgmSource.isPlaying) _bgmSource.Pause();
                else if (!_adSuspended && !_muted && _musicVolume > 0.001f && _bgmSource.clip != null && !_bgmSource.isPlaying) _bgmSource.Play();
            }
        }

        private void UpdateBgmSourceVolume()
        {
            if (_bgmSource != null)
                _bgmSource.volume = (_muted || _adSuspended) ? 0f : _musicVolume * 0.55f; // Cozy gentle background balance
        }

        public void Play(BentoSfx sfx, float pitchJitter = 0.04f)
        {
            if (_muted || _adSuspended || _sfxVolume <= 0.001f || library == null || _sfxSource == null) return;

            AudioClip clip = GetClip(sfx);
            if (clip == null) return;

            _sfxSource.pitch = pitchJitter > 0f ? Random.Range(1f - pitchJitter, 1f + pitchJitter) : 1f;
            _sfxSource.PlayOneShot(clip, _sfxVolume);
        }

        public void PlayWithPitch(BentoSfx sfx, float exactPitch, float volumeScale = 1f)
        {
            if (_muted || _adSuspended || _sfxVolume <= 0.001f || library == null || _sfxSource == null) return;

            AudioClip clip = GetClip(sfx);
            if (clip == null) return;

            _sfxSource.pitch = Mathf.Clamp(exactPitch, 0.5f, 2.0f);
            _sfxSource.PlayOneShot(clip, _sfxVolume * Mathf.Clamp01(volumeScale));
        }

        public AudioClip GetClip(BentoSfx sfx)
        {
            if (library == null) return null;
            switch (sfx)
            {
                case BentoSfx.Pickup: return library.SfxPickup;
                case BentoSfx.PlacePop: return library.SfxPlacePop;
                case BentoSfx.Rotate: return library.SfxRotate;
                case BentoSfx.Blocked: return library.SfxBlocked;
                case BentoSfx.Undo: return library.SfxUndo;
                case BentoSfx.Win: return library.SfxWin;
                case BentoSfx.UiClick: return library.SfxUiClick != null ? library.SfxUiClick : library.SfxPickup;
                case BentoSfx.PopupOpen: return library.SfxPopupOpen;
                case BentoSfx.CoinTick: return library.SfxCoinTick;
                case BentoSfx.PurchaseSuccess: return library.SfxPurchaseSuccess;
                case BentoSfx.BoxUnlock: return library.SfxBoxUnlock != null ? library.SfxBoxUnlock : library.SfxPurchaseSuccess;
                case BentoSfx.StarPop: return library.SfxStarPop;
                default: return null;
            }
        }
    }
}
