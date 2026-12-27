using Bento.Generation;
using Bento.Solver;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bento.Editor
{
    /// <summary>
    /// UI Toolkit Editor Window for generating, certifying, and inspecting Bento Master puzzles.
    /// </summary>
    public sealed class BentoLevelStudioWindow : EditorWindow
    {
        private IntegerField _widthField;
        private IntegerField _heightField;
        private IntegerField _minPieceField;
        private IntegerField _maxPieceField;
        private LongField _seedField;
        private Label _outputLabel;

        [MenuItem("Bento/Bento Level Studio")]
        public static void ShowWindow()
        {
            var win = GetWindow<BentoLevelStudioWindow>("Bento Level Studio");
            win.minSize = new Vector2(420f, 380f);
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            root.style.paddingTop = 10;

            var header = new Label("Bento Master — Level Studio");
            header.style.fontSize = 18;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginBottom = 8;
            root.Add(header);

            _widthField = new IntegerField("Board Width (2..8)") { value = 5 };
            _heightField = new IntegerField("Board Height (2..8)") { value = 5 };
            _minPieceField = new IntegerField("Min Piece Cells") { value = 3 };
            _maxPieceField = new IntegerField("Max Piece Cells") { value = 5 };
            _seedField = new LongField("Deterministic Seed") { value = 202601 };

            root.Add(_widthField);
            root.Add(_heightField);
            root.Add(_minPieceField);
            root.Add(_maxPieceField);
            root.Add(_seedField);

            var genBtn = new Button(GenerateSinglePreview) { text = "Generate & Dual-Solve Preview" };
            genBtn.style.marginTop = 8;
            genBtn.style.height = 30;
            root.Add(genBtn);

            var batchBtn = new Button(RunPrototypeBatch) { text = "Generate & Certify All 10 Prototype Levels" };
            batchBtn.style.marginTop = 6;
            batchBtn.style.height = 32;
            root.Add(batchBtn);

            _outputLabel = new Label("Ready.");
            _outputLabel.style.whiteSpace = WhiteSpace.Normal;
            _outputLabel.style.marginTop = 12;
            root.Add(_outputLabel);
        }

        private void GenerateSinglePreview()
        {
            var cfg = new GenerationConfig
            {
                LevelId = $"PREVIEW_{_seedField.value}",
                Width = Mathf.Clamp(_widthField.value, 2, 8),
                Height = Mathf.Clamp(_heightField.value, 2, 8),
                MinPieceSize = Mathf.Clamp(_minPieceField.value, 2, 6),
                MaxPieceSize = Mathf.Clamp(_maxPieceField.value, 2, 7)
            };

            var gen = new PartitionGenerator();
            if (!gen.TryGenerate(cfg, unchecked((ulong)_seedField.value), out var level))
            {
                _outputLabel.text = "Failed to generate partition with current parameters.";
                return;
            }

            var cert = LevelPackExporter.CertifyLevel(level);
            _outputLabel.text =
                $"Board {level.Width}x{level.Height} | Pieces: {level.Pieces.Count} | WitnessValid: {cert.WitnessValid}\n" +
                $"AlgX: {cert.AlgX.Status} ({cert.AlgX.SolutionsFound} sols, {cert.AlgX.ElapsedMs:F2} ms, {cert.AlgX.NodesVisited} nodes)\n" +
                $"DLX:  {cert.Dlx.Status} ({cert.Dlx.SolutionsFound} sols, {cert.Dlx.ElapsedMs:F2} ms, {cert.Dlx.NodesVisited} nodes)\n" +
                $"Agree: {cert.SolversAgree} | Score: {cert.Difficulty.DifficultyScore} ({cert.Difficulty.Tier})";
        }

        private void RunPrototypeBatch()
        {
            _outputLabel.text = BatchGenerationRunner.GenerateAndCertifyPrototype10Levels();
        }
    }
}
