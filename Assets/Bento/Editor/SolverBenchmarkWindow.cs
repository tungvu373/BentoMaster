using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bento.Editor
{
    /// <summary>
    /// Side-by-side BitmaskAlgorithmX vs DancingLinks (DLX) benchmark window over all exported levels.
    /// </summary>
    public sealed class SolverBenchmarkWindow : EditorWindow
    {
        private Label _reportLabel;

        [MenuItem("Bento/Solver Benchmark (AlgX vs DLX)")]
        public static void ShowWindow()
        {
            var win = GetWindow<SolverBenchmarkWindow>("Solver Benchmark");
            win.minSize = new Vector2(520f, 380f);
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            root.style.paddingTop = 10;

            var btn = new Button(RunBenchmark) { text = "Run AlgX vs DLX Benchmark on Content/Levels" };
            btn.style.height = 32;
            root.Add(btn);

            var scroll = new ScrollView();
            scroll.style.marginTop = 10;
            _reportLabel = new Label("Click Run to benchmark all exported JSON levels.");
            _reportLabel.style.whiteSpace = WhiteSpace.Normal;
            scroll.Add(_reportLabel);
            root.Add(scroll);
        }

        private void RunBenchmark()
        {
            var levels = LevelPackExporter.LoadAllLevelsFromDisk();
            if (levels.Count == 0)
            {
                _reportLabel.text = "No JSON levels found in Assets/Bento/Content/Levels.";
                return;
            }

            var sb = new StringBuilder();
            double totalAlgX = 0, totalDlx = 0;
            int agreeCount = 0;

            for (int i = 0; i < levels.Count; i++)
            {
                var cert = LevelPackExporter.CertifyLevel(levels[i]);
                totalAlgX += cert.AlgX.ElapsedMs;
                totalDlx += cert.Dlx.ElapsedMs;
                if (cert.SolversAgree) agreeCount++;

                sb.AppendLine(
                    $"{cert.Level.LevelId,-8} ({cert.Level.Width}x{cert.Level.Height}, {cert.Level.Pieces.Count}p) " +
                    $"| {cert.AlgX.Status,-8} | AlgX={cert.AlgX.ElapsedMs:F2}ms ({cert.AlgX.NodesVisited}n) " +
                    $"| DLX={cert.Dlx.ElapsedMs:F2}ms ({cert.Dlx.NodesVisited}n) | Agree={cert.SolversAgree}");
            }

            sb.AppendLine($"\nTOTAL ({levels.Count} levels): AlgX={totalAlgX:F2}ms | DLX={totalDlx:F2}ms | Agreement={agreeCount}/{levels.Count}");
            _reportLabel.text = sb.ToString();
            Debug.Log("[SolverBenchmark]\n" + sb);
        }
    }
}
