using Newtonsoft.Json.Linq;

namespace Bento.Persistence
{
    /// <summary>
    /// Upgrades Schema v3 saves cleanly to Schema v4:
    /// - Preserves all completed levels, stars, wallet, owned themes, and daily rewards
    /// - Adds ClaimedAchievementIds list for the Achievements system
    /// - Normalizes LanguageCode to "en" (English-only release)
    /// </summary>
    public sealed class SaveV3ToV4Migrator : ISaveMigrator
    {
        public int FromVersion => 3;
        public int ToVersion => 4;

        public string MigratePayload(string payloadJson)
        {
            var root = JObject.Parse(payloadJson);
            root["SchemaVersion"] = 4;

            if (root["ClaimedAchievementIds"] == null || root["ClaimedAchievementIds"].Type != JTokenType.Array)
                root["ClaimedAchievementIds"] = new JArray();

            if (root["Settings"] is JObject settingsObj)
            {
                settingsObj["LanguageCode"] = "en";
                if (settingsObj["MusicVolume"] == null)
                    settingsObj["MusicVolume"] = 0.55f;
            }

            return root.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
