using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bento.Core.Model;
using Bento.Core.Rules;
using Bento.Persistence;
using Bento.Solver;
using UnityEditor;
using UnityEngine;

namespace Bento.Editor
{
    public sealed class LevelCertificationRow
    {
        public LevelData Level;
        public SolveResult AlgX;
        public SolveResult Dlx;
        public DifficultyReport Difficulty;
        public bool WitnessValid;
        public bool SolversAgree;
    }

    public static class LevelPackExporter
    {
        public static string LevelsFolder => "Assets/Bento/Content/Levels";
        public static string ReportPath => "Assets/Bento/Content/Levels/batch_report.csv";

        public static LevelCertificationRow CertifyLevel(LevelData level, int timeBudgetMs = 2000)
        {
            var val = LevelValidator.Validate(level, requireWitness: true);
            var opts = new SolverOptions
            {
                SolutionLimit = 2,
                NodeLimit = 300000,
                TimeBudgetMs = timeBudgetMs,
                EnableSymmetryBreaking = true
            };

            var algX = new BitmaskAlgorithmXSolver().Solve(level, opts);
            var dlx = new DancingLinksSolver().Solve(level, opts);
            var diff = new DifficultyEvaluator(new BitmaskAlgorithmXSolver()).Evaluate(level, timeBudgetMs);

            return new LevelCertificationRow
            {
                Level = level,
                AlgX = algX,
                Dlx = dlx,
                Difficulty = diff,
                WitnessValid = val.IsValid,
                SolversAgree = algX.Status == dlx.Status && algX.SolutionsFound == dlx.SolutionsFound
            };
        }

        public static void WriteLevelJson(LevelData level, string fileName)
        {
            string fullDir = Path.Combine(Application.dataPath, "Bento", "Content", "Levels");
            Directory.CreateDirectory(fullDir);
            string fullPath = Path.Combine(fullDir, fileName);
            File.WriteAllText(fullPath, LevelJsonCodec.ToJson(level, indented: true), Encoding.UTF8);
        }

        public static string ExportBatchCsv(IReadOnlyList<LevelCertificationRow> rows, string fileName = "batch_report.csv")
        {
            var sb = new StringBuilder();
            sb.AppendLine("LevelId,ChapterId,Size,UsableCells,Pieces,Status,SolutionsFound,AlgX_Ms,DLX_Ms,AlgX_Nodes,DLX_Nodes,DifficultyScore,Tier,WitnessValid,SolversAgree");

            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var l = r.Level;
                sb.AppendLine(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "{0},{1},{2}x{3},{4},{5},{6},{7},{8:F3},{9:F3},{10},{11},{12},{13},{14},{15}",
                    l.LevelId, l.ChapterId, l.Width, l.Height, l.UsableCellCount, l.Pieces.Count,
                    r.AlgX.Status, r.AlgX.SolutionsFound,
                    r.AlgX.ElapsedMs, r.Dlx.ElapsedMs,
                    r.AlgX.NodesVisited, r.Dlx.NodesVisited,
                    r.Difficulty.DifficultyScore, r.Difficulty.Tier,
                    r.WitnessValid, r.SolversAgree));
            }

            string fullPath = Path.Combine(Application.dataPath, "Bento", "Content", "Levels", fileName);
            File.WriteAllText(fullPath, sb.ToString(), Encoding.UTF8);
            AssetDatabase.Refresh();
            return fullPath;
        }

        public static List<LevelData> LoadAllLevelsFromDisk()
        {
            var list = new List<LevelData>();
            string fullDir = Path.Combine(Application.dataPath, "Bento", "Content", "Levels");
            if (!Directory.Exists(fullDir)) return list;

            string[] files = Directory.GetFiles(fullDir, "*.json", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                try
                {
                    list.Add(LevelJsonCodec.FromJson(File.ReadAllText(files[i], Encoding.UTF8)));
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[LevelPackExporter] Failed to parse {files[i]}: {ex.Message}");
                }
            }
            return list;
        }
    }
}
