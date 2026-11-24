using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EchoLab.Gameplay
{
    /// <summary>Shared camera-space creature reveal. The game pauses consistently while the scare runs in unscaled time.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class PlayerJumpscare : MonoBehaviour
    {
        public bool IsActive { get; private set; }
        public bool LastWasFatal { get; private set; }
        public int TriggerCount { get; private set; }
        public bool ActorVisible => stage != null && stage.activeSelf;
        private EchoGame game;
        private GameObject stage, overlay;
        private Transform actor;
        private Transform headBone;
        private Vector3 headPoint;
        private Renderer[] viewmodel;
        private bool[] originalVisibility;
        private Image vignette, flash;
        private Texture2D vignetteTexture;
        private Sprite vignetteSprite;
        private Material backdropMaterial;
        private Camera scareCamera;
        private int savedCullingMask;
        private Quaternion savedRotation;
        private float savedFov, elapsed, duration, lastDetection = -1000;

        public void Initialize(EchoGame owner, GameObject prefab)
        {
            game = owner;
            viewmodel = game.Player.GetComponentsInChildren<Renderer>(true);
            originalVisibility = new bool[viewmodel.Length];
            stage = new GameObject("Shared jumpscare • creature stage");
            stage.transform.SetParent(game.playerCamera.transform, false);
            stage.SetActive(false);
            if (prefab == null)
            {
                Debug.LogError("ECHO LAB: assign a creature prefab for the shared jumpscare.", this);
                return;
            }
            actor = Instantiate(prefab, stage.transform).transform;
            actor.localPosition = Vector3.zero;
            actor.localRotation = Quaternion.identity;
            foreach (var item in actor.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = 2;
            foreach (var collider in actor.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var agent in actor.GetComponentsInChildren<NavMeshAgent>(true)) agent.enabled = false;
            foreach (var body in actor.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; body.useGravity = false; }
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
            {
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            headPoint = FindHeadPoint(actor);
            var cameraObject = new GameObject("Creature overlay camera", typeof(Camera));
            cameraObject.transform.SetParent(stage.transform, false);
            scareCamera = cameraObject.GetComponent<Camera>();
            scareCamera.cullingMask = 1 << 2;
            scareCamera.nearClipPlane = 0.03f; scareCamera.farClipPlane = 12f;
            var cameraData = scareCamera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Overlay;
            game.playerCamera.GetUniversalAdditionalCameraData().cameraStack.Add(scareCamera);
            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.name = "Dark backdrop"; backdrop.layer = 2;
            backdrop.transform.SetParent(stage.transform, false);
            backdrop.transform.localPosition = Vector3.forward * 2.6f;
            backdrop.transform.localScale = Vector3.one * 12;
            Destroy(backdrop.GetComponent<Collider>());
            backdropMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            backdropMaterial.SetColor("_BaseColor", Color.black);
            backdropMaterial.SetFloat("_Smoothness", 0);
            var backdropRenderer = backdrop.GetComponent<Renderer>();
            backdropRenderer.sharedMaterial = backdropMaterial;
            backdropRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ScareLight("Face key", new Vector3(-0.2f, 0.2f, 0.12f), new Color(1f, 0.29f, 0.2f), 0.85f);
            ScareLight("Cold rim", new Vector3(0.3f, -0.1f, 0.65f), new Color(0.15f, 0.7f, 0.9f), 0.6f);
            CreateOverlay();
        }

        private Vector3 FindHeadPoint(Transform root)
        {
            Transform best = null;
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.ToLowerInvariant();
                if ((name == "head" || name.EndsWith(":head") || name == "bip001 head") && !name.Contains("end"))
                { best = bone; break; }
            }
            headBone = best;
            if (best != null) return root.InverseTransformPoint(best.position);
            var points = new List<Vector3>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SkinnedMeshRenderer skin)
                {
                    // Skin import bounds can include the rest pose and unrelated animation extents.
                    var baked = new Mesh();
                    skin.BakeMesh(baked);
                    foreach (var vertex in baked.vertices)
                        points.Add(root.InverseTransformPoint(skin.transform.TransformPoint(vertex)));
                    Destroy(baked);
                }
                else
                {
                    var bounds = renderer.bounds;
                    for (int x = -1; x <= 1; x += 2)
                        for (int y = -1; y <= 1; y += 2)
                            for (int z = -1; z <= 1; z += 2)
                                points.Add(root.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z))));
                }
            }
            if (points.Count == 0) return new Vector3(0, 1.8f, 0);
            var bodyBounds = new Bounds(points[0], Vector3.zero);
            foreach (var point in points) bodyBounds.Encapsulate(point);
            return new Vector3(bodyBounds.center.x, bodyBounds.min.y + bodyBounds.size.y * 0.98f, bodyBounds.center.z);
        }

        private void ScareLight(string name, Vector3 position, Color color, float intensity)
        {
            var item = new GameObject(name);
            item.transform.SetParent(stage.transform, false);
            item.transform.localPosition = position;
            var light = item.AddComponent<Light>();
            light.type = LightType.Point; light.range = 3.3f; light.intensity = intensity;
            light.color = color; light.cullingMask = 1 << 2; light.shadows = LightShadows.None;
        }

        private void CreateOverlay()
        {
            overlay = new GameObject("Shared jumpscare • vignette", typeof(Canvas));
            var canvas = overlay.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 250;
            vignetteTexture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            vignetteTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            {
                float radius = new Vector2((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f).magnitude;
                pixels[y * 128 + x] = new Color(0.12f, 0.007f, 0.004f, Mathf.Clamp01((radius - 0.22f) * 1.2f) * 0.94f);
            }
            vignetteTexture.SetPixels(pixels); vignetteTexture.Apply();
            vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, 128, 128), Vector2.one * 0.5f);
            vignette = OverlayImage("Peripheral darkness"); vignette.sprite = vignetteSprite;
            flash = OverlayImage("Single impact flash");
            overlay.SetActive(false);
        }

        private Image OverlayImage(string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(overlay.transform, false);
            var rect = item.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            var image = item.GetComponent<Image>(); image.raycastTarget = false;
            return image;
        }

        public bool TryPlay(bool fatal)
        {
            if (actor == null || game == null || IsActive) return false;
            float cooldown = game.audioProfile != null ? game.audioProfile.detectionCooldown : 14f;
            if (!fatal && Time.unscaledTime - lastDetection < cooldown) return false;
            if (!fatal) lastDetection = Time.unscaledTime;
            LastWasFatal = fatal; TriggerCount++;
            duration = game.audioProfile != null ? (fatal ? game.audioProfile.captureScareDuration : game.audioProfile.detectionScareDuration)
                : (fatal ? 1.35f : 0.72f);
            elapsed = 0;
            savedFov = game.playerCamera.fieldOfView;
            savedCullingMask = game.playerCamera.cullingMask;
            game.playerCamera.cullingMask &= ~(1 << 2);
            savedRotation = game.playerCamera.transform.localRotation;
            for (int i = 0; i < viewmodel.Length; i++)
            {
                if (viewmodel[i] == null) continue;
                originalVisibility[i] = viewmodel[i].enabled; viewmodel[i].enabled = false;
            }
            IsActive = true;
            stage.SetActive(true); overlay.SetActive(true);
            // FBX rest transforms can differ from the evaluated animation pose.
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
            {
                animator.Rebind();
                animator.Update(0);
            }
            headPoint = FindHeadPoint(actor);
            Pose(0);
            EchoAudio.Instance?.PlayScare(fatal);
            return true;
        }

        private void LateUpdate()
        {
            if (!IsActive) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float progress = Mathf.Clamp01(elapsed / duration);
            Pose(progress);
            if (progress >= 1f)
            {
                bool fatal = LastWasFatal;
                Restore();
                game.CompleteScare(fatal);
            }
        }

        private void Pose(float progress)
        {
            if (headBone != null) headPoint = actor.InverseTransformPoint(headBone.position);
            float lunge = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress / 0.24f));
            float depth = Mathf.Lerp(1.8f, LastWasFatal ? 0.28f : 0.43f, lunge);
            Quaternion rotation = Quaternion.Euler(0, 180f + Mathf.Sin(progress * 13f) * 3f, LastWasFatal ? -8 : 4);
            actor.localRotation = rotation;
            actor.localPosition = new Vector3(Mathf.Sin(elapsed * 37) * 0.008f, 0.02f, depth) - rotation * headPoint;
            float shake = Mathf.Sin(progress * Mathf.PI) * (LastWasFatal ? 1.6f : 0.8f);
            game.playerCamera.transform.localRotation = savedRotation * Quaternion.Euler(Mathf.Sin(elapsed * 47) * shake, Mathf.Cos(elapsed * 37) * shake, 0);
            game.playerCamera.fieldOfView = Mathf.Lerp(savedFov, savedFov - 9f, lunge);
            scareCamera.fieldOfView = game.playerCamera.fieldOfView;
            flash.color = new Color(0.8f, 0.12f, 0.06f, elapsed < 0.045f ? 0.35f : 0f);
            vignette.color = new Color(1, 1, 1, 0.75f + 0.25f * lunge);
        }

        private void Restore()
        {
            if (game != null && game.playerCamera != null)
            {
                game.playerCamera.fieldOfView = savedFov;
                game.playerCamera.cullingMask = savedCullingMask;
                game.playerCamera.transform.localRotation = savedRotation;
            }
            for (int i = 0; i < viewmodel.Length; i++)
                if (viewmodel[i] != null) viewmodel[i].enabled = originalVisibility[i];
            if (stage != null) stage.SetActive(false);
            if (overlay != null) overlay.SetActive(false);
            IsActive = false;
        }

        public void ResetForLoop()
        {
            if (IsActive) Restore();
            lastDetection = -1000;
        }

        private void OnDestroy()
        {
            if (IsActive && game != null && game.playerCamera != null) Restore();
            if (game != null && game.playerCamera != null && scareCamera != null)
                game.playerCamera.GetUniversalAdditionalCameraData().cameraStack.Remove(scareCamera);
            if (stage != null) Destroy(stage);
            if (overlay != null) Destroy(overlay);
            if (vignetteSprite != null) Destroy(vignetteSprite);
            if (vignetteTexture != null) Destroy(vignetteTexture);
            if (backdropMaterial != null) Destroy(backdropMaterial);
        }
    }
}
