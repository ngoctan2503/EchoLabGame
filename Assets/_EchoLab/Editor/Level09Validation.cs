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
    /// <summary>Full Level 09 verification: real movement and raycasts, real Echo recordings, the permission station, three breakers, gates and the old route.</summary>
    [InitializeOnLoad]
    public static class Level09Validation
    {
        private static readonly Vector3 StationSpot = new Vector3(-6.5f, 0.05f, 22f);
        private static readonly Vector3 StandA = new Vector3(7.6f, 0.05f, 22f), StandB = new Vector3(7.6f, 0.05f, 44f), StandC = new Vector3(7.6f, 0.05f, 63f);
        private static readonly Vector3 BeforeGateA = new Vector3(0f, 0.05f, 31f), BeforeGateB = new Vector3(0f, 0.05f, 51f), ExitSpot = new Vector3(0f, 0.05f, 78.4f);
        private static readonly Vector3 ModelStand = new Vector3(0f, 0.05f, 4.9f), LogStand = new Vector3(3.4f, 0.05f, 2.4f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelNinePuzzle puzzle;
        private static LoopDoor gateA, gateB, oldRoute, coreDoor;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level09Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/24 • Verify full Level 09")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 09 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level09Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level09Path);
            SessionState.SetBool("EchoLab.VerifyLevel09", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel09", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel09", false);
                puzzle = game.Breakers;
                var doors = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None);
                gateA = doors.First(d => d.rule == DoorRule.Branch && d.chamberIndex == 0); gateB = doors.First(d => d.rule == DoorRule.Branch && d.chamberIndex == 1);
                oldRoute = doors.First(d => d.rule == DoorRule.Branch && d.chamberIndex == 2); coreDoor = doors.First(d => d.rule == DoorRule.Access);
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
                    Pass("ALL LEVEL 09 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level09-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 09 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " phase=" + game.Phase + " player=" + game.Player.transform.position.ToString("0.0")
            + " station=" + puzzle.StationHeld + " cuts=" + puzzle.Cut(0) + "/" + puzzle.Cut(1) + "/" + puzzle.Cut(2) + " gates=" + gateA.IsOpen + "/" + gateB.IsOpen + " old=" + oldRoute.IsOpen + " msg=" + puzzle.LastMessage;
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
            Check(puzzle != null && puzzle.station != null && puzzle.breakers.Length == 3 && puzzle.breakers.All(b => b != null) && puzzle.model != null && puzzle.powerLog != null
                && puzzle.zone0Lights.Length > 0 && puzzle.zone1Lights.Length > 0 && puzzle.zone2Lights.Length > 0,
                "Level 09 has a permission station, three breakers, a scale model, a power log and three light zones");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level09Path && s.enabled), "Level 09 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.captureStinger == firstProfile.captureStinger, "Level 09 has its own horror mix and the approved capture screech");
            Check(gateA != null && gateB != null && oldRoute != null && coreDoor != null && !gateA.IsOpen && !gateB.IsOpen && !coreDoor.IsOpen, "Both gates and the core door start closed");
            Check(PathLength(new Vector3(0, 0, 3.6f), StationSpot) < 1000 && PathLength(StationSpot, StandA) < 1000 && PathLength(StandA, StandB) < 1000
                && PathLength(StandB, StandC) < 1000 && PathLength(StandC, ExitSpot) < 1000, "Prep room, station, three breakers and the core passage form one walkable route");
            Check(PathLength(new Vector3(8f, 0, 28f), new Vector3(0, 0, 20)) > 1000f, "The caged creature has no walkable route out of its cell");
            Check(PathLength(new Vector3(0, 0, 3.6f), new Vector3(-12, 0, 18)) < 1000f, "The old west route is a walkable alternative from the prep room to the hub");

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
            wait = Wait(2.2f); while (wait.MoveNext()) yield return null;
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed })
                Check(Array.Exists(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None), s => s.loop && s.clip == clip && s.isPlaying), "Level 09 audio layer is playing: " + clip.name);
            Check(oldRoute.IsOpen && oldRoute.barrier != null && !oldRoute.barrier.enabled, "The old west route starts open");

            // Training: scale model and power log (neither is ever recorded).
            stage = "training";
            game.Player.Teleport(ModelStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("BREAKER_MODEL"));
            wait = Wait(1.0f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelText.text.Contains("NO STATION"), "The scale model first shows breakers locked while no station is held");
            wait = Wait(3.0f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelText.text.Contains("GATE A OPEN"), "The scale model then shows station held and gate A opening");
            wait = Wait(4.2f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelText.text.Contains("OLD ROUTE CLOSED"), "The scale model shows breaker B opening gate B and closing the old route");
            wait = Wait(4.0f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelText.text.Contains("CORE ACCESS"), "The scale model ends with breaker C opening core access");
            Check(game.CurrentRecording.events.Count == 0, "Model and log interactions are never recorded");
            game.Player.Teleport(LogStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("POWER_LOG"));
            Check(game.Phase == GamePhase.Journal && game.JournalBody.Contains("TRẠM CHO PHÉP") && game.JournalBody.Contains("Cổng A"), "The power log opens and lists the station, breakers and gates");
            game.CloseOverlay();

            // Rule tests with the player alone: breakers are locked without a station.
            stage = "locked";
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            float baseIntensity = puzzle.zone0Lights[0].intensity;
            game.Player.Teleport(StandA, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(puzzle.Prompt(Device("BREAKER_A")).Contains("khóa") && puzzle.Prompt(Device("BREAKER_A")).Contains("trạm cho phép đang trống"), "Breaker A's prompt explains it is locked because the station is empty");
            Interact(Device("BREAKER_A"));
            Check(!puzzle.Cut(0) && !gateA.IsOpen && puzzle.LastMessage.Contains("BỘ NGẮT A BỊ KHÓA") && game.CurrentRecording.events.Count == 0, "Cutting A with an empty station is refused with a clear message and is not recorded");
            game.Player.Teleport(StandB, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(puzzle.Prompt(Device("BREAKER_B")).Contains("bộ ngắt A phải được cắt trước"), "Breaker B's prompt says A must be cut first");
            Check(!puzzle.ThrowBreaker(Device("BREAKER_B"), true) && !puzzle.Cut(1), "An Echo cutting B before A is refused too");
            game.Player.Teleport(StationSpot, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.5f); while (wait.MoveNext()) yield return null;
            Check(puzzle.StationHeld && puzzle.stationText.text.Contains("HELD"), "Standing on the station marks it held and updates its sign");

            // The real solution: Echo 1 holds the station, Echo 2 cuts A, Echo 3 cuts B, the player cuts C.
            stage = "loop1";
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            var walk = WalkPath(StationSpot); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label.Contains("GIỮ TRẠM"), "Echo 01 is recorded holding the permission station");

            stage = "loop2";
            walk = WalkPath(StandA); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.StationHeld, 25); while (wait.MoveNext()) yield return null;
            Interact(Device("BREAKER_A"));
            Check(puzzle.Cut(0) && game.CurrentRecording.events.Any(e => e.targetId == "BREAKER_A"), "With Echo 01 on the station, breaker A cuts and is recorded");
            wait = WaitUntil(() => gateA.IsOpen && !gateA.barrier.enabled, 5); while (wait.MoveNext()) yield return null;
            Check(puzzle.zone0Lights[0].intensity < baseIntensity * 0.5f, "Cutting A darkens branch 1 (emergency lighting)");
            Shot("breaker-a"); yield return null; yield return null;
            Interact(Device("BREAKER_A"));
            Check(puzzle.Cut(0), "Cutting A again does nothing (latched for the loop)");
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label.Contains("NGẮT A"), "Echo 02 is recorded cutting breaker A");

            stage = "loop3";
            walk = WalkPath(BeforeGateA); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.Cut(0) && gateA.IsOpen && !gateA.barrier.enabled, 25); while (wait.MoveNext()) yield return null;
            Check(puzzle.StationHeld, "Echo 01 holds the station while Echo 02 replays its cut and gate A opens");
            walk = WalkPath(StandB); while (walk.MoveNext()) yield return null;
            Check(puzzle.Prompt(Device("BREAKER_B")).Contains("→"), "Breaker B shows a preview of its effects once A is cut");
            Interact(Device("BREAKER_B"));
            Check(puzzle.Cut(1), "Breaker B cuts once A is cut and the station is held");
            wait = WaitUntil(() => gateB.IsOpen && !oldRoute.IsOpen && oldRoute.barrier.enabled, 5); while (wait.MoveNext()) yield return null;
            Check(true, "Cutting B opens gate B and closes the old west route");
            Check(puzzle.zone1Lights[0].intensity < 5.6f * 0.5f, "Cutting B darkens branch 2");
            Check(PathLength(StandB, StandC) < 1000, "The main route to branch 3 remains walkable after the old route closes");
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 3 && game.Recordings[2].label.Contains("NGẮT B"), "Echo 03 is recorded cutting breaker B");

            stage = "loop4";
            walk = WalkPath(BeforeGateA); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => gateA.IsOpen && !gateA.barrier.enabled, 25); while (wait.MoveNext()) yield return null;
            walk = WalkPath(BeforeGateB); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.Cut(1) && gateB.IsOpen && !gateB.barrier.enabled, 40); while (wait.MoveNext()) yield return null;
            Check(puzzle.Cut(0) && puzzle.Cut(1) && puzzle.StationHeld, "The three Echoes have held the station and cut A and B when the player reaches gate B");
            walk = WalkPath(StandC); while (walk.MoveNext()) yield return null;
            Shot("branch-3"); yield return null; yield return null;
            Interact(Device("BREAKER_C"));
            Check(puzzle.Cut(2) && game.AccessGranted && game.EscapeUnlocked, "The player cuts breaker C: branch 3 is isolated and the core is unlocked");
            wait = WaitUntil(() => coreDoor.IsOpen && !coreDoor.barrier.enabled, 5); while (wait.MoveNext()) yield return null;
            Check(coreDoor.IsOpen && !coreDoor.barrier.enabled, "The core door opens once branch C is isolated");
            walk = WalkPath(ExitSpot, 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically enters the core passage within 90 seconds");
            Check(game.Scares.TriggerCount == 0, "The solution never touched the caged creature");
            Shot("victory"); yield return null; yield return null;

            game.Retry(); game.Player.SetControlEnabled(false);
            wait = Wait(1.2f); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !game.AccessGranted && !puzzle.Cut(0) && !puzzle.Cut(1) && !puzzle.Cut(2) && !gateA.IsOpen && !gateB.IsOpen && !coreDoor.IsOpen && oldRoute.IsOpen,
                "Retry keeps the three Echoes while breakers, gates, core door and the old route return to their start state");
            Check(Mathf.Approximately(puzzle.zone0Lights[0].intensity, baseIntensity), "Retry restores the branch lighting");
            game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 2, "Undo removes the last Echo");
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.Cut(0) && !gateA.IsOpen, "Timer expiry resets breakers and gates");
            game.loopDuration = 90;
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("09  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Breakers != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 09 briefing");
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 09 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level09-" + name + ".png");
    }
}
