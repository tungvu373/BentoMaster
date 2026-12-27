using Newtonsoft.Json.Linq;

namespace Bento.Persistence
{
    /// <summary>
    /// Upgrades Schema v1 saves (pre-monetization) cleanly to Schema v2 (with Wallet, Themes, Daily Gift).
    /// </summary>
    public sealed class SaveV1ToV2Migrator : ISaveMigrator
    {
        public int FromVersion => 1;
        public int ToVersion => 2;

        public string MigratePayload(string payloadJson)
        {
            var root = JObject.Parse(payloadJson);
            root["SchemaVersion"] = 2;

            if (root["Wallet"] == null || root["Wallet"].Type == JTokenType.Null)
            {
                root["Wallet"] = JObject.FromObject(new WalletSaveData());
            }

            if (root["TotalLevelsCompleted"] == null)
            {
                int completedCount = 0;
                if (root["CompletedLevels"] is JObject compObj)
                    completedCount = compObj.Count;
                root["TotalLevelsCompleted"] = completedCount;
            }

            return root.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
