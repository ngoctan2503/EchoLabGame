using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EchoLab.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace EchoLab.Editor
{
    /// <summary>Reproducible art import. Updates shared prefabs without regenerating levels.</summary>
    public static class CharacterPresentationUpgrade
    {
        public const string Art = "Assets/_EchoLab/Art/CharacterUpgrade";
        private const string ViewPrefab = "Assets/_EchoLab/Prefabs/Player/PF_FlashlightViewmodel.prefab";
        private const string PlayerPrefab = "Assets/_EchoLab/Prefabs/Player/PF_Player.prefab";
        private const string EchoPrefab = "Assets/_EchoLab/Prefabs/Characters/PF_TimeEcho.prefab";
        private const string Controller = Art + "/EL_Technician.controller";
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before upgrading character prefabs.");
            Backup();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Directory.CreateDirectory(Art + "/Materials");
            materials.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool normal = path.Contains("_Normal");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !path.Contains("Gloss") && !path.Contains("Specular");
                importer.maxTextureSize = path.Contains("Body") ? 2048 : 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            ConfigureRig(Art + "/EL_Technician.fbx", false);
            foreach (string clip in new[] { "Idle", "Walk", "Run" }) ConfigureRig(Art + "/Animations/EL_" + clip + ".fbx", true);
            var viewImporter = (ModelImporter)AssetImporter.GetAtPath(Art + "/EL_FlashlightHands.fbx");
            viewImporter.importAnimation = false;
            viewImporter.animationType = ModelImporterAnimationType.None;
            viewImporter.SaveAndReimport();
            GameObject technician = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/EL_Technician.fbx");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Art + "/EL_Technician.fbx").OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new InvalidOperationException("The technician needs a valid Humanoid avatar before prefab changes.");
            AnimatorController controller = CreateController();
            Texture2D cookie = CreateCookie();
            UpdateViewPrefab(cookie);
            UpdatePlayerPrefab(cookie);
            GameObject echo = PrefabUtility.LoadPrefabContents(EchoPrefab);
            try
            {
                while (echo.transform.childCount > 0) UnityEngine.Object.DestroyImmediate(echo.transform.GetChild(0).gameObject);
                var body = (GameObject)PrefabUtility.InstantiatePrefab(technician, echo.transform);
                body.name = "Technician";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                AssignMaterials(body);
                Animator animator = body.GetComponent<Animator>();
                if (animator == null) animator = body.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var renderer in body.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
                foreach (var renderer in body.GetComponentsInChildren<SkinnedMeshRenderer>()) renderer.updateWhenOffscreen = true;
                PrefabUtility.SaveAsPrefabAsset(echo, EchoPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(echo); }
            AssetDatabase.SaveAssets();
            Inspect();
        }

        private static void Backup()
        {
            string path = "Library/EchoLab/ArtBackup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            Directory.CreateDirectory(path);
            foreach (string asset in new[] { ViewPrefab, PlayerPrefab, EchoPrefab })
                File.Copy(asset, path + "/" + Path.GetFileName(asset));
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (scene.isDirty) EditorSceneManager.SaveScene(scene, path + "/" + scene.name + ".unity", true);
            }
        }

        private static void ConfigureRig(string path, bool animated)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = animated;
            importer.optimizeGameObjects = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
            if (!animated) return;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = Path.GetFileNameWithoutExtension(path);
                clip.loopTime = clip.loopPose = true;
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static AnimatorController CreateController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            foreach (var layer in controller.layers)
                foreach (var state in layer.stateMachine.states) layer.stateMachine.RemoveState(state.state);
            controller.parameters = new[] { new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float } };
            BlendTree tree;
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out tree);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            string[] names = { "Idle", "Walk", "Run" };
            float[] thresholds = { 0, 3, 5.5f };
            float[] cadence = { 1, 1.7f, 1.35f };
            var children = new ChildMotion[3];
            for (int i = 0; i < 3; i++)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(Art + "/Animations/EL_" + names[i] + ".fbx")
                    .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
                if (clip == null || !clip.humanMotion) throw new InvalidOperationException("Missing Humanoid motion: " + names[i]);
                children[i] = new ChildMotion { motion = clip, threshold = thresholds[i], timeScale = cadence[i] };
            }
            tree.children = children;
            controller.layers[0].stateMachine.defaultState = locomotion;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static Texture2D CreateCookie()
        {
            string path = Art + "/FlashlightBeam.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(256, 256, TextureFormat.RGBA32, true, true) { name = "Soft reflector beam" };
                AssetDatabase.CreateAsset(texture, path);
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            var pixels = new Color[256 * 256];
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float dx = (x + .5f) / 128 - 1, dy = (y + .5f) / 128 - 1;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float falloff = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.76f, 1, r));
                // A reflector has a soft central hotspot and a broad, weaker spill.
                float value = (.84f * Mathf.Exp(-r * r * 23) + .16f * Mathf.Exp(-r * r * 2.3f)) * falloff;
                pixels[y * 256 + x] = new Color(value, value, value, 1);
            }
            texture.SetPixels(pixels); texture.Apply(); EditorUtility.SetDirty(texture);
            return texture;
        }

        private static void ConfigureLight(Light light, Texture2D cookie)
        {
            light.type = LightType.Spot; light.color = new Color(1, .95f, .85f);
            light.intensity = 18; light.range = 21; light.spotAngle = 82; light.innerSpotAngle = 76;
            light.cookie = cookie; light.shadows = LightShadows.Soft;
            light.shadowBias = .025f; light.shadowNormalBias = .08f; light.shadowNearPlane = .04f;
            light.cullingMask = ~(1 << 8 | 1 << 2);
            light.transform.localRotation = Quaternion.identity;
        }

        private static void UpdateViewPrefab(Texture2D cookie)
        {
            var root = PrefabUtility.LoadPrefabContents(ViewPrefab);
            try
            {
                Light light = root.GetComponentInChildren<Light>(true);
                var remove = new List<GameObject>();
                foreach (Transform child in root.transform) if (child != light.transform) remove.Add(child.gameObject);
                foreach (var child in remove) UnityEngine.Object.DestroyImmediate(child);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/EL_FlashlightHands.fbx"), root.transform);
                model.name = "StraightFlashlightHands";
                model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
                AssignMaterials(model);
                var lens = model.GetComponentsInChildren<Renderer>().First(r => r.name == "EL_GlassLens");
                light.transform.position = lens.bounds.center + Vector3.forward * .007f;
                ConfigureLight(light, cookie);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, ViewPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void UpdatePlayerPrefab(Texture2D cookie)
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                var controller = root.GetComponentInChildren<FlashlightController>(true);
                var light = controller.GetComponentInChildren<Light>(true);
                ConfigureLight(light, cookie);
                var serialized = new SerializedObject(controller);
                serialized.FindProperty("viewRoot").objectReferenceValue = controller.transform;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AssignMaterials(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = GetMaterial(slots[i] == null ? "EL_Workwear" : slots[i].name);
                renderer.sharedMaterials = slots;
            }
        }

        private static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Textures/" + name + ".png");

        private static Material GetMaterial(string name)
        {
            if (materials.TryGetValue(name, out var result)) return result;
            string path = Art + "/Materials/" + name + ".mat";
            result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result == null) { result = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(result, path); }
            result.shader = Shader.Find("Universal Render Pipeline/Lit");
            Color color = Color.white;
            float metal = 0, smooth = .25f;
            string texture = null;
            switch (name)
            {
                case "Bodymat": case "Eyelashmat": texture = "Remy_Body"; break;
                case "Bottommat": texture = "Remy_Bottom"; color = new Color(.45f,.54f,.48f); break;
                case "Topmat": texture = "Remy_Top"; color = new Color(.6f,.75f,.67f); break;
                case "Hairmat": texture = "Remy_Hair"; color = new Color(.13f,.10f,.08f); smooth = .1f; break;
                case "Shoesmat": texture = "Remy_Shoes"; color = new Color(.14f,.16f,.16f); break;
                case "EL_Workwear": color = new Color(.08f,.11f,.095f); smooth = .08f; break;
                case "EL_WorkTrousers": color = new Color(.075f,.10f,.085f); smooth = .08f; break;
                case "EL_AnodizedBlack": color = new Color(.045f,.052f,.06f); metal = .86f; smooth = .65f; break;
                case "EL_GripRubber": color = new Color(.025f,.029f,.032f); metal = .06f; smooth = .25f; break;
                case "EL_BrushedSteel": color = new Color(.53f,.56f,.58f); metal = .95f; smooth = .76f; break;
                case "EL_Reflector": color = new Color(.7f,.74f,.76f); metal = 1; smooth = .9f; break;
                case "EL_Lens":
                    color = new Color(.5f,.61f,.63f,.1f); metal = .02f; smooth = .96f;
                    result.SetFloat("_Surface", 1); result.SetFloat("_ZWrite", 0);
                    result.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); result.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    result.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); result.renderQueue = (int)RenderQueue.Transparent;
                    break;
                case "EL_LED": color = new Color(.9f,.88f,.72f); smooth = .7f; result.EnableKeyword("_EMISSION"); result.SetColor("_EmissionColor", color * 2); break;
            }
            result.SetColor("_BaseColor", color);
            result.SetFloat("_Metallic", metal); result.SetFloat("_Smoothness", smooth);
            if (texture != null)
            {
                result.SetTexture("_BaseMap", Texture(texture + "_Diffuse"));
                var normal = Texture(texture + "_Normal"); result.SetTexture("_BumpMap", normal);
                if (normal != null) { result.EnableKeyword("_NORMALMAP"); result.SetFloat("_BumpScale", .65f); }
            }
            if (name == "Hairmat")
            {
                result.shader = Shader.Find("EchoLab/TechnicianHair");
                result.SetTexture("_BaseMap", Texture("Remy_Hair_Diffuse"));
                result.SetTexture("_OpacityMap", Texture("Remy_Hair_Opacity"));
                result.SetColor("_BaseColor", color); result.SetFloat("_Cutoff", .42f);
            }
            EditorUtility.SetDirty(result); materials.Add(name, result); return result;
        }

        public static void Inspect()
        {
            var lines = new List<string>();
            foreach (string path in new[] { Art + "/EL_Technician.fbx", Art + "/EL_FlashlightHands.fbx", EchoPrefab, ViewPrefab })
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                lines.Add(path);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>()) lines.Add("  " + renderer.name + " bounds " + renderer.bounds + " materials " + string.Join(",", renderer.sharedMaterials.Select(m => m ? m.name : "MISSING")));
                foreach (var animator in model.GetComponentsInChildren<Animator>()) lines.Add("  avatar=" + animator.avatar?.isHuman + " controller=" + animator.runtimeAnimatorController?.name);
            }
            Directory.CreateDirectory("Library/EchoLab");
            File.WriteAllText("Library/EchoLab/art-inspection.txt", string.Join("\n", lines));
        }
    }
}
