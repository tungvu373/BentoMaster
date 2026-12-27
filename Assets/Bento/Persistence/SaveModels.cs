using System;
using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;

namespace Bento.Persistence
{
    public static class SaveSchemaConstants
    {
        public const int CurrentSchemaVersion = 5;
    }

    public sealed class SaveEnvelope
    {
        public int SchemaVersion { get; set; }
        public string ChecksumSha256 { get; set; }
        public string PayloadJson { get; set; }
    }

    public sealed class SettingsData
    {
        public float SfxVolume { get; set; } = 0.85f;
        public float MusicVolume { get; set; } = 0.55f;
        public bool HapticsEnabled { get; set; } = true;
        public bool ReducedMotion { get; set; } = false;
        public bool DevUnlockAll { get; set; } = false;
        public string LanguageCode { get; set; } = "en";
    }

    public sealed class LevelCompletionRecord
    {
        public string LevelId { get; set; }
        public int BestMoves { get; set; }
        public float BestTimeSeconds { get; set; }
        public int BestHintsUsed { get; set; }
        public int BestStars { get; set; }
        public int CompletionCount { get; set; }
        public long CompletedUtcTicks { get; set; }
    }

    public sealed class SavedPlacementDto
    {
        public int PieceId { get; set; }
        public int OriginX { get; set; }
        public int OriginY { get; set; }
        public int Rotation { get; set; }
    }

    public sealed class ActiveSessionSaveData
    {
        public string LevelId { get; set; }
        public int MoveCount { get; set; }
        public int UndoCount { get; set; }
        public int HintUsedCount { get; set; }
        public float ElapsedSeconds { get; set; }
        public List<SavedPlacementDto> Placements { get; set; } = new List<SavedPlacementDto>();

        public static ActiveSessionSaveData FromSnapshot(SessionSnapshot snapshot)
        {
            if (snapshot == null) return null;
            var dto = new ActiveSessionSaveData
            {
                LevelId = snapshot.LevelId,
                MoveCount = snapshot.MoveCount,
                UndoCount = snapshot.UndoCount,
                HintUsedCount = snapshot.HintUsedCount,
                ElapsedSeconds = snapshot.ElapsedSeconds,
                Placements = new List<SavedPlacementDto>(snapshot.Placements.Count)
            };

            for (int i = 0; i < snapshot.Placements.Count; i++)
            {
                var p = snapshot.Placements[i];
                dto.Placements.Add(new SavedPlacementDto
                {
                    PieceId = p.PieceId,
                    OriginX = p.Origin.X,
                    OriginY = p.Origin.Y,
                    Rotation = p.Rotation
                });
            }
            return dto;
        }

        public SessionSnapshot ToSnapshot()
        {
            var list = new List<PiecePlacement>(Placements != null ? Placements.Count : 0);
            if (Placements != null)
            {
                for (int i = 0; i < Placements.Count; i++)
                {
                    var p = Placements[i];
                    list.Add(new PiecePlacement(p.PieceId, new Int2(p.OriginX, p.OriginY), p.Rotation, 0UL));
                }
            }
            return new SessionSnapshot(LevelId ?? "", list, MoveCount, HintUsedCount, ElapsedSeconds, UndoCount);
        }
    }

    public sealed class WalletSaveData
    {
        public int Coins { get; set; } = 50;
        public int HintBalance { get; set; } = 3;
        public bool HasRemovedAds { get; set; } = false;
        public bool StarterBundlePurchased { get; set; } = false;
        public List<string> OwnedThemeIds { get; set; } = new List<string> { "ch1_hinoki" };
        /// <summary>Empty string = Auto Chapter Theme (each chapter uses its signature Bento box).</summary>
        public string EquippedThemeId { get; set; } = "";
        public string TrialThemeId { get; set; } = "";
        public int TrialRemainingLevels { get; set; } = 0;
        public string DailyFreeAdDateUtc { get; set; } = "";
        public int DailyFreeAdCount { get; set; } = 0;
        public long LastFreeAdUtcTicks { get; set; } = 0L;
        public string DailyHintAdDateUtc { get; set; } = "";
        public int DailyHintAdCount { get; set; } = 0;
        public List<string> ProcessedTransactionIds { get; set; } = new List<string>();
        public int WinsSinceLastInterstitial { get; set; } = 0;
        public long LastAdUtcTicks { get; set; } = 0L;
        public string DailyReplayRewardDateUtc { get; set; } = "";
        public List<string> DailyReplayRewardedLevelIds { get; set; } = new List<string>();
    }

