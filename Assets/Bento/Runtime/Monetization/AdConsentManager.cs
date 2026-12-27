using System.Threading;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// Google User Messaging Platform (UMP) consent flow required for CH Play 2026 EEA/UK/US compliance.
    /// </summary>
    public sealed class AdConsentManager
    {
        public bool CanRequestAds => ConsentInformation.CanRequestAds();
        public bool IsPrivacyOptionsRequired => ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        public UniTask<bool> RequestConsentAsync(CancellationToken ct = default)
        {
            var utcs = new UniTaskCompletionSource<bool>();
            var req = new ConsentRequestParameters();

            ConsentInformation.Update(req, updateError =>
            {
                if (updateError != null)
                {
                    Debug.LogWarning($"[AdConsentManager] UMP update error: {updateError.Message}");
                    utcs.TrySetResult(ConsentInformation.CanRequestAds());
                    return;
                }

                ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                {
                    if (formError != null)
                        Debug.LogWarning($"[AdConsentManager] UMP form error: {formError.Message}");

                    utcs.TrySetResult(ConsentInformation.CanRequestAds());
                });
            });

            return utcs.Task;
        }

        public UniTask ShowPrivacyOptionsAsync(CancellationToken ct = default)
        {
            var utcs = new UniTaskCompletionSource();
            ConsentForm.ShowPrivacyOptionsForm(err =>
            {
                if (err != null)
                    Debug.LogWarning($"[AdConsentManager] Privacy options error: {err.Message}");
                utcs.TrySetResult();
            });
            return utcs.Task;
        }
    }
}
