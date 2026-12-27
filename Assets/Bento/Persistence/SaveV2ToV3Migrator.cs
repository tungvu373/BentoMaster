using Newtonsoft.Json.Linq;

namespace Bento.Persistence
{
    /// <summary>
    /// Upgrades Schema v2 saves cleanly to Schema v3:
    /// - Backfills BestStars (1..3) on legacy completed levels based on BestHintsUsed
    /// - Adds DailyRewards (7-day check-in + daily playtime milestones)
    /// - Adds DailyHintAdDateUtc & DailyHintAdCount to Wallet
    /// - Converts default "ch1_hinoki" EquippedThemeId to "" (Auto Chapter Theme) unless player owns & equipped another theme
    /// </summary>
    public sealed class SaveV2ToV3Migrator : ISaveMigrator
    {
        public int FromVersion => 2;
        public int ToVersion => 3;

        public string MigratePayload(string payloadJson)
        {
            var root = JObject.Parse(payloadJson);
            root["SchemaVersion"] = 3;

            if (root["DailyRewards"] == null || root["DailyRewards"].Type == JTokenType.Null)
            {
                root["DailyRewards"] = JObject.FromObject(new DailyRewardSaveData());
            }

            if (root["Wallet"] is JObject walletObj)
            {
                if (walletObj["DailyHintAdDateUtc"] == null)
                    walletObj["DailyHintAdDateUtc"] = "";
                if (walletObj["DailyHintAdCount"] == null)
                    walletObj["DailyHintAdCount"] = 0;

                // Preserve any explicitly equipped non-default Shop theme; convert default ch1_hinoki to Auto Chapter mode
                string equipped = walletObj["EquippedThemeId"]?.ToString() ?? "";
                if (string.Equals(equipped, "ch1_hinoki", System.StringComparison.OrdinalIgnoreCase))
                    walletObj["EquippedThemeId"] = "";
            }

            if (root["CompletedLevels"] is JObject compObj)
            {
                foreach (var prop in compObj.Properties())
                {
                    if (prop.Value is JObject rec && (rec["BestStars"] == null || rec["BestStars"].Value<int>() <= 0))
                    {
                        int hints = rec["BestHintsUsed"]?.Value<int>() ?? 0;
                        rec["BestStars"] = hints == 0 ? 3 : (hints == 1 ? 2 : 1);
                    }
                }
            }

            return root.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
