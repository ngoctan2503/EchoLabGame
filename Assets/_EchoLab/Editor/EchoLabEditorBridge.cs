using System;
using System.IO;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoLab.Editor
{
    /// <summary>Local-only authoring commands and reproducible validation. Never included in a player build.</summary>
    [InitializeOnLoad]
    public static class EchoLabEditorBridge
    {
        private const string Request = "Library/EchoLab/request.txt";
        private const string Result = "Library/EchoLab/result.txt";
        private static double nextCheck;
        static EchoLabEditorBridge() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextCheck || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            nextCheck = EditorApplication.timeSinceStartup + 0.5;
            if (!File.Exists(Request)) return;
            string command = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                switch (command)
                {
                    case "generate": EchoLabBuilder.Generate(); break;
                    case "upgrade-level1": Level01Upgrade.Apply(); break;
                    case "apply-capture-audio": Level01Upgrade.ApplyCaptureAudio(); break;
                    case "generate-level2": Level02Builder.Generate(); break;
                    case "generate-level3": Level03Builder.Generate(); break;
                    case "generate-level4": Level04Builder.Generate(); break;
                    case "generate-level5": Level05Builder.Generate(); break;
                    case "generate-level6": Level06Builder.Generate(); break;
                    case "generate-level7": Level07Builder.Generate(); break;
                    case "test-level7": Level07Validation.Run(); break;
                    case "test-signs": SignOrientationValidation.Run(); break;
                    case "test-settings": SettingsValidation.Run(); break;
                    case "generate-level8": Level08Builder.Generate(); break;
                    case "test-level8": Level08Validation.Run(); break;
                    case "generate-level9": Level09Builder.Generate(); break;
                    case "test-level9": Level09Validation.Run(); break;
                    case "generate-level10": Level10Builder.Generate(); break;
                    case "test-level10": Level10Validation.Run(); break;
                    case "fix-level-labels": LevelLabelFix.Apply(); break;
                    case "test-level6": Level06Validation.Run(); break;
                    case "test-level5": Level05Validation.Run(); break;
                    case "test-level4": Level04Validation.Run(); break;
                    case "test-level3": Level03Validation.Run(); break;
                    case "test-level2": Level02Validation.Run(); break;
                    case "refresh": AssetDatabase.Refresh(); break;
                    case "upgrade-monster": MonsterUpgrade.Apply(); break;
                    case "upgrade-character": CharacterPresentationUpgrade.Apply(); break;
                    case "inspect-character": CharacterPresentationUpgrade.Inspect(); break;
                    case "test-character": CharacterPresentationValidation.Run(); break;
                    case "test-character-runtime": CharacterRuntimeValidation.Run(); break;
                    case "clear-console":
                        typeof(EditorApplication).Assembly.GetType("UnityEditor.LogEntries")?.GetMethod("Clear")?.Invoke(null, null);
                        break;
                    case "sign-report":
                        string signs = "";
                        foreach (var label in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                            signs += label.text.Replace("\n", " / ") + " : " + label.GetComponent<Renderer>().bounds.size + "\n";
                        File.WriteAllText("Library/EchoLab/signs.txt", signs);
                        break;
                    case "menu":
                        if (EditorApplication.isPlaying) EchoGame.Instance.ReturnToMenu();
                        else EditorSceneManager.OpenScene(EchoLabBuilder.Menu);
                        break;
                    case "play": EditorApplication.isPlaying = true; break;
                    case "stop": EditorApplication.isPlaying = false; break;
                    case "focus-game":
                        EditorApplication.isPaused = false;
                        var gameView = typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView");
                        EditorWindow.GetWindow(gameView).Focus();
                        break;
                    case "status":
                        File.WriteAllText("Library/EchoLab/editor-status.txt", "Playing=" + EditorApplication.isPlaying
                            + " Paused=" + EditorApplication.isPaused + " Frame=" + Time.frameCount
                            + " Focus=" + EditorWindow.focusedWindow?.GetType().Name);
                        break;
                    case "begin": EchoGame.Instance.BeginFirstLoop(); break;
                    case "guide": EchoGame.Instance.OpenHelp(); break;
                    case "pause": EchoGame.Instance.Pause(); break;
                    case "resume": EchoGame.Instance.Resume(); break;
                    case "validate": EchoLabValidation.RunEditChecks(); break;
                    case "test": EchoLabValidation.RunPlayChecks(); break;
                    case "test-capture-audio": EchoLabValidation.RunCaptureAudioChecks(); break;
                    case "build": BuildWindows(); break;
                    default:
                        if (command.StartsWith("capture:"))
                        {
                            string filename = Path.GetFileName(command.Substring(8));
                            Directory.CreateDirectory("Library/EchoLab/Captures");
                            ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/" + filename);
                        }
                        else throw new ArgumentException("Unknown ECHO LAB editor command: " + command);
                        break;
                }
                File.WriteAllText(Result, "OK: " + command + "\n" + DateTime.Now.ToString("O"));
            }
            catch (Exception ex)
            {
                File.WriteAllText(Result, "ERROR: " + command + "\n" + ex);
                Debug.LogException(ex);
            }
        }

        [MenuItem("ECHO LAB/04 • Build Windows game")]
        public static void BuildWindows()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building.");
            Directory.CreateDirectory("Builds/Windows");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { EchoLabBuilder.Menu, EchoLabBuilder.Level01, EchoSceneCatalog.Level02Path, EchoSceneCatalog.Level03Path, EchoSceneCatalog.Level04Path, EchoSceneCatalog.Level05Path, EchoSceneCatalog.Level06Path, EchoSceneCatalog.Level07Path, EchoSceneCatalog.Level08Path, EchoSceneCatalog.Level09Path, EchoSceneCatalog.Level10Path },
                locationPathName = "Builds/Windows/EchoLab.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Player build: " + report.summary.result);
            File.WriteAllText("Builds/Windows/BUILD-INFO.txt", "ECHO LAB\nUnity " + Application.unityVersion
                + "\nWindows x64\nBuild successful\n" + DateTime.Now.ToString("O")
                + "\nStart EchoLab.exe. The Data folder must stay beside the executable.\n");
            Debug.Log("ECHO LAB: Windows build succeeded. " + report.summary.totalSize + " bytes.");
        }
    }
}
