using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EchoLab.Editor
{
    /// <summary>
    /// Checks that every upright text sign a player can see from the usual standing points of the Level 05-07 start rooms reads correctly
    /// (a TextMesh is mirrored when seen from behind).
    /// </summary>
    [InitializeOnLoad]
    public static class SignOrientationValidation
    {
        private struct View { public Vector3 stand, look; public string name; }
        private static IEnumerator suite;
        private static EchoGame game;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        static SignOrientationValidation() { EditorApplication.update += Tick; }

        private static readonly Dictionary<int, View[]> Views = new Dictionary<int, View[]>
        {
            { 5, new[] {
                new View { name = "decoding log (west wall)", stand = new Vector3(-3.6f, 0.05f, 5f), look = new Vector3(-5.4f, 1.8f, 5f) },
                new View { name = "example board (east wall)", stand = new Vector3(3.5f, 0.05f, 5f), look = new Vector3(5.8f, 2.2f, 5f) },
                new View { name = "archive sign (south wall)", stand = new Vector3(0f, 0.05f, 4f), look = new Vector3(0f, 2.6f, 0.3f) },
                new View { name = "practice room sign (north wall)", stand = new Vector3(0f, 0.05f, 6f), look = new Vector3(0f, 3.3f, 9.8f) } } },
            { 6, new[] {
                new View { name = "optics log (east wall)", stand = new Vector3(3.4f, 0.05f, 5f), look = new Vector3(5.2f, 2.0f, 5f) },
                new View { name = "practice mirror and angle label", stand = new Vector3(1.4f, 0.05f, 3.2f), look = new Vector3(3f, 1.8f, 2f) },
                new View { name = "practice bench (west)", stand = new Vector3(-2.6f, 0.05f, 3.2f), look = new Vector3(-5.3f, 1.6f, 2f) },
                new View { name = "bench signs (north wall)", stand = new Vector3(0f, 0.05f, 6f), look = new Vector3(0f, 2.8f, 9.8f) } } },
            { 7, new[] {
                new View { name = "pump log (east wall)", stand = new Vector3(3.4f, 0.05f, 5f), look = new Vector3(5.2f, 2.0f, 5f) },
                new View { name = "training valves (west wall)", stand = new Vector3(-3.3f, 0.05f, 4.6f), look = new Vector3(-5.4f, 1.6f, 4.6f) },
                new View { name = "training gauge (north wall)", stand = new Vector3(0f, 0.05f, 6.2f), look = new Vector3(-4f, 2.5f, 9.8f) },
                new View { name = "annex sign (south wall)", stand = new Vector3(0f, 0.05f, 4f), look = new Vector3(0f, 2.6f, 0.3f) } } },
        };

        [MenuItem("ECHO LAB/19 • Verify sign orientation (Level 05-07)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting the sign check.");
            EditorSceneManager.OpenScene(EchoSceneCatalog.Level05Path);
            SessionState.SetBool("EchoLab.VerifySigns", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifySigns", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifySigns", false);
                background = Application.runInBackground;
                Application.runInBackground = true;
                game.VerificationInProgress = true;
                results.Clear();
                suite = Verify();
            }
            if (suite == null) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            try
            {
                if (!suite.MoveNext())
                {
                    results.Add("PASS: ALL SIGN ORIENTATION CHECKS PASSED"); Report();
                    suite = null; Application.runInBackground = background;
                    if (game != null) game.VerificationInProgress = false;
                }
            }
            catch (Exception e)
            {
                results.Add("FAIL: " + e); Report(); suite = null;
                Application.runInBackground = background;
                if (game != null) { game.VerificationInProgress = false; game.Pause(); }
                Debug.LogException(e);
            }
        }

        private static void Report() => File.WriteAllText("Library/EchoLab/sign-validation.txt", string.Join("\n", results));

        private static IEnumerator Verify()
        {
            Directory.CreateDirectory("Library/EchoLab/Captures");
            foreach (int level in new[] { 5, 6, 7 })
            {
                if (game.LevelNumber != level)
                {
                    game.StartLevel(level);
                    float until = Time.unscaledTime + 8;
                    while (EchoGame.Instance == null || EchoGame.Instance.LevelNumber != level || EchoGame.Instance.Scares == null || EchoGame.Instance.Phase != GamePhase.Briefing)
                    {
                        if (Time.unscaledTime > until) throw new TimeoutException("Level " + level + " did not load");
                        yield return null;
                    }
                    game = EchoGame.Instance; game.VerificationInProgress = true;
                }
                game.BeginFirstLoop(); game.Player.SetControlEnabled(false);
                for (int i = 0; i < 10; i++) yield return null;
                int viewIndex = 0;
                foreach (var view in Views[level])
                {
                    game.Player.Teleport(view.stand, Quaternion.identity); game.Player.SetControlEnabled(false);
                    Vector3 eye = game.playerCamera.transform.position;
                    game.playerCamera.transform.rotation = Quaternion.LookRotation(view.look - eye);
                    for (int i = 0; i < 6; i++) yield return null;
                    var bad = new List<string>(); int seen = 0;
                    foreach (var label in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                    {
                        var t = label.transform;
                        if (Mathf.Abs(t.forward.y) > 0.5f) continue;
                        Vector3 viewport = game.playerCamera.WorldToViewportPoint(t.position);
                        if (viewport.z < 0.5f || viewport.z > 8f || viewport.x < 0.03f || viewport.x > 0.97f || viewport.y < 0.03f || viewport.y > 0.97f) continue;
                        seen++;
                        if (Vector3.Dot(-t.forward, game.playerCamera.transform.position - t.position) <= 0f) bad.Add("'" + label.text.Replace("\n", " / ") + "'");
                    }
                    if (seen == 0) throw new InvalidOperationException("Level " + level + " view '" + view.name + "' shows no sign, so the check proves nothing");
                    if (bad.Count > 0) throw new InvalidOperationException("Level " + level + " view '" + view.name + "' has mirrored signs: " + string.Join("; ", bad));
                    results.Add("PASS: Level " + level + " / " + view.name + ": " + seen + " sign(s) read correctly"); Report();
                    ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/signs-level" + level + "-" + (viewIndex++) + ".png");
                    for (int i = 0; i < 3; i++) yield return null;
                }
            }
        }
    }
}
