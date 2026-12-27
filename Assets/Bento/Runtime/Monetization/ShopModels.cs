using System;

namespace Bento.Runtime.Monetization
{
    public static class ShopSkuIds
    {
        public const string RemoveAds = "bento_remove_ads";
        public const string StarterBundle = "bento_starter_bundle";
        public const string HintsPack5 = "bento_hints_5";
        public const string HintsPack20 = "bento_hints_20";
    }

    public enum IapProductKind
    {
        Consumable = 0,
        NonConsumable = 1
    }

    public enum RewardedAdPlacement
    {
        ExtraHint = 0,
        DoubleWinCoins = 1,
        DailyFreeGift = 2,
        ThemeTrial3Levels = 3,
        SmartUnstuck = 4
    }

    public enum AdShowOutcome
    {
        Completed = 0,
        Cancelled = 1,
        NotReady = 2,
        Failed = 3
    }

    public readonly struct AdResult
    {
        public readonly AdShowOutcome Outcome;
        public readonly string Message;
        public bool IsRewardEarned => Outcome == AdShowOutcome.Completed;

        public AdResult(AdShowOutcome outcome, string message = "")
        {
            Outcome = outcome;
            Message = message ?? "";
        }
    }

    public readonly struct IapPurchaseResult
    {
        public readonly bool Success;
        public readonly bool IsPending;
        public readonly bool Cancelled;
        public readonly string ProductId;
        public readonly string TransactionId;
        public readonly string Message;

        public IapPurchaseResult(bool success, string productId, string transactionId = "", string message = "", bool isPending = false, bool cancelled = false)
        {
            Success = success;
            ProductId = productId ?? "";
            TransactionId = transactionId ?? "";
            Message = message ?? "";
            IsPending = isPending;
            Cancelled = cancelled;
        }
    }

    public readonly struct DailyGiftTierInfo
    {
        public readonly int TierIndex;
        public readonly int Coins;
        public readonly int Hints;
        public readonly string Label;

        public DailyGiftTierInfo(int tierIndex, int coins, int hints, string label)
        {
            TierIndex = tierIndex;
            Coins = coins;
            Hints = hints;
            Label = label;
        }
    }
}
