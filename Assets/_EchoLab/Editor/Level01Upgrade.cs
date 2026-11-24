using System;
using System.Collections.Generic;
using System.IO;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoLab.Editor
{
    public static class Level01Upgrade
    {
        public const string ProfilePath = "Assets/_EchoLab/Audio/Profiles/Level01_TinhThuc.asset";
        public const string CaptureAudioPath = "Assets/_EchoLab/Audio/Level01/L01_CaptureMonsterScreech.wav";
        private const string OldPlayable = "Assets/_EchoLab/Scenes/Facility.unity";
        private const string OldBlockout = "Assets/_EchoLab/Scenes/Levels/Level01.unity";
        private const string Blockout = "Assets/_EchoLab/Scenes/Levels/Level01_Blockout.unity";

        [MenuItem("ECHO LAB/05 • Upgrade Level 01 audio and scares")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before upgrading Level 01.");
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open,
                    "Library/EchoLab/SceneBackups/" + open.name + "-before-level01-upgrade-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string originalGuid = AssetDatabase.AssetPathToGUID(OldPlayable);
            MoveIfPresent(OldPlayable, EchoSceneCatalog.Level01Path);
            MoveIfPresent(OldBlockout, Blockout);
            if (!string.IsNullOrEmpty(originalGuid) && originalGuid != AssetDatabase.AssetPathToGUID(EchoSceneCatalog.Level01Path))
                throw new InvalidOperationException("Playable scene GUID was not preserved.");
            foreach (string path in new[] { EchoSceneCatalog.MainMenuPath, EchoSceneCatalog.Level01Path })
            {
                var scene = EditorSceneManager.OpenScene(path);
                var game = UnityEngine.Object.FindFirstObjectByType<EchoGame>();
                if (game == null) throw new InvalidOperationException("Missing game director in " + path);
                ConfigurePresentation(game);
                EditorUtility.SetDirty(game);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            var buildScenes = new List<EditorBuildSettingsScene>();
            var seen = new HashSet<string>();
            foreach (var entry in EditorBuildSettings.scenes)
            {
                string path = entry.path == OldPlayable ? EchoSceneCatalog.Level01Path : entry.path;
                if (seen.Add(path)) buildScenes.Add(new EditorBuildSettingsScene(path, entry.enabled));
            }
            if (seen.Add(EchoSceneCatalog.MainMenuPath)) buildScenes.Insert(0, new EditorBuildSettingsScene(EchoSceneCatalog.MainMenuPath, true));
            if (seen.Add(EchoSceneCatalog.Level01Path)) buildScenes.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level01Path, true));
            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(EchoSceneCatalog.Level01Path);
            File.WriteAllText("Library/EchoLab/level01-upgrade.txt", "PASS: scene moved with GUID preserved\n" + EchoSceneCatalog.Level01Path
                + "\nOriginal blockout preserved: " + Blockout + "\nHorror profile: " + ProfilePath
                + "\nShared creature jumpscare assigned to MainMenu and Level01.\n");
            Debug.Log("ECHO LAB: Level 01 scene migration and horror presentation upgrade completed.");
        }

        private static void MoveIfPresent(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(from) == null) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(to) != null) throw new InvalidOperationException("Refusing to overwrite existing scene: " + to);
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
        }

        public static void ConfigurePresentation(EchoGame game)
        {
            game.audioProfile = EnsureAudioProfile();
            game.scarePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_EchoLab/Prefabs/Characters/PF_MonsterIdle.prefab");
            if (game.scarePrefab == null) throw new FileNotFoundException("Missing shared scare creature prefab.");
        }

        public static HorrorAudioProfile EnsureAudioProfile()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_EchoLab/Audio/Profiles"))
                AssetDatabase.CreateFolder("Assets/_EchoLab/Audio", "Profiles");
            var profile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(ProfilePath);
            bool create = profile == null;
            if (create) profile = ScriptableObject.CreateInstance<HorrorAudioProfile>();
            profile.levelTitle = "Level 01 • Tỉnh thức";
            profile.roomTone = Clip("L01_RoomTone", true);
            profile.tensionBed = Clip("L01_Tension", true);
            profile.pursuitBed = Clip("L01_Pursuit", true);
            profile.distantImpact = Clip("L01_DistantImpact", false);
            profile.breathing = Clip("L01_Breathing", false);
            profile.creatureCall = Clip("L01_Creature", false);
            profile.detectionStinger = Clip("L01_DetectionSting", false);
            profile.captureStinger = ApprovedCaptureClip();
            profile.rewindSweep = Clip("L01_Rewind", false);
            profile.alarmPulse = Clip("L01_Alarm", false);
            if (create) AssetDatabase.CreateAsset(profile, ProfilePath);
            else EditorUtility.SetDirty(profile);
            return profile;
        }

        public static void ApplyCaptureAudio()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before changing the audio profile.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var profile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(ProfilePath);
            if (profile == null) throw new FileNotFoundException("Missing Level 01 audio profile.");
            profile.captureStinger = ApprovedCaptureClip();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            Debug.Log("ECHO LAB: approved single-hit monster screech assigned for capture.");
        }

        private static AudioClip ApprovedCaptureClip()
        {
            var importer = AssetImporter.GetAtPath(CaptureAudioPath) as AudioImporter;
            if (importer == null) throw new FileNotFoundException("Missing approved capture audio: " + CaptureAudioPath);
            var settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.DecompressOnLoad || settings.compressionFormat != AudioCompressionFormat.PCM
                || !settings.preloadAudioData || importer.forceToMono || importer.loadInBackground)
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.preloadAudioData = true;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = false;
                importer.loadInBackground = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(CaptureAudioPath);
        }

        private static AudioClip Clip(string name, bool continuous)
        {
            string path = "Assets/_EchoLab/Audio/Level01/" + name + ".wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new FileNotFoundException("Missing horror audio clip: " + path);
            var settings = importer.defaultSampleSettings;
            AudioClipLoadType desired = continuous ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            if (settings.loadType != desired || settings.compressionFormat != AudioCompressionFormat.Vorbis || importer.forceToMono)
            {
                settings.loadType = desired; settings.compressionFormat = AudioCompressionFormat.Vorbis; settings.quality = 0.85f;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings; importer.forceToMono = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
