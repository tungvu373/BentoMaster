using System;
using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using Bento.Core.Rules;
using Bento.Generation;
using Bento.Runtime.Progression;
using Bento.Solver;
using UnityEditor;
using UnityEngine;

namespace Bento.Editor
{
    public static class BatchGenerationRunner
    {
        [MenuItem("Bento/Generate & Certify All 35 Production Levels")]
        public static string GenerateAndCertifyAll35ProductionLevels()
        {
            var rows = new List<LevelCertificationRow>(35);
            var usedMultisets = new HashSet<string>();

            // --- Chapter 0: 5 Handcrafted Tutorials (TUT_01..TUT_05) ---
            var tutorials = BuildHandcraftedTutorials();
            for (int i = 0; i < tutorials.Count; i++)
            {
                var lvl = tutorials[i];
                var cert = LevelPackExporter.CertifyLevel(lvl);
                if (!cert.WitnessValid || !cert.SolversAgree || cert.AlgX.Status == SolveStatus.NoSolution)
                    throw new InvalidOperationException($"Tutorial {lvl.LevelId} failed certification!");

                usedMultisets.Add(CanonicalSignature.ComputeLevelMultisetSignature(lvl.Width, lvl.Height, lvl.BlockedMask, lvl.Pieces));
                LevelPackExporter.WriteLevelJson(lvl, $"{lvl.LevelId}.json");
                rows.Add(cert);
            }

            // --- Chapters 1..4: 30 Certified Levels (8 Hinoki + 8 Sakura + 7 Unique Bamboo + 7 Unique Master) ---
            var specs = Build30ProductionSpecs();
            var gen = new PartitionGenerator();

            for (int s = 0; s < specs.Length; s++)
            {
                var sp = specs[s];
                LevelCertificationRow certified = SearchCertifiedLevel(gen, sp, usedMultisets, maxSeedOffsets: 1500);
                if (certified == null)
                    throw new InvalidOperationException($"Failed to find certified level for {sp.LevelId} (RequireUnique={sp.RequireUnique})!");

                var raw = certified.Level;
                var baked = new LevelData(
                    raw.LevelId, raw.ChapterId, raw.OrderInChapter, raw.Title,
                    raw.Width, raw.Height, raw.BlockedMask, raw.Pieces, raw.Witness,
                    raw.Seed, isTutorial: false, tutorialHintText: "",
                    difficultyScore: certified.Difficulty.DifficultyScore,
                    solutionCountCapped: certified.AlgX.SolutionsFound);

                certified.Level = baked;
                LevelPackExporter.WriteLevelJson(baked, $"{baked.LevelId}.json");
                rows.Add(certified);
            }

            string csvPath = LevelPackExporter.ExportBatchCsv(rows, "batch_report_35.csv");
            AssetDatabase.Refresh();

            // Auto-wire all 35 certified levels into LevelCatalogConfig.asset cleanly
            UpdateLevelCatalogAsset(rows);

            int uniqueCount = 0;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].AlgX.Status == SolveStatus.Unique) uniqueCount++;