    public sealed class DailyRewardSaveData
    {
        /// <summary>0..6 index of the NEXT 7-day check-in reward to claim.</summary>
        public int CheckInDayIndex { get; set; } = 0;
        public string LastCheckInDateLocal { get; set; } = "";
        public string PlaytimeDateLocal { get; set; } = "";
        public float DailyPlaySeconds { get; set; } = 0f;
        /// <summary>Bitmask of claimed playtime milestones today (bit 0 = 3m, bit 1 = 10m, bit 2 = 20m).</summary>
        public int ClaimedPlaytimeMask { get; set; } = 0;
        /// <summary>Bitmask of playtime milestones doubled via optional Rewarded Ad today.</summary>
        public int DoubledPlaytimeMask { get; set; } = 0;
    }

    public sealed class MyBentoItemPlacement
    {
        public string ItemId { get; set; } = "";
        public float NormX { get; set; }
        public float NormY { get; set; }
        public float RotationDeg { get; set; }
        public float Scale { get; set; } = 1f;
        public bool FlipX { get; set; }
        public int SortOrder { get; set; }

        public MyBentoItemPlacement Clone()
        {
            return new MyBentoItemPlacement
            {
                ItemId = ItemId ?? "",
                NormX = NormX,
                NormY = NormY,
                RotationDeg = RotationDeg,
                Scale = Scale,
                FlipX = FlipX,
                SortOrder = SortOrder
            };
        }
    }

    public sealed class MyBentoSaveData
    {
        public string BoxThemeId { get; set; } = "ch1_hinoki";
        public bool InitializedStarter { get; set; } = false;
        public List<MyBentoItemPlacement> Items { get; set; } = new List<MyBentoItemPlacement>();
        public List<string> OwnedDecorIds { get; set; } = new List<string>();
        public List<string> SeenUnlockIds { get; set; } = new List<string>();
    }

    public sealed class PlayerSaveData
    {
        public int SchemaVersion { get; set; } = SaveSchemaConstants.CurrentSchemaVersion;
        public SettingsData Settings { get; set; } = new SettingsData();
        public Dictionary<string, LevelCompletionRecord> CompletedLevels { get; set; } = new Dictionary<string, LevelCompletionRecord>(StringComparer.OrdinalIgnoreCase);
        public ActiveSessionSaveData ActiveSession { get; set; }
        public WalletSaveData Wallet { get; set; } = new WalletSaveData();
        public DailyRewardSaveData DailyRewards { get; set; } = new DailyRewardSaveData();
        public MyBentoSaveData MyBento { get; set; } = new MyBentoSaveData();
        public List<string> ClaimedAchievementIds { get; set; } = new List<string>();
        public int TotalLevelsCompleted { get; set; } = 0;
        public string LastPlayedLevelId { get; set; } = "TUT_01";
        public long SavedUtcTicks { get; set; }

        public static PlayerSaveData CreateDefault()
        {
            return new PlayerSaveData
            {
                SchemaVersion = SaveSchemaConstants.CurrentSchemaVersion,
                Settings = new SettingsData(),
                CompletedLevels = new Dictionary<string, LevelCompletionRecord>(StringComparer.OrdinalIgnoreCase),
                ActiveSession = null,
                Wallet = new WalletSaveData(),
                DailyRewards = new DailyRewardSaveData(),
                MyBento = new MyBentoSaveData(),
                ClaimedAchievementIds = new List<string>(),
                TotalLevelsCompleted = 0,
                LastPlayedLevelId = "TUT_01",
                SavedUtcTicks = DateTime.UtcNow.Ticks
            };
        }
    }

    public enum SaveLoadSource
    {
        Primary = 0,
        BackupRecovered = 1,
        FreshDefault = 2
    }

    public sealed class SaveLoadResult
    {
        public PlayerSaveData Data { get; set; }
        public SaveLoadSource Source { get; set; }
        public bool WasMigrated { get; set; }
        public int OriginalVersion { get; set; }
        public string DiagnosticMessage { get; set; } = "";
    }
}
