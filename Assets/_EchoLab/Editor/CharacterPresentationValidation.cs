using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEngine;

namespace EchoLab.Editor
{
    public static class CharacterPresentationValidation
    {
        public static void Run()
        {
            string dir = "Library/EchoLab/Captures";
            Directory.CreateDirectory(dir);
            var report = new List<string>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_EchoLab/Prefabs/Characters/PF_TimeEcho.prefab");
            var preview = new PreviewRenderUtility();
            GameObject actor = UnityEngine.Object.Instantiate(prefab);
            var baked = new List<Mesh>();
            try
            {
                actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                preview.AddSingleGO(actor);
                preview.ambientColor = new Color(.32f,.36f,.39f);
                preview.lights[0].intensity = 1.4f; preview.lights[0].transform.rotation = Quaternion.Euler(35, 30, 0);
                preview.lights[1].intensity = 1.1f; preview.lights[1].transform.rotation = Quaternion.Euler(320, 210, 0);
                var animator = actor.GetComponentInChildren<Animator>();
                Require(animator && animator.avatar && animator.avatar.isValid && animator.avatar.isHuman, "Valid Humanoid avatar", report);
                Require(!animator.applyRootMotion, "Recording owns root position; animation root motion disabled", report);
                animator.Rebind(); animator.Update(0);
                Transform knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
                var staticRenderers = new List<MeshFilter>();
                foreach (var skin in skins)
                {
                    var holder = new GameObject(skin.name + " baked preview");
                    holder.transform.SetParent(skin.transform, false);
                    var filter = holder.AddComponent<MeshFilter>();
                    filter.sharedMesh = new Mesh(); baked.Add(filter.sharedMesh);
                    holder.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                    skin.enabled = false; staticRenderers.Add(filter);
                }
                Vector3 idleKnee = Vector3.zero;
                for (int i = 0; i < 3; i++)
                {
                    float speed = i == 0 ? 0 : i == 1 ? 3 : 5.5f;
                    animator.SetFloat("Speed", speed);
                    animator.Update(.26f);
                    for (int j = 0; j < skins.Length; j++)
                    {
                        skins[j].BakeMesh(staticRenderers[j].sharedMesh, false);
                        // BakeMesh returns scale-free vertices. FBX renderers can
                        // carry a compensating scale below their armature root.
                        Vector3 size = staticRenderers[j].sharedMesh.bounds.size;
                        Vector3 worldSize = skins[j].bounds.size;
                        float denominator = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                        float numerator = Mathf.Max(worldSize.x, Mathf.Max(worldSize.y, worldSize.z));
                        float scale = denominator > 0 ? numerator / denominator : 1;
                        staticRenderers[j].transform.localScale = Vector3.one * scale / Mathf.Max(.00001f, skins[j].transform.lossyScale.x);
                    }
                    if (i == 0) idleKnee = knee.position;
                    else Require(Vector3.Distance(idleKnee, knee.position) > .025f, (i == 1 ? "Walking" : "Running") + " changes leg pose", report);
                    Require(actor.transform.position.sqrMagnitude < .000001f, "No root drift at speed " + speed, report);
                    preview.camera.fieldOfView = 34;
                    preview.camera.nearClipPlane = .03f; preview.camera.farClipPlane = 20;
                    preview.camera.transform.position = new Vector3(2.5f, 1.35f, 3.5f);
                    preview.camera.transform.LookAt(new Vector3(0,.92f,0));
                    Save(preview, dir + "/Technician-" + i + ".png", 700, 900);
                }
                var clipPaths = new[] { "Idle", "Walk", "Run" };
                foreach (string name in clipPaths)
                {
                    var path = CharacterPresentationUpgrade.Art + "/Animations/EL_" + name + ".fbx";
                    var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                    var settings = ((ModelImporter)AssetImporter.GetAtPath(path)).clipAnimations[0];
                    Require(clip.humanMotion && settings.loopTime && settings.lockRootPositionXZ && settings.lockRootHeightY, name + " uses looped Humanoid in-place motion", report);
                }
            }
            finally { preview.Cleanup(); foreach (var mesh in baked) UnityEngine.Object.DestroyImmediate(mesh); }
            preview = new PreviewRenderUtility();
            var view = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_EchoLab/Prefabs/Player/PF_FlashlightViewmodel.prefab"));
            try
            {
                preview.AddSingleGO(view);
                preview.ambientColor = new Color(.35f,.38f,.4f);
                preview.lights[0].intensity = 1.1f; preview.lights[0].transform.rotation = Quaternion.Euler(40, 190, 0);
                preview.lights[1].intensity = .7f; preview.lights[1].transform.rotation = Quaternion.Euler(325, 20, 0);
                var light = view.GetComponentInChildren<Light>();
                var lens = view.GetComponentsInChildren<Renderer>().First(r => r.name == "EL_GlassLens");
                Require(Vector3.Distance(light.transform.position, lens.bounds.center) < .02f, "Light emitter aligns with straight flashlight lens", report);
                Require(Vector3.Dot(light.transform.forward, view.transform.forward) > .999f, "Beam stays on the straight housing axis", report);
                var cookie = light.cookie as Texture2D;
                Require(cookie != null && cookie.GetPixel(128,128).r > cookie.GetPixel(15,128).r * 5, "Reflector cookie has a central hotspot and a soft spill", report);
                Require(light.shadows == LightShadows.Soft, "Flashlight casts soft shadows", report);
                preview.camera.fieldOfView = 72;
                preview.camera.nearClipPlane = .025f; preview.camera.farClipPlane = 10;
                preview.camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Save(preview, dir + "/Hands-Unity.png", 1100, 700);
                preview.camera.fieldOfView = 40;
                preview.camera.transform.position = new Vector3(-.65f,.15f,.8f);
                preview.camera.transform.LookAt(new Vector3(-.2f,-.17f,.4f));
                Save(preview, dir + "/Hands-Unity-Detail.png", 1100, 700);
            }
            finally { preview.Cleanup(); }
            File.WriteAllText("Library/EchoLab/character-validation.txt", string.Join("\n", report) + "\nALL CHARACTER PRESENTATION CHECKS PASSED\n");
        }

        private static void Save(PreviewRenderUtility preview, string path, int width, int height)
        {
            preview.BeginStaticPreview(new Rect(0,0,width,height));
            preview.Render(true);
            Texture2D image = preview.EndStaticPreview();
            File.WriteAllBytes(path, image.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(image);
        }

        private static void Require(bool condition, string description, List<string> report)
        {
            if (!condition) throw new InvalidOperationException(description);
            report.Add("PASS: " + description);
        }
    }
}
