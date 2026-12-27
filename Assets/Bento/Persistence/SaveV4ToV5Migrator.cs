using Newtonsoft.Json.Linq;

namespace Bento.Persistence
{
    /// <summary>
    /// Upgrades Schema v4 saves cleanly to Schema v5:
    /// - Preserves all completed levels, stars, wallet, owned themes, daily rewards, and achievements
    /// - Adds MyBentoSaveData (defaulting BoxThemeId to EquippedThemeId if valid, else "ch1_hinoki")
    ///   with InitializedStarter = false so MyBentoService seeds the Starter Bento layout cleanly.
    /// </summary>
    public sealed class SaveV4ToV5Migrator : ISaveMigrator
    {
        public int FromVersion => 4;
        public int ToVersion => 5;

        public string MigratePayload(string payloadJson)
        {
            var root = JObject.Parse(payloadJson);
            root["SchemaVersion"] = 5;

            if (root["MyBento"] == null || root["MyBento"].Type != JTokenType.Object)
            {
                string defaultBox = "ch1_hinoki";
                if (root["Wallet"] is JObject walletObj)
                {
                    string equipped = walletObj["EquippedThemeId"]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(equipped))
                        defaultBox = equipped;
                }

                root["MyBento"] = new JObject
                {
                    ["BoxThemeId"] = defaultBox,
                    ["InitializedStarter"] = false,
                    ["Items"] = new JArray(),
                    ["OwnedDecorIds"] = new JArray(),
                    ["SeenUnlockIds"] = new JArray()
                };
            }

            return root.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
