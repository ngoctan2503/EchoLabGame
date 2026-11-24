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
    /// <summary>Full Level 08 verification: real movement and raycasts, real Echo recordings with codes, real and simulated pads, and the gates.</summary>
    [InitializeOnLoad]
    public static class Level08Validation
    {
        private static readonly Vector3 RealPad1 = new Vector3(-6.5f, 0.05f, 22f), FakePad1 = new Vector3(6.5f, 0.05f, 22f);
        private static readonly Vector3 FakePad2 = new Vector3(-6.5f, 0.05f, 40f), RealPad2 = new Vector3(6.5f, 0.05f, 40f);
        private static readonly Vector3 TerminalStand = new Vector3(0f, 0.05f, 57.6f), ExitSpot = new Vector3(0f, 0.05f, 66.6f);
        private static readonly Vector3 ScanStandLeft = new Vector3(-1.0f, 0.05f, 5.2f), ScanStandRight = new Vector3(1.0f, 0.05f, 5.2f), LogStand = new Vector3(3.4f, 0.05f, 2.4f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelEightPuzzle puzzle;
        private static LoopDoor gate1, gate2, exitDoor;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level08Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/22 • Verify full Level 08")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 08 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level08Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level08Path);
            SessionState.SetBool("EchoLab.VerifyLevel08", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel08", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel08", false);
                puzzle = game.Verify;
                var doors = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None);
                gate1 = doors.First(d => d.rule == DoorRule.Verified && d.chamberIndex == 0); gate2 = doors.First(d => d.rule == DoorRule.Verified && d.chamberIndex == 1);
                exitDoor = doors.First(d => d.rule == DoorRule.Access);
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
                    Pass("ALL LEVEL 08 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level08-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 08 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " phase=" + game.Phase + " player=" + game.Player.transform.position.ToString("0.0")
            + " gates=" + puzzle.GateOpen(0) + "/" + puzzle.GateOpen(1) + " pads=" + string.Join(",", puzzle.pads.Select(p => (p.isReal ? "R" : "F") + (p.Valid ? "V" : p.Mismatch ? "M" : p.Occupant != "" ? "o" : "-")));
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

        private static LoopInteractable Device(string id) =>
            UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(d => d.deviceId == id);
        private static VerifyPad PadAt(Vector3 position) => puzzle.pads.First(p => Vector3.Distance(new Vector3(p.transform.position.x, 0, p.transform.position.z), new Vector3(position.x, 0, position.z)) < 0.5f);

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.pads.Length == 4 && puzzle.scanners.Length == 2 && puzzle.echoTags.Length == 3 && puzzle.terminal != null && puzzle.authLog != null,
                "Level 08 has four verification pads, two test scanners, three Echo tags, an authentication log and a terminal");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level08Path && s.enabled), "Level 08 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.captureStinger == firstProfile.captureStinger, "Level 08 has its own horror mix and the approved capture screech");
            var allCodes = new[] { puzzle.Code(0), puzzle.Code(1), puzzle.Code(2) };
            Check(allCodes.Distinct().Count() == 3 && allCodes.All(c => c.Length == 3), "The three Echo codes are distinct three-character codes (" + string.Join(",", allCodes) + ")");
            var real1 = PadAt(RealPad1); var fake1 = PadAt(FakePad1); var fake2 = PadAt(FakePad2); var real2 = PadAt(RealPad2);
            Check(real1.isReal && real2.isReal && !fake1.isReal && !fake2.isReal && real1.checkpoint == 0 && real2.checkpoint == 1, "Each control point has exactly one real pad and one simulated pad; the real side differs between the points");
            Check(real1.requirement == puzzle.Code(0) && real2.requirement == puzzle.Code(1) && !allCodes.Contains(fake1.requirement) && !allCodes.Contains(fake2.requirement)
                && fake1.requirement != real1.requirement && fake2.requirement != real2.requirement, "Real pads require the matching Echo code; simulated pads show a code no Echo will ever carry");
            Check(real1.plaque.text.Contains("REC-" + puzzle.Code(0)) && fake1.plaque.text.Contains("REC-" + fake1.requirement) && real1.plaque.text != fake1.plaque.text, "The plaques display the required codes");
            Check(gate1 != null && gate2 != null && !gate1.IsOpen && !gate2.IsOpen && exitDoor != null, "Both control gates and the exit door start closed");
            Check(PathLength(new Vector3(0, 0, 3.6f), RealPad1) < 1000 && PathLength(RealPad1, RealPad2) < 1000 && PathLength(RealPad2, TerminalStand) < 1000 && PathLength(TerminalStand, ExitSpot) < 1000,
                "Test room, both control halls, terminal and exit form one walkable route");
            Check(PathLength(new Vector3(8f, 0, 26f), new Vector3(0, 0, 20)) > 1000f, "The caged creature has no walkable route to the control hall");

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
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed })
                Check(Array.Exists(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None), s => s.loop && s.clip == clip && s.isPlaying), "Level 08 audio layer is playing: " + clip.name);

            // Training scanners and the log.
            stage = "training";
            game.Player.Teleport(ScanStandLeft, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("AUTH_SCANNER_REAL")); wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            Check(puzzle.scannerScreens[0].text.Contains("AUTH OK") && puzzle.scannerScreens[0].text.Contains("REC-DEMO"), "Scanning the real demo Echo reports an authentication code and an active sensor");
            game.Player.Teleport(ScanStandRight, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("AUTH_SCANNER_FAKE")); wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            Check(puzzle.scannerScreens[1].text.Contains("NO AUTH CODE") && puzzle.scannerScreens[1].text.Contains("NONE"), "Scanning the projection reports no authentication code and no sensor contact");
            Check(game.CurrentRecording.events.Count == 0, "Test scans are never recorded");
            game.Player.Teleport(LogStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(puzzle.authLog);
            Check(game.Phase == GamePhase.Journal && game.JournalBody.Contains("REC-" + puzzle.Code(0)) && game.JournalBody.Contains("Máy quét thử"), "The authentication log opens and lists the codes and the test scans");
            game.CloseOverlay();

            // The live player has no code and cannot verify; simulated pads explain themselves.
            stage = "player-on-pads";
            game.Player.Teleport(RealPad1, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.5f); while (wait.MoveNext()) yield return null;
            Check(!puzzle.GateOpen(0) && !gate1.IsOpen, "The live player standing on a real pad does not open the gate (only an Echo code verifies)");
            game.Player.Teleport(FakePad1, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.5f); while (wait.MoveNext()) yield return null;
            Check(puzzle.LastMessage.Contains("BỆ MÔ PHỎNG") && !puzzle.GateOpen(0), "Standing on a simulated pad says it has no sensor");

            // Experiment 1: an Echo on the SIMULATED pad never opens the gate.
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            stage = "fake-pad-loop";
            var walk = WalkPath(FakePad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label.StartsWith("REC-" + puzzle.Code(0)) && game.Recordings[0].label.Contains("BỆ PHẢI"), "The HUD labels Echo 01 with its code and the pad it holds");
            wait = WaitUntil(() => PadAt(FakePad1).Occupant == puzzle.Code(0), 20); while (wait.MoveNext()) yield return null;
            wait = Wait(1.2f); while (wait.MoveNext()) yield return null;
            Check(!PadAt(FakePad1).Valid && !puzzle.GateOpen(0) && !gate1.IsOpen, "A real Echo on a simulated pad does not open the gate: there is no sensor there");
            Check(puzzle.echoTags[0].gameObject.activeSelf && puzzle.echoTags[0].text == "REC-" + puzzle.Code(0), "The Echo wears a floating tag with the same code the HUD shows");
            game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 0, "Undoing the Echo removes the recording");
            Check(!puzzle.echoTags[0].gameObject.activeSelf, "Undoing the Echo hides its tag");

            // Experiment 2: the right pad but the wrong code (Echo 02 on control point 1).
            stage = "wrong-code";
            walk = WalkPath(FakePad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            walk = WalkPath(RealPad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label.StartsWith("REC-" + puzzle.Code(1)), "The second recording carries the second code");
            wait = WaitUntil(() => PadAt(RealPad1).Occupant == puzzle.Code(1), 25); while (wait.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            Check(PadAt(RealPad1).Mismatch && !puzzle.GateOpen(0) && puzzle.WaitingText().Contains("KHÔNG KHỚP"), "A real Echo with the wrong code on the real pad leaves the gate closed and the HUD says the codes do not match");
            Shot("wrong-code"); yield return null; yield return null;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 0, "Both mistaken Echoes are removed");

            // The real solution.
            stage = "loop1";
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            walk = WalkPath(RealPad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label.StartsWith("REC-" + puzzle.Code(0)), "Echo 01 is recorded on the real pad of control point 1");

            stage = "loop2";
            walk = WalkPath(new Vector3(0, 0.05f, 24f)); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.GateOpen(0) && gate1.IsOpen, 25); while (wait.MoveNext()) yield return null;
            Check(PadAt(RealPad1).Valid && PadAt(RealPad1).Occupant == puzzle.Code(0), "Echo 01 stands on the real pad with the matching code and gate 1 opens");
            Shot("gate1-open"); yield return null; yield return null;
            walk = WalkPath(RealPad2); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            Check(game.Elapsed < 40f, "The player passes gate 1 while Echo 01 holds it");
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label.StartsWith("REC-" + puzzle.Code(1)) && game.Recordings[1].label.Contains("BỆ PHẢI"), "Echo 02 is recorded on the real pad of control point 2 (the other side)");

            stage = "loop3";
            walk = WalkPath(TerminalStand); while (walk.MoveNext()) yield return null;
            Check(puzzle.GateOpen(0) && puzzle.GateOpen(1) && gate1.IsOpen && gate2.IsOpen, "Both Echoes hold their real pads and both gates are open when the player reaches the monitoring room");
            Shot("monitoring-room"); yield return null; yield return null;
            Interact(puzzle.terminal);
            Check(game.AccessGranted && game.EscapeUnlocked && PlayerPrefs.GetString("EchoLab.Notebook.Level8", "").Contains("E-09"), "The terminal releases the power-feed data and saves it to the notebook");
            wait = WaitUntil(() => exitDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            walk = WalkPath(ExitSpot, 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically leaves through the exit door within 90 seconds");
            Check(game.Scares.TriggerCount == 0, "The solution never touched the caged creature");
            Shot("victory"); yield return null; yield return null;

            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !game.AccessGranted && !gate1.IsOpen && !gate2.IsOpen && !exitDoor.IsOpen && !puzzle.GateOpen(0),
                "Completed Echoes survive retry while gates, exit and verification reset");
            string kept = puzzle.Code(0);
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.GateOpen(0) && puzzle.Code(0) == kept, "Timer expiry resets the gates but keeps the same Echo codes");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && puzzle.Code(0) == kept, "Undo removes recordings without changing the codes");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("08  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Verify != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 08 briefing");
        }

        private static void Interact(LoopInteractable device)
        {
            var collider = device.GetComponentInChildren<Collider>();
            Vector3 aim = collider != null ? collider.bounds.center : device.transform.position;
            Vector3 delta = aim - game.playerCamera.transform.position;
            game.playerCamera.transform.rotation = Quaternion.LookRotation(delta);
            Physics.SyncTransforms();
            bool hit = Physics.Raycast(game.playerCamera.transform.position, delta.normalized, out var info, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            if (!(hit && info.collider.GetComponentInParent<LoopInteractable>() == device)) throw new InvalidOperationException("Interaction ray misses " + device.deviceId + " [" + Where() + "]");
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 08 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level08-" + name + ".png");
    }
}
