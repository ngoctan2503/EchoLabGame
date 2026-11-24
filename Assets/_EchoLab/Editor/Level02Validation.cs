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
    [InitializeOnLoad]
    public static class Level02Validation
    {
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelTwoPuzzle puzzle;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static double began;
        static Level02Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/08 • Verify full Level 02")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 02 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level02Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level02Path);
            SessionState.SetBool("EchoLab.VerifyLevel02", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel02", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel02", false);
                puzzle = game.Relays;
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
                    Pass("ALL LEVEL 02 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level02-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 02 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text); Pass(text); }

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.relays.Length == 3 && puzzle.practice != null, "Level 02 has three relays and a separate training relay");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level02Path && s.enabled), "Level 02 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.captureStinger == firstProfile.captureStinger,
                "Level 02 has its own horror mix and preserves the approved capture screech");
            Vector3[] stands = { new Vector3(-24, 0, 24.8f), new Vector3(24, 0, 24.8f), new Vector3(3.5f, 0, 49.6f) };
            for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++)
            {
                var path = new NavMeshPath();
                Check(NavMesh.CalculatePath(stands[i], stands[j], NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
                    "Connected floor route between relays " + i + " and " + j);
                float length = 0;
                for (int corner = 1; corner < path.corners.Length; corner++) length += Vector3.Distance(path.corners[corner - 1], path.corners[corner]);
                Check(length / 5.5f > LevelTwoPuzzle.RelayWindow, "Fastest relay route requires more than eight seconds even at sprint speed (" + length.ToString("0.0") + "m)");
            }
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
                Check(Array.Exists(EchoAudio.Instance.GetComponents<AudioSource>(), s => s.loop && s.clip == clip && s.isPlaying), "Level 02 audio layer is playing: " + clip.name);
            Check(game.monster.State == MonsterState.Dormant, "Creature stays sealed during puzzle preparation");
            Check(!game.TryInteract(puzzle.relays[1]) && !game.TryInteract(puzzle.relays[2]) && game.CurrentRecording.events.Count == 0,
                "B/C reject wrong order and rejected interactions are not recorded");
            game.ReplayEvent("RELAY_C");
            Check(puzzle.SequenceStep == 0 && !puzzle.Stable, "Echo playback obeys the same relay order rules");
            game.TryInteract(puzzle.practice);
            game.Pause(); float paused = game.Elapsed;
            wait = Wait(0.35f); while (wait.MoveNext()) yield return null;
            Check(game.Elapsed == paused && puzzle.practice.Activated, "Pause freezes the practice timer and loop clock");
            game.Resume(); game.Player.SetControlEnabled(false);
            wait = Wait(4.15f); while (wait.MoveNext()) yield return null;
            Check(!puzzle.practice.Activated && puzzle.SequenceStep == 0, "Practice relay expires independently after four seconds");
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            puzzle.Objective(out string firstTask, out _);
            Check(game.Recordings.Count == 1 && firstTask.Contains("relay A"), "Recording a practice run does not incorrectly skip the instruction to record relay A");
            game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.TryInteract(puzzle.relays[0]) && !game.TryInteract(puzzle.relays[0]), "A activates once and cannot be spammed to extend its timer");
            var impact = EchoAudio.Instance.GetComponentsInChildren<AudioSource>().First(s => s.clip == game.audioProfile.distantImpact && s.isPlaying);
            Check(impact.maxDistance > Vector3.Distance(impact.transform.position, stands[1]) && impact.spatialBlend == 1,
                "Sealed-door impact remains within audible spatial range from the distant B branch");
            wait = Wait(8.1f); while (wait.MoveNext()) yield return null;
            Check(puzzle.SequenceStep == 0 && !puzzle.IsActive(0) && !game.EscapeUnlocked, "Expired relay clears the sequence and keeps the lift locked");
            game.Player.Teleport(new Vector3(0, 0.05f, 52.2f), Quaternion.identity);
            game.Player.GetComponent<CharacterController>().Move(Vector3.forward * 3);
            Check(game.Player.transform.position.z < 54, "Unpowered lift gate physically blocks the player");
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            game.Player.Teleport(stands[2] + Vector3.up * 0.05f, Quaternion.identity);
            foreach (var relay in puzzle.relays) Check(game.TryInteract(relay), "Ordered relay latch accepts " + relay.deviceId);
            Check(puzzle.Stable && game.EscapeUnlocked && puzzle.IsActive(0) && puzzle.IsActive(2), "All three relays latch the power and lift gate");
            wait = WaitUntil(() => puzzle.Hunting && game.monster.State == MonsterState.Chase, 6); while (wait.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Scare && !game.Scares.LastWasFatal, "Door breach starts the shared detection scare after the escape grace period");
            wait = WaitUntil(() => game.IsPlaying, 3); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            game.Player.Teleport(game.monster.transform.position + Vector3.forward * 0.4f, Quaternion.identity);
            wait = WaitUntil(() => game.Phase == GamePhase.Scare && game.Scares.LastWasFatal, 4); while (wait.MoveNext()) yield return null;
            Check(game.EscapeUnlocked && puzzle.Stable, "Actual AI contact can still capture the player after the lift unlocks");
            wait = Wait(0.55f); while (wait.MoveNext()) yield return null;
            Shot("capture-scare");
            var voice = Array.Find(EchoAudio.Instance.GetComponents<AudioSource>(), s => !s.loop && s.isPlaying);
            Check(voice != null && voice.ignoreListenerPause, "Approved capture audio plays during the frozen fatal scare");
            wait = WaitUntil(() => game.Phase == GamePhase.GameOver, 4); while (wait.MoveNext()) yield return null;
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(!puzzle.Stable && !puzzle.Hunting && puzzle.SequenceStep == 0 && game.monster.State == MonsterState.Dormant,
                "Retry fully resets power, relay timers, containment and creature");

            // Real controller traversal at 3 m/s, real raycasts and actual recordings: A25, B27, player C29.
            var walk = Walk(new Vector3(0, 0, 12)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(-24, 0, 12)); while (walk.MoveNext()) yield return null;
            walk = Walk(stands[0]); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= 25, 28); while (wait.MoveNext()) yield return null;
            Interact(puzzle.relays[0]);
            Shot("relay-a"); yield return null; yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].events.Any(e => e.targetId == "RELAY_A" && Mathf.Abs(e.time - 25) < 0.3f),
                "First real recording activates A at 25 seconds");
            walk = Walk(new Vector3(0, 0, 12)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(24, 0, 12)); while (walk.MoveNext()) yield return null;
            walk = Walk(stands[1]); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= 27, 29); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsActive(0), "Echo A powers the remote branch without the live player being there");
            Interact(puzzle.relays[1]);
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].events.Any(e => e.targetId == "RELAY_B" && Mathf.Abs(e.time - 27) < 0.3f),
                "Second real recording activates B after A at 27 seconds");
            walk = Walk(new Vector3(0, 0, 46.5f)); while (walk.MoveNext()) yield return null;
            walk = Walk(stands[2]); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= 29, 31); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsActive(0) && puzzle.IsActive(1), "Two independent Echoes overlap A and B at the planned time");
            Interact(puzzle.relays[2]);
            Check(puzzle.Stable && game.CanSynchronize && game.Recordings.Count == 2, "Actual three-loop solution locks all relays with only two Echoes");
            Shot("grid-locked"); yield return null; yield return null;
            walk = Walk(new Vector3(0, 0, 50.8f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 56)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 71.2f), 5.5f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically escapes through the powered lift during the final pursuit within 90 seconds");
            Shot("victory"); yield return null; yield return null;
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !puzzle.Stable && game.monster.State == MonsterState.Dormant, "Completed Echoes survive retry while all level hazards reset");
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.Stable && !puzzle.Hunting, "Timer expiry creates a new loop and restores all relay/chase states");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].events.Any(e => e.targetId == "RELAY_A"), "Undo can remove a mistaken relay recording without losing the older A plan");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("02  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Relays != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 02 briefing");
        }

        private static void Interact(LoopInteractable device)
        {
            Vector3 delta = device.transform.position - game.playerCamera.transform.position;
            game.playerCamera.transform.rotation = Quaternion.LookRotation(delta);
            Physics.SyncTransforms();
            bool hit = Physics.Raycast(game.playerCamera.transform.position, delta.normalized, out var info, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Check(hit && info.collider.GetComponentInParent<LoopInteractable>() == device && game.TryInteract(device), "Real interaction ray activates " + device.deviceId);
        }
        private static IEnumerator Walk(Vector3 goal, float speed = 3, bool finishing = false)
        {
            float timeout = Time.unscaledTime + 24;
            game.Player.SetControlEnabled(false);
            var controller = game.Player.GetComponent<CharacterController>();
            while (true)
            {
                var delta = goal - game.Player.transform.position; delta.y = 0;
                if (delta.magnitude < 0.13f || (finishing && game.Phase == GamePhase.Victory)) yield break;
                if (Time.unscaledTime > timeout) throw new TimeoutException("Blocked at " + game.Player.transform.position + " going to " + goal);
                if (game.Phase == GamePhase.Scare && !game.Scares.LastWasFatal) { yield return null; continue; }
                if (!game.IsPlaying) throw new InvalidOperationException("Traversal interrupted by " + game.Phase);
                game.Player.SetControlEnabled(false);
                game.Player.transform.rotation = Quaternion.LookRotation(delta);
                game.playerCamera.transform.localRotation = Quaternion.identity;
                controller.Move(delta.normalized * Mathf.Min(delta.magnitude, speed * Time.deltaTime));
                yield return null;
            }
        }
        private static IEnumerator Wait(float seconds)
        { float until = Time.unscaledTime + seconds; while (Time.unscaledTime < until) yield return null; }
        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float until = Time.unscaledTime + timeout;
            while (!condition()) { if (Time.unscaledTime > until) throw new TimeoutException("Level 02 condition timed out after " + timeout + "s"); yield return null; }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level02-" + name + ".png");
    }
}
