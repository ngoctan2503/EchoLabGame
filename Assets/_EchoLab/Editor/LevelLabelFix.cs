using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EchoLab.Editor
{
    /// <summary>
    /// The opening sign of Levels 02-07 used to read the facility floor ("LEVEL -04" in Level 02). It now shows the real level number.
    /// This edits the saved scenes in place instead of regenerating them, so hand edits made in the scenes are preserved.
    /// </summary>
    public static class LevelLabelFix
    {
        private static readonly (string path, int level)[] Scenes =
        {
            (EchoSceneCatalog.Level02Path, 2), (EchoSceneCatalog.Level03Path, 3), (EchoSceneCatalog.Level04Path, 4),
            (EchoSceneCatalog.Level05Path, 5), (EchoSceneCatalog.Level06Path, 6), (EchoSceneCatalog.Level07Path, 7)
        };

        [MenuItem("ECHO LAB/20 • Fix level numbers on opening signs")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play first.");
            string original = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            var report = new StringBuilder();
            foreach (var (path, level) in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int changed = 0;
                foreach (var label in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var match = Regex.Match(label.text, @"LEVEL -0\d");
                    if (!match.Success) continue;
                    label.text = label.text.Replace(match.Value, "LEVEL 0" + level);
                    label.gameObject.name = label.text;
                    changed++;
                }
                if (changed > 0) EditorSceneManager.SaveScene(scene);
                report.AppendLine(Path.GetFileName(path) + ": " + changed + " sign(s) updated to LEVEL 0" + level);
            }
            if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            File.WriteAllText("Library/EchoLab/level-label-fix.txt", report.ToString());
            Debug.Log("ECHO LAB: level numbers on opening signs updated.\n" + report);
        }
    }
}
