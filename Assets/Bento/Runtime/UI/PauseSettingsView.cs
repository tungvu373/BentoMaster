using System;
using Bento.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    public sealed class PauseSettingsView : MonoBehaviour
    {
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Image musicIconImage;
        [SerializeField] private Sprite musicOnSprite;
        [SerializeField] private Sprite musicOffSprite;

        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Image soundIconImage;
        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;

        [SerializeField] private Toggle hapticsToggle;
        [SerializeField] private Toggle reducedMotionToggle;
        [SerializeField] private Button privacyOptionsButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button versionBadgeButton;
        [SerializeField] private TMP_Text versionBadgeText;

        private int _versionTapCount;
        private float _lastTapTime;
        private bool _sliderDirty;

        public event Action<float> OnMusicVolumeChanged;
        public event Action<float> OnSfxVolumeChanged;
        public event Action OnSettingsCommitted;
        public event Action<bool> OnHapticsChanged;
        public event Action<bool> OnReducedMotionChanged;
        public event Action OnPrivacyOptionsClicked;
        public event Action OnResumeClicked;
        public event Action OnRestartClicked;
        public event Action OnHomeClicked;
        public event Action OnDevUnlockToggled;

        public void Configure(
            Slider sfx,
            Toggle haptics,
            Toggle reducedMotion,
            Button privacyBtn,
            Button resume,
            Button restart,
            Button home,
            Button versionBtn,
            TMP_Text versionLabel,
            Slider music = null)
        {
            musicSlider = music;
            sfxSlider = sfx;
            hapticsToggle = haptics;
            reducedMotionToggle = reducedMotion;
            privacyOptionsButton = privacyBtn;
            resumeButton = resume;
            restartButton = restart;
            homeButton = home;
            versionBadgeButton = versionBtn;
            versionBadgeText = versionLabel;
            WireControls();
        }

        private void Awake() => WireControls();

        private void WireControls()
        {
            if (musicSlider != null)
            {
                musicSlider.onValueChanged.RemoveAllListeners();
                musicSlider.onValueChanged.AddListener(v =>
                {
                    _sliderDirty = true;
                    UpdateMusicIcon(v);
                    OnMusicVolumeChanged?.Invoke(v);
                });
                AttachReleaseRelay(musicSlider);
            }
            if (sfxSlider != null)
            {
                sfxSlider.onValueChanged.RemoveAllListeners();
                sfxSlider.onValueChanged.AddListener(v =>
                {
                    _sliderDirty = true;
                    UpdateSoundIcon(v);
                    OnSfxVolumeChanged?.Invoke(v);
                });
                AttachReleaseRelay(sfxSlider);
            }
            if (hapticsToggle != null)
            {
                hapticsToggle.onValueChanged.RemoveAllListeners();
                hapticsToggle.onValueChanged.AddListener(v => OnHapticsChanged?.Invoke(v));
            }
            if (reducedMotionToggle != null)
            {
                reducedMotionToggle.onValueChanged.RemoveAllListeners();
                reducedMotionToggle.onValueChanged.AddListener(v => OnReducedMotionChanged?.Invoke(v));
            }
            if (privacyOptionsButton != null)
            {
                privacyOptionsButton.onClick.RemoveAllListeners();
                privacyOptionsButton.onClick.AddListener(() => OnPrivacyOptionsClicked?.Invoke());
                BentoButtonFeedback.Attach(privacyOptionsButton);
            }
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveAllListeners();
                resumeButton.onClick.AddListener(() => OnResumeClicked?.Invoke());
                BentoButtonFeedback.Attach(resumeButton);
            }
            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(() => OnRestartClicked?.Invoke());
                BentoButtonFeedback.Attach(restartButton);
            }
            if (homeButton != null)
            {
                homeButton.onClick.RemoveAllListeners();
                homeButton.onClick.AddListener(() => OnHomeClicked?.Invoke());
                BentoButtonFeedback.Attach(homeButton);
            }
            if (versionBadgeButton != null)
            {
                versionBadgeButton.onClick.RemoveAllListeners();
                versionBadgeButton.onClick.AddListener(HandleVersionTap);
            }
        }

        private void AttachReleaseRelay(Slider slider)
        {
            var relay = slider.GetComponent<SliderReleaseRelay>();
            if (relay == null) relay = slider.gameObject.AddComponent<SliderReleaseRelay>();
            relay.OnReleased -= FlushSliderCommit;
            relay.OnReleased += FlushSliderCommit;
        }

        private void FlushSliderCommit()
        {
            if (!_sliderDirty) return;
            _sliderDirty = false;
            OnSettingsCommitted?.Invoke();
        }

        public void Show(SettingsData settings, bool showGameplayButtons)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _sliderDirty = false;
            if (settings != null)
            {
                if (musicSlider != null) musicSlider.SetValueWithoutNotify(settings.MusicVolume);
                UpdateMusicIcon(settings.MusicVolume);
                if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(settings.SfxVolume);
                UpdateSoundIcon(settings.SfxVolume);
                if (hapticsToggle != null) hapticsToggle.SetIsOnWithoutNotify(settings.HapticsEnabled);
                if (reducedMotionToggle != null) reducedMotionToggle.SetIsOnWithoutNotify(settings.ReducedMotion);
                UpdateVersionLabel(settings.DevUnlockAll);
            }
            if (restartButton != null) restartButton.gameObject.SetActive(showGameplayButtons);
            if (homeButton != null) homeButton.gameObject.SetActive(showGameplayButtons);
            var restartRow = restartButton != null ? restartButton.transform.parent : null;
            if (restartRow != null && restartRow.name == "RestartHomeRow")
                restartRow.gameObject.SetActive(showGameplayButtons);
        }

        private void UpdateMusicIcon(float volume)
        {
            if (musicIconImage == null) return;
            Sprite sp = volume <= 0.01f ? (musicOffSprite != null ? musicOffSprite : musicOnSprite) : musicOnSprite;
            if (sp != null) musicIconImage.sprite = sp;
        }

        private void UpdateSoundIcon(float volume)
        {
            if (soundIconImage == null) return;
            Sprite sp = volume <= 0.01f ? (soundOffSprite != null ? soundOffSprite : soundOnSprite) : soundOnSprite;
            if (sp != null) soundIconImage.sprite = sp;
        }

        public void RefreshLocalizedTexts()
        {
            // English-only build
        }

        public void UpdateVersionLabel(bool devUnlockAll)
        {
            if (versionBadgeText != null)
            {
                string ver = string.IsNullOrEmpty(Application.version) ? "0.2.0" : Application.version;
                versionBadgeText.text = devUnlockAll ? $"Bento Master v{ver} [DEV]" : $"Bento Master v{ver}";
            }
        }

        private void HandleVersionTap()
        {
            float now = Time.unscaledTime;
            if (now - _lastTapTime > 1.8f)
                _versionTapCount = 0;

            _lastTapTime = now;
            _versionTapCount++;

            if (_versionTapCount >= 7)
            {
                _versionTapCount = 0;
                OnDevUnlockToggled?.Invoke();
            }
        }

        public void Hide()
        {
            FlushSliderCommit();
            gameObject.SetActive(false);
        }
    }
}
