using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Zindan.Editor
{
    /// <summary>
    /// Builds both the standard Windows x64 folder build and a portable single-file
    /// Zindan_KulGecesi_TekDosya.exe requiring no Unity installation or extra DLLs.
    /// </summary>
    public static class GoldenSliceStandaloneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/GoldenSlice_KulGecesi.unity";
        private const string OutputDir = "Builds/Zindan_KulGecesi";
        private const string OutputExePath = OutputDir + "/Zindan_KulGecesi.exe";
        private const string SingleExePath = "Builds/Zindan_KulGecesi_TekDosya.exe";
        private const string LauncherTemplatePath = "Assets/_Project/Editor/SingleExeLauncherTemplate.txt";
        private const string CscExePath = @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe";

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
            if (File.Exists(PartySetupSceneBuilder.PartySetupScenePath))
                PartySetupSceneBuilder.EnsureBuildSettingsOrder();

            if (!Directory.Exists(OutputDir))
            {
                Directory.CreateDirectory(OutputDir);
            }

            string[] buildScenes = File.Exists(PartySetupSceneBuilder.PartySetupScenePath)
                ? new[] { PartySetupSceneBuilder.PartySetupScenePath, ScenePath }
                : new[] { ScenePath };

            var options = new BuildPlayerOptions
            {
                scenes = buildScenes,
                locationPathName = OutputExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                CleanupExtraBuildFolders(OutputDir);
                WriteReadmeFile(OutputDir);
                TryBuildSingleFileExe(OutputDir, SingleExePath);
            }
            return report;
        }

        private static void TryBuildSingleFileExe(string folderDir, string singleExeOut)
        {
            if (!File.Exists(CscExePath) || !File.Exists(LauncherTemplatePath))
            {
                Debug.LogWarning("[Zindan] Single-file EXE skipped: csc.exe or launcher template not found.");
                return;
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "ZindanSingleExe_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string flatZip = Path.Combine(tempDir, "payload_flat.zip");
                ZipFile.CreateFromDirectory(Path.GetFullPath(folderDir), flatZip, System.IO.Compression.CompressionLevel.Optimal, false);

                string hash;
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(flatZip))
                {
                    byte[] digest = sha.ComputeHash(fs);
                    hash = BitConverter.ToString(digest).Replace("-", string.Empty).Substring(0, 8).ToLowerInvariant();
                }

                string launcherCs = Path.Combine(tempDir, "SingleExeLauncher.cs");
                string source = File.ReadAllText(LauncherTemplatePath).Replace("{{BUILD_HASH}}", hash);
                File.WriteAllText(launcherCs, source);

                string fullOut = Path.GetFullPath(singleExeOut);
                if (File.Exists(fullOut)) File.Delete(fullOut);

                string args =
                    $"/nologo /target:winexe /platform:x64 /optimize+ \"/out:{fullOut}\" \"/resource:{flatZip},ZindanPayload.zip\" " +
                    "/r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll " +
                    $"/r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll \"{launcherCs}\"";

                var psi = new ProcessStartInfo
                {
                    FileName = CscExePath,
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (Process proc = Process.Start(psi))
                {
                    string stdErr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit();
                    if (proc.ExitCode == 0 && File.Exists(fullOut))
                    {
                        Debug.Log($"[Zindan] Portable single-file EXE built: {fullOut}");
                    }
                    else
                    {
                        Debug.LogWarning($"[Zindan] Single-file EXE compile failed (exit {proc.ExitCode}): {stdErr}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Zindan] Single-file EXE packaging error: {ex.Message}");
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { /* ignore temp cleanup failure */ }
            }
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
