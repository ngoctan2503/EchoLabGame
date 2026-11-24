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
    /// <summary>Full Level 07 verification: real movement and raycasts, real Echo recordings, rotor carrying, pressure rules and the rising water.</summary>
    [InitializeOnLoad]
    public static class Level07Validation
    {
        private static readonly Vector3 Pad1 = new Vector3(-28f, 0.05f, 21f), Pad2 = new Vector3(28f, 0.05f, 21f);
        private static readonly Vector3 RotorStand = new Vector3(27.8f, 0.05f, 39f), PumpStand = new Vector3(0f, 0.05f, 42.3f), StartStand = new Vector3(4.2f, 0.05f, 42.4f);
        private static readonly Vector3 TrainingStand = new Vector3(-3.3f, 0.05f, 4.6f), ExitSpot = new Vector3(0f, 0.05f, 53f), SafePadTop = new Vector3(-9.5f, 1.3f, 26f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelSevenPuzzle puzzle;
        private static LoopDoor exitDoor;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level07Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/18 • Verify full Level 07")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 07 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level07Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level07Path);
            SessionState.SetBool("EchoLab.VerifyLevel07", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel07", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel07", false);
                puzzle = game.Pump;
                exitDoor = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None).First();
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
                    Pass("ALL LEVEL 07 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level07-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 07 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " phase=" + game.Phase + " player=" + game.Player.transform.position.ToString("0.0")
            + " v1=" + puzzle.Valve1 + " v2=" + puzzle.Valve2 + " pressure=" + puzzle.Pressure.ToString("0") + " water=" + puzzle.WaterLevel.ToString("0.00") + " stage=" + puzzle.Stage
            + " part=" + puzzle.HasPart + " installed=" + puzzle.Installed + " running=" + puzzle.Running;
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

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.valve1 != null && puzzle.valve2 != null && puzzle.part != null && puzzle.bay != null && puzzle.startConsole != null, "Level 07 has two valves, a rotor, a pump bay and a start console");
            Check(puzzle.water != null && puzzle.gaugeBar != null && puzzle.safePads.Length >= 3 && puzzle.floodLights.Length >= 4 && puzzle.overheadPath.Length == 2, "Level 07 has water, a pressure gauge, safe pads, flood lights and overhead footsteps");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level07Path && s.enabled), "Level 07 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.waterLoop != null && game.audioProfile.pumpLoop != null && game.audioProfile.captureStinger == firstProfile.captureStinger,
                "Level 07 has its own horror mix, water loop, pump loop and the approved capture screech");
            float apart = PathLength(Pad1, Pad2);
            Check(apart > 45f && PathLength(new Vector3(0, 0, 3.6f), Pad1) < 1000 && PathLength(new Vector3(0, 0, 3.6f), RotorStand) < 1000 && PathLength(RotorStand, PumpStand) < 1000
                && PathLength(StartStand, ExitSpot) < 1000, "The valves are too far apart for one person (" + apart.ToString("0.0") + "m); rotor, pump and exit are all reachable");
            Check(PathLength(new Vector3(12f, 0, 46f), new Vector3(0, 0, 30)) > 1000f, "The caged creature has no walkable route to the pump hall");
            Check(LevelSevenPuzzle.BasePressure - 2 * LevelSevenPuzzle.ValveDrop >= LevelSevenPuzzle.SafeMin && LevelSevenPuzzle.BasePressure - 2 * LevelSevenPuzzle.ValveDrop <= LevelSevenPuzzle.SafeMax
                && LevelSevenPuzzle.BasePressure - LevelSevenPuzzle.ValveDrop > LevelSevenPuzzle.SafeMax, "Only both valves together bring the pressure into the safe band");
            Check(puzzle.safePads.All(p => PathLength(new Vector3(0, 0, 3.6f), new Vector3(p.center.x + (p.center.x < 0 ? 2.4f : -2.4f), 0, p.center.y)) < 1000), "Every safe pad can be reached by its staircase");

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
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed, game.audioProfile.waterLoop })
                Check(Array.Exists(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None), s => s.loop && s.clip == clip && s.isPlaying), "Level 07 audio layer is playing: " + clip.name);

            // Training: two safe valves and a gauge that follow the rule.
            stage = "training";
            game.Player.Teleport(TrainingStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.trainingText.text.Contains("UNSAFE") && puzzle.trainingText.text.Contains("85"), "The training gauge starts unsafe with both valves closed");
            Interact(Device("TRAINING_VALVE_1")); wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.trainingText.text.Contains("UNSAFE") && puzzle.trainingText.text.Contains("63"), "One open training valve is still unsafe");
            Interact(Device("TRAINING_VALVE_2")); wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.trainingText.text.Contains("41") && !puzzle.trainingText.text.Contains("UNSAFE"), "Both training valves open put the practice pressure in the safe band");
            Check(game.CurrentRecording.events.Count == 0 && puzzle.Pressure == 85f, "Training valves are never recorded and do not change the real pressure");

            // Failure messages and real-player-only rules, with no Echoes yet.
            stage = "rules";
            var rotor = Device("PUMP_ROTOR");
            Check(!rotor.Activate(true) && !puzzle.HasPart && rotor.gameObject.activeSelf, "An Echo cannot pick up the rotor");
            game.Player.Teleport(RotorStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(rotor);
            Check(puzzle.HasPart && !rotor.gameObject.activeSelf, "The live player picks up the rotor");
            game.Player.Teleport(PumpStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(puzzle.bay);
            Check(!puzzle.Installed && puzzle.HasPart && puzzle.FailureReason().Contains("VAN 1") && puzzle.FailureReason().Contains("VAN 2"),
                "The rotor cannot be installed while the pressure is wrong, and the message names both valves");
            game.Player.Teleport(StartStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(puzzle.startConsole);
            Check(!puzzle.Running, "The pump cannot start before the rotor is installed");
            game.Player.Teleport(Pad1, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Valve1 && !puzzle.Valve2 && puzzle.Pressure == 63f && !puzzle.PressureSafe && puzzle.FailureReason().Contains("VAN 2") && !puzzle.FailureReason().Contains("VAN 1 chưa"),
                "One held valve gives pressure 63, still unsafe, and only VAN 2 is blamed");
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            Check(!puzzle.HasPart && rotor.gameObject.activeSelf, "Reset puts the rotor back on its shelf and clears what the player carries");

            // Real three-loop solution.
            stage = "loop1";
            var walk = WalkPath(Pad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label == "GIỮ VAN 1" && puzzle.HasValveRecording(1), "First recording is labelled as holding valve 1");

            stage = "loop2";
            walk = WalkPath(Pad2); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label == "GIỮ VAN 2" && puzzle.HasValveRecording(2), "Second recording is labelled as holding valve 2");

            stage = "loop3";
            walk = WalkPath(RotorStand); while (walk.MoveNext()) yield return null;
            Interact(rotor);
            Check(puzzle.HasPart, "The player takes the rotor from the storage shelf");
            walk = WalkPath(PumpStand); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.PressureSafe, 40); while (wait.MoveNext()) yield return null;
            Check(puzzle.Valve1 && puzzle.Valve2 && Mathf.Approximately(puzzle.Pressure, 41f), "Both Echoes hold their valves and the gauge reads 41 (safe)");
            Shot("pressure-safe"); yield return null; yield return null;
            Interact(puzzle.bay);
            Check(puzzle.Installed && !puzzle.HasPart, "The live player installs the rotor while the pressure is safe");
            walk = WalkPath(StartStand); while (walk.MoveNext()) yield return null;
            // Push the water clock to the deadly stage to watch the drain after the pump starts.
            puzzle.testClockOffset = 50f;
            wait = WaitUntil(() => puzzle.WaterLevel > 0.25f, 5); while (wait.MoveNext()) yield return null;
            Check(puzzle.Stage == 3 && puzzle.floodLights.Count(l => !l.enabled) >= 2 && puzzle.water.gameObject.activeSelf, "At the third mark the water is visible and half of the lights are out");
            Shot("water-rising"); yield return null; yield return null;
            float before = puzzle.WaterLevel;
            Interact(puzzle.startConsole);
            Check(puzzle.Running && game.AccessGranted && game.EscapeUnlocked, "Starting the pump with a safe pressure unlocks the simulation block door");
            wait = WaitUntil(() => puzzle.WaterLevel < 0.05f, 8); while (wait.MoveNext()) yield return null;
            Check(before > 0.25f && puzzle.floodLights.All(l => l.enabled), "The water drains once the pump runs and the lights return");
            wait = WaitUntil(() => exitDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            walk = WalkPath(ExitSpot, 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically leaves through the simulation block door within 90 seconds");
            Check(game.Scares.TriggerCount == 0, "The solution never touched the creature or drowned the player");
            Shot("victory"); yield return null; yield return null;

            // Water pressure: stages, safe pads, drowning, and the clear failure message.
            stage = "water";
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !puzzle.Running && !puzzle.Installed && puzzle.WaterLevel < 0f && !exitDoor.IsOpen && rotor.gameObject.activeSelf,
                "Completed Echoes survive retry while the pump, rotor, water and door reset");
            game.Player.Teleport(SafePadTop, Quaternion.identity); game.Player.SetControlEnabled(false);
            puzzle.testClockOffset = 62f;
            wait = WaitUntil(() => puzzle.Stage == 2 && puzzle.WaterLevel > 0.5f, 12); while (wait.MoveNext()) yield return null;
            Check(puzzle.floodLights.Count(l => !l.enabled) >= 2, "At the second mark the electrical systems fail and half of the lights go out");
            puzzle.testClockOffset = 80f;
            wait = WaitUntil(() => puzzle.WaterLevel >= LevelSevenPuzzle.DeadlyWater + 0.1f, 12); while (wait.MoveNext()) yield return null;
            wait = Wait(3.2f); while (wait.MoveNext()) yield return null;
            Check(game.IsPlaying && puzzle.OnSafePad(game.Player.transform.position) && puzzle.DrownProgress == 0f, "Standing on a raised safe pad is safe even when the hall is deep underwater");
            Shot("on-safe-pad"); yield return null; yield return null;
            game.Player.Teleport(new Vector3(0, 0.05f, 30f), Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = WaitUntil(() => puzzle.DrownProgress > 0.3f, 3); while (wait.MoveNext()) yield return null;
            Check(puzzle.WaitingText().Contains("BỆ AN TOÀN"), "The warning tells the player to climb onto a safe pad");
            wait = WaitUntil(() => game.Phase == GamePhase.Scare && game.Scares.LastWasFatal, 5); while (wait.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Phase == GamePhase.GameOver, 4); while (wait.MoveNext()) yield return null;
            Check(game.JournalBody.Contains("vạch 3") && game.JournalBody.Contains("bệ an toàn"), "Drowning explains the cause and the remedy");

            game.Retry(); game.Player.SetControlEnabled(false);
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.Running && puzzle.WaterLevel < 0f && puzzle.testClockOffset == 0f, "Timer expiry resets the pump, the water and the clock");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && puzzle.HasValveRecording(1), "Undo removes a mistaken recording without losing the valve 1 plan");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("07  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Pump != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 07 briefing");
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 07 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level07-" + name + ".png");
    }
}
