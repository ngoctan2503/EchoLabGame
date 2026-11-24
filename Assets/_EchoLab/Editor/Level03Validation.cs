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
    /// <summary>Full Level 03 verification with real controller movement, real raycasts, the real creature AI and real recordings.</summary>
    [InitializeOnLoad]
    public static class Level03Validation
    {
        private const float SpeakerAAt = 14f, SpeakerBAt = 38f;
        private static readonly Vector3 StandA = new Vector3(-16.1f, 0.05f, 21f), StandB = new Vector3(-16.1f, 0.05f, 36f);
        private static readonly Vector3 CardStand = new Vector3(11.4f, 0.05f, 40.2f), HideSpot = new Vector3(12.9f, 0.05f, 44.2f);
        private static readonly Vector3 ReaderStand = new Vector3(2.4f, 0.05f, 45.3f);
        private static IEnumerator suite;
        private static EchoGame game;
        private static LevelThreePuzzle puzzle;
        private static readonly List<string> results = new List<string>();
        private static int lastFrame = -1;
        private static bool background, watchChase;
        private static string stage = "";
        private static float nextTrace;
        private static double began;
        static Level03Validation() { EditorApplication.update += Tick; }

        [MenuItem("ECHO LAB/10 • Verify full Level 03")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before starting Level 03 verification.");
            if (SceneManager.GetActiveScene().path != EchoSceneCatalog.Level03Path)
                EditorSceneManager.OpenScene(EchoSceneCatalog.Level03Path);
            SessionState.SetBool("EchoLab.VerifyLevel03", true);
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifyLevel03", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.Scares == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.VerifyLevel03", false);
                puzzle = game.Calls;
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
                    Pass("ALL LEVEL 03 CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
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

        private static void Report() => File.WriteAllText("Library/EchoLab/level03-validation.txt", string.Join("\n", results));
        private static void Pass(string text) { results.Add("PASS: " + text); Report(); Debug.Log("LEVEL 03 TEST: " + text); }
        private static void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text); Pass(text); }
        private static void Trace()
        {
            if (game == null || Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + 2f;
            results.Add("  TRACE " + stage + " t=" + game.Elapsed.ToString("00.0") + " player=" + game.Player.transform.position.ToString("0.0")
                + " creature=" + game.monster.transform.position.ToString("0.0") + " " + game.monster.State
                + " speed=" + game.monster.GetComponent<NavMeshAgent>().speed.ToString("0.00") + "/" + game.monster.GetComponent<NavMeshAgent>().velocity.magnitude.ToString("0.00")
                + " dt=" + Time.deltaTime.ToString("0.000")
                + (puzzle.IsActive(0) ? " A" : "") + (puzzle.IsActive(1) ? " B" : ""));
            Report();
        }

        private static float PathLength(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 1.5f, NavMesh.AllAreas)) return 0f;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return float.MaxValue;
            float length = 0;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length;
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
            Check(puzzle != null && puzzle.buttons.Length == 2 && puzzle.speakers.Length == 2 && puzzle.card != null, "Level 03 has two speaker controls, two loudspeakers and a keycard");
            Check(EditorBuildSettings.scenes.Any(s => s.path == EchoSceneCatalog.Level03Path && s.enabled), "Level 03 is registered for runtime scene navigation");
            var firstProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            Check(game.audioProfile != firstProfile && game.audioProfile.speakerCall != null && game.audioProfile.captureStinger == firstProfile.captureStinger,
                "Level 03 has its own horror mix, a speaker lure clip and the approved capture screech");
            Check(game.audioProfile.speakerCall.length >= LevelThreePuzzle.SpeakerSeconds - 0.05f, "Speaker call covers the whole twelve-second lure");
            Vector3 hallMid = new Vector3(0, 0, 25), exitSide = new Vector3(0, 0, 52);
            Check(Connected(new Vector3(0, 0, 3), new Vector3(0, 0, 17)) && Connected(new Vector3(0, 0, 17), CardStand) && Connected(CardStand, ReaderStand)
                && Connected(ReaderStand, exitSide), "The hall, glass room, reader and security door form one walkable route");
            Check(Connected(new Vector3(0, 0, 3), StandA) && Connected(StandA, StandB), "Both speaker controls are reachable through the safe technical corridor");
            // The divider only has glass windows: the shortest walk between the two sides of a window must go all the way round through the entrance.
            Check(PathLength(new Vector3(-15f, 0, 21f), new Vector3(-12.5f, 0, 21f)) > 30f && PathLength(new Vector3(-15f, 0, 36f), new Vector3(-12.5f, 0, 36f)) > 30f,
                "The observation windows physically separate the safe corridor from the creature's hall");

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
                Check(Array.Exists(EchoAudio.Instance.GetComponents<AudioSource>(), s => s.loop && s.clip == clip && s.isPlaying), "Level 03 audio layer is playing: " + clip.name);
            Check(game.monster.State == MonsterState.Patrol, "The creature patrols the storage hall from the first second");

            // Mechanics with the creature held still so interaction rules are checked in isolation.
            game.monster.StandDown();
            game.ReplayEvent("KEYCARD_L3");
            Check(!game.HasKeycard && puzzle.card.gameObject.activeSelf, "An Echo cannot pick up or duplicate the keycard");
            var reader = UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsSortMode.None).First(d => d.kind == DeviceKind.SecurityReader);
            game.ResetWorld(); game.Player.SetControlEnabled(false); game.monster.StandDown();
            Check(!game.TryInteract(reader) && !game.AccessGranted, "The security reader rejects the player without the keycard");
            game.Player.Teleport(CardStand, Quaternion.identity); game.Player.SetControlEnabled(false);
            Interact(puzzle.card);
            Check(game.HasKeycard && puzzle.CardTaken && puzzle.boothLights.All(l => l.intensity > 1f) && puzzle.mirrorFigure.activeSelf,
                "Taking the real keycard lights the glass room and reveals the figure");
            game.ReplayEvent("SECURITY_READER");
            Check(!game.AccessGranted, "An Echo replaying a scan cannot open the security door");
            game.ResetWorld(); game.Player.SetControlEnabled(false); game.monster.StandDown();
            Check(!game.HasKeycard && !puzzle.CardTaken && !puzzle.mirrorFigure.activeSelf && puzzle.boothLights.All(l => l.intensity < 0.01f),
                "Reset returns the keycard, lights and figure to their opening state");

            // Speaker A: activation rules and the creature's reaction.
            game.monster.ResetForLoop();
            game.Player.Teleport(StandA, Quaternion.identity); game.Player.SetControlEnabled(false);
            Check(game.TryInteract(puzzle.buttons[0]) && !game.TryInteract(puzzle.buttons[0]) && game.CurrentRecording.events.Count == 1,
                "Speaker A starts once; spamming it is rejected and not recorded");
            var voiceA = puzzle.speakers[0].GetComponent<AudioSource>();
            Check(voiceA.isPlaying && voiceA.spatialBlend == 1 && voiceA.maxDistance > 30, "Speaker A plays a spatial call through its loudspeaker");
            wait = WaitUntil(() => game.monster.State == MonsterState.Investigate, 3); while (wait.MoveNext()) yield return null;
            Check(true, "The creature reacts to the loudspeaker call");
            wait = WaitUntil(() => Vector3.Distance(game.monster.transform.position, puzzle.FloorPoint(0)) < 4.5f, 16); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsActive(0), "The creature reaches loudspeaker A while the call is still playing");
            game.Pause(); float frozen = puzzle.Remaining(0);
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            Check(Mathf.Abs(puzzle.Remaining(0) - frozen) < 0.001f && !voiceA.isPlaying, "Pause freezes the speaker timer and silences the call");
            game.Resume(); game.Player.SetControlEnabled(false);
            wait = WaitUntil(() => !puzzle.IsActive(0), 14); while (wait.MoveNext()) yield return null;
            Check(!voiceA.isPlaying, "Speaker A stops after twelve seconds");
            wait = WaitUntil(() => game.monster.State == MonsterState.Search, 12); while (wait.MoveNext()) yield return null;
            Check(true, "When the speaker stops the creature searches near the last place it heard");
            wait = WaitUntil(() => game.monster.State == MonsterState.Patrol, 16); while (wait.MoveNext()) yield return null;
            Check(true, "The creature resumes patrol after searching");
            Check(!puzzle.AnyActive && puzzle.FailureReason(false).Contains("Loa đã ngừng"),
                "A failure after the speaker stops explains that the creature searches and the player should hide");
            wait = Wait(0.1f); while (wait.MoveNext()) yield return null;

            // Danger is real: crossing the hall with no lure is detected.
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            stage = "no-lure";
            // Straight up the central lane, where the patrol loop runs; a detour along the east wall is not what this check is about.
            var crossing = WalkPath(new Vector3(0, 0.05f, 30f), 3f, true); while (crossing.MoveNext()) yield return null;
            if (game.Phase != GamePhase.Scare && game.monster.State != MonsterState.Chase) { crossing = WalkPath(new Vector3(0, 0.05f, 42f), 3f, true); while (crossing.MoveNext()) yield return null; }
            Check(game.Phase == GamePhase.Scare || game.monster.State == MonsterState.Chase, "Crossing the patrolled hall without a lure gets the player detected");
            wait = WaitUntil(() => game.IsPlaying || game.Phase == GamePhase.GameOver, 6); while (wait.MoveNext()) yield return null;
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 0 && game.monster.State == MonsterState.Patrol, "Retry after detection resets the creature without leaking a bad recording");

            // Real three-loop solution: Echo 1 speaker A, Echo 2 speaker B, then the player takes the card and escapes.
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            game.Player.Teleport(new Vector3(0, 0.06f, 3), Quaternion.identity); game.Player.SetControlEnabled(false);
            stage = "loop1";
            var walk = WalkPath(StandA); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= SpeakerAAt, 40); while (wait.MoveNext()) yield return null;
            Interact(puzzle.buttons[0]);
            Shot("speaker-a"); yield return null; yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].events.Any(e => e.targetId == "SPEAKER_A" && Mathf.Abs(e.time - SpeakerAAt) < 0.3f),
                "First real recording turns on speaker A at the planned time");

            stage = "loop2";
            walk = WalkPath(StandB); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= SpeakerAAt + 1f, 40); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsActive(0) && game.Echoes.Count == 1, "Echo 1 starts loudspeaker A without the live player being there");
            wait = WaitUntil(() => game.Elapsed >= SpeakerBAt, 40); while (wait.MoveNext()) yield return null;
            Interact(puzzle.buttons[1]);
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 4); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Recordings[1].events.Any(e => e.targetId == "SPEAKER_B" && Mathf.Abs(e.time - SpeakerBAt) < 0.3f),
                "Second real recording turns on speaker B at the planned time");

            stage = "loop3";
            watchChase = true;
            wait = WaitUntil(() => game.Elapsed >= SpeakerAAt + 3f, 40); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsActive(0) && game.monster.State == MonsterState.Investigate, "Speaker A has pulled the creature away from the hall entrance");
            walk = WalkPath(CardStand); while (walk.MoveNext()) yield return null;
            Interact(puzzle.card);
            Check(game.HasKeycard && !game.AccessGranted, "The live player reaches the glass room and takes the card during the first lure");
            Shot("card-taken"); yield return null; yield return null;
            walk = WalkPath(HideSpot); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.Elapsed >= SpeakerBAt + 1f, 60); while (wait.MoveNext()) yield return null;
            Check(puzzle.IsActive(1) && game.monster.State != MonsterState.Chase, "Second speaker is active while the player is still undetected");
            walk = WalkPath(ReaderStand); while (walk.MoveNext()) yield return null;
            Interact(UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsSortMode.None).First(d => d.kind == DeviceKind.SecurityReader));
            Check(game.AccessGranted && game.EscapeUnlocked && game.Recordings.Count == 2, "The player scans the real card with only two Echoes");
            Shot("access-granted"); yield return null; yield return null;
            wait = Wait(1.4f); while (wait.MoveNext()) yield return null;
            walk = WalkPath(new Vector3(0, 0.05f, 52.8f), 3f, false, true); while (walk.MoveNext()) yield return null;
            watchChase = false;
            Check(game.Phase == GamePhase.Victory && game.Elapsed < 90, "Player physically escapes through the security door within 90 seconds");
            Shot("victory"); yield return null; yield return null;

            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && !game.AccessGranted && !puzzle.CardTaken && !puzzle.AnyActive && game.monster.State == MonsterState.Patrol,
                "Completed Echoes survive retry while door, card, speakers and creature reset");
            game.loopDuration = 1.2f;
            int loop = game.LoopNumber;
            wait = WaitUntil(() => game.LoopNumber > loop && game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && !puzzle.CardTaken && !puzzle.AnyActive, "Timer expiry creates a new loop and restores all speaker, card and creature state");
            game.loopDuration = 90;
            game.UndoLastEcho(); game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Recordings[0].events.Any(e => e.targetId == "SPEAKER_A"), "Undo removes a mistaken recording without losing the speaker A plan");
            game.ReturnToMenu();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Phase == GamePhase.Menu, 5); while (wait.MoveNext()) yield return null;
            Check(EchoGame.Instance.Recordings.Count == 0, "Returning to MainMenu does not leak Echoes between levels");
            var choose = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CHỌN MÀN");
            choose.onClick.Invoke(); yield return null;
            var start = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.StartsWith("03  /"));
            start.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Calls != null && EchoGame.Instance.Scares != null, 5); while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "MainMenu level-selection button loads a fresh Level 03 briefing");
        }

        private static void Interact(LoopInteractable device)
        {
            Vector3 delta = device.transform.position - game.playerCamera.transform.position;
            game.playerCamera.transform.rotation = Quaternion.LookRotation(delta);
            Physics.SyncTransforms();
            bool hit = Physics.Raycast(game.playerCamera.transform.position, delta.normalized, out var info, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Check(hit && info.collider.GetComponentInParent<LoopInteractable>() == device && game.TryInteract(device), "Real interaction ray activates " + device.deviceId);
        }

        /// <summary>Walks the NavMesh path to a goal with the real CharacterController.</summary>
        private static IEnumerator WalkPath(Vector3 goal, float speed = 3f, bool expectDetection = false, bool finishing = false)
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
                float timeout = Time.unscaledTime + 45;
                while (true)
                {
                    var delta = corner - game.Player.transform.position; delta.y = 0;
                    if (delta.magnitude < 0.15f || (finishing && game.Phase == GamePhase.Victory)) break;
                    if (Time.unscaledTime > timeout) throw new TimeoutException("Blocked at " + game.Player.transform.position + " going to " + corner);
                    if (expectDetection && (game.Phase == GamePhase.Scare || game.monster.State == MonsterState.Chase)) yield break;
                    if (watchChase && (game.Phase == GamePhase.Scare || game.monster.State == MonsterState.Chase))
                        throw new InvalidOperationException("Creature detected the player during " + stage + " at t=" + game.Elapsed.ToString("0.0")
                            + " player=" + game.Player.transform.position.ToString("0.0") + " creature=" + game.monster.transform.position.ToString("0.0"));
                    if (game.Phase == GamePhase.Scare && !game.Scares.LastWasFatal) { yield return null; continue; }
                    if (!game.IsPlaying) throw new InvalidOperationException("Traversal interrupted by " + game.Phase + " during " + stage + " at t=" + game.Elapsed.ToString("0.0")
                        + " player=" + game.Player.transform.position.ToString("0.0") + " creature=" + game.monster.transform.position.ToString("0.0"));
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
                if (Time.unscaledTime > until) throw new TimeoutException("Level 03 condition timed out after " + timeout + "s during " + stage
                    + " t=" + game.Elapsed.ToString("0.0") + " creature=" + game.monster.transform.position.ToString("0.0") + " " + game.monster.State);
                if (watchChase && (game.Phase == GamePhase.Scare || game.monster.State == MonsterState.Chase))
                    throw new InvalidOperationException("Creature detected the player while waiting during " + stage + " at t=" + game.Elapsed.ToString("0.0")
                        + " player=" + game.Player.transform.position.ToString("0.0") + " creature=" + game.monster.transform.position.ToString("0.0"));
                Trace();
                yield return null;
            }
        }
        private static void Shot(string name) => ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level03-" + name + ".png");
    }
}
