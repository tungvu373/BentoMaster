using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace Bento.Persistence
{
    /// <summary>
    /// Crash-safe atomic JSON save repository:
    /// writes .tmp -> flushes to disk -> backs up previous primary to .bak -> atomically replaces primary.
    /// Protects payload with SHA-256 checksum and automatically recovers from .bak on corruption.
    /// </summary>
    public sealed class AtomicJsonSaveRepository : ISaveRepository
    {
        private readonly string _primaryPath;
        private readonly string _tempPath;
        private readonly string _backupPath;
        private readonly SaveMigrationPipeline _migrationPipeline;
        private readonly bool _requireEncrypted;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Include,
            ObjectCreationHandling = ObjectCreationHandling.Replace
        };

        public string PrimaryPath => _primaryPath;
        public string BackupPath => _backupPath;
        public string LastError { get; private set; }
        public Action<string> OnSaveFailed { get; set; }

        public AtomicJsonSaveRepository(string primaryFilePath, SaveMigrationPipeline migrationPipeline = null, bool requireEncrypted = false)
        {
            if (string.IsNullOrWhiteSpace(primaryFilePath))
                throw new ArgumentException("Primary save path cannot be empty.", nameof(primaryFilePath));

            _primaryPath = primaryFilePath;
            _tempPath = primaryFilePath + ".tmp";
            _backupPath = primaryFilePath + ".bak";
            _migrationPipeline = migrationPipeline ?? SaveMigrationPipeline.CreateDefault();
            _requireEncrypted = requireEncrypted;
        }

        public SaveLoadResult Load()
        {
            if (TryReadValidated(_primaryPath, out var data, out bool migrated, out bool sanitized, out int origVer, out string primaryErr))
            {
                if (migrated || sanitized)
                {
                    // Persist upgraded or deduplicated save cleanly right away
                    Save(data);
                }

                return new SaveLoadResult
                {
                    Data = data,
                    Source = SaveLoadSource.Primary,
                    WasMigrated = migrated,
                    OriginalVersion = origVer,
                    DiagnosticMessage = migrated ? $"Migrated primary v{origVer} -> v{SaveSchemaConstants.CurrentSchemaVersion}" : "Loaded primary"
                };
            }

            if (TryReadValidated(_backupPath, out var bakData, out bool bakMigrated, out _, out int bakVer, out string bakErr))
            {
                // Restore healthy primary from backup
                Save(bakData);
                return new SaveLoadResult
                {
                    Data = bakData,
                    Source = SaveLoadSource.BackupRecovered,
                    WasMigrated = bakMigrated,
                    OriginalVersion = bakVer,
                    DiagnosticMessage = $"Recovered from .bak (primary error: {primaryErr})"
                };
            }

            var fresh = PlayerSaveData.CreateDefault();
            return new SaveLoadResult
            {
                Data = fresh,
                Source = SaveLoadSource.FreshDefault,
                WasMigrated = false,
                OriginalVersion = SaveSchemaConstants.CurrentSchemaVersion,
                DiagnosticMessage = $"Created default save (primary: {primaryErr}; bak: {bakErr})"
            };
        }

        public bool Save(PlayerSaveData data)
        {
            if (data == null) return false;
            LastError = null;

            string dir = Path.GetDirectoryName(_primaryPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            data.SchemaVersion = SaveSchemaConstants.CurrentSchemaVersion;
            data.SavedUtcTicks = DateTime.UtcNow.Ticks;

            string payloadJson = JsonConvert.SerializeObject(data, JsonSettings);
            var envelope = new SaveEnvelope
            {
                SchemaVersion = data.SchemaVersion,
                ChecksumSha256 = SaveChecksum.ComputeSha256Hex(payloadJson),
                PayloadJson = payloadJson
            };
            string envelopeJson = JsonConvert.SerializeObject(envelope, JsonSettings);
            byte[] bytes = SaveChecksum.EncryptEnvelope(envelopeJson);

            Exception lastEx = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(_tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }

                    if (File.Exists(_primaryPath))
                    {
                        // Single OS-atomic swap that updates .bak without leaving a missing-primary window
                        File.Replace(_tempPath, _primaryPath, _backupPath, ignoreMetadataErrors: true);
                    }
                    else
                    {
                        File.Move(_tempPath, _primaryPath);
                    }
                    return true;
                }
                catch (IOException ex) when (attempt == 0)
                {
                    lastEx = ex;
                    Thread.Sleep(25);
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    break;
                }
            }

            LastError = lastEx?.Message ?? "Unknown save failure.";
            OnSaveFailed?.Invoke(LastError);
            TryDelete(_tempPath);
            return false;
        }

        public void DeleteAll()
        {
            TryDelete(_primaryPath);
            TryDelete(_backupPath);
            TryDelete(_tempPath);
        }

        private bool TryReadValidated(string path, out PlayerSaveData data, out bool wasMigrated, out bool wasSanitized, out int originalVersion, out string error)
        {
            data = null;
            wasMigrated = false;
            wasSanitized = false;
            originalVersion = 0;
            error = null;

            if (!File.Exists(path))
            {
                error = "File does not exist.";
                return false;
            }

            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw))
                {
                    error = "File is empty.";
                    return false;
                }

                string envelopeJson = raw;
                bool wasLegacyPlaintext = false;
                if (raw.StartsWith(SaveChecksum.EncryptedHeader, StringComparison.Ordinal))
                {
                    if (!SaveChecksum.TryDecryptEnvelope(raw, out envelopeJson))
                    {
                        error = "Encrypted save failed HMAC/AES integrity verification.";
                        return false;
                    }
                }
                else
                {
                    if (_requireEncrypted)
                    {
                        error = "Plain-text save rejected in release mode.";
                        return false;
                    }
                    // Legacy plain JSON save accepted only in Editor / migration tests and re-encrypted on load
                    wasLegacyPlaintext = true;
                }

                var envelope = JsonConvert.DeserializeObject<SaveEnvelope>(envelopeJson, JsonSettings);
                if (envelope == null || string.IsNullOrEmpty(envelope.PayloadJson))
                {
                    error = "Invalid save envelope.";
                    return false;
                }

                if (!SaveChecksum.Verify(envelope.PayloadJson, envelope.ChecksumSha256))
                {
                    error = "SHA-256 checksum mismatch.";
                    return false;
                }

                originalVersion = envelope.SchemaVersion > 0 ? envelope.SchemaVersion : 1;
                if (!_migrationPipeline.TryMigrate(
                        originalVersion,
                        SaveSchemaConstants.CurrentSchemaVersion,
                        envelope.PayloadJson,
                        out string migratedPayload,
                        out wasMigrated,
                        out string migErr))
                {
                    error = migErr;
                    return false;
                }

                data = JsonConvert.DeserializeObject<PlayerSaveData>(migratedPayload, JsonSettings);
                if (data == null)
                {
                    error = "Failed to deserialize PlayerSaveData.";
                    return false;
                }

                // Ensure nested containers are never null and clean up any legacy list duplicates
                data.Settings ??= new SettingsData();
                if (string.IsNullOrWhiteSpace(data.Settings.LanguageCode))
                    data.Settings.LanguageCode = "en";

                var normalizedLevels = new Dictionary<string, LevelCompletionRecord>(StringComparer.OrdinalIgnoreCase);
                if (data.CompletedLevels != null)
                {
                    foreach (var kvp in data.CompletedLevels)
                    {
                        if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value != null)
                            normalizedLevels[kvp.Key] = kvp.Value;
                    }
                }
                data.CompletedLevels = normalizedLevels;

                data.Wallet ??= new WalletSaveData();
                data.DailyRewards ??= new DailyRewardSaveData();
                data.MyBento ??= new MyBentoSaveData();
                data.MyBento.Items ??= new List<MyBentoItemPlacement>();
                if (string.IsNullOrWhiteSpace(data.MyBento.BoxThemeId))
                    data.MyBento.BoxThemeId = "ch1_hinoki";
                bool itemsCleaned = SanitizeMyBentoItems(data.MyBento.Items);
                data.MyBento.OwnedDecorIds = DeduplicateList(data.MyBento.OwnedDecorIds, ensureDefault: null, out bool ownedDecorCleaned);
                data.MyBento.SeenUnlockIds = DeduplicateList(data.MyBento.SeenUnlockIds, ensureDefault: null, out bool seenUnlockCleaned);
                data.Wallet.OwnedThemeIds = DeduplicateList(data.Wallet.OwnedThemeIds, ensureDefault: "ch1_hinoki", out bool themesCleaned);
                data.Wallet.ProcessedTransactionIds = DeduplicateList(data.Wallet.ProcessedTransactionIds, ensureDefault: null, out bool txCleaned);
                wasSanitized = wasLegacyPlaintext || themesCleaned || txCleaned || itemsCleaned || ownedDecorCleaned || seenUnlockCleaned;

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool SanitizeMyBentoItems(List<MyBentoItemPlacement> items)
        {
            if (items == null) return false;
            bool changed = false;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                if (it == null || string.IsNullOrWhiteSpace(it.ItemId))
                {
                    items.RemoveAt(i);
                    changed = true;
                    continue;
                }
                if (float.IsNaN(it.NormX) || float.IsInfinity(it.NormX)) { it.NormX = 0f; changed = true; }
                if (float.IsNaN(it.NormY) || float.IsInfinity(it.NormY)) { it.NormY = 0f; changed = true; }
                if (float.IsNaN(it.RotationDeg) || float.IsInfinity(it.RotationDeg)) { it.RotationDeg = 0f; changed = true; }
                if (float.IsNaN(it.Scale) || float.IsInfinity(it.Scale) || it.Scale <= 0.1f) { it.Scale = 1f; changed = true; }
            }
            return changed;
        }

        private static List<string> DeduplicateList(List<string> list, string ensureDefault, out bool changed)
        {
            if (list == null)
            {
                var created = new List<string>();
                if (!string.IsNullOrEmpty(ensureDefault)) created.Add(ensureDefault);
                changed = true;
                return created;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clean = new List<string>(list.Count);
            changed = false;

            for (int i = 0; i < list.Count; i++)
            {
                string item = list[i];
                if (string.IsNullOrWhiteSpace(item) || !seen.Add(item))
                {
                    changed = true;
                    continue;
                }
                clean.Add(item);
            }

            if (!string.IsNullOrEmpty(ensureDefault) && !seen.Contains(ensureDefault))
            {
                clean.Insert(0, ensureDefault);
                changed = true;
            }

            return changed ? clean : list;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Ignore
            }
        }
    }
}
