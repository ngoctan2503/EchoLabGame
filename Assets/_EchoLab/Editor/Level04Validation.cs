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
    /// <summary>Full Level 04 verification: real controller movement, real raycasts, plate occupancy and real Echo recordings.</summary>
    [InitializeOnLoad]
    public static class Level04Validation
    {
        private static readonly Vector3 PlateA = new Vector3(-3.4f, 0.05f, 16.6f), PlateB = new Vector3(2.6f, 0.05f, 28.6f);
        private static readonly Vector3 StageA = new Vector3(-1.4f, 0.05f, 16.6f), StageB = new Vector3(0.4f, 0.05f, 28.6f);
        private static readonly Vector3 PanelStand = new Vector3(4.4f, 0.05f, 38f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelFourPuzzle puzzle;
        private static LoopDoor outerDoor, innerDoor, exitDoor;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level04Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/12 • Verify full Level 04")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 04 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level04Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level04Path);
            SessionState.SetBool("EchoLab.VerifyLevel04", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel04", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel04", false);
                puzzle = game.Chamber;
                var doors = UnityEngine.Object.FindObjectsByType<LoopDoor>(FindObjectsSortMode.None);
                outerDoor = doors.First(d => d.name.StartsWith("Outer")); innerDoor = doors.First(d => d.name.StartsWith("Inner")); exitDoor = doors.First(d => d.name.StartsWith("Control"));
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
                    Pass("ALL LEVEL 04 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level04-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 04 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text + " [" + Where() + "]"); Pass(text); }
        private static string Where() => stage + " t=" + game.Elapsed.ToString("0.0") + " player=" + game.Player.transform.position.ToString("0.0")
            + " A=" + puzzle.plateA.Occupied + " B=" + puzzle.plateB.Occupied + " outer=" + outerDoor.IsOpen + " inner=" + innerDoor.IsOpen;
        private static void Trace()
        {
            if (game == null || Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + 2f;
            results.Add("  TRACE " + Where() + " echoes=" + game.Echoes.Count); Report();
        }

        private static bool Connected(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 1.5f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private static IEnumerator Verify()
        {
            EchoLabValidation.RunEditChecks();
            Check(puzzle != null && puzzle.plateA != null && puzzle.plateB != null && puzzle.model != null && puzzle.panel != null, "Level 04 has plates A and B, a scale model and a final panel");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level04Path && s.enabled), "Level 04 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.steamHiss != null && game.audioProfile.glassSlam != null
                && game.audioProfile.captureStinger == firstProfile.captureStinger, "Level 04 has its own horror mix, steam hiss, glass slam and the approved capture screech");
            Check(Connected(new Vector3(0, 0, 3), PlateA) && Connected(PlateA, StageB) && Connected(StageB, PanelStand) && Connected(PanelStand, new Vector3(0, 0, 48.5f)),
                "Preparation hall, chamber, final room and exit form one walkable route");
            Check(!Connected(new Vector3(-5f, 0, 26f), new Vector3(0, 0, 26f)), "The creature's service lane is sealed from the chamber by glass and walls");
            Check(Vector3.Distance(PlateA, new Vector3(0, 0, 20)) > 2.5f && Mathf.Abs(PlateB.x) > 1.5f, "Neither plate lies on the central walking line through the doors");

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
                Check(Array.Exists(EchoAudio.Instance.GetComponents<AudioSource>(), s => s.loop && s.clip == clip && s.isPlaying), "Level 04 audio layer is playing: " + clip.name);
            Check(!outerDoor.IsOpen && !innerDoor.IsOpen && !exitDoor.IsOpen && !puzzle.OuterOpen && !puzzle.InnerOpen, "Both isolation doors start closed");

            // Scale model: explanation only; it is never recorded.
            stage = "model";
            game.Player.Teleport(new Vector3(-2.5f, 0.05f, 7.2f), Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(!game.TryInteract(puzzle.model) && game.CurrentRecording.events.Count == 0, "The scale model starts its demonstration without being recorded");
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelDisplay.text.Contains("A HELD") && !puzzle.model.Activated, "The scale model begins with A held, outer door open and inner door locked");
            wait = Wait(3.2f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelDisplay.text.Contains("A RELEASED"), "The scale model then shows A released and both doors closed");
            wait = Wait(3.0f); while (wait.MoveNext()) yield return null;
            Check(puzzle.modelDisplay.text.Contains("B HELD"), "The scale model then shows B opening the inner door only after A is free");

            // Plate A: opens the outer door and locks the inner one.
            stage = "plate-a";
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            game.Player.Teleport(PlateA, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = WaitUntil(() => outerDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            Check(puzzle.OuterOpen && !puzzle.InnerOpen && !innerDoor.IsOpen, "Holding plate A opens the outer door while the inner door stays locked");
            Check(game.Player.GetComponentInChildren<Camera>() != null && game.HUD != null, "HUD is live while a plate is held");
            game.Player.Teleport(StageA, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = WaitUntil(() => !outerDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            Check(!puzzle.OuterOpen, "Releasing plate A closes the outer door");

            // Plate B alone: record Echo 1 on B, then test the lock with A held at the same time.
            stage = "plate-b";
            game.Player.Teleport(PlateB, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = WaitUntil(() => innerDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            Check(puzzle.InnerOpen && !puzzle.OuterOpen, "Holding plate B with A free opens the inner door");
            wait = Wait(1.0f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            wait = Wait(0.6f); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 1 && puzzle.plateB.Occupied, "An Echo keeps plate B held until the end of its recording");
            game.Player.Teleport(PlateA, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(1.4f); while (wait.MoveNext()) yield return null;
            Check(puzzle.plateA.Occupied && puzzle.plateB.Occupied && puzzle.OuterOpen && !puzzle.InnerOpen && !innerDoor.IsOpen,
                "With A held, B cannot open the inner door");
            Check(puzzle.WaitingText().Length >= 0 && puzzle.HudStatus().Contains("KHÓA"), "The HUD reports the locked inner door while A and B are both held");
            game.Player.Teleport(StageA, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = WaitUntil(() => innerDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            Check(!puzzle.OuterOpen && puzzle.InnerOpen, "Releasing A while B is held opens the inner door");

            // Panel gating.
            stage = "panel";
            game.Player.Teleport(new Vector3(0, 0.05f, 38f), Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Beyond(game.Player.transform.position) && puzzle.InnerOpen && !game.TryInteract(puzzle.panel) && !game.AccessGranted,
                "The final panel refuses while B still holds the inner door open");
            game.ReplayEvent("CHAMBER_PANEL");
            Check(!game.AccessGranted, "An Echo replaying the panel cannot complete isolation");
            game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            game.Player.Teleport(PanelStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            wait = Wait(0.4f); while (wait.MoveNext()) yield return null;
            Check(puzzle.Sealed && game.Recordings.Count == 0, "With both doors closed and the player beyond the inner door the chamber is sealed");
            Interact(puzzle.panel);
            Check(game.AccessGranted && game.EscapeUnlocked, "The final panel confirms isolation and unlocks the exit");
            wait = WaitUntil(() => exitDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            Check(exitDoor.IsOpen, "The control-center door opens after isolation");
            Shot("panel"); yield return null; yield return null;

            // Real three-loop solution: Echo A holds A 18-28 and steps off, Echo B holds B 32-44 and steps off, the player crosses both doors.
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            stage = "loop1";
            var walk = WalkPath(StageA); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= 17.6f, 30); while (wait.MoveNext()) yield return null;
            walk = WalkPath(PlateA); while (walk.MoveNext()) yield return null;
            Check(puzzle.OuterOpen, "Standing on plate A at about 18 seconds opens the outer door");
            wait = WaitUntil(() => game.Elapsed >= 28f, 30); while (wait.MoveNext()) yield return null;
            walk = WalkPath(StageA); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => !puzzle.OuterOpen, 3); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && puzzle.HoldSpan(game.Recordings[0], puzzle.plateA, out float a0, out float a1, out bool aOff) && aOff && a0 > 17f && a0 < 19f && a1 > 27f && a1 < 29.2f,
                "First real recording holds A from about 18 to 28 seconds and includes stepping off");
            Check(game.Recordings[0].label.StartsWith("GIỮ A"), "The HUD labels Echo 1 as holding A");

            stage = "loop2";
            walk = WalkPath(new Vector3(0, 0.05f, 18.4f)); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => outerDoor.IsOpen, 25); while (wait.MoveNext()) yield return null;
            Check(puzzle.plateA.Occupied && puzzle.OuterOpen && game.Echoes.Count == 1, "Echo 1 holds plate A and opens the outer door without the live player");
            walk = WalkPath(StageB); while (walk.MoveNext()) yield return null;
            Check(game.Elapsed < 28.5f && puzzle.InChamber(game.Player.transform.position), "The player enters the chamber while Echo 1 still holds the outer door");
            wait = WaitUntil(() => game.Elapsed >= 30f, 30); while (wait.MoveNext()) yield return null;
            Check(!outerDoor.IsOpen && !puzzle.plateA.Occupied, "Echo 1 steps off A and the outer door closes behind the player");
            wait = WaitUntil(() => game.Elapsed >= 31.6f, 30); while (wait.MoveNext()) yield return null;
            walk = WalkPath(PlateB); while (walk.MoveNext()) yield return null;
            Check(puzzle.InnerOpen, "Standing on plate B at about 32 seconds opens the inner door once A is free");
            wait = WaitUntil(() => game.Elapsed >= 44.7f, 40); while (wait.MoveNext()) yield return null;
            walk = WalkPath(StageB); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => !puzzle.plateB.Occupied, 3); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && puzzle.HoldSpan(game.Recordings[1], puzzle.plateB, out float b0, out float b1, out bool bOff) && bOff && b0 > 31f && b0 < 33.5f && b1 > 43.5f && b1 < 46f,
                "Second real recording holds B from about 32 to 44 seconds and includes stepping off");

            stage = "loop3";
            walk = WalkPath(new Vector3(0, 0.05f, 18.4f)); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => outerDoor.IsOpen, 25); while (wait.MoveNext()) yield return null;
            walk = WalkPath(new Vector3(0, 0.05f, 26f)); while (walk.MoveNext()) yield return null;
            Check(game.Elapsed < 28.5f && puzzle.InChamber(game.Player.transform.position), "The player crosses the outer door during the A window");
            wait = WaitUntil(() => game.Elapsed >= 30f, 30); while (wait.MoveNext()) yield return null;
            Check(!outerDoor.IsOpen && !innerDoor.IsOpen, "Both doors are closed while the player waits in the chamber");
            Shot("chamber-closed"); yield return null; yield return null;
            wait = WaitUntil(() => innerDoor.IsOpen, 20); while (wait.MoveNext()) yield return null;
            Check(puzzle.plateB.Occupied && !puzzle.plateA.Occupied, "Echo 2 holds B and the inner door opens");
            walk = WalkPath(new Vector3(0, 0.05f, 36f)); while (walk.MoveNext()) yield return null;
            Check(puzzle.Beyond(game.Player.transform.position) && puzzle.InnerOpen && !game.TryInteract(puzzle.panel), "The player crosses the inner door; the panel stays locked while B is held");
            wait = WaitUntil(() => !puzzle.plateB.Occupied, 20); while (wait.MoveNext()) yield return null;
            wait = WaitUntil(() => !innerDoor.IsOpen && puzzle.Sealed, 4); while (wait.MoveNext()) yield return null;
            Check(game.Elapsed < 60f, "Echo 2 steps off B, the inner door closes behind the player and the chamber seals");
            walk = WalkPath(PanelStand); while (walk.MoveNext()) yield return null;
            Interact(puzzle.panel);
            Check(game.AccessGranted && game.Recordings.Count == 2, "The live player seals the chamber at the panel with only two Echoes");
            Shot("access-granted"); yield return null; yield return null;
            wait = WaitUntil(() => exitDoor.IsOpen, 3); while (wait.MoveNext()) yield return null;
            walk = WalkPath(new Vector3(0, 0.05f, 48.6f), 3f, true); while (walk.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically reaches the control-center exit within 90 seconds");
            Check(game.Scares.TriggerCount == 0, "The creature behind the glass never caught or scared the player during the solution");
            Shot("victory"); yield return null; yield return null;

            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !game.AccessGranted && !outerDoor.IsOpen && !innerDoor.IsOpen && !exitDoor.IsOpen && !puzzle.plateA.Occupied && !puzzle.plateB.Occupied,
                "Completed Echoes survive retry while plates, doors and panel reset");
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !game.AccessGranted && !outerDoor.IsOpen, "Timer expiry creates a new loop and restores doors and panel");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && puzzle.HoldSpan(game.Recordings[0], puzzle.plateA, out _, out _, out _), "Undo removes a mistaken recording without losing the plate A plan");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            Shot("level-select"); yield return null; yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("04  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Chamber != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 04 briefing");
        }

        private static void Interact(LoopInteractable device)
        {
            Vector3 delta = device.transform.position - game.playerCamera.transform.position;
            game.playerCamera.transform.rotation = Quaternion.LookRotation(delta);
            Physics.SyncTransforms();
            bool hit = Physics.Raycast(game.playerCamera.transform.position, delta.normalized, out var info, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Check(hit && info.collider.GetComponentInParent<LoopInteractable>() == device && game.TryInteract(device), "Real interaction ray activates " + device.deviceId);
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
                float timeout = Time.unscaledTime + 40;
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 04 condition timed out after " + timeout + "s [" + Where() + "]");
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level04-" + name + ".png");
    }
}
