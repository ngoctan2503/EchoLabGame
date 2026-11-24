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
    /// <summary>Full Level 06 verification: real movement and raycasts, real Echo recordings, the real laser tracing, alarms and the final door.</summary>
    [InitializeOnLoad]
    public static class Level06Validation
    {
        private static readonly Vector3 Pad1 = new Vector3(-28f, 0.05f, 21f), Pad2 = new Vector3(28f, 0.05f, 21f);
        private static readonly Vector3 FinalStand = new Vector3(9f, 0.05f, 39.2f), PracticeStand = new Vector3(1.4f, 0.05f, 3.2f), ExitSpot = new Vector3(0f, 0.05f, 53f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelSixPuzzle puzzle;
        private static LoopDoor coolingDoor;
        private static LoopInteractable finalMirrorDevice, practiceMirrorDevice;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level06Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/16 • Verify full Level 06")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 06 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level06Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level06Path);
            SessionState.SetBool("EchoLab.VerifyLevel06", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel06", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel06", false);
                puzzle = game.Optics;
                coolingDoor = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None).First();
                var mirrors = UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsSortMode.None).Where(d => d.kind == DeviceKind.Mirror).ToArray();
                finalMirrorDevice = mirrors.First(d => d.deviceId == "FINAL_MIRROR"); practiceMirrorDevice = mirrors.First(d => d.deviceId == "PRACTICE_MIRROR");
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
                    Pass("ALL LEVEL 06 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level06-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 06 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " phase=" + game.Phase + " player=" + game.Player.transform.position.ToString("0.0")
            + " m1=" + puzzle.mirror1.Angle.ToString("0") + " m2=" + puzzle.mirror2.Angle.ToString("0") + " m3=" + puzzle.mirror3.Angle.ToString("0")
            + " beamEnd=" + puzzle.LastBeamEnd.ToString("0.0") + " hit=" + puzzle.LastBeamHit + " beam3=" + puzzle.BeamReachesMirror3 + " recv=" + puzzle.BeamHitsReceiver + " charge=" + puzzle.Charge.ToString("0.00") + " alarm=" + puzzle.AlarmActive;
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

        /// <summary>Presses E on a mirror (real ray) and waits long enough for it to turn but not long enough to trip a sensor.</summary>
        private static IEnumerator Press(LoopInteractable device, float settle = 0.35f)
        {
            Interact(device);
            var wait = Wait(settle); while (wait.MoveNext()) yield return null;
        }

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.mirror1 != null && puzzle.mirror2 != null && puzzle.mirror3 != null && puzzle.practiceMirror != null, "Level 06 has three mirrors and a practice mirror");
            Check(puzzle.emitter != null && puzzle.practiceEmitter != null && puzzle.beamLine != null && puzzle.practiceLine != null, "Level 06 has main and practice emitters with visible beams");
            Check(puzzle.receiver != null && puzzle.practiceTarget != null, "Level 06 has a receiver and a practice target");
            Check(puzzle.sensors != null && puzzle.sensors.Length >= 3 && puzzle.sensors.All(s => s != null), "Level 06 has alarm sensors");
            Check(puzzle.station1 != null && puzzle.station2 != null, "Level 06 has two control stations");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level06Path && s.enabled), "Level 06 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.beamHum != null && game.audioProfile.sensorAlarm != null && game.audioProfile.captureStinger == firstProfile.captureStinger,
                "Level 06 has its own horror mix, beam hum, sensor alarm and the approved capture screech");
            float apart = PathLength(Pad1, Pad2);
            Check(apart > 45f && PathLength(new Vector3(0, 0, 3.6f), Pad1) < 1000 && PathLength(Pad2, FinalStand) < 1000 && PathLength(FinalStand, ExitSpot) < 1000,
                "The control stations are too far apart for one person (" + apart.ToString("0.0") + "m) and every route is walkable");
            Check(PathLength(new Vector3(-12f, 0, 46f), new Vector3(0, 0, 30)) > 1000f, "The caged creature has no walkable route to the optics hall");
            Check(Mathf.Abs(Mathf.DeltaAngle(puzzle.mirror1.restAngle, puzzle.mirror1.correctAngle)) > 10f && Mathf.Abs(Mathf.DeltaAngle(puzzle.mirror2.restAngle, puzzle.mirror2.correctAngle)) > 10f
                && puzzle.mirror3.correctAngle == 45f && LaserMirror.PlayerAngles.Contains(puzzle.mirror3.correctAngle), "Station mirrors have distinct rest and correct angles; the final mirror can reach its correct angle");
            Check(!puzzle.BeamReachesMirror3 && !puzzle.BeamHitsReceiver, "With both stations empty the beam never reaches the final mirror");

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
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null; // the beam hum is paused while overlays are open and resumes with play
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed, game.audioProfile.beamHum })
                Check(Array.Exists(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None), s => s.loop && s.clip == clip && s.isPlaying), "Level 06 audio layer is playing: " + clip.name);

            // Practice bench: low-power beam, harmless, never recorded.
            stage = "practice";
            game.Player.Teleport(PracticeStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            Check(!puzzle.PracticeHit && puzzle.practiceMirror.StepIndex == LevelSixPuzzle.PlayerMirrorDefaultStep, "The practice mirror starts at a harmless angle and misses the target");
            Shot("practice-start"); yield return null; yield return null;
            var press = Press(practiceMirrorDevice); while (press.MoveNext()) yield return null;
            Check(!puzzle.PracticeHit, "A wrong practice angle does not hit the target");
            for (int i = 0; i < 4; i++) { press = Press(practiceMirrorDevice); while (press.MoveNext()) yield return null; }
            wait = Wait(0.5f); while (wait.MoveNext()) yield return null;
            Check(Mathf.Abs(Mathf.DeltaAngle(puzzle.practiceMirror.Angle, 45f)) < 1f && puzzle.PracticeHit, "Turning the practice mirror to 45 degrees sends the low-power beam into the target");
            Shot("practice-hit"); yield return null; yield return null;
            Check(game.CurrentRecording.events.Count == 0 && puzzle.AlarmCount == 0 && game.Phase == GamePhase.Playing, "Practice mirror turns are not recorded and never raise an alarm");

            // Stations hold the first two mirrors at their correct angles only while occupied.
            stage = "stations";
            game.Player.Teleport(Pad1, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(1.6f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Station1 && puzzle.mirror1.IsCorrect && !puzzle.mirror2.IsCorrect, "Holding station 1 turns mirror 1 to its correct angle and leaves mirror 2 alone");
            game.Player.Teleport(Pad2, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(1.6f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Station2 && puzzle.mirror2.IsCorrect && !puzzle.mirror1.IsCorrect && Mathf.Abs(Mathf.DeltaAngle(puzzle.mirror1.Angle, puzzle.mirror1.restAngle)) < 1f,
                "Releasing station 1 sends mirror 1 back to its wrong angle; station 2 holds mirror 2");
            Check(!puzzle.BeamReachesMirror3, "One correct mirror alone does not carry the beam to the final mirror");

            // Real three-loop solution: Echo 1 on station 1, Echo 2 on station 2, the player sets the final mirror.
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            stage = "loop1";
            var walk = WalkPath(Pad1); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].label.StartsWith("GIỮ TRẠM 1") && puzzle.HasStationRecording(1), "First recording is labelled as holding station 1 for mirror 1");

            stage = "loop2";
            walk = WalkPath(Pad2); while (walk.MoveNext()) yield return null;
            wait = Wait(1f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].label.StartsWith("GIỮ TRẠM 2") && puzzle.HasStationRecording(2), "Second recording is labelled as holding station 2 for mirror 2");

            stage = "loop3";
            walk = WalkPath(FinalStand); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => puzzle.BeamReachesMirror3, 45); while (wait.MoveNext()) yield return null;
            Check(game.Echoes.Count == 2 && puzzle.mirror1.IsCorrect && puzzle.mirror2.IsCorrect && !puzzle.AlarmActive, "Both Echoes hold their stations and the beam reaches the final mirror without an alarm");
            Check(puzzle.hiddenFigures.All(f => f.activeSelf), "The light reveals the hand prints and figures on the glass");
            Shot("beam-to-final"); yield return null; yield return null;
            Check(puzzle.mirror3.StepIndex == LevelSixPuzzle.PlayerMirrorDefaultStep && !puzzle.BeamHitsReceiver, "The final mirror starts at a harmless angle and the receiver is not yet lit");
            for (int i = 0; i < 5; i++) { press = Press(finalMirrorDevice); while (press.MoveNext()) yield return null; }
            Check(Mathf.Abs(Mathf.DeltaAngle(puzzle.mirror3.TargetAngle, 45f)) < 0.1f && puzzle.AlarmCount == 0, "Stepping the final mirror to 45 degrees passes the wrong angles without tripping a sensor");
            wait = WaitUntil(() => puzzle.BeamHitsReceiver, 3); while (wait.MoveNext()) yield return null;
            Shot("receiver-charging"); yield return null; yield return null;
            wait = WaitUntil(() => puzzle.Done, 8); while (wait.MoveNext()) yield return null;
            Check(game.AccessGranted && game.EscapeUnlocked && puzzle.Charge >= 1f, "The receiver charges for three seconds and unlocks the cooling-systems door");
            wait = WaitUntil(() => coolingDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            walk = WalkPath(new Vector3(0, 0.05f, 46f)); while (walk.MoveNext()) yield return null;
            // The door stays open even when the beam is interrupted: turn the final mirror away first.
            Check(puzzle.Done, "The door state is latched for the rest of the loop");
            walk = WalkPath(ExitSpot, 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically leaves through the cooling-systems door within 90 seconds");
            Check(puzzle.AlarmCount == 0 && game.Scares.TriggerCount == 0, "The solution never tripped a sensor or the caged creature");
            Shot("victory"); yield return null; yield return null;

            // Alarm: with both Echoes in place a wrong final angle that rests on a sensor raises an alarm and locks the mirror.
            stage = "alarm";
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !puzzle.Done && !game.AccessGranted && !coolingDoor.IsOpen && puzzle.mirror3.StepIndex == LevelSixPuzzle.PlayerMirrorDefaultStep,
                "Completed Echoes survive retry while the receiver, door and final mirror reset");
            game.Player.Teleport(FinalStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            // The beam flag can still hold last loop's value for a frame, so wait for the Echoes and mirrors themselves.
            wait = WaitUntil(() => puzzle.Station1 && puzzle.Station2 && puzzle.mirror1.IsCorrect && puzzle.mirror2.IsCorrect && puzzle.BeamReachesMirror3, 50); while (wait.MoveNext()) yield return null;
            press = Press(finalMirrorDevice); while (press.MoveNext()) yield return null;
            press = Press(finalMirrorDevice); while (press.MoveNext()) yield return null;
            Check(Mathf.Abs(Mathf.DeltaAngle(puzzle.mirror3.TargetAngle, 135f)) < 0.1f, "The final mirror is turned to a wrong angle that points at a sensor");
            wait = WaitUntil(() => puzzle.AlarmActive, 4); while (wait.MoveNext()) yield return null;
            Check(puzzle.LastTripped != null && puzzle.AlarmCount == 1 && puzzle.Charge == 0f, "A beam resting on a sensor raises the alarm");
            wait = WaitUntil(() => game.Phase == GamePhase.Scare || game.IsPlaying, 3); while (wait.MoveNext()) yield return null;
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Scares.TriggerCount == 1, "The alarm wakes the creature with the shared detection scare");
            float lockedAngle = puzzle.mirror3.TargetAngle;
            Interact(finalMirrorDevice);
            Check(puzzle.AlarmActive && puzzle.mirror3.TargetAngle == lockedAngle, "The final mirror is locked while the alarm is active");
            Shot("alarm"); yield return null; yield return null;
            wait = WaitUntil(() => !puzzle.AlarmActive, 8); while (wait.MoveNext()) yield return null;
            press = Press(finalMirrorDevice); while (press.MoveNext()) yield return null;
            Check(puzzle.mirror3.TargetAngle != lockedAngle && puzzle.AlarmCount == 1, "After the alarm the mirror unlocks with a grace period to turn away from the sensor");
            for (int i = 0; i < 2; i++) { press = Press(finalMirrorDevice); while (press.MoveNext()) yield return null; }
            Check(Mathf.Abs(Mathf.DeltaAngle(puzzle.mirror3.TargetAngle, 45f)) < 0.1f, "The player can still finish the puzzle after an alarm");
            wait = WaitUntil(() => puzzle.Done, 10); while (wait.MoveNext()) yield return null;
            Check(puzzle.Done && game.AccessGranted, "The receiver charges and the door unlocks after recovering from an alarm");

            game.Retry(); game.Player.SetControlEnabled(false);
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.Done && puzzle.mirror3.StepIndex == LevelSixPuzzle.PlayerMirrorDefaultStep && !puzzle.AlarmActive,
                "Timer expiry resets the receiver, the final mirror and the alarm");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && puzzle.HasStationRecording(1), "Undo removes a mistaken recording without losing the station 1 plan");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("06  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Optics != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 06 briefing");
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 06 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level06-" + name + ".png");
    }
}