            string summary = $"Generated & Certified {rows.Count}/35 Production Levels (Unique={uniqueCount}, AllWitnessValid=True, AllAlgX==DLX=True) -> {csvPath}";
            Debug.Log("[BatchGenerationRunner] " + summary);
            return summary;
        }

        private static ChapterGenSpec[] Build30ProductionSpecs()
        {
            return new[]
            {
                // --- Chapter 1: Hinoki (8 Easy levels, smooth 4 pcs -> 5 pcs, Multiple solutions so newcomers never stall) ---
                new ChapterGenSpec { LevelId = "CH1_01", ChapterId = "ch1_hinoki", Order = 1, Title = "Hinoki #1", Width = 4, Height = 4, BlockedMask = 0UL, MinPiece = 3, MaxPiece = 4, TargetPieces = 4, RequireMultiple = true, SeedStart = 11001UL },
                new ChapterGenSpec { LevelId = "CH1_02", ChapterId = "ch1_hinoki", Order = 2, Title = "Hinoki #2", Width = 4, Height = 4, BlockedMask = BitMath.BitAt(3, 3, 4), MinPiece = 3, MaxPiece = 4, TargetPieces = 4, RequireMultiple = true, SeedStart = 12001UL },
                new ChapterGenSpec { LevelId = "CH1_03", ChapterId = "ch1_hinoki", Order = 3, Title = "Hinoki #3", Width = 4, Height = 4, BlockedMask = 0UL, MinPiece = 3, MaxPiece = 5, TargetPieces = 4, RequireMultiple = true, SeedStart = 13001UL },
                new ChapterGenSpec { LevelId = "CH1_04", ChapterId = "ch1_hinoki", Order = 4, Title = "Hinoki #4", Width = 4, Height = 5, BlockedMask = BitMath.BitAt(0, 0, 4) | BitMath.BitAt(3, 4, 4) | BitMath.BitAt(3, 0, 4), MinPiece = 3, MaxPiece = 5, TargetPieces = 4, RequireMultiple = true, SeedStart = 14001UL },
                new ChapterGenSpec { LevelId = "CH1_05", ChapterId = "ch1_hinoki", Order = 5, Title = "Hinoki #5", Width = 5, Height = 4, BlockedMask = BitMath.BitAt(0, 3, 5) | BitMath.BitAt(4, 3, 5), MinPiece = 4, MaxPiece = 5, TargetPieces = 4, RequireMultiple = true, SeedStart = 15001UL },
                new ChapterGenSpec { LevelId = "CH1_06", ChapterId = "ch1_hinoki", Order = 6, Title = "Hinoki #6", Width = 4, Height = 5, BlockedMask = BitMath.BitAt(0, 0, 4) | BitMath.BitAt(3, 4, 4), MinPiece = 3, MaxPiece = 4, TargetPieces = 5, RequireMultiple = true, SeedStart = 16001UL },
                new ChapterGenSpec { LevelId = "CH1_07", ChapterId = "ch1_hinoki", Order = 7, Title = "Hinoki #7", Width = 4, Height = 5, BlockedMask = BitMath.BitAt(3, 4, 4), MinPiece = 3, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, SeedStart = 17001UL },
                new ChapterGenSpec { LevelId = "CH1_08", ChapterId = "ch1_hinoki", Order = 8, Title = "Hinoki #8", Width = 4, Height = 5, BlockedMask = 0UL, MinPiece = 3, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, SeedStart = 18001UL },

                // --- Chapter 2: Sakura (8 Medium levels, 5x5 smooth 21 -> 25 usable cells, 5 pieces) ---
                new ChapterGenSpec { LevelId = "CH2_01", ChapterId = "ch2_sakura", Order = 1, Title = "Sakura #1", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(0, 0, 5) | BitMath.BitAt(4, 0, 5) | BitMath.BitAt(0, 4, 5) | BitMath.BitAt(4, 4, 5), MinPiece = 3, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, MaxNodes = 35, SeedStart = 21001UL },
                new ChapterGenSpec { LevelId = "CH2_02", ChapterId = "ch2_sakura", Order = 2, Title = "Sakura #2", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(0, 4, 5) | BitMath.BitAt(2, 2, 5) | BitMath.BitAt(4, 0, 5), MinPiece = 4, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, MaxNodes = 40, SeedStart = 22001UL },
                new ChapterGenSpec { LevelId = "CH2_03", ChapterId = "ch2_sakura", Order = 3, Title = "Sakura #3", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(0, 0, 5) | BitMath.BitAt(4, 4, 5) | BitMath.BitAt(2, 1, 5), MinPiece = 4, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, MaxNodes = 45, SeedStart = 23001UL },
                new ChapterGenSpec { LevelId = "CH2_04", ChapterId = "ch2_sakura", Order = 4, Title = "Sakura #4", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(1, 1, 5) | BitMath.BitAt(3, 3, 5), MinPiece = 4, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, SeedStart = 24001UL },
                new ChapterGenSpec { LevelId = "CH2_05", ChapterId = "ch2_sakura", Order = 5, Title = "Sakura #5", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(0, 4, 5) | BitMath.BitAt(4, 0, 5), MinPiece = 4, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, SeedStart = 25001UL },
                new ChapterGenSpec { LevelId = "CH2_06", ChapterId = "ch2_sakura", Order = 6, Title = "Sakura #6", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(2, 2, 5), MinPiece = 4, MaxPiece = 5, TargetPieces = 5, RequireMultiple = true, SeedStart = 26001UL },
                new ChapterGenSpec { LevelId = "CH2_07", ChapterId = "ch2_sakura", Order = 7, Title = "Sakura #7", Width = 5, Height = 5, BlockedMask = BitMath.BitAt(1, 3, 5), MinPiece = 4, MaxPiece = 6, TargetPieces = 5, RequireMultiple = true, SeedStart = 27001UL },
                new ChapterGenSpec { LevelId = "CH2_08", ChapterId = "ch2_sakura", Order = 8, Title = "Sakura #8", Width = 5, Height = 5, BlockedMask = 0UL, MinPiece = 4, MaxPiece = 6, TargetPieces = 5, RequireMultiple = false, SeedStart = 28001UL },

                // --- Chapter 3: Bamboo (7 UNIQUE Hard levels, smooth 6x5 5 pcs -> 6x6 6 pcs) ---
                new ChapterGenSpec { LevelId = "CH3_01", ChapterId = "ch3_bamboo", Order = 1, Title = "Bamboo #1", Width = 6, Height = 5, BlockedMask = BitMath.BitAt(0, 0, 6) | BitMath.BitAt(5, 0, 6) | BitMath.BitAt(1, 4, 6) | BitMath.BitAt(4, 3, 6), MinPiece = 4, MaxPiece = 6, TargetPieces = 5, RequireUnique = true, SeedStart = 31001UL },
                new ChapterGenSpec { LevelId = "CH3_02", ChapterId = "ch3_bamboo", Order = 2, Title = "Bamboo #2", Width = 6, Height = 5, BlockedMask = BitMath.BitAt(0, 4, 6) | BitMath.BitAt(2, 2, 6) | BitMath.BitAt(5, 1, 6), MinPiece = 4, MaxPiece = 6, TargetPieces = 5, RequireUnique = true, SeedStart = 32001UL },
                new ChapterGenSpec { LevelId = "CH3_03", ChapterId = "ch3_bamboo", Order = 3, Title = "Bamboo #3", Width = 6, Height = 5, BlockedMask = BitMath.BitAt(1, 1, 6) | BitMath.BitAt(4, 2, 6) | BitMath.BitAt(0, 4, 6), MinPiece = 4, MaxPiece = 6, TargetPieces = 5, RequireUnique = true, SeedStart = 33001UL },
                new ChapterGenSpec { LevelId = "CH3_04", ChapterId = "ch3_bamboo", Order = 4, Title = "Bamboo #4", Width = 6, Height = 6, BlockedMask = BitMath.BitAt(0, 5, 6) | BitMath.BitAt(2, 3, 6) | BitMath.BitAt(4, 1, 6) | BitMath.BitAt(5, 4, 6), MinPiece = 4, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 34001UL },
                new ChapterGenSpec { LevelId = "CH3_05", ChapterId = "ch3_bamboo", Order = 5, Title = "Bamboo #5", Width = 6, Height = 6, BlockedMask = BitMath.BitAt(1, 1, 6) | BitMath.BitAt(4, 1, 6) | BitMath.BitAt(1, 4, 6) | BitMath.BitAt(5, 3, 6), MinPiece = 4, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 35001UL },
                new ChapterGenSpec { LevelId = "CH3_06", ChapterId = "ch3_bamboo", Order = 6, Title = "Bamboo #6", Width = 6, Height = 6, BlockedMask = BitMath.BitAt(0, 0, 6) | BitMath.BitAt(3, 2, 6) | BitMath.BitAt(5, 4, 6), MinPiece = 5, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 36001UL },
                new ChapterGenSpec { LevelId = "CH3_07", ChapterId = "ch3_bamboo", Order = 7, Title = "Bamboo #7", Width = 6, Height = 6, BlockedMask = BitMath.BitAt(0, 5, 6) | BitMath.BitAt(5, 1, 6) | BitMath.BitAt(2, 2, 6) | BitMath.BitAt(3, 4, 6), MinPiece = 5, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 37001UL },

                // --- Chapter 4: Master Imperial Lacquer (7 UNIQUE Master levels, smooth 6x6 6 pcs -> 7x6 7 pcs) ---
                new ChapterGenSpec { LevelId = "CH4_01", ChapterId = "ch4_lacquer", Order = 1, Title = "Master #1", Width = 6, Height = 6, BlockedMask = BitMath.BitAt(1, 0, 6) | BitMath.BitAt(4, 5, 6) | BitMath.BitAt(2, 3, 6) | BitMath.BitAt(4, 2, 6), MinPiece = 5, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 41001UL },
                new ChapterGenSpec { LevelId = "CH4_02", ChapterId = "ch4_lacquer", Order = 2, Title = "Master #2", Width = 6, Height = 6, BlockedMask = BitMath.BitAt(2, 1, 6) | BitMath.BitAt(3, 3, 6) | BitMath.BitAt(5, 5, 6), MinPiece = 5, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 42001UL },
                new ChapterGenSpec { LevelId = "CH4_03", ChapterId = "ch4_lacquer", Order = 3, Title = "Master #3", Width = 7, Height = 6, BlockedMask = BitMath.BitAt(0, 0, 7) | BitMath.BitAt(1, 4, 7) | BitMath.BitAt(3, 2, 7) | BitMath.BitAt(4, 3, 7) | BitMath.BitAt(6, 4, 7) | BitMath.BitAt(5, 0, 7), MinPiece = 5, MaxPiece = 6, TargetPieces = 6, RequireUnique = true, SeedStart = 43001UL },
                new ChapterGenSpec { LevelId = "CH4_04", ChapterId = "ch4_lacquer", Order = 4, Title = "Master #4", Width = 7, Height = 6, BlockedMask = BitMath.BitAt(0, 0, 7) | BitMath.BitAt(6, 0, 7) | BitMath.BitAt(0, 5, 7) | BitMath.BitAt(5, 5, 7) | BitMath.BitAt(3, 2, 7) | BitMath.BitAt(4, 3, 7), MinPiece = 5, MaxPiece = 6, TargetPieces = 7, RequireUnique = true, SeedStart = 44001UL },
                new ChapterGenSpec { LevelId = "CH4_05", ChapterId = "ch4_lacquer", Order = 5, Title = "Master #5", Width = 7, Height = 6, BlockedMask = BitMath.BitAt(1, 1, 7) | BitMath.BitAt(5, 1, 7) | BitMath.BitAt(3, 3, 7) | BitMath.BitAt(0, 5, 7) | BitMath.BitAt(6, 4, 7), MinPiece = 5, MaxPiece = 6, TargetPieces = 7, RequireUnique = true, SeedStart = 45001UL },
                new ChapterGenSpec { LevelId = "CH4_06", ChapterId = "ch4_lacquer", Order = 6, Title = "Master #6", Width = 7, Height = 6, BlockedMask = BitMath.BitAt(0, 2, 7) | BitMath.BitAt(2, 4, 7) | BitMath.BitAt(4, 1, 7) | BitMath.BitAt(6, 3, 7) | BitMath.BitAt(2, 5, 7), MinPiece = 5, MaxPiece = 6, TargetPieces = 7, RequireUnique = true, SeedStart = 46001UL },
                new ChapterGenSpec { LevelId = "CH4_07", ChapterId = "ch4_lacquer", Order = 7, Title = "Master #7", Width = 7, Height = 6, BlockedMask = BitMath.BitAt(1, 1, 7) | BitMath.BitAt(5, 4, 7) | BitMath.BitAt(2, 4, 7) | BitMath.BitAt(5, 1, 7) | BitMath.BitAt(0, 3, 7), MinPiece = 5, MaxPiece = 6, TargetPieces = 7, RequireUnique = true, SeedStart = 47001UL }
            };
        }

        private static void UpdateLevelCatalogAsset(List<LevelCertificationRow> rows)
        {
            const string cfgPath = "Assets/Bento/Content/Configs/LevelCatalogConfig.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalogConfig>(cfgPath);
            if (catalog == null) return;

            var byChapter = new Dictionary<string, List<TextAsset>>();
            for (int i = 0; i < rows.Count; i++)
            {
                var lvl = rows[i].Level;
                var ta = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Bento/Content/Levels/{lvl.LevelId}.json");
                if (ta == null) continue;
                if (!byChapter.TryGetValue(lvl.ChapterId, out var list))
                {
                    list = new List<TextAsset>();
                    byChapter[lvl.ChapterId] = list;
                }
                list.Add(ta);
            }

            int runningUnlock = 0;
            for (int c = 0; c < catalog.Chapters.Count; c++)
            {
                var ch = catalog.Chapters[c];
                ch.UnlockRequiredCompletions = runningUnlock;
                if (byChapter.TryGetValue(ch.ChapterId, out var assets))
                {
                    ch.LevelJsonAssets = assets;
                    runningUnlock += assets.Count;
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Bento/Generate & Certify 10 Prototype Levels")]
        public static string GenerateAndCertifyPrototype10Levels()
        {
            var rows = new List<LevelCertificationRow>(10);

            // --- 5 Handcrafted Tutorials (ch0_tutorial) ---
            var tutorials = BuildHandcraftedTutorials();
            for (int i = 0; i < tutorials.Count; i++)
            {
                var lvl = tutorials[i];
                var cert = LevelPackExporter.CertifyLevel(lvl);
                if (!cert.WitnessValid || !cert.SolversAgree || cert.AlgX.Status == SolveStatus.NoSolution)
                    throw new InvalidOperationException($"Tutorial {lvl.LevelId} failed certification! Witness={cert.WitnessValid}, Agree={cert.SolversAgree}, Status={cert.AlgX.Status}");

                LevelPackExporter.WriteLevelJson(lvl, $"{lvl.LevelId}.json");
                rows.Add(cert);
            }

            // --- 5 Representative Chapter Levels (Generated + Certified) ---
            var specs = new[]
            {
                new ChapterGenSpec
                {
                    LevelId = "CH1_01", ChapterId = "ch1_hinoki", Order = 1, Title = "Gỗ Hinoki #1",
                    Width = 4, Height = 4, BlockedMask = 0UL, MinPiece = 3, MaxPiece = 5,
                    RequireUnique = false, SeedStart = 11001UL
                },
                new ChapterGenSpec
                {
                    LevelId = "CH1_02", ChapterId = "ch1_hinoki", Order = 2, Title = "Gỗ Hinoki #2",
                    Width = 4, Height = 5, BlockedMask = BitMath.BitAt(3, 4, 4), MinPiece = 3, MaxPiece = 5,
                    RequireUnique = false, SeedStart = 12001UL
                },
                new ChapterGenSpec
                {
                    LevelId = "CH2_01", ChapterId = "ch2_sakura", Order = 1, Title = "Hoa Anh Đào #1",
                    Width = 5, Height = 5, BlockedMask = BitMath.BitAt(2, 2, 5), MinPiece = 4, MaxPiece = 5,
                    RequireUnique = false, SeedStart = 21001UL
                },
                new ChapterGenSpec
                {
                    LevelId = "CH3_01", ChapterId = "ch3_bamboo", Order = 1, Title = "Vườn Trúc #1",
                    Width = 6, Height = 6,
                    BlockedMask = BitMath.BitAt(0, 5, 6) | BitMath.BitAt(2, 3, 6) | BitMath.BitAt(4, 1, 6) | BitMath.BitAt(5, 4, 6),
                    MinPiece = 4, MaxPiece = 6,
                    RequireUnique = true, SeedStart = 31001UL
                },
                new ChapterGenSpec
                {
                    LevelId = "CH4_01", ChapterId = "ch4_lacquer", Order = 1, Title = "Sơn Mài Hoàng Gia #1",
                    Width = 7, Height = 6,
                    BlockedMask = BitMath.BitAt(0, 0, 7) | BitMath.BitAt(1, 4, 7) | BitMath.BitAt(3, 2, 7) | BitMath.BitAt(4, 3, 7) | BitMath.BitAt(6, 4, 7) | BitMath.BitAt(5, 0, 7),
                    MinPiece = 5, MaxPiece = 6,
                    RequireUnique = true, SeedStart = 41001UL
                }
            };

            var gen = new PartitionGenerator();
            var usedMultisets = new HashSet<string>();

            for (int s = 0; s < specs.Length; s++)
            {
                var sp = specs[s];
                LevelCertificationRow certified = SearchCertifiedLevel(gen, sp, usedMultisets);
                if (certified == null)
                    throw new InvalidOperationException($"Failed to find certified level for {sp.LevelId}!");

                // Bake certified difficulty score & solution count into exported LevelData
                var raw = certified.Level;
                var baked = new LevelData(
                    raw.LevelId, raw.ChapterId, raw.OrderInChapter, raw.Title,
                    raw.Width, raw.Height, raw.BlockedMask, raw.Pieces, raw.Witness,
                    raw.Seed, isTutorial: false, tutorialHintText: "",
                    difficultyScore: certified.Difficulty.DifficultyScore,
                    solutionCountCapped: certified.AlgX.SolutionsFound);

                certified.Level = baked;
                LevelPackExporter.WriteLevelJson(baked, $"{baked.LevelId}.json");
                rows.Add(certified);
            }

            string csvPath = LevelPackExporter.ExportBatchCsv(rows);
            AssetDatabase.Refresh();

            int uniqueCount = 0;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].AlgX.Status == SolveStatus.Unique) uniqueCount++;

            string summary = $"Generated & Certified {rows.Count}/10 Prototype Levels (Unique={uniqueCount}, AllWitnessValid=True, AllAlgX==DLX=True) -> {csvPath}";
            Debug.Log("[BatchGenerationRunner] " + summary);
            return summary;
        }

        private sealed class ChapterGenSpec
        {
            public string LevelId;
            public string ChapterId;
            public int Order;
            public string Title;
            public int Width;
            public int Height;
            public ulong BlockedMask;
            public int MinPiece;
            public int MaxPiece;
            public int TargetPieces;
            public bool RequireUnique;
            public bool RequireMultiple;
            public long MaxNodes;
            public ulong SeedStart;
        }

        private static LevelCertificationRow SearchCertifiedLevel(PartitionGenerator gen, ChapterGenSpec sp, HashSet<string> usedMultisets, ulong maxSeedOffsets = 600)
        {
            var cfg = new GenerationConfig
            {
                LevelId = sp.LevelId,
                ChapterId = sp.ChapterId,
                OrderInChapter = sp.Order,
                Title = sp.Title,
                Width = sp.Width,
                Height = sp.Height,
                BlockedMask = sp.BlockedMask,
                MinPieceSize = sp.MinPiece,
                MaxPieceSize = sp.MaxPiece,
                MaxAttempts = 120,
                MaxIdenticalShapes = sp.RequireUnique ? 1 : 2,
                RandomizeBaseOrientations = true,
                RandomizeTrayRotations = true
            };

            for (ulong offset = 0; offset < maxSeedOffsets; offset++)
            {
                ulong seed = sp.SeedStart + offset;
                if (!gen.TryGenerate(cfg, seed, out var level)) continue;
                if (sp.TargetPieces > 0 && level.Pieces.Count != sp.TargetPieces) continue;

                string sig = CanonicalSignature.ComputeLevelMultisetSignature(level.Width, level.Height, level.BlockedMask, level.Pieces);
                if (usedMultisets.Contains(sig)) continue;

                var cert = LevelPackExporter.CertifyLevel(level, timeBudgetMs: 800);
                if (!cert.WitnessValid || !cert.SolversAgree) continue;
                if (cert.AlgX.Status == SolveStatus.NoSolution || cert.AlgX.Status == SolveStatus.Unknown) continue;
                if (sp.RequireUnique && cert.AlgX.Status != SolveStatus.Unique) continue;
                if (sp.RequireMultiple && cert.AlgX.Status != SolveStatus.Multiple) continue;
                if (sp.MaxNodes > 0 && cert.AlgX.NodesVisited > sp.MaxNodes) continue;

                usedMultisets.Add(sig);
                return cert;
            }

            return null;
        }

        private static List<LevelData> BuildHandcraftedTutorials()
        {
            var list = new List<LevelData>(5);

            // TUT_01: 3x2, 2 pieces (L4 + I2) — Drag from tray into box!
            list.Add(BuildLevel(
                "TUT_01", "ch0_tutorial", 1, "Basics #1", 3, 2, 0UL,
                "Drag food pieces from the bottom tray to fit snugly inside the Bento box!",
                new[]
                {
                    (1, FoodSkinId.Rice, 0, new[] { new Int2(0,0), new Int2(1,0), new Int2(2,0), new Int2(0,1) }, new Int2(0,0), 0),
                    (2, FoodSkinId.Salmon, 0, new[] { new Int2(0,0), new Int2(1,0) }, new Int2(1,1), 0)
                }));

            // TUT_02: 3x3, 3 pieces (T4 + L3 + I2) — Tap to rotate 90°!
            list.Add(BuildLevel(
                "TUT_02", "ch0_tutorial", 2, "Rotate #2", 3, 3, 0UL,
                "Tap a piece in the tray or on the board to rotate 90° (no flipping)!",
                new[]
                {
                    (1, FoodSkinId.Tamago, 1, new[] { new Int2(0,0), new Int2(1,0), new Int2(2,0), new Int2(1,1) }, new Int2(0,0), 0),
                    (2, FoodSkinId.Cucumber, 2, new[] { new Int2(0,0), new Int2(0,1), new Int2(1,1) }, new Int2(0,1), 0),
                    (3, FoodSkinId.Carrot, 1, new[] { new Int2(0,0), new Int2(0,1) }, new Int2(2,1), 0)
                }));

            // TUT_03: 4x3, 3 tetrominoes (L4 + S4 + L4-mirror -> no, O4 + T4 + L4 -> 12 cells!)
            // Let's tile 4x3 = 12 cells cleanly:
            // Row 0: (0,0)P1 (1,0)P1 (2,0)P2 (3,0)P2
            // Row 1: (0,1)P1 (1,1)P1 (2,1)P2 (3,1)P3
            // Row 2: (0,2)P3 (1,2)P2? Wait keep 4-connected!
            // Cleaner 4x3 tiling:
            // P1 (2x2 Mochi): (0,0),(1,0),(0,1),(1,1) at (0,0)
            // P2 (L4 Salmon): (0,2),(1,2),(2,2),(2,1) -> norm (0,1),(1,1),(2,1),(2,0) at (0,1)
            // P3 (L4 Edamame): (2,0),(3,0),(3,1),(3,2) -> norm (0,0),(1,0),(1,1),(1,2) at (2,0)
            // Union: Row0=(0,0)P1,(1,0)P1,(2,0)P3,(3,0)P3; Row1=(0,1)P1,(1,1)P1,(2,1)P2,(3,1)P3; Row2=(0,2)P2,(1,2)P2,(2,2)P2,(3,2)P3 -> 12/12!
            list.Add(BuildLevel(
                "TUT_03", "ch0_tutorial", 3, "Fit Pieces #3", 4, 3, 0UL,
                "Rotate and arrange all 3 food pieces to fill every cell in the tray!",
                new[]
                {
                    (1, FoodSkinId.Mochi, 0, new[] { new Int2(0,0), new Int2(1,0), new Int2(0,1), new Int2(1,1) }, new Int2(0,0), 0),
                    (2, FoodSkinId.Salmon, 2, new[] { new Int2(0,1), new Int2(1,1), new Int2(2,1), new Int2(2,0) }, new Int2(0,1), 0),
                    (3, FoodSkinId.Edamame, 1, new[] { new Int2(0,0), new Int2(1,0), new Int2(1,1), new Int2(1,2) }, new Int2(2,0), 0)
                }));

            // TUT_04: 4x4 with 2 wooden blocked dividers at (1,1) & (2,2) — 14 usable cells, 4 pieces!
            list.Add(BuildLevel(
                "TUT_04", "ch0_tutorial", 4, "Wood Dividers #4", 4, 4,
                BitMath.BitAt(1, 1, 4) | BitMath.BitAt(2, 2, 4),
                "Wooden divider cells are blocked — arrange pieces around them!",
                new[]
                {
                    (1, FoodSkinId.Rice, 1, new[] { new Int2(0,0), new Int2(1,0), new Int2(2,0), new Int2(0,1) }, new Int2(0,0), 0),
                    (2, FoodSkinId.Salmon, 2, new[] { new Int2(1,0), new Int2(0,1), new Int2(1,1) }, new Int2(2,0), 0),
                    (3, FoodSkinId.Edamame, 0, new[] { new Int2(0,0), new Int2(1,0), new Int2(0,1), new Int2(1,1) }, new Int2(0,2), 0),
                    (4, FoodSkinId.Seaweed, 3, new[] { new Int2(1,0), new Int2(0,1), new Int2(1,1) }, new Int2(2,2), 0)
                }));

            // TUT_05: 4x4 L-shaped Bento box (top-right 2x2 blocked: (2,2),(3,2),(2,3),(3,3) -> 12 usable cells, 3 pieces!)
            // P1 (L4 Tamago): (0,0),(1,0),(0,1),(0,2) -> wait leaves (0,3),(1,3),(1,2),(1,1),(2,0),(3,0),(2,1),(3,1)
            // Exact clean tiling of L-box (12 usable cells):
            // P1 (L4 Tamago): (0,0),(1,0),(2,0),(0,1) at (0,0)
            // P2 (L4 Carrot): (3,0),(3,1),(2,1),(1,1) -> norm (2,0),(0,1),(1,1),(2,1) at (1,0)
            // P3 (2x2 Mochi): (0,2),(1,2),(0,3),(1,3) at (0,2)
            // Check: Row0=(0,0)P1,(1,0)P1,(2,0)P1,(3,0)P2; Row1=(0,1)P1,(1,1)P2,(2,1)P2,(3,1)P2; Row2=(0,2)P3,(1,2)P3,BLK,BLK; Row3=(0,3)P3,(1,3)P3,BLK,BLK -> 12/12!
            ulong lBoxBlocked = BitMath.BitAt(2, 2, 4) | BitMath.BitAt(3, 2, 4) | BitMath.BitAt(2, 3, 4) | BitMath.BitAt(3, 3, 4);
            list.Add(BuildLevel(
                "TUT_05", "ch0_tutorial", 5, "L-Shaped Tray #5", 4, 4, lBoxBlocked,
                "L-shaped Bento box! Tap Hint or Undo anytime if you need a hand.",
                new[]
                {
                    (1, FoodSkinId.Tamago, 2, new[] { new Int2(0,0), new Int2(1,0), new Int2(2,0), new Int2(0,1) }, new Int2(0,0), 0),
                    (2, FoodSkinId.Carrot, 1, new[] { new Int2(2,0), new Int2(0,1), new Int2(1,1), new Int2(2,1) }, new Int2(1,0), 0),
                    (3, FoodSkinId.Mochi, 0, new[] { new Int2(0,0), new Int2(1,0), new Int2(0,1), new Int2(1,1) }, new Int2(0,2), 0)
                }));

            return list;
        }

        private static LevelData BuildLevel(
            string id, string chapter, int order, string title,
            int w, int h, ulong blockedMask, string hintText,
            (int id, FoodSkinId skin, int trayRot, Int2[] cells, Int2 origin, int witnessRot)[] defs)
        {
            var pieces = new List<PieceDefinition>(defs.Length);
            var witness = new List<PiecePlacement>(defs.Length);

            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                var poly = new Polyomino(d.cells);
                pieces.Add(new PieceDefinition(d.id, poly, d.skin, d.trayRot, isLocked: false));
                poly.TryBuildBoardMask(d.witnessRot, d.origin, w, h, out ulong mask);
                witness.Add(new PiecePlacement(d.id, d.origin, d.witnessRot, mask));
            }

            return new LevelData(id, chapter, order, title, w, h, blockedMask, pieces, new LevelWitness(witness),
                seed: (ulong)(order * 100), isTutorial: true, tutorialHintText: hintText, difficultyScore: 8 + order * 3, solutionCountCapped: 1);
        }
    }
}
