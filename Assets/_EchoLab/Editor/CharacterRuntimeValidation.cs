using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EchoLab.Gameplay;
using EchoLab.Player;
using UnityEditor;
using UnityEngine;

namespace EchoLab.Editor
{
    [InitializeOnLoad]
    public static class CharacterRuntimeValidation
    {
        private static IEnumerator suite;
        private static int frame = -1;
        private static readonly List<string> report = new List<string>();
        static CharacterRuntimeValidation() { EditorApplication.update += Tick; }

        public static void Run()
        {
            if (!EditorApplication.isPlaying || EchoGame.Instance == null) throw new InvalidOperationException("Play a level before runtime character checks.");
            report.Clear(); suite = Verify();
        }

        private static void Tick()
        {
            if (suite == null || !EditorApplication.isPlaying) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            try
            {
                if (!suite.MoveNext()) { suite = null; report.Add("ALL RUNTIME CHARACTER CHECKS PASSED"); Write(); }
            }
            catch (Exception error) { suite = null; report.Add("FAIL: " + error); Write(); Debug.LogException(error); }
        }

        private static IEnumerator Verify()
        {
            var game = EchoGame.Instance;
            bool background = Application.runInBackground;
            bool monsterEnabled = game.monster.enabled;
            var actors = new List<GameObject>();
            Application.runInBackground = true;
            game.VerificationInProgress = true;
            try
            {
                if (game.Phase == GamePhase.Briefing) game.BeginFirstLoop();
                game.monster.enabled = false;
                game.Player.SetControlEnabled(false);
                game.Player.Teleport(game.spawn.position, game.spawn.rotation);
                yield return null;
                var flashlight = game.Player.GetComponentInChildren<FlashlightController>();
                bool on = flashlight.IsOn;
                flashlight.SetLightEnabled(true); Require(flashlight.IsOn, "Flashlight can turn on");
                flashlight.Toggle(); Require(!flashlight.IsOn, "F toggling turns the beam off");
                flashlight.Toggle(); Require(flashlight.IsOn, "F toggling restores the beam");
                Transform view = flashlight.transform;
                var hand = Array.Find(view.GetComponentsInChildren<Renderer>(), r => r.name == "EL_LeftHand");
                Vector3 screen = game.playerCamera.WorldToViewportPoint(hand.bounds.center);
                Require(screen.z > 0 && screen.x > 0 && screen.x < .5f && screen.y > 0 && screen.y < .5f,
                    "Hand is visible in the lower left of the gameplay camera");
                var emitter = view.GetComponentInChildren<Light>();
                var wall = new GameObject("Temporary emitter occlusion test"); actors.Add(wall);
                wall.transform.position = game.playerCamera.transform.position + game.playerCamera.transform.forward * .3f;
                wall.transform.rotation = game.playerCamera.transform.rotation;
                wall.AddComponent<BoxCollider>().size = new Vector3(2,2,.02f);
                Physics.SyncTransforms();
                yield return null; yield return null;
                float depth = Vector3.Dot(emitter.transform.position - game.playerCamera.transform.position, game.playerCamera.transform.forward);
                Require(depth < .29f, "Emitter retreats behind a nearby wall instead of leaking light through it");
                UnityEngine.Object.Destroy(wall);
                yield return null;

                var recording = new LoopRecording();
                recording.frames.Add(new EchoFrame { time = 0, position = Vector3.zero, rotation = Quaternion.identity });
                recording.frames.Add(new EchoFrame { time = 1, position = Vector3.right * 3, rotation = Quaternion.identity });
                recording.frames.Add(new EchoFrame { time = 2, position = Vector3.right * 8.5f, rotation = Quaternion.identity, sprinting = true });
                var testActor = UnityEngine.Object.Instantiate(game.echoPrefab); actors.Add(testActor);
                var playback = testActor.AddComponent<EchoPlayback>(); playback.Initialize(recording, 0); playback.enabled = false;
                foreach (int fps in new[] { 30,60,144 })
                {
                    playback.Restart();
                    for (int i = 0; i < fps / 2; i++) playback.Tick(i / (float)fps);
                    Require(Mathf.Abs(playback.RecordedSpeed(.49f) - 3) < .001f, "Recorded walking speed is stable at " + fps + " FPS");
                }
                playback.Tick(1.5f); Require(Mathf.Abs(playback.RecordedSpeed(1.5f) - 5.5f) < .001f, "Recorded running speed drives the Run blend");
                playback.Tick(3); Require(playback.RecordedSpeed(3) == 0, "Echo returns to Idle at the recording end");
                UnityEngine.Object.Destroy(testActor);
                yield return null;
                for (int i = 0; i < 3; i++)
                {
                    var actor = UnityEngine.Object.Instantiate(game.echoPrefab); actors.Add(actor);
                    Vector3 position = game.Player.transform.position + game.Player.transform.forward * 3.0f + game.Player.transform.right * ((i - 1) * 1.1f);
                    position.y = game.Player.transform.position.y;
                    actor.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-game.Player.transform.forward));
                    actor.AddComponent<EchoAppearance>().Apply(game.echoMaterials[i]);
                    var animator = actor.GetComponentInChildren<Animator>();
                    animator.SetFloat("Speed", i == 0 ? 0 : i == 1 ? 3 : 5.5f);
                }
                for (int i = 0; i < 12; i++) yield return null;
                // The Editor temporarily draws cyan placeholders while asynchronous
                // shader variants compile. Capture the completed shader, not that placeholder.
                double deadline = EditorApplication.timeSinceStartup + 30;
                while (ShaderUtil.anythingCompiling && EditorApplication.timeSinceStartup < deadline) yield return null;
                Require(!ShaderUtil.anythingCompiling, "Character shaders finished compiling before the visual capture");
                for (int i = 0; i < 4; i++) yield return null;
                Directory.CreateDirectory("Library/EchoLab/Captures");
                ScreenCapture.CaptureScreenshot("Library/EchoLab/Captures/CharacterUpgrade-Level" + game.LevelNumber + ".png");
                yield return null; yield return null;
                Vector3 frozen = view.localPosition;
                game.Pause();
                double until = EditorApplication.timeSinceStartup + .2;
                while (EditorApplication.timeSinceStartup < until) yield return null;
                Require(Vector3.Distance(view.localPosition, frozen) < .00001f, "Hand sway freezes while paused");
                game.Resume(); flashlight.SetLightEnabled(on);
            }
            finally
            {
                foreach (var actor in actors) if (actor != null) UnityEngine.Object.Destroy(actor);
                game.monster.enabled = monsterEnabled;
                game.VerificationInProgress = false;
                Application.runInBackground = background;
            }
        }

        private static void Require(bool condition, string text)
        {
            if (!condition) throw new InvalidOperationException(text);
            report.Add("PASS: " + text); Write();
        }
        private static void Write() => File.WriteAllText("Library/EchoLab/character-runtime-validation.txt", string.Join("\n", report));
    }
}
