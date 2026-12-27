using System;
using System.Collections.Generic;

namespace Bento.Persistence
{
    public sealed class SaveMigrationPipeline
    {
        private readonly Dictionary<int, ISaveMigrator> _migrators = new Dictionary<int, ISaveMigrator>();

        public SaveMigrationPipeline(IEnumerable<ISaveMigrator> migrators = null)
        {
            if (migrators != null)
            {
                foreach (var m in migrators)
                {
                    if (m != null) _migrators[m.FromVersion] = m;
                }
            }
        }

        public static SaveMigrationPipeline CreateDefault()
        {
            return new SaveMigrationPipeline(new ISaveMigrator[]
            {
                new SaveV1ToV2Migrator(),
                new SaveV2ToV3Migrator(),
                new SaveV3ToV4Migrator(),
                new SaveV4ToV5Migrator()
            });
        }

        public bool TryMigrate(int sourceVersion, int targetVersion, string payloadJson, out string migratedJson, out bool wasMigrated, out string error)
        {
            migratedJson = payloadJson;
            wasMigrated = false;
            error = null;

            if (sourceVersion == targetVersion)
                return true;

            if (sourceVersion > targetVersion)
            {
                error = $"Unsupported future save schema version {sourceVersion} (current: {targetVersion}).";
                return false;
            }

            int current = sourceVersion;
            string currentJson = payloadJson;
            int guard = 32;

            while (current < targetVersion && guard-- > 0)
            {
                if (!_migrators.TryGetValue(current, out var migrator))
                {
                    error = $"Missing migrator from version {current}.";
                    return false;
                }

                try
                {
                    currentJson = migrator.MigratePayload(currentJson);
                    current = migrator.ToVersion;
                    wasMigrated = true;
                }
                catch (Exception ex)
                {
                    error = $"Migration v{migrator.FromVersion}->v{migrator.ToVersion} failed: {ex.Message}";
                    return false;
                }
            }

            if (current != targetVersion)
            {
                error = $"Migration loop did not reach target version {targetVersion} (stopped at {current}).";
                return false;
            }

            migratedJson = currentJson;
            return true;
        }
    }
}
