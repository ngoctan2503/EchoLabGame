using System;
using System.IO;
using System.Linq;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoLab.Editor
{
    public static class EchoLabEditorBridge
    {
        [MenuItem("ECHO LAB/04 • Build Windows game")]
        public static void BuildWindows()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building.");
            Directory.CreateDirectory("Builds/Windows");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EchoSceneCatalog.LevelPaths,
                locationPathName = "Builds/Windows/EchoLab.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Player build: " + report.summary.result);
            File.WriteAllText("Builds/Windows/BUILD-INFO.txt", "ECHO LAB\nUnity " + Application.unityVersion
                + "\nWindows x64 / 5 levels\nBuild successful\n" + DateTime.Now.ToString("O")
                + "\nStart EchoLab.exe. The Data folder must stay beside the executable.\n");
            Debug.Log("ECHO LAB: Windows build succeeded. " + report.summary.totalSize + " bytes.");
        }
    }
}
