using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoLab.Editor
{
    /// <summary>Explicit release commands only; each build gets a fresh output directory.</summary>
    [InitializeOnLoad]
    public static class EchoLabReleaseBuild
    {
        private const string Work = "Library/EchoLab";
        private const string Request = Work + "/release-request.txt";
        private const string PlanFile = Work + "/release-plan.json";
        private const string Icon = "Assets/Branding/ECHO_LAB_Icon_1024.png";
        private static double nextPoll;

        [Serializable]
        private sealed class Plan
        {
            public string unityVersion, editorExecutable, generatedAtUtc, outputDirectory, outputExecutable;
            public string iconAsset, iconSha256, backupDirectory, scriptingBackend;
            public string[] scenes;
        }

        [Serializable]
        private sealed class Status
        {
            public string phase, message, timeUtc, outputDirectory;
        }

        [Serializable]
        private sealed class Summary
        {
            public string result, outputExecutable, completedAtUtc, totalSizeBytes, durationSeconds;
            public int totalErrors, totalWarnings, sceneCount;
            public string[] scenes;
            public string iconAsset, iconSha256;
        }

        static EchoLabReleaseBuild() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll || EditorApplication.isCompiling
                || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
            nextPoll = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(Request)) return;
            string command = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (command == "prepare") Prepare();
                else if (command == "build") BuildPrepared();
                else throw new ArgumentException("Unknown release command: " + command);
            }
            catch (Exception error)
            {
                WriteStatus("FAILED", error.ToString(), "");
                Debug.LogException(error);
            }
        }

        private static void WriteStatus(string phase, string message, string output)
        {
            Directory.CreateDirectory(Work);
            File.WriteAllText(Work + "/release-status.json", JsonUtility.ToJson(new Status {
                phase = phase, message = message, timeUtc = DateTime.UtcNow.ToString("O"), outputDirectory = output
            }, true));
        }

        private static void Prepare()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before preparing a Windows release.");
            if (EditorUtility.scriptCompilationFailed) throw new InvalidOperationException("Fix script compilation errors before building.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Windows x64 build support is not installed for this Editor.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Activate Windows x64 before preparing this release.");
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != "Assets/_EchoLab/Scenes/MainMenu.unity")
                throw new InvalidOperationException("The enabled scene list must start with MainMenu.");
            if (scenes.Distinct().Count() != scenes.Length || scenes.Any(s => !File.Exists(s)))
                throw new InvalidOperationException("The enabled scene list has duplicates or missing files.");
            if (!File.Exists(Icon)) throw new FileNotFoundException("Missing approved horror icon", Icon);
            string source = "Documentation/AppIcon_EchoLab_v2/ECHO_LAB_Icon_1024.png";
            if (!File.Exists(source) || Sha256(Icon) != Sha256(source))
                throw new InvalidOperationException("The imported icon does not match the approved horror icon v2.");

            string stamp = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).ToString("yyyyMMdd_HHmmss");
            string backup = Work + "/ReleaseBackups/" + stamp;
            Directory.CreateDirectory(backup);
            File.Copy("ProjectSettings/ProjectSettings.asset", backup + "/ProjectSettings.asset", false);
            File.Copy("ProjectSettings/EditorBuildSettings.asset", backup + "/EditorBuildSettings.asset", false);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.isDirty) continue;
                EditorSceneManager.SaveScene(scene, backup + "/" + scene.name + ".unity", true);
                if (!string.IsNullOrEmpty(scene.path) && !EditorSceneManager.SaveScene(scene))
                    throw new IOException("Could not save edited scene: " + scene.path);
            }

            var importer = AssetImporter.GetAtPath(Icon) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The icon has not been imported as a texture.");
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
            if (icon == null || icon.width != 1024 || icon.height != 1024)
                throw new InvalidOperationException("Expected the approved 1024-square icon.");
            AssignIcon(NamedBuildTarget.Unknown, icon);
            AssignIcon(NamedBuildTarget.Standalone, icon);
            AssetDatabase.SaveAssets();
            string output = "Builds/Windows_Horror_" + stamp;
            if (Directory.Exists(output)) throw new IOException("Refusing to overwrite an existing release: " + output);
            var plan = new Plan {
                unityVersion = Application.unityVersion, editorExecutable = EditorApplication.applicationPath,
                generatedAtUtc = DateTime.UtcNow.ToString("O"), outputDirectory = output,
                outputExecutable = output + "/EchoLab.exe", scenes = scenes,
                iconAsset = Icon, iconSha256 = Sha256(Icon), backupDirectory = backup,
                scriptingBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone).ToString()
            };
            File.WriteAllText(PlanFile, JsonUtility.ToJson(plan, true));
            WriteStatus("PREPARED", "Windows x64; " + scenes.Length + " scenes; approved horror icon assigned.", output);
        }

        private static void AssignIcon(NamedBuildTarget target, Texture2D icon)
        {
            int[] sizes = PlayerSettings.GetIconSizes(target, IconKind.Any);
            if (sizes.Length == 0) throw new InvalidOperationException("No icon slots for target " + target.TargetName);
            PlayerSettings.SetIcons(target, Enumerable.Repeat(icon, sizes.Length).ToArray(), IconKind.Any);
            Texture2D[] assigned = PlayerSettings.GetIcons(target, IconKind.Any);
            if (assigned.Length != sizes.Length || assigned.Any(t => t != icon))
                throw new InvalidOperationException("Icon assignment did not persist for " + target.TargetName);
        }

        private static void BuildPrepared()
        {
            if (EditorApplication.isPlaying || EditorUtility.scriptCompilationFailed)
                throw new InvalidOperationException("Editor must be stopped and free of compilation errors.");
            if (!File.Exists(PlanFile)) throw new InvalidOperationException("Prepare the release first.");
            Plan plan = JsonUtility.FromJson<Plan>(File.ReadAllText(PlanFile));
            if (Directory.Exists(plan.outputDirectory)) throw new IOException("Output already exists; prepare a fresh release.");
            if (!plan.scenes.SequenceEqual(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)))
                throw new InvalidOperationException("Scene list changed after preparation; prepare again.");
            Directory.CreateDirectory(plan.outputDirectory);
            WriteStatus("BUILDING", "Compiling and packaging Windows x64 Player.", plan.outputDirectory);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = plan.scenes, locationPathName = plan.outputExecutable,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
            });
            var summary = new Summary {
                result = report.summary.result.ToString(), outputExecutable = plan.outputExecutable,
                completedAtUtc = DateTime.UtcNow.ToString("O"), totalSizeBytes = report.summary.totalSize.ToString(),
                durationSeconds = report.summary.totalTime.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                totalErrors = (int)report.summary.totalErrors, totalWarnings = (int)report.summary.totalWarnings,
                sceneCount = plan.scenes.Length, scenes = plan.scenes, iconAsset = plan.iconAsset, iconSha256 = plan.iconSha256
            };
            string json = JsonUtility.ToJson(summary, true);
            File.WriteAllText(Work + "/release-summary.json", json);
            File.WriteAllText(plan.outputDirectory + "/BUILD-REPORT.json", json);
            File.Copy(PlanFile, plan.outputDirectory + "/BUILD-PLAN.json");
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows Player build failed. See release-summary.json and Editor.log.");
            if (!File.Exists(plan.outputExecutable) || !Directory.Exists(plan.outputDirectory + "/EchoLab_Data"))
                throw new IOException("Build output is incomplete.");
            File.WriteAllText(plan.outputDirectory + "/MO_GAME.txt",
                "ECHO LAB - Windows x64\n\nMo EchoLab.exe de choi.\nGiu nguyen toan bo thu muc build, gom EchoLab_Data va cac DLL.\n"
                + "MainMenu va " + (plan.scenes.Length - 1) + " level. Icon kinh di v2.\n"
                + "WASD: di chuyen; chuot: nhin; Shift: chay; E: tuong tac; F: den pin.\n"
                + "Giu R: luu Echo/reset; H: huong dan; M: so do; Esc: tam dung.\n");
            WriteStatus("SUCCEEDED", "Windows x64 release built successfully.", plan.outputDirectory);
            Debug.Log("ECHO LAB RELEASE: " + plan.outputExecutable);
        }

        private static string Sha256(string path)
        {
            using (var algorithm = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
