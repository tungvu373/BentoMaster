using System.IO;
using Bento.Core.Rules;
using Bento.Persistence;
using Bento.Solver;
using NUnit.Framework;
using UnityEngine;

namespace Bento.Tests.EditMode
{
    public sealed class Prototype10LevelsCertificationTests
    {
        private static string LevelsDir => Path.Combine(Application.dataPath, "Bento", "Content", "Levels");

        [TestCase("TUT_01.json", false)]
        [TestCase("TUT_02.json", false)]
        [TestCase("TUT_03.json", false)]
        [TestCase("TUT_04.json", false)]
        [TestCase("TUT_05.json", false)]
        [TestCase("CH1_01.json", false)]
        [TestCase("CH1_02.json", false)]
        [TestCase("CH2_01.json", false)]
        [TestCase("CH3_01.json", true)]
        [TestCase("CH4_01.json", true)]
        public void PrototypeLevel_PassesWitnessReplay_AndDualSolverAgreement(string fileName, bool requireUnique)
        {
            string path = Path.Combine(LevelsDir, fileName);
            Assert.IsTrue(File.Exists(path), $"Missing exported prototype level: {path}");

            var level = LevelJsonCodec.FromJson(File.ReadAllText(path));
            var val = LevelValidator.Validate(level, requireWitness: true);
            Assert.IsTrue(val.IsValid, $"Level {fileName} validation errors: {string.Join("; ", val.Errors)}");

            var opts = new SolverOptions
            {
                SolutionLimit = 2,
                NodeLimit = 300000,
                TimeBudgetMs = 2000,
                EnableSymmetryBreaking = true
            };

            var algX = new BitmaskAlgorithmXSolver().Solve(level, opts);
            var dlx = new DancingLinksSolver().Solve(level, opts);

            Assert.AreNotEqual(SolveStatus.NoSolution, algX.Status, $"{fileName} has no solution!");
            Assert.AreEqual(algX.Status, dlx.Status, $"AlgX vs DLX status mismatch on {fileName}");
            Assert.AreEqual(algX.SolutionsFound, dlx.SolutionsFound, $"AlgX vs DLX count mismatch on {fileName}");

            if (requireUnique)
            {
                Assert.AreEqual(SolveStatus.Unique, algX.Status, $"{fileName} must be strictly Unique!");
            }
        }
    }
}
