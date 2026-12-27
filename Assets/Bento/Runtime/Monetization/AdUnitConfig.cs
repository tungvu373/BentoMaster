using UnityEngine;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// AdMob configuration pre-populated with official Google AdMob TEST Ad Unit IDs.
    /// Swap with production IDs only immediately prior to CH Play Closed Testing / Release.
    /// </summary>
    [CreateAssetMenu(fileName = "AdUnitConfig", menuName = "Bento/Configs/Ad Unit Config")]
    public sealed class AdUnitConfig : ScriptableObject
    {
        [Header("Runtime Mode")]
        public bool UseMockInEditor = true;
        public bool ForceMockOnDevice = false;
        public float MockAdDurationSeconds = 1.5f;

        [Header("Google AdMob Official Test IDs (Android)")]
        public string AndroidAppId = "ca-app-pub-3940256099942544~3347511713";
        public string AndroidInterstitialId = "ca-app-pub-3940256099942544/1033173712";
        public string AndroidRewardedId = "ca-app-pub-3940256099942544/5224354917";

        [Header("Fair Interstitial Policy")]
        public int MinWinsBeforeInterstitial = 5;
        public int LevelsPerInterstitial = 3;
        public double InterstitialCooldownSeconds = 180.0;

        [Header("Google Play Privacy Policy")]
        [Tooltip("Public HTTPS Privacy Policy URL required on Google Play Console & in-app Settings.")]
        public string PrivacyPolicyUrl = "";
    }
}
