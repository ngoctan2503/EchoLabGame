using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace EchoLab.Editor
{
    /// <summary>
    /// Makes the creature's Idle/Walk/Run clips loop and builds one locomotion controller (float Speed)
    /// for the shared monster prefab. Only import settings and the controller/prefab reference change; the FBX files stay as-is.
    /// </summary>
    public static class MonsterUpgrade
    {
        private const string Models = "Assets/ThirdParty/HorrorCollection/Monster/Models/";
        private const string ControllerPath = "Assets/_EchoLab/Animations/Controllers/Monster_Locomotion.controller";
        private const string PrefabPath = "Assets/_EchoLab/Prefabs/Characters/PF_MonsterWalk.prefab";

        [MenuItem("ECHO LAB/Monster • Apply loop locomotion")]
        public static void Apply()
        {
            foreach (var name in new[] { "Idle", "Walk", "Run" }) MakeLoop(Models + name + ".fbx");
            AssetDatabase.Refresh();

            var idle = FirstClip(Models + "Idle.fbx");
            var walk = FirstClip(Models + "Walk.fbx");
            var run = FirstClip(Models + "Run.fbx");
            if (idle == null || walk == null || run == null) throw new System.InvalidOperationException("Monster clips missing.");

            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var state = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            // Speeds are the agent speeds used by MonsterBrain: patrol 1.45, investigate 2.5, chase 3.25-4.2.
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1.45f);
            tree.AddChild(run, 3.6f);
            controller.layers[0].stateMachine.defaultState = state;
            EditorUtility.SetDirty(controller);

            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var animator = prefab.GetComponentInChildren<Animator>(true);
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            DarkenSkin();
            AssetDatabase.SaveAssets();
            Debug.Log("ECHO LAB: monster locomotion controller applied.");
        }

        /// <summary>Charred, wet-looking skin: darker albedo and a sharper specular so the flashlight glistens on it.</summary>
        private static void DarkenSkin()
        {
            var skin = AssetDatabase.LoadAssetAtPath<Material>("Assets/_EchoLab/Art/Materials/Monster_Black.mat");
            if (skin == null) return;
            skin.SetColor("_BaseColor", new Color(0.36f, 0.3f, 0.3f, 1f));
            skin.SetFloat("_Smoothness", 0.62f);
            skin.SetFloat("_SpecularHighlights", 1f);
            skin.EnableKeyword("_SPECULARHIGHLIGHTS_ON");
            skin.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            skin.SetFloat("_BumpScale", 1.4f);
            EditorUtility.SetDirty(skin);
        }

        private static void MakeLoop(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            var defaults = importer.defaultClipAnimations;
            var clips = new List<ModelImporterClipAnimation>();
            foreach (var clip in defaults)
            {
                clip.loopTime = true;
                clip.loopPose = true;
                clips.Add(clip);
            }
            importer.clipAnimations = clips.ToArray();
            importer.SaveAndReimport();
        }

        private static AnimationClip FirstClip(string path)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
            return null;
        }
    }
}
