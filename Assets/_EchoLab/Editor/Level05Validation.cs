using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EchoLab.Editor
{
    /// <summary>Full Level 05 verification: real movement, real raycasts, real Echo recordings, and the code is derived from the displayed screens.</summary>
    [InitializeOnLoad]
    public static class Level05Validation
    {
        private static readonly Vector3 Pad1 = new Vector3(-26f, 0.05f, 23f), Pad2 = new Vector3(26f, 0.05f, 23f);
        private static readonly Vector3 HubStand = new Vector3(0f, 0.05f, 22.2f), ExitSpot = new Vector3(0f, 0.05f, 36.8f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelFivePuzzle puzzle;
        private static LoopDoor labDoor;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level05Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/14 • Verify full Level 05")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 05 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level05Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level05Path);
            SessionState.SetBool("EchoLab.VerifyLevel05", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel05", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel05", false);
                puzzle = game.Cipher;
                labDoor = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None).First();
                PlayerPrefs.DeleteKey("EchoLab.Notebook.Level5");
                background = Application.runInBackground;
                Application.runInBackground = true;
                game.VerificationInProgress = true;
                results.Clear(); began = EditorApplication.timeSinceStartup;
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
                    Pass("ALL LEVEL 05 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level05-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 05 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " phase=" + game.Phase + " player=" + game.Player.transform.position.ToString("0.0")
            + " s1=" + puzzle.Station1 + " s2=" + puzzle.Station2;
        private static void Trace()
        {
            if (game == null || Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + 2f;
            results.Add("  TRACE " + Where() + " echoes=" + game.Echoes.Count); Report();
        }

        private static float PathLength(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 1.5f, NavMesh.AllAreas)) return -1f;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return float.MaxValue;
            float length = 0;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length;
        }

        /// <summary>Re-derives the code purely from the three on-screen texts, the way a player would.</summary>
        private static string ReadCodeFromScreens()
        {
            var digits = new Dictionary<char, char>();
            foreach (var line in puzzle.ScreenText(0).Split('\n').Skip(1))
                foreach (var part in line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    if (part.Length == 3 && part[1] == ':') digits[part[0]] = part[2];
            var order = puzzle.ScreenText(1).Split('\n')[1].Split(new[] { ' ', '>' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s[0]).ToList();
            var faults = puzzle.ScreenText(2).Split('\n')[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s[0]).ToList();
            string code = "";
            foreach (char id in order) if (!faults.Contains(id)) code += digits[id];
            return code;
        }

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.station1 != null && puzzle.station2 != null && puzzle.terminal != null && puzzle.digitsScreen != null
                && puzzle.orderScreen != null && puzzle.faultScreen != null && puzzle.replayFigure != null, "Level 05 has two decoder stations, three data screens, a computer and a replay figure");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level05Path && s.enabled), "Level 05 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.cipherStinger != null && game.audioProfile.captureStinger == firstProfile.captureStinger,
                "Level 05 has its own horror mix, a replay stinger and the approved capture screech");
            Check(puzzle.Code.Length == LevelFivePuzzle.CodeLength && puzzle.Code.All(char.IsDigit), "The puzzle generated a four-digit code");
            float apart = PathLength(Pad1, Pad2);
            Check(apart > 45f && PathLength(HubStand, Pad1) > 20f && PathLength(HubStand, Pad2) > 20f, "The decoder stations are too far apart for one person to hold both (" + apart.ToString("0.0") + "m)");
            Check(PathLength(new Vector3(0, 0, 3), Pad1) < 1000 && PathLength(Pad2, HubStand) < 1000 && PathLength(HubStand, ExitSpot) < 1000, "Start, both stations, computer and exit form one walkable route");
            Check(PathLength(new Vector3(-12f, 0, 30f), new Vector3(0, 0, 24)) > 1000f, "The caged creature has no walkable route to the hub");

            Directory.CreateDirectory("Library/EchoLab/Captures");
            var wait = Wait(0.2f); while (wait.MoveNext()) yield return null;
            Shot("briefing");
            yield return null; yield return null;
            game.OpenHelp();
            for (int page = 0; page < 4; page++)
            {
                wait = Wait(0.1f); while (wait.MoveNext()) yield return null;
                Shot("guide-" + (page + 1));
                yield return null; yield return null;
                if (page < 3) UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                    .First(b => b.GetComponentInChildren<Text>().text == "TRANG SAU  →").onClick.Invoke();
            }
            game.CloseOverlay();
            Check(game.Elapsed == 0 && game.Phase == GamePhase.Briefing, "All four guide pages can be read without consuming loop time");
            game.BeginFirstLoop(); game.Player.SetControlEnabled(false);
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed })
                Check(Array.Exists(EchoAudio.Instance.GetComponents<AudioSource>(), s => s.loop && s.clip == clip && s.isPlaying), "Level 05 audio layer is playing: " + clip.name);

            // The tutorial journal explains the rule and carries a worked example.
            stage = "journal";
            var journal = UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsSortMode.None).First(d => d.kind == DeviceKind.Journal);
            Check(!game.TryInteract(journal) && game.Phase == GamePhase.Journal && game.JournalBody.Contains("6 3 2 8"), "The decoding log opens in-game and shows a worked example");
            game.CloseOverlay();
            Check(game.IsPlaying && game.CurrentRecording.events.Count == 0, "Reading the log does not record an Echo action");

            // Screens depend on the stations.
            stage = "gating";
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.ScreenText(0).Contains("MẤT TÍN HIỆU") && puzzle.ScreenText(1).Contains("MẤT TÍN HIỆU") && puzzle.ScreenText(2).Contains("CẦN CẢ HAI TRẠM"),
                "With both stations empty all three screens are unreadable");
            game.Player.Teleport(Pad1, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Station1 && !puzzle.Station2 && puzzle.ScreenText(0).Contains("A:") && puzzle.ScreenText(1).Contains("MẤT TÍN HIỆU") && puzzle.ScreenText(2).Contains("CẦN CẢ HAI TRẠM"),
                "Station 1 alone reveals only the digits screen");
            game.Player.Teleport(Pad2, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(!puzzle.Station1 && puzzle.Station2 && puzzle.ScreenText(1).Contains(">") && puzzle.ScreenText(0).Contains("MẤT TÍN HIỆU") && puzzle.ScreenText(2).Contains("CẦN CẢ HAI TRẠM"),
                "Station 2 alone reveals only the reading-order screen");

            // The computer: keypad phase, frozen clock, notebook, and station authentication.
            stage = "keypad";
            game.Player.Teleport(HubStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.2f); while (wait.MoveNext()) yield return null;
            Check(!game.TryInteract(puzzle.terminal) && game.Phase == GamePhase.Code && game.CurrentRecording.events.Count == 0, "The computer opens the keypad and is not recorded");
            float frozen = game.Elapsed;
            puzzle.PressDigit(1); puzzle.PressDigit(2);
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            Check(game.Elapsed == frozen && puzzle.Entered == "12", "The loop clock is frozen while the keypad is open");
            Shot("code-panel"); yield return null; yield return null;
            puzzle.Backspace();
            Check(puzzle.Entered == "1", "Backspace removes the last digit");
            game.OpenHelp();
            Check(game.Phase == GamePhase.Help, "The notebook can be opened from the keypad");
            game.CloseOverlay();
            Check(game.Phase == GamePhase.Code && puzzle.Entered == "1", "Closing the notebook returns to the keypad with the digits intact");
            puzzle.ClearEntry();
            foreach (char c in puzzle.Code) puzzle.PressDigit(c - '0');
            Check(!puzzle.Submit() && !game.AccessGranted && puzzle.Entered == "" && game.Phase == GamePhase.Playing,
                "The correct code is refused while the decoder stations are not both authenticated");
            Check(PlayerPrefs.GetString("EchoLab.Notebook.Level5", "") == "", "Nothing is written to the notebook for a refused code");

            // Real three-loop solution: Echo 1 on station 1, Echo 2 on station 2, then the player reads and enters the code.
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            stage = "loop1";
            var walk = WalkPath(Pad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Station1, "Standing on the pad authenticates station 1");
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label.StartsWith("GIỮ TRẠM 1") && puzzle.HasStationRecording(1), "First recording is labelled as holding station 1");

            stage = "loop2";
            walk = WalkPath(Pad2); while (walk.MoveNext()) yield return null;
            Check(puzzle.Station1 && puzzle.Station2 && game.Echoes.Count == 1, "Echo 1 holds station 1 while the live player holds station 2");
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label.StartsWith("GIỮ TRẠM 2") && puzzle.HasStationRecording(2), "Second recording is labelled as holding station 2");

            stage = "loop3";
            walk = WalkPath(HubStand); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.BothStations, 40); while (wait.MoveNext()) yield return null;
            Check(game.Echoes.Count == 2 && game.Elapsed < 40f, "Both Echoes reach their stations and the screens light up");
            Shot("screens"); yield return null; yield return null;
            string read = ReadCodeFromScreens();
            Check(read.Length == LevelFivePuzzle.CodeLength && read == puzzle.Code, "The code derived from the three screens (" + read + ") matches the computer's code");
            var wrongDigits = read.ToCharArray(); wrongDigits[0] = (char)('0' + (wrongDigits[0] - '0' + 1) % 10);
            string wrong = new string(wrongDigits);
            Interact(puzzle.terminal);
            Check(game.Phase == GamePhase.Code, "A real interaction ray opens the keypad");
            foreach (char c in wrong) puzzle.PressDigit(c - '0');
            Check(!puzzle.Submit() && puzzle.Entered == "" && game.Phase == GamePhase.Code && !puzzle.Solved, "A wrong code is rejected, the entry clears and the keypad stays open");
            foreach (char c in read) puzzle.PressDigit(c - '0');
            Check(puzzle.Submit() && puzzle.Solved && game.AccessGranted && game.EscapeUnlocked && game.Phase == GamePhase.Playing,
                "The correct code with both stations authenticated unlocks the optics lab");
            Check(PlayerPrefs.GetString("EchoLab.Notebook.Level5", "") == puzzle.Code, "The solved code is saved to the campaign notebook");
            wait = WaitUntil(() => puzzle.replayFigure.activeSelf, 2); while (wait.MoveNext()) yield return null;
            Check(puzzle.ScreenText(1).Contains("PHÍA SAU"), "The screens replay the camera footage with a second person behind the player");
            Shot("replay"); yield return null; yield return null;
            wait = WaitUntil(() => labDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            walk = WalkPath(ExitSpot, 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically enters the optics lab within 90 seconds");
            Check(game.Scares.TriggerCount == 0, "The caged creature and the cameras never harmed the player");
            Shot("victory"); yield return null; yield return null;

            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !puzzle.Solved && !game.AccessGranted && !puzzle.replayFigure.activeSelf && !labDoor.IsOpen,
                "Completed Echoes survive retry while the code state, door and replay figure reset");
            string kept = puzzle.Code;
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.Solved && puzzle.Code == kept, "Timer expiry restores the puzzle state but keeps the same data across loops");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && puzzle.HasStationRecording(1) && puzzle.Code == kept, "Undo removes a mistaken recording without losing the station 1 plan or changing the data");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("05  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Cipher != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 05 briefing");
        }

        private static void Interact(LoopInteractable device)
        {
            Vector3 delta = device.transform.position - game.playerCamera.transform.position;
            game.playerCamera.transform.rotation = Quaternion.LookRotation(delta);
            Physics.SyncTransforms();
            bool hit = Physics.Raycast(game.playerCamera.transform.position, delta.normalized, out var info, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Check(hit && info.collider.GetComponentInParent<LoopInteractable>() == device, "Real interaction ray reaches " + device.deviceId);
            game.TryInteract(device);
        }

        private static IEnumerator WalkPath(Vector3 goal, float speed = 3f, bool finishing = false)
        {
            var path = new NavMeshPath();
            NavMesh.SamplePosition(game.Player.transform.position, out var from, 2f, NavMesh.AllAreas);
            NavMesh.SamplePosition(goal, out var to, 2f, NavMesh.AllAreas);
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                throw new InvalidOperationException("No NavMesh path from " + from.position + " to " + goal);
            var corners = path.corners.Skip(1).ToList();
            if (corners.Count == 0 || Vector3.Distance(corners[corners.Count - 1], goal) > 0.2f) corners.Add(goal);
            var controller = game.Player.GetComponent<CharacterController>();
            foreach (var corner in corners)
            {
                float timeout = Time.unscaledTime + 60;
                while (true)
                {
                    var delta = corner - game.Player.transform.position; delta.y = 0;
                    if (delta.magnitude < 0.12f || (finishing && game.Phase == GamePhase.Victory)) break;
                    if (Time.unscaledTime > timeout) throw new TimeoutException("Blocked at " + Where() + " going to " + corner);
                    if (!game.IsPlaying) throw new InvalidOperationException("Traversal interrupted by " + game.Phase + " [" + Where() + "]");
                    game.Player.SetControlEnabled(false);
                    game.Player.transform.rotation = Quaternion.LookRotation(delta);
                    game.playerCamera.transform.localRotation = Quaternion.identity;
                    controller.Move(delta.normalized * Mathf.Min(delta.magnitude, speed * Time.deltaTime));
                    Trace();
                    yield return null;
                }
            }
        }

        private static IEnumerator Wait(float seconds)
        { float until = Time.unscaledTime + seconds; while (Time.unscaledTime < until) { Trace(); yield return null; } }
        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float until = Time.unscaledTime + timeout;
            while (!condition())
            {
                if (Time.unscaledTime > until) throw new TimeoutException("Level 05 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level05-" + name + ".png");
    }
}
