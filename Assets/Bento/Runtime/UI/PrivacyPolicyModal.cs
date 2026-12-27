using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Lightweight Google Play compliant Privacy & Data Notice modal shown whenever a player taps
    /// the Privacy Shield in Settings outside EEA/UMP regions (or in Editor/Test builds).
    /// Ensures the Privacy button ALWAYS provides clear disclosure and optional HTTPS Policy link.
    /// </summary>
    public static class PrivacyPolicyModal
    {
        private static GameObject _activeModal;

        public static bool IsOpen => _activeModal != null && _activeModal.activeInHierarchy;

        public static void Close()
        {
            if (_activeModal != null)
            {
                Object.Destroy(_activeModal);
                _activeModal = null;
            }
        }

        public static void Show(string privacyPolicyUrl = "")
        {
            if (!Application.isPlaying) return;
            Close();

            var canvasGo = new GameObject("PrivacyPolicyModalCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _activeModal = canvasGo;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9500;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            scrim.transform.SetParent(canvasGo.transform, false);
            var srt = scrim.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            scrim.GetComponent<UnityEngine.UI.Image>().color = BentoUiTokens.ScrimDark;

            // Warm wooden frame around readable parchment card
            var cardBorder = new GameObject("CardBorder", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            cardBorder.transform.SetParent(canvasGo.transform, false);
            var cbrt = cardBorder.GetComponent<RectTransform>();
            cbrt.sizeDelta = new Vector2(860f, 820f);
            cardBorder.GetComponent<UnityEngine.UI.Image>().color = new Color(0.56f, 0.34f, 0.16f, 1f);

            var card = new GameObject("Card", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            card.transform.SetParent(cardBorder.transform, false);
            var crt = card.GetComponent<RectTransform>();
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(10f, 10f); crt.offsetMax = new Vector2(-10f, -10f);
            card.GetComponent<UnityEngine.UI.Image>().color = BentoUiTokens.ModalSheet;

            AddText(card.transform, "Title", "PRIVACY & DATA POLICY",
                new Vector2(0.07f, 0.84f), new Vector2(0.93f, 0.94f), 32f, FontStyles.Bold,
                BentoUiTokens.TextPrimary, TextAlignmentOptions.Center);

            string body =
                "CDĐ Studio respects your privacy when you play Bento Master.\n\n" +
                "• Game Progress: Levels, stars, coins, and My Bento designs are stored locally in encrypted form on your device.\n\n" +
                "• Ads & Consent: Optional rewarded ads and limited interstitial ads are served via Google AdMob in accordance with Google Play & UMP consent policies.\n\n" +
                "• In-App Purchases: Processed securely by Google Play Billing. Use Restore Purchases in Shop anytime.\n\n" +
                "• Contact & Deletion: Uninstall the app to erase all local data, or email catbao54@gmail.com.";

            AddText(card.transform, "Body", body,
                new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.82f), 22f, FontStyles.Normal,
                BentoUiTokens.TextSecondary, TextAlignmentOptions.TopLeft);

            bool hasUrl = !string.IsNullOrWhiteSpace(privacyPolicyUrl)
                          && (privacyPolicyUrl.StartsWith("https://") || privacyPolicyUrl.StartsWith("http://"));

            if (hasUrl)
            {
                CreateBtn(card.transform, "Btn_OpenUrl", "Open Policy URL",
                    new Vector2(0.08f, 0.07f), new Vector2(0.48f, 0.17f),
                    BentoUiTokens.BtnSecondary, () => Application.OpenURL(privacyPolicyUrl));
                CreateBtn(card.transform, "Btn_Close", "Close",
                    new Vector2(0.52f, 0.07f), new Vector2(0.92f, 0.17f),
                    BentoUiTokens.BtnPrimary, Close);
            }
            else
            {
                CreateBtn(card.transform, "Btn_Close", "Close",
                    new Vector2(0.24f, 0.07f), new Vector2(0.76f, 0.17f),
                    BentoUiTokens.BtnPrimary, Close);
            }
        }

        private static void AddText(Transform parent, string name, string txt, Vector2 minA, Vector2 maxA, float size, FontStyles style, Color col, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minA; rt.anchorMax = maxA;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = txt; tmp.fontSize = size; tmp.fontStyle = style;
            tmp.color = col; tmp.alignment = align;
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 16f; tmp.fontSizeMax = size;
            tmp.raycastTarget = false;
        }

        private static void CreateBtn(Transform parent, string name, string label, Vector2 minA, Vector2 maxA, Color bg, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minA; rt.anchorMax = maxA;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = bg;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            BentoButtonFeedback.Attach(btn);
            AddText(go.transform, "Lbl", label, Vector2.zero, Vector2.one, 25f, FontStyles.Bold,
                new Color(0.24f, 0.14f, 0.07f, 1f), TextAlignmentOptions.Center);
        }
    }
}
