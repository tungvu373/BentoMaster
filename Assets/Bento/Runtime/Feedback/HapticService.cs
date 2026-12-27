using CandyCoded.HapticFeedback;

namespace Bento.Runtime.Feedback
{
    public sealed class HapticService
    {
        public bool IsEnabled { get; set; } = true;

        public HapticService(bool enabled = true)
        {
            IsEnabled = enabled;
        }

        public void PlayLight()
        {
            if (!IsEnabled) return;
            HapticFeedback.LightFeedback();
        }

        public void PlayMedium()
        {
            if (!IsEnabled) return;
            HapticFeedback.MediumFeedback();
        }

        public void PlayHeavy()
        {
            if (!IsEnabled) return;
            HapticFeedback.HeavyFeedback();
        }
    }
}
