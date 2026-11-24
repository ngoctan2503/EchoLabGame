using System;
using System.Collections;
using System.IO;
using System.Linq;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EchoLab.Editor
{
    /// <summary>Verifies the Settings page: each slider is hit by a real UI raycast, dragging changes its value and the game applies it.</summary>
    [InitializeOnLoad]
    public static class SettingsValidation
    {
        private static IEnumerator suite;
        private static readonly System.Collections.Generic.List<string> results = new System.Collections.Generic.List<string>();
        private static int lastFrame = -1;
        static SettingsValidation() { EditorApplication.update += Tick; }

        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            EditorSceneManager.OpenScene("Assets/_EchoLab/Scenes/MainMenu.unity");
            SessionState.SetBool("EchoLab.VerifySettings", true);
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (suite == null && SessionState.GetBool("EchoLab.VerifySettings", false))
            {
                var game = EchoGame.Instance;
                if (game == null || game.Phase != GamePhase.Menu) return;
                SessionState.SetBool("EchoLab.VerifySettings", false);
                results.Clear(); suite = Verify(game);
            }
            if (suite == null) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            try { if (!suite.MoveNext()) { results.Add("PASS: ALL SETTINGS CHECKS PASSED"); Report(); suite = null; } }
            catch (Exception e) { results.Add("FAIL: " + e); Report(); suite = null; }
        }

        private static void Report() => File.WriteAllText("Library/EchoLab/settings-validation.txt", string.Join("\n", results));
        private static void Check(bool ok, string text) { if (!ok) throw new InvalidOperationException(text); results.Add("PASS: " + text); Report(); }

        private static IEnumerator Verify(EchoGame game)
        {
            foreach (var key in new[] { "EchoLab.Volume", "EchoLab.Sensitivity", "EchoLab.FOV" }) PlayerPrefs.DeleteKey(key);
            yield return null; yield return null;
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text == "CÀI ĐẶT").onClick.Invoke();
            yield return null; yield return null; yield return null;
            var sliders = UnityEngine.Object.FindObjectsByType<Slider>(FindObjectsSortMode.None).OrderByDescending(s => s.transform.position.y).ToArray();
            Check(sliders.Length == 3, "Settings page shows three sliders");
            string[] keys = { "EchoLab.Volume", "EchoLab.Sensitivity", "EchoLab.FOV" };
            for (int i = 0; i < sliders.Length; i++)
            {
                var slider = sliders[i];
                var rt = (RectTransform)slider.transform;
                Vector2 Point(float t)
                {
                    var corners = new Vector3[4]; rt.GetWorldCorners(corners);
                    var canvas = rt.GetComponentInParent<Canvas>().rootCanvas;
                    Vector3 world = Vector3.Lerp(corners[0], corners[3], t) + (corners[1] - corners[0]) * 0.5f;
                    return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? (Vector2)world : RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, world);
                }
                var data = new PointerEventData(EventSystem.current) { position = Point(0.9f), button = PointerEventData.InputButton.Left };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Slider>() == slider, "Slider " + (i + 1) + " is the first thing hit by a real UI raycast");
                float before = slider.value;
                data.pressPosition = data.position;
                ExecuteEvents.Execute(slider.gameObject, data, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(slider.gameObject, data, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(slider.gameObject, data, ExecuteEvents.pointerUpHandler);
                yield return null;
                float high = slider.value;
                Check(high > Mathf.Lerp(slider.minValue, slider.maxValue, 0.8f), "Slider " + (i + 1) + " moves to the right on a click (" + before.ToString("0.00") + " -> " + high.ToString("0.00") + ")");
                Check(Mathf.Approximately(PlayerPrefs.GetFloat(keys[i], -1f), high), "Slider " + (i + 1) + " saves its value");
                data.position = Point(0.1f);
                ExecuteEvents.Execute(slider.gameObject, data, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(slider.gameObject, data, ExecuteEvents.pointerUpHandler);
                yield return null;
                Check(slider.value < high - 0.01f * (slider.maxValue - slider.minValue), "Slider " + (i + 1) + " moves back to the left");
            }
            Check(Mathf.Approximately(AudioListener.volume, PlayerPrefs.GetFloat("EchoLab.Volume")), "Master volume is applied to AudioListener");
            Check(Mathf.Approximately(game.playerCamera.fieldOfView, PlayerPrefs.GetFloat("EchoLab.FOV")), "Field of view is applied to the camera");
            foreach (var key in keys) PlayerPrefs.DeleteKey(key);
            game.ApplySettings();
        }
    }
}
