using System;
using Bento.Runtime.UI;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bento.Runtime.Bootstrap
{
    public static class BentoSceneNames
    {
        public const string Boot = "Boot";
        public const string Menu = "Menu";
        public const string Gameplay = "Gameplay";
    }

    public sealed class SceneNavigator
    {
        private bool _isLoading;
        public string PendingLevelId { get; private set; }

        public string ConsumePendingLevelId()
        {
            string id = PendingLevelId;
            PendingLevelId = null;
            return id;
        }

        public async UniTask LoadMenuAsync(AppServices services)
        {
            if (_isLoading) return;
            _isLoading = true;
            try
            {
                PendingLevelId = null;
                await LoadSceneWithSplitLoadingAsync(
                    services,
                    BentoSceneNames.Menu,
                    null,
                    "Opening Bento Master...");
            }
            finally
            {
                _isLoading = false;
            }
        }

        public async UniTask LoadGameplayAsync(AppServices services, string levelId)
        {
            if (_isLoading) return;
            _isLoading = true;
            try
            {
                PendingLevelId = levelId;
                string title = (services != null && services.LevelCatalog.TryGetLevel(levelId, out var info))
                    ? $"Preparing {BentoLoc.GlobalLevelLabel(info.GlobalIndex)}..."
                    : "Preparing Bento Box...";

                await LoadSceneWithSplitLoadingAsync(
                    services,
                    BentoSceneNames.Gameplay,
                    levelId,
                    title);
            }
            finally
            {
                _isLoading = false;
            }
        }

        private static async UniTask LoadSceneWithSplitLoadingAsync(
            AppServices services,
            string sceneName,
            string payloadLevelId,
            string loadingLabel)
        {
            var overlay = services?.LoadingOverlay;
            bool reducedMotion = services?.SaveData?.Settings?.ReducedMotion ?? false;

            if (overlay != null)
            {
                await overlay.RunTransitionAsync(
                    loadingLabel,
                    async reportProgress =>
                    {
                        var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                        while (op != null && !op.isDone)
                        {
                            reportProgress?.Invoke(Mathf.Clamp01(op.progress / 0.9f));
                            await UniTask.Yield(PlayerLoopTiming.Update);
                        }
                        InitializeSceneEntryPoint(services, payloadLevelId);
                        reportProgress?.Invoke(1f);
                    },
                    services.Audio,
                    services.Haptics,
                    reducedMotion);
            }
            else
            {
                await SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single).ToUniTask();
                InitializeSceneEntryPoint(services, payloadLevelId);
            }
        }

        public static void InitializeSceneEntryPoint(AppServices services, string levelId)
        {
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var entry = roots[i].GetComponentInChildren<ISceneEntryPoint>(includeInactive: true);
                if (entry != null)
                {
                    entry.InitializeScene(services, levelId);
                    return;
                }
            }
        }
    }
}
