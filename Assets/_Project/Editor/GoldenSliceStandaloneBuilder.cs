using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Zindan.Editor
{
    /// <summary>
    /// Builds a standalone Windows x64 executable package for sharing without requiring Unity.
    /// </summary>
    public static class GoldenSliceStandaloneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/GoldenSlice_KulGecesi.unity";
        private const string OutputDir = "Builds/Zindan_KulGecesi";
        private const string OutputExePath = OutputDir + "/Zindan_KulGecesi.exe";

        [MenuItem("Tools/Zindan/Build Windows EXE Package")]
        public static void BuildWindows64Menu()
        {
            BuildReport report = RunWindows64Build();
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Zindan] Windows x64 build succeeded: {Path.GetFullPath(OutputExePath)} ({report.summary.totalSize} bytes)");
            }
            else
            {
                Debug.LogError($"[Zindan] Windows x64 build failed: {report.summary.result} (errors: {report.summary.totalErrors})");
            }
        }

        public static void BuildWindows64Cli()
        {
            BuildReport report = RunWindows64Build();
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Zindan] Windows x64 CLI build succeeded: {Path.GetFullPath(OutputExePath)} ({report.summary.totalSize} bytes)");
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[Zindan] Windows x64 CLI build failed: {report.summary.result} (errors: {report.summary.totalErrors})");
                EditorApplication.Exit(1);
            }
        }

        private static BuildReport RunWindows64Build()
        {
            PlayerSettings.companyName = "ZindanFRP";
            PlayerSettings.productName = "Zindan - Kul Gecesi";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;

            GoldenSliceSceneBuilder.BuildGoldenSliceScene();

            if (!Directory.Exists(OutputDir))
            {
                Directory.CreateDirectory(OutputDir);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                CleanupExtraBuildFolders(OutputDir);
                WriteReadmeFile(OutputDir);
            }
            return report;
        }

        private static void CleanupExtraBuildFolders(string outputDir)
        {
            if (!Directory.Exists(outputDir)) return;
            foreach (string subDir in Directory.GetDirectories(outputDir))
            {
                string name = Path.GetFileName(subDir);
                if (name.Contains("DoNotShip") || name.Contains("ButDontShipItWithYourGame"))
                {
                    Directory.Delete(subDir, true);
                }
            }
        }

        private static void WriteReadmeFile(string outputDir)
        {
            string readmePath = Path.Combine(outputDir, "BENI_OKU.txt");
            string content =
                "ZINDAN - KUL GECESI (WINDOWS x64 DEMO)\r\n" +
                "======================================\r\n\r\n" +
                "1. Oyunu baslatmak icin Zindan_KulGecesi.exe dosyasina cift tiklayin (Unity kurulumu gerekmez).\r\n" +
                "2. Zindan_KulGecesi.exe dosyasini yanindaki Zindan_KulGecesi_Data klasorunden ve UnityPlayer.dll dosyasindan ayirmayin.\r\n" +
                "3. Sag ustten 'Mod: SOLO / HOTSEAT' (4 kisilik ayni ekran), 'Hizli Zar' ve 'Durus' seceneklerini degistirebilirsiniz.\r\n" +
                "4. Alt + Enter: Tam ekran / pencere gecisi\r\n" +
                "5. Esc veya sag ust 'Cikis' butonu: Oyundan cikis\r\n";
            File.WriteAllText(readmePath, content);
        }
    }
}
