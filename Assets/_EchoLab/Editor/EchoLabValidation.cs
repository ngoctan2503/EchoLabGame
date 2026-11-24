using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace EchoLab.Editor
{
    [InitializeOnLoad]
    public static class EchoLabValidation
    {
        private static IEnumerator suite;
        private static int lastFrame = -1;
        private static readonly List<string> results = new List<string>();
        private static double began;
        private static EchoGame game;
        private static bool originalBackground;
        private static string reportPath = "Library/EchoLab/play-validation.txt";
        static EchoLabValidation() { EditorApplication.update += Tick; }
        [MenuItem("ECHO LAB/02 • Validate scene")]
        public static void RunEditChecks()
        {
            var errors = new List<string>();
            var game = UnityEngine.Object.FindFirstObjectByType<EchoGame>();
            if (game == null) errors.Add("Missing game director");
            else
            {
                if (game.Player == null || game.playerCamera == null || game.spawn == null) errors.Add("Player references missing");
                if (game.echoPrefab == null || game.echoMaterials.Length != 3) errors.Add("Echo references missing");
                if (game.Relays == null && game.Calls == null && game.Chamber == null && game.Cipher == null && game.Optics == null && game.Pump == null && game.Verify == null && game.Breakers == null && game.Core == null && game.GetComponent<LevelTwoPuzzle>() == null
                    && (game.entryPlate == null || game.plateA == null || game.plateB == null)) errors.Add("Pressure plate references missing");
                if (game.monster == null || game.monster.patrolPoints.Length < 3) errors.Add("Monster references missing");
                if (game.scarePrefab == null) errors.Add("Shared jumpscare prefab missing");
                if (game.audioProfile == null || game.audioProfile.roomTone == null || game.audioProfile.tensionBed == null
                    || game.audioProfile.pursuitBed == null || game.audioProfile.detectionStinger == null || game.audioProfile.captureStinger == null)
                    errors.Add("Level horror audio profile or required clips missing");
                if (UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Length != 1) errors.Add("Expected one camera");
                var ids = new HashSet<string>();
                foreach (var d in UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (string.IsNullOrEmpty(d.deviceId) || !ids.Add(d.deviceId)) errors.Add("Invalid device id: " + d.name);
                foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    foreach (var material in renderer.sharedMaterials)
                        if (material == null || material.shader == null || !material.shader.isSupported) errors.Add("Invalid material: " + renderer.name);
                if (!NavMesh.SamplePosition(game.monster.home.position, out _, 1f, NavMesh.AllAreas)) errors.Add("Monster home off NavMesh");
                var path = new NavMeshPath();
                if (game.GetComponent<LevelTwoPuzzle>() == null && game.GetComponent<LevelThreePuzzle>() == null && game.GetComponent<LevelFourPuzzle>() == null && game.GetComponent<LevelFivePuzzle>() == null && game.GetComponent<LevelSixPuzzle>() == null && game.GetComponent<LevelSevenPuzzle>() == null && game.GetComponent<LevelEightPuzzle>() == null && game.GetComponent<LevelNinePuzzle>() == null && game.GetComponent<LevelTenPuzzle>() == null && (!NavMesh.CalculatePath(new Vector3(-3.7f, 0, 30), new Vector3(-4.5f, 0, 23.5f), NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete)) errors.Add("No complete NavMesh path to alarm");
            }
            Directory.CreateDirectory("Library/EchoLab");
            File.WriteAllText("Library/EchoLab/edit-validation.txt", errors.Count == 0 ? "PASS: scene references, materials, unique IDs, camera and NavMesh." : string.Join("\n", errors));
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
            Debug.Log("ECHO LAB edit validation passed.");
        }

        [MenuItem("ECHO LAB/03 • Run full gameplay verification")]
        public static void RunPlayChecks()
        {
            StartChecks(false);
        }

        [MenuItem("ECHO LAB/06 • Verify capture scare audio")]
        public static void RunCaptureAudioChecks() { StartChecks(true); }

        private static void StartChecks(bool captureOnly)
        {
            EditorApplication.isPaused = false;
            EditorWindow.GetWindow(typeof(EditorApplication).Assembly.GetType("UnityEditor.GameView")).Focus();
            SessionState.SetBool("EchoLab.RunSuite", true);
            SessionState.SetBool("EchoLab.CaptureAudioOnly", captureOnly);
            if (!EditorApplication.isPlaying)
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != EchoLabBuilder.Level01)
                    EditorSceneManager.OpenScene(EchoLabBuilder.Level01);
                EditorApplication.isPlaying = true;
            }
            else if (EchoGame.Instance != null) EchoGame.Instance.StartNewGame();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.RunSuite", false))
            {
                game = EchoGame.Instance;
                if (game == null || game.HUD == null || game.Phase != GamePhase.Briefing) return;
                SessionState.SetBool("EchoLab.RunSuite", false);
                results.Clear();
                began = EditorApplication.timeSinceStartup;
                bool captureOnly = SessionState.GetBool("EchoLab.CaptureAudioOnly", false);
                reportPath = captureOnly ? "Library/EchoLab/capture-audio-validation.txt" : "Library/EchoLab/play-validation.txt";
                suite = captureOnly ? VerifyCaptureAudio() : VerifyGameplay();
            }
            if (suite == null) return;
            // Keep verification advancing when the desktop foreground belongs to another app.
            EditorApplication.QueuePlayerLoopUpdate();
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            try
            {
                if (!suite.MoveNext())
                {
                    Record("ALL PLAY CHECKS PASSED (" + (EditorApplication.timeSinceStartup - began).ToString("0.0") + "s)");
                    suite = null;
                    Application.runInBackground = originalBackground;
                    game.VerificationInProgress = false;
                    WriteReport();
                }
            }
            catch (Exception ex)
            {
                results.Add("FAIL: " + ex);
                WriteReport();
                suite = null;
                Application.runInBackground = originalBackground;
                if (game != null) game.VerificationInProgress = false;
                Debug.LogException(ex);
                game?.Pause();
            }
        }

        private static void WriteReport()
        {
            Directory.CreateDirectory("Library/EchoLab");
            File.WriteAllText(reportPath, string.Join("\n", results));
        }

        private static void Record(string message)
        {
            results.Add("PASS: " + message);
            Debug.Log("ECHO LAB TEST: " + message);
            WriteReport();
        }

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            Record(description);
        }

        private static IEnumerator VerifyCaptureAudio()
        {
            originalBackground = Application.runInBackground;
            Application.runInBackground = true;
            game.VerificationInProgress = true;
            RunEditChecks();
            var expected = AssetDatabase.LoadAssetAtPath<AudioClip>(Level01Upgrade.CaptureAudioPath);
            Check(expected != null && game.audioProfile.captureStinger == expected, "Capture uses the approved monster screech asset");
            Check(expected.loadState == AudioDataLoadState.Loaded && Mathf.Abs(expected.length - 3.15f) < 0.02f,
                "Approved stereo capture audio is preloaded with its complete duration");
            game.BeginFirstLoop();
            game.Player.SetControlEnabled(false);
            yield return null;
            int count = game.Scares.TriggerCount;
            float clock = game.Elapsed;
            game.Lose("Capture sound verification.");
            Check(game.Phase == GamePhase.Scare && game.Scares.LastWasFatal, "Capture begins the fatal creature reveal");
            var voice = Array.Find(EchoAudio.Instance.GetComponents<AudioSource>(), s => !s.loop && s.isPlaying);
            Check(voice != null && voice.ignoreListenerPause && !voice.mute && voice.spatialBlend == 0,
                "Capture voice plays in 2D and remains audible during the paused world");
            Record("Listener volume=" + AudioListener.volume.ToString("0.00") + "; listener paused=" + AudioListener.pause);
            var wait = Wait(0.55f); while (wait.MoveNext()) yield return null;
            float peak = 0;
            var samples = new float[1024];
            for (int frame = 0; frame < 6; frame++)
            {
                voice.GetOutputData(samples, 0);
                foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                yield return null;
            }
            Check(peak > 0.001f, "Monster screech produces a non-silent engine audio signal during the scare (peak=" + peak.ToString("0.0000") + ")");
            Check(Mathf.Abs(game.Elapsed - clock) < 0.001f, "Capture sound does not advance the loop clock");
            game.Lose("Duplicate capture must be ignored.");
            Check(game.Scares.TriggerCount == count + 1, "Repeated capture requests do not retrigger or stack the hit");
            wait = WaitUntil(() => game.Phase == GamePhase.GameOver, 4); while (wait.MoveNext()) yield return null;
            Check(voice.isPlaying && !game.Scares.IsActive, "Vocal tail continues naturally after the Game Over transition");
            wait = WaitUntil(() => !voice.isPlaying, 4); while (wait.MoveNext()) yield return null;
            Check(!voice.loop, "Capture sound ends naturally after one play");
            game.Retry(); game.Player.SetControlEnabled(false);
            game.Lose("Retry cleanup verification.");
            wait = Wait(0.55f); while (wait.MoveNext()) yield return null;
            Check(voice.isPlaying, "A later capture starts a fresh sound");
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.IsPlaying && !voice.isPlaying && !game.Scares.IsActive, "Retry cancels the previous scare and sound cleanly");
            game.Pause();
        }

        private static IEnumerator VerifyGameplay()
        {
            originalBackground = Application.runInBackground;
            Application.runInBackground = true;
            game.VerificationInProgress = true;
            RunEditChecks();
            // Test the sampling contract before exercising the real gameplay scene.
            var data = new LoopRecording();
            data.frames.Add(new EchoFrame { time = 0, position = Vector3.zero, rotation = Quaternion.identity });
            data.frames.Add(new EchoFrame { time = 1, position = new Vector3(10, 0, 0), rotation = Quaternion.Euler(0, 90, 0) });
            int cursor = 0;
            Check(Mathf.Abs(data.Evaluate(0.5f, ref cursor).position.x - 5) < 0.001f, "Echo samples interpolate between timestamps");
            Check(Mathf.Abs(data.Evaluate(80, ref cursor).position.x - 10) < 0.001f, "Echo holds final position to the end of the loop");
            cursor = 0;
            Check(data.Evaluate(-1, ref cursor).position == Vector3.zero, "Echo clamps safely before first frame");
            game.BeginFirstLoop();
            game.Player.SetControlEnabled(false);
            yield return null;
            Check(EchoAudio.Instance.Profile == game.audioProfile, "Level 01 uses its assigned horror audio profile");
            foreach (var clip in new[] { game.audioProfile.roomTone, game.audioProfile.tensionBed, game.audioProfile.pursuitBed })
                Check(Array.Exists(EchoAudio.Instance.GetComponents<AudioSource>(), s => s.loop && s.clip == clip && s.isPlaying),
                    "Horror layer loaded and playing: " + clip.name);
            var reader = Device("READER");
            Check(!game.TryInteract(reader) && !game.AccessGranted, "Reader rejects missing power and keycard");
            game.Pause();
            float pausedAt = game.Elapsed;
            var pauseWait = Wait(0.4f); while (pauseWait.MoveNext()) yield return null;
            Check(Mathf.Abs(game.Elapsed - pausedAt) < 0.001f, "Pause freezes countdown and recording");
            game.Resume(); game.Player.SetControlEnabled(false);

            // Exercise real AI sight, the creature reveal, frozen world clock, restore and anti-spam behavior.
            float cameraFov = game.playerCamera.fieldOfView;
            int cameraMask = game.playerCamera.cullingMask;
            game.monster.transform.rotation = Quaternion.Euler(0, 180, 0);
            game.Player.Teleport(new Vector3(-3.7f, 0.05f, 27.5f), Quaternion.identity);
            Physics.SyncTransforms();
            var scareWait = WaitUntil(() => game.Phase == GamePhase.Scare, 6); while (scareWait.MoveNext()) yield return null;
            Check(game.Scares.IsActive && game.Scares.ActorVisible && !game.Scares.LastWasFatal, "AI visual detection triggers the visible shared creature scare");
            Check(Array.Exists(EchoAudio.Instance.GetComponents<AudioSource>(), s => !s.loop && s.isPlaying),
                "Detection stinger plays alongside the creature reveal");
            float scareClock = game.Elapsed;
            scareWait = Wait(0.18f); while (scareWait.MoveNext()) yield return null;
            Check(Mathf.Abs(game.Elapsed - scareClock) < 0.001f, "Detection scare freezes loop time and Echo replay");
            var scareRig = game.playerCamera.transform.Find("Shared jumpscare • creature stage").GetChild(0);
            var rigReport = new System.Text.StringBuilder();
            foreach (var bone in scareRig.GetComponentsInChildren<Transform>(true))
                if (bone.name.ToLowerInvariant().Contains("head") || bone.name.ToLowerInvariant().Contains("neck"))
                    rigReport.AppendLine(bone.name + " local-to-actor=" + scareRig.InverseTransformPoint(bone.position)
                        + " camera=" + game.playerCamera.transform.InverseTransformPoint(bone.position));
            foreach (var mesh in scareRig.GetComponentsInChildren<Renderer>(true))
                rigReport.AppendLine(mesh.name + " bounds=" + mesh.bounds);
            File.WriteAllText("Library/EchoLab/scare-rig.txt", rigReport.ToString());
            ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level01-detection-scare.png");
            scareWait = WaitUntil(() => game.IsPlaying, 4); while (scareWait.MoveNext()) yield return null;
            game.Player.Teleport(game.spawn.position, game.spawn.rotation);
            game.Player.SetControlEnabled(false);
            Check(!game.Scares.IsActive && !game.Scares.ActorVisible && Mathf.Abs(game.playerCamera.fieldOfView - cameraFov) < 0.001f,
                "Detection scare restores camera FOV and removes the creature overlay");
            Check(game.playerCamera.cullingMask == cameraMask, "Scare restores the original world and viewmodel rendering layers");
            int scareCount = game.Scares.TriggerCount;
            game.OnPlayerDetected();
            Check(game.IsPlaying && game.Scares.TriggerCount == scareCount, "Repeated detection respects the scare cooldown");
            game.ResetWorld(); game.Player.SetControlEnabled(false);

            // Physical barrier test uses the actual CharacterController, rather than position assignment.
            game.Player.Teleport(new Vector3(0, 0.05f, 7.1f), Quaternion.identity);
            game.Player.GetComponent<CharacterController>().Move(Vector3.forward * 2f);
            Check(game.Player.transform.position.z < 8f, "Locked security door physically blocks the player");
            game.ResetWorld(); game.Player.SetControlEnabled(false);
            var walk = Walk(new Vector3(-2.5f, 0, 4.8f)); while (walk.MoveNext()) yield return null;
            Interact("GENERATOR");
            Check(game.Powered, "Generator restores power");
            Check(!game.TryInteract(reader), "Powered reader still rejects missing keycard");
            walk = Walk(new Vector3(2f, 0, 4f)); while (walk.MoveNext()) yield return null;
            Interact("KEYCARD");
            Check(game.HasKeycard && !Device("KEYCARD").gameObject.activeSelf, "Picking up keycard updates inventory and removes world item");
            walk = Walk(new Vector3(1f, 0, 6.3f)); while (walk.MoveNext()) yield return null;
            Interact("READER");
            var wait = Wait(0.8f); while (wait.MoveNext()) yield return null;
            Check(game.AccessGranted, "Security reader opens door when both prerequisites hold");
            walk = Walk(new Vector3(0, 0, 10)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(-3.6f, 0, 12)); while (walk.MoveNext()) yield return null;
            wait = Wait(0.25f); while (wait.MoveNext()) yield return null;
            Check(game.entryPlate.Occupied, "Player feet activate pressure plate");
            yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 1 && game.Echoes.Count == 1, "First rewind creates exactly one Echo");
            Check(!game.HasKeycard && Device("KEYCARD").gameObject.activeSelf, "Reset restores keycard and clears inventory");
            Check(!game.Powered && !game.AccessGranted, "Reset restores power and door state before replay");
            Check(game.Recordings[0].label == "GIỮ CỬA 02", "First Echo remembers its final plate role");
            int firstFrameCount = game.Recordings[0].frames.Count;
            var route = ReachCore(); while (route.MoveNext()) yield return null;
            walk = Walk(new Vector3(-3.5f, 0, 43)); while (walk.MoveNext()) yield return null;
            wait = Wait(0.2f); while (wait.MoveNext()) yield return null;
            Check(game.plateA.Occupied, "Player activates final plate A");
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2, "Second recording coexists with first Echo");
            Check(game.Recordings[0].frames.Count == firstFrameCount, "Reset does not mutate an older recording");
            route = ReachCore(); while (route.MoveNext()) yield return null;
            walk = Walk(new Vector3(3.5f, 0, 43)); while (walk.MoveNext()) yield return null;
            wait = Wait(0.25f); while (wait.MoveNext()) yield return null;
            Check(game.plateA.Occupied && game.plateB.Occupied, "Echo A and current player can hold both final plates");
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 3 && game.Echoes.Count == 3, "Three independent Echoes can coexist");
            route = ReachCore(); while (route.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 42.8f)); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.plateA.Occupied && game.plateB.Occupied, 25); while (wait.MoveNext()) yield return null;
            Check(game.CanSynchronize, "All final puzzle prerequisites satisfied by real replays");
            game.playerCamera.transform.localRotation = Quaternion.identity;
            wait = Wait(0.3f); while (wait.MoveNext()) yield return null;
            ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/verified-gameplay.png");
            Interact("TERMINAL");
            Check(game.EscapeUnlocked && game.monster.State == MonsterState.Dormant, "Terminal stops the loop and neutralizes creature");
            wait = Wait(1); while (wait.MoveNext()) yield return null;
            walk = Walk(new Vector3(2.2f, 0, 46)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 49.5f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 53.3f), true); while (walk.MoveNext()) yield return null;
            wait = Wait(0.2f); while (wait.MoveNext()) yield return null;
            Check(game.Phase == GamePhase.Victory, "Player can physically reach exit and trigger ending");
            ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/verified-victory.png");
            // Retry/death and cap semantics are checked after the real four-loop victory.
            game.Retry(); game.Player.SetControlEnabled(false);
            game.Lose("Verification of Game Over and retry.");
            Check(game.Phase == GamePhase.Scare && game.Scares.LastWasFatal, "Capture plays the fatal creature scare before Game Over");
            wait = Wait(0.18f); while (wait.MoveNext()) yield return null;
            ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/level01-capture-scare.png");
            wait = WaitUntil(() => game.Phase == GamePhase.GameOver, 4); while (wait.MoveNext()) yield return null;
            Check(!game.Scares.IsActive && game.Phase == GamePhase.GameOver, "Fatal scare finishes cleanly at Game Over");
            game.Retry(); game.Player.SetControlEnabled(false);
            Check(game.IsPlaying && game.Recordings.Count == 3, "Retry preserves completed Echoes");
            wait = Wait(0.65f); while (wait.MoveNext()) yield return null;
            game.RequestRewind(true);
            wait = WaitUntil(() => game.IsPlaying, 5); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3 && game.Echoes.Count == 3, "Full Echo capacity never silently evicts a required recording");
            game.Player.SetControlEnabled(false);
            int previousLoop = game.LoopNumber;
            game.loopDuration = 1.2f;
            wait = WaitUntil(() => game.LoopNumber > previousLoop, 6); while (wait.MoveNext()) yield return null;
            Check(game.Recordings.Count == 3, "Timer expiry automatically resets the world and preserves Echo capacity");
            game.loopDuration = 90f;
            game.Pause();
            game.UndoLastEcho(); game.Player.SetControlEnabled(false);
            Check(game.Recordings.Count == 2 && game.Echoes.Count == 2, "Undo removes only newest Echo and resets the world");
            game.Win();
            var continueButton = Array.Find(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None),
                b => b.GetComponentInChildren<UnityEngine.UI.Text>().text.StartsWith("TIẾP TỤC  /  LEVEL 02"));
            Check(continueButton != null, "Level 01 chapter ending offers the Level 02 continuation button");
            continueButton.onClick.Invoke();
            wait = WaitUntil(() => EchoGame.Instance != null && EchoGame.Instance.Relays != null && EchoGame.Instance.Scares != null, 5);
            while (wait.MoveNext()) yield return null;
            game = EchoGame.Instance;
            Check(game.Phase == GamePhase.Briefing && game.Recordings.Count == 0, "Level 01 ending button loads a fresh Level 02 without carrying Echoes");
        }

        private static IEnumerator ReachCore()
        {
            var walk = Walk(new Vector3(2f, 0, 4f)); while (walk.MoveNext()) yield return null;
            Interact("KEYCARD");
            var wait = WaitUntil(() => game.AccessGranted, 20); while (wait.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 14.5f)); while (walk.MoveNext()) yield return null;
            wait = WaitUntil(() => game.entryPlate.Occupied, 20); while (wait.MoveNext()) yield return null;
            wait = Wait(0.9f); while (wait.MoveNext()) yield return null;
            Check(game.entryPlate.Occupied, "Replay holds entry plate while current player crosses");
            walk = Walk(new Vector3(0, 0, 20.5f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(-3.5f, 0, 22.2f)); while (walk.MoveNext()) yield return null;
            if (!Device("ALARM").Activated) Interact("ALARM");
            wait = Wait(1.5f); while (wait.MoveNext()) yield return null;
            Check(game.monster.IsDistracted, "Alarm makes creature investigate a sound source");
            walk = Walk(new Vector3(0, 0, 25.3f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(3.6f, 0, 26)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(3.6f, 0, 30.4f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 31.3f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 33.1f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(3.5f, 0, 33.1f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(3.5f, 0, 38.5f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 39.1f)); while (walk.MoveNext()) yield return null;
            walk = Walk(new Vector3(0, 0, 41.5f)); while (walk.MoveNext()) yield return null;
            Check(game.IsPlaying && game.Player.transform.position.z > 40, "Quiet route crosses containment without capture or wall clipping");
        }

        private static LoopInteractable Device(string id)
        {
            foreach (var device in UnityEngine.Object.FindObjectsByType<LoopInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (device.deviceId == id) return device;
            throw new InvalidOperationException("Device not found: " + id);
        }

        private static void Interact(string id)
        {
            var device = Device(id);
            var direction = device.transform.position - game.playerCamera.transform.position;
            game.playerCamera.transform.rotation = Quaternion.LookRotation(direction);
            Physics.SyncTransforms();
            bool hit = Physics.Raycast(game.playerCamera.transform.position, direction.normalized, out var info, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            if (!hit || info.collider.GetComponentInParent<LoopInteractable>() != device)
                throw new InvalidOperationException("Device not reachable by real interaction ray: " + id + "; hit=" + (hit ? info.collider.name : "none"));
            bool success = game.TryInteract(device);
            if (!success && id != "TERMINAL") throw new InvalidOperationException("Interaction failed: " + id);
            Record("Real interaction ray reaches " + id);
        }

        private static IEnumerator Walk(Vector3 goal, bool finishing = false)
        {
            float timeout = Time.unscaledTime + 18;
            var controller = game.Player.GetComponent<CharacterController>();
            game.Player.SetControlEnabled(false);
            while (true)
            {
                Vector3 delta = goal - game.Player.transform.position; delta.y = 0;
                if (delta.magnitude < 0.12f) yield break;
                if (finishing && game.Phase == GamePhase.Victory) yield break;
                if (game.Phase == GamePhase.Scare && !game.Scares.LastWasFatal)
                {
                    if (Time.unscaledTime > timeout) throw new TimeoutException("Detection scare did not finish during navigation.");
                    yield return null;
                    continue;
                }
                if (!game.IsPlaying) throw new InvalidOperationException("Walking interrupted by phase " + game.Phase);
                if (Time.unscaledTime > timeout) throw new TimeoutException("Player blocked on route to " + goal + " at " + game.Player.transform.position);
                game.Player.transform.rotation = Quaternion.LookRotation(delta);
                game.Player.SetControlEnabled(false);
                game.playerCamera.transform.localRotation = Quaternion.identity;
                controller.Move(delta.normalized * Mathf.Min(delta.magnitude, 3f * Time.deltaTime));
                yield return null;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float until = Time.unscaledTime + timeout;
            while (!condition())
            {
                if (Time.unscaledTime > until) throw new TimeoutException("Expected condition not reached in " + timeout + "s");
                yield return null;
            }
        }
    }
}
