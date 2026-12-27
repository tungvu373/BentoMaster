using UnityEngine;

namespace Bento.Runtime.Feedback
{
    [CreateAssetMenu(fileName = "AudioLibraryConfig", menuName = "Bento/Configs/Audio Library")]
    public sealed class AudioLibraryConfig : ScriptableObject
    {
        [Header("Background Music (Seamless Loop)")]
        public AudioClip BgmMain;

        [Header("Core Gameplay SFX")]
        public AudioClip SfxPickup;
        public AudioClip SfxPlacePop;
        public AudioClip SfxRotate;
        public AudioClip SfxBlocked;
        public AudioClip SfxUndo;
        public AudioClip SfxWin;

        [Header("UI, Rewards & Shop SFX")]
        public AudioClip SfxUiClick;
        public AudioClip SfxPopupOpen;
        public AudioClip SfxCoinTick;
        public AudioClip SfxPurchaseSuccess;
        public AudioClip SfxBoxUnlock;
        public AudioClip SfxStarPop;
    }
}
