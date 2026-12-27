using UnityEngine;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Shared visual design tokens for Bento Master's borderless Japanese paper UI direction.
    /// Single source of truth for flat parchment sheets, soft tinted cards, CTA pills, and text contrast.
    /// </summary>
    public static class BentoUiTokens
    {
        // Surfaces (warm washi parchment — zero heavy wooden outer frames)
        public static readonly Color ModalSheet = new Color(0.99f, 0.96f, 0.90f, 0.98f);
        public static readonly Color TabSheet = new Color(0.99f, 0.96f, 0.90f, 0.94f);
        public static readonly Color CardSurface = new Color(0.96f, 0.92f, 0.84f, 0.92f);
        public static readonly Color CardHighlight = new Color(1.00f, 0.93f, 0.72f, 0.96f);
        public static readonly Color CardCompleted = new Color(0.90f, 0.95f, 0.85f, 0.96f);
        public static readonly Color CardLocked = new Color(0.91f, 0.88f, 0.82f, 0.86f);
        public static readonly Color BannerSoft = new Color(0.95f, 0.90f, 0.80f, 0.88f);
        public static readonly Color ScrimDark = new Color(0.10f, 0.06f, 0.03f, 0.68f);

        // Flat borderless CTA buttons (AA/AAA text contrast with TextPrimary)
        public static readonly Color BtnPrimary = new Color(0.95f, 0.52f, 0.42f, 1f);
        public static readonly Color BtnSecondary = new Color(0.92f, 0.86f, 0.76f, 1f);
        public static readonly Color BtnDisabled = new Color(0.85f, 0.81f, 0.75f, 0.82f);
        public static readonly Color BtnClaimed = new Color(0.80f, 0.90f, 0.75f, 0.92f);

        // Typography & Accents
        public static readonly Color TextPrimary = new Color(0.22f, 0.12f, 0.06f, 1f);
        public static readonly Color TextSecondary = new Color(0.44f, 0.30f, 0.19f, 1f);
        public static readonly Color TextAccent = new Color(0.74f, 0.30f, 0.14f, 1f);
        public static readonly Color TextSuccess = new Color(0.20f, 0.46f, 0.18f, 1f);

        // Progress & Navigation states
        public static readonly Color TrackBg = new Color(0.86f, 0.79f, 0.69f, 1f);
        public static readonly Color TrackFill = new Color(0.93f, 0.54f, 0.24f, 1f);
        public static readonly Color NavActiveIcon = Color.white;
        public static readonly Color NavIdleIcon = new Color(0.82f, 0.78f, 0.72f, 0.74f);
        public static readonly Color NavActiveText = new Color(0.74f, 0.28f, 0.12f, 1f);
        public static readonly Color NavIdleText = new Color(0.36f, 0.24f, 0.15f, 0.78f);
        public static readonly Color SoftShadow = new Color(0.20f, 0.11f, 0.05f, 0.22f);
        public static readonly Color ModalShadow = new Color(0.12f, 0.06f, 0.02f, 0.28f);

        public static void ApplySoftShadow(GameObject go, float yOffset = -3f, bool modal = false)
        {
            if (go == null) return;
            var sh = go.GetComponent<UnityEngine.UI.Shadow>();
            if (sh == null) sh = go.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = modal ? ModalShadow : SoftShadow;
            sh.effectDistance = new Vector2(0f, yOffset);
            sh.useGraphicAlpha = true;
        }
    }
}
