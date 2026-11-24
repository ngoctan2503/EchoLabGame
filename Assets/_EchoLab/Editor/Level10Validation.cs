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
    /// <summary>Full Level 10 verification: power plate, alarm chain, shutter, isolation seal, authentication, sync window and shutdown, with real movement and Echo recordings.</summary>
    [InitializeOnLoad]
    public static class Level10Validation
    {
        private static readonly Vector3 PowerSpot = new Vector3(-6.5f, 0.05f, 22f), IsoSpot = new Vector3(-6.5f, 0.05f, 62f), IsoOff = new Vector3(-2.5f, 0.05f, 62f);
        private static readonly Vector3 StandAlpha = new Vector3(7.6f, 0.05f, 40f), StandBeta = new Vector3(7.6f, 0.05f, 46f);
        private static readonly Vector3 BeforeShutter = new Vector3(0f, 0.05f, 51f), BeforeRear = new Vector3(0f, 0.05f, 71f), InCore = new Vector3(0f, 0.05f, 78.5f);
        private static readonly Vector3 TerminalStand = new Vector3(0f, 0.05f, 85.4f), ExitSpot = new Vector3(0f, 0.05f, 98.4f);
        private static readonly Vector3 PlanStand = new Vector3(0f, 0.05f, 4.9f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelTenPuzzle puzzle;
        private static LoopDoor shutter, rear, exitDoor;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level10Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/26 • Verify full Level 10")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 10 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level10Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level10Path);
            SessionState.SetBool("EchoLab.VerifyLevel10", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel10", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel10", false);
                puzzle = game.Core;
                var doors = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None);
                shutter = doors.First(d => d.rule == DoorRule.Core && d.chamberIndex == 0); rear = doors.First(d => d.rule == DoorRule.Core && d.chamberIndex == 1);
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
                    Pass("ALL LEVEL 10 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level10-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 10 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " phase=" + game.Phase + " player=" + game.Player.transform.position.ToString("0.0")
            + " power=" + puzzle.PowerOn + " iso=" + puzzle.IsoHeld + " sealed=" + puzzle.Sealed + " auth=" + puzzle.Authed + " lured=" + puzzle.Lured + " doors=" + shutter.IsOpen + "/" + rear.IsOpen + " msg=" + puzzle.LastMessage;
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
        private static Vector3 AuthStand(int i) => new Vector3(7.6f, 0.05f, 79.5f + i * 3f);
        private static int CorrectPanel() => Enumerable.Range(0, 3).First(i => puzzle.authTexts[i].text.Contains(puzzle.AuthCode));

        private static IEnumerator ToCore()
        {
            // Common route of the final run up to standing inside the core: both doors open on their own thanks to the Echoes.
            var walk = WalkPath(BeforeShutter); while (walk.MoveNext()) yield return null;
            var wait = WaitUntil(() => shutter.IsOpen && !shutter.barrier.enabled, 40); while (wait.MoveNext()) yield return null;
            walk = WalkPath(BeforeRear); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => rear.IsOpen && !rear.barrier.enabled, 40); while (wait.MoveNext()) yield return null;
            walk = WalkPath(InCore); while (walk.MoveNext()) yield return null;
        }

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.powerPlate != null && puzzle.isoPlate != null && puzzle.alarms.Length == 2 && puzzle.alarms.All(a => a != null)
                && puzzle.authPanels.Length == 3 && puzzle.authPanels.All(a => a != null) && puzzle.terminal != null && puzzle.planBoard != null
                && puzzle.hallLights.Length > 0 && puzzle.alarmHallLights.Length > 0, "Level 10 has two plates, two alarms, three authentication panels, a terminal and a plan board");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level10Path && s.enabled), "Level 10 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.captureStinger == firstProfile.captureStinger, "Level 10 has its own horror mix and the approved capture screech");
            Check(puzzle.AuthCode.Length == 4 && puzzle.authTexts.Count(t => t.text.Contains(puzzle.AuthCode)) == 1, "Exactly one of the three authentication panels shows the notebook code (" + puzzle.AuthCode + ")");
            Check(shutter != null && rear != null && exitDoor != null && !shutter.IsOpen && !rear.IsOpen && !exitDoor.IsOpen, "The shutter, the isolation rear door and the exit start closed");
            Check(PathLength(new Vector3(0, 0, 3.6f), PowerSpot) < 1000 && PathLength(PowerSpot, StandAlpha) < 1000 && PathLength(StandBeta, BeforeShutter) < 1000
                && PathLength(BeforeShutter, IsoSpot) < 1000 && PathLength(IsoSpot, InCore) < 1000 && PathLength(InCore, TerminalStand) < 1000 && PathLength(TerminalStand, ExitSpot) < 1000
                && Enumerable.Range(0, 3).All(i => PathLength(InCore, AuthStand(i)) < 1000), "Plates, alarms, shutter, rear door, authentication panels, terminal and exit form one walkable route");
            Check(PathLength(new Vector3(8f, 0, 68f), new Vector3(0, 0, 60)) > 1000f, "The caged creature has no walkable route out of its cell");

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
            Check(game.Elapsed == 0 && game.Phase == GamePhase.Briefing, "All four notebook pages (including the authentication code) can be read without consuming loop time");
            game.BeginFirstLoop(); game.Player.SetControlEnabled(false);
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed })
                Check(Array.Exists(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None), s => s.loop && s.clip == clip && s.isPlaying), "Level 10 audio layer is playing: " + clip.name);

            stage = "plan";
            game.Player.Teleport(PlanStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("PLAN_BOARD"));
            Check(game.Phase == GamePhase.Journal && game.JournalBody.Contains("Echo 1") && game.JournalBody.Contains("25 giây") && game.CurrentRecording.events.Count == 0, "The plan board lists the three Echo roles and is never recorded");
            game.CloseOverlay();

            // Rules with the player alone.
            stage = "locked";
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            game.Player.Teleport(StandAlpha, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(puzzle.Prompt(Device("ALARM_ALPHA")).Contains("nguồn lõi chưa được giữ"), "Alarm alpha's prompt explains that it is locked until power is held");
            Interact(Device("ALARM_ALPHA"));
            Check(!puzzle.Lured && puzzle.LastMessage.Contains("BÁO ĐỘNG α BỊ KHÓA") && game.CurrentRecording.events.Count == 0, "Alarm alpha without power is refused with a clear message and is not recorded");
            Check(!puzzle.Alarm(Device("ALARM_BETA"), true), "Alarm beta before alpha is refused");
            game.Player.Teleport(TerminalStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(puzzle.Prompt(Device("CORE_TERMINAL")).Contains("nguồn lõi chưa được giữ"), "The terminal prompt names the missing condition");
            Interact(Device("CORE_TERMINAL"));
            Check(!game.AccessGranted && puzzle.LastMessage.Contains("MÁY TÍNH BỊ KHÓA") && game.CurrentRecording.events.Count == 0, "The terminal refuses to shut the core down and the refusal is not recorded");
            game.Player.Teleport(PowerSpot, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.5f); while (wait.MoveNext()) yield return null;
            Check(puzzle.PowerOn && puzzle.powerText.text.Contains("HELD"), "Standing on the power plate marks power held and updates its sign");
            Check(puzzle.Alarm(Device("ALARM_ALPHA"), true), "With power held, alarm alpha starts the 25 second chain");
            wait = WaitUntil(() => game.Elapsed >= 27f, 60); while (wait.MoveNext()) yield return null;
            Check(!puzzle.Alarm(Device("ALARM_BETA"), true) && !puzzle.Lured, "Alarm beta after more than 25 seconds is refused (chain expired)");

            // The real solution: Echo 1 holds power, Echo 2 runs the alarm chain, Echo 3 holds then releases isolation, the player shuts the core down.
            stage = "loop1";
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            var walk = WalkPath(PowerSpot); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label.Contains("GIỮ NGUỒN"), "Echo 01 is recorded holding core power");

            stage = "loop2";
            walk = WalkPath(StandAlpha); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.PowerOn, 25); while (wait.MoveNext()) yield return null;
            Interact(Device("ALARM_ALPHA"));
            Check(puzzle.ChainOpen && game.CurrentRecording.events.Any(e => e.targetId == "ALARM_ALPHA"), "With power held, alarm alpha starts and is recorded");
            walk = WalkPath(StandBeta); while (walk.MoveNext()) yield return null;
            Interact(Device("ALARM_BETA"));
            Check(puzzle.Lured && game.CurrentRecording.events.Any(e => e.targetId == "ALARM_BETA"), "Alarm beta within 25 seconds lures the creature away and is recorded");
            wait = WaitUntil(() => shutter.IsOpen && !shutter.barrier.enabled, 5); while (wait.MoveNext()) yield return null;
            Check(puzzle.WaitingText().Contains("CỬA CHẮN MỞ"), "The HUD announces the shutter window");
            Shot("alarm-chain"); yield return null; yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label.Contains("BÁO ĐỘNG α") && game.Recordings[1].label.Contains("BÁO ĐỘNG β"), "Echo 02 is recorded running alarm alpha then beta");

            stage = "loop3";
            walk = WalkPath(BeforeShutter); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => shutter.IsOpen && !shutter.barrier.enabled, 40); while (wait.MoveNext()) yield return null;
            Check(puzzle.PowerOn, "Echo 01 holds power while Echo 02's alarm chain opens the shutter");
            walk = WalkPath(IsoSpot); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => rear.IsOpen && !rear.barrier.enabled, 5); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsoHeld && puzzle.isoText.text.Contains("HELD"), "Standing on the isolation plate holds the rear door open");
            wait = WaitUntil(() => game.Elapsed >= 33f, 40); while (wait.MoveNext()) yield return null;
            walk = WalkPath(IsoOff); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => !rear.IsOpen, 5); while (wait.MoveNext()) yield return null;
            Check(!puzzle.Sealed, "Releasing the plate while the player is outside the core closes the rear door but does not seal the core");
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 3 && game.Recordings[2].label.Contains("GIỮ RỒI NHẢ CÁCH LY"), "Echo 03 is recorded holding then releasing isolation (the recording ends after the release)");

            stage = "loop4";
            var route = ToCore(); while (route.MoveNext()) yield return null;
            Check(puzzle.PowerOn, "All three Echoes are working when the player stands in the core");
            wait = WaitUntil(() => puzzle.Sealed, 30); while (wait.MoveNext()) yield return null;
            Check(!rear.IsOpen && puzzle.WindowOpen && puzzle.WaitingText().Contains("BỊT KÍN"), "Echo 03 releases the plate with the player inside: the core is sealed and the 25 second window opens");
            Shot("sealed"); yield return null; yield return null;
            int right = CorrectPanel(), wrong = (right + 1) % 3;
            game.Player.Teleport(TerminalStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(puzzle.Prompt(Device("CORE_TERMINAL")).Contains("chưa xác thực"), "Before authentication the terminal prompt says authentication is missing");
            Interact(Device("CORE_TERMINAL"));
            Check(!game.AccessGranted && game.CurrentRecording.events.Count == 0, "The terminal refuses before authentication");
            game.Player.Teleport(AuthStand(wrong), Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("AUTH_" + (wrong + 1)));
            Check(!puzzle.Authed && puzzle.LastMessage.Contains("MÃ KHÔNG KHỚP"), "A panel whose code does not match the notebook is refused");
            game.Player.Teleport(AuthStand(right), Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("AUTH_" + (right + 1)));
            Check(puzzle.Authed, "The panel with the notebook code authenticates");
            game.Player.Teleport(TerminalStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(puzzle.WindowOpen && puzzle.Prompt(Device("CORE_TERMINAL")).StartsWith("E"), "Power, seal and authentication are valid inside the window");
            Interact(Device("CORE_TERMINAL"));
            Check(game.AccessGranted && game.EscapeUnlocked, "The terminal shuts the core down");
            wait = Wait(3.6f); while (wait.MoveNext()) yield return null;
            Check(game.Echoes.Count > 0 && game.Echoes.All(e => e != null && e.transform.localScale.x < 0.05f), "The Echoes destabilise and vanish after the shutdown");
            Shot("shutdown"); yield return null; yield return null;
            wait = WaitUntil(() => exitDoor.IsOpen && !exitDoor.barrier.enabled, 5); while (wait.MoveNext()) yield return null;
            walk = WalkPath(ExitSpot, 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically leaves through the exit within 90 seconds");
            Check(game.Scares.TriggerCount == 0, "The solution never touched the caged creature");
            Shot("victory"); yield return null; yield return null;

            // The window is real: waiting too long after the seal makes the terminal refuse.
            stage = "window";
            game.Retry(); game.Player.SetControlEnabled(false);
            wait = Wait(1.2f); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !game.AccessGranted && !puzzle.Sealed && !puzzle.Authed && !puzzle.Lured && !shutter.IsOpen && !rear.IsOpen && !exitDoor.IsOpen,
                "Retry keeps the three Echoes while power, alarms, seal, authentication and doors reset");
            route = ToCore(); while (route.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.Sealed, 30); while (wait.MoveNext()) yield return null;
            game.Player.Teleport(AuthStand(CorrectPanel()), Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("AUTH_" + (CorrectPanel() + 1)));
            wait = WaitUntil(() => puzzle.Sealed && puzzle.WindowLeft <= 0.01f, 40); while (wait.MoveNext()) yield return null;
            wait = Wait(0.6f); while (wait.MoveNext()) yield return null;
            game.Player.Teleport(TerminalStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(Device("CORE_TERMINAL"));
            Check(!game.AccessGranted && puzzle.LastMessage.Contains("MÁY TÍNH BỊ KHÓA"), "Waiting longer than the 25 second window after the seal makes the terminal refuse");

            game.Retry(); game.Player.SetControlEnabled(false);
            wait = Wait(0.6f); while (wait.MoveNext()) yield return null;
            game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 2, "Undo removes the last Echo");
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.Sealed && !puzzle.Lured && !shutter.IsOpen, "Timer expiry resets the whole puzzle");
            game.loopDuration = 90;
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("10  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Core != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 10 briefing");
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 10 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level10-" + name + ".png");
    }
}
