using System;
using System.IO;
using EchoLab.Gameplay;
using EchoLab.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EchoLab.Editor
{
    /// <summary>Deterministic, editable scene authoring. Existing Level01 and source prefabs remain intact.</summary>
    public static class EchoLabBuilder
    {
        public const string Root = "Assets/_EchoLab";
        public const string Generated = Root + "/Art/Generated";
        public const string Level01 = EchoSceneCatalog.Level01Path;
        public const string Menu = EchoSceneCatalog.MainMenuPath;
        private static Transform geometry, details;
        private static Material wall, floor, metal, dark, cyan, amber, red, white, glass, plateIdle, plateActive, signMaterial;
        private static Font signFont;

        [MenuItem("ECHO LAB/01 • Generate complete game")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before generating scenes.");
            Directory.CreateDirectory(Generated);
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            // Preserve any unsaved scene content as a copy before changing the open scene.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open,
                    "Library/EchoLab/SceneBackups/" + open.name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateMaterials();
            geometry = new GameObject("01 • Architecture & navigation").transform;
            details = new GameObject("02 • Props & practical lighting").transform;
            signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.23f, 0.3f, 0.34f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.026f, 0.053f, 0.064f);
            RenderSettings.fogDensity = 0.025f;
            RenderSettings.reflectionIntensity = 0.35f;
            BuildArchitecture();
            DressRooms();

            var game = new GameObject("00 • ECHO LAB Game Director").AddComponent<EchoGame>();
            game.gameObject.AddComponent<WorldSignage>();
            Level01Upgrade.ConfigurePresentation(game);
            var actor = Spawn(Root + "/Prefabs/Player/PF_Player.prefab", new Vector3(0, 0.06f, 2), details);
            actor.name = "Player";
            actor.transform.rotation = Quaternion.identity;
            SetLayer(actor, 8);
            game.Player = actor.GetComponent<FirstPersonController>();
            game.playerCamera = actor.GetComponentInChildren<Camera>();
            game.playerCamera.fieldOfView = 72;
            game.playerCamera.farClipPlane = 85;
            game.playerCamera.backgroundColor = new Color(0.015f, 0.027f, 0.04f);
            game.playerCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            game.playerCamera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            game.spawn = Marker("Player spawn", new Vector3(0, 0.06f, 2));
            game.echoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab");
            game.echoMaterials = new[] { Load("Echo_Cyan"), Load("Echo_Lilac"), Load("Echo_Amber") };
            game.entryPlate = CreatePlate("ENTRY", new Vector3(-3.6f, 0.02f, 12), "01");
            game.plateA = CreatePlate("A", new Vector3(-3.5f, 0.02f, 43), "A");
            game.plateB = CreatePlate("B", new Vector3(3.5f, 0.02f, 43), "B");
            Door(8, DoorRule.Access, null);
            Door(16, DoorRule.EchoPlate, game.entryPlate);
            Door(48, DoorRule.Escape, null);
            Devices();
            PostProcessing();
            BuildNavigation(game);
            ConfigureProject();
            EditorSceneManager.SaveScene(scene, Level01);
            EditorSceneManager.SaveScene(scene, Menu, true);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level02Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level03Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level04Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level05Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level06Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level06Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level07Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level06Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level07Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level08Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level06Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level07Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level08Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level09Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level06Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level07Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level08Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level09Path, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EchoSceneCatalog.Level10Path) != null)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(Level01, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level06Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level07Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level08Path, true), new EditorBuildSettingsScene(EchoSceneCatalog.Level09Path, true),
                    new EditorBuildSettingsScene(EchoSceneCatalog.Level10Path, true) };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Menu);
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.LookAt(new Vector3(0, 1, 25), Quaternion.Euler(65, 0, 0), 37);
            Debug.Log("ECHO LAB: generated MainMenu + Levels/Level01_TinhThuc, 7 zones, 3 puzzles, NavMesh, horror presentation and ending.");
        }

        private static void CreateMaterials()
        {
            wall = Clone("ConcreteWall", "Wall", new Color(0.49f, 0.57f, 0.58f), new Vector2(1.8f, 1));
            floor = Clone("ConcreteFloor", "Floor", new Color(0.52f, 0.58f, 0.58f), new Vector2(2, 2));
            metal = Make("Metal", new Color(0.19f, 0.24f, 0.27f), 0.65f, 0.55f);
            dark = Make("Carbon", new Color(0.025f, 0.045f, 0.06f), 0.3f, 0.4f);
            cyan = Make("Cyan", new Color(0.14f, 0.8f, 0.75f), 0.1f, 0.5f, new Color(0.08f, 1.35f, 1.15f));
            amber = Make("Amber", new Color(0.9f, 0.46f, 0.14f), 0.1f, 0.4f, new Color(1.8f, 0.6f, 0.08f));
            red = Make("Red", new Color(0.65f, 0.1f, 0.05f), 0.2f, 0.4f, new Color(1.3f, 0.08f, 0.025f));
            white = Make("White", new Color(0.78f, 0.9f, 0.91f), 0.1f, 0.6f, new Color(1.8f, 2.2f, 2.2f));
            glass = Make("Core", new Color(0.04f, 0.22f, 0.3f), 0.75f, 0.85f, new Color(0.06f, 0.38f, 0.5f));
            plateIdle = Make("PlateIdle", new Color(0.09f, 0.25f, 0.28f), 0.6f, 0.5f, new Color(0.02f, 0.25f, 0.29f));
            plateActive = Make("PlateActive", new Color(0.17f, 0.8f, 0.46f), 0.3f, 0.5f, new Color(0.15f, 1.7f, 0.65f));
            EchoMaterial("Echo_Cyan", new Color(0.12f, 0.9f, 1f, 0.5f));
            EchoMaterial("Echo_Lilac", new Color(0.7f, 0.4f, 1f, 0.5f));
            EchoMaterial("Echo_Amber", new Color(1f, 0.6f, 0.17f, 0.5f));
            signMaterial = Persist(new Material(Shader.Find("EchoLab/WorldSign")), "WorldSigns");
        }

        private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + name + ".mat");

        private static Material Persist(Material value, string name)
        {
            string path = Generated + "/" + name + ".mat";
            var previous = Load(name);
            if (previous != null) { EditorUtility.CopySerialized(value, previous); Object.DestroyImmediate(value); return previous; }
            value.name = name;
            AssetDatabase.CreateAsset(value, path);
            return value;
        }

        private static Material Make(string name, Color color, float metallic, float smooth, Color emission = default)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic); mat.SetFloat("_Smoothness", smooth);
            mat.enableInstancing = true;
            if (emission.maxColorComponent > 0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emission); }
            return Persist(mat, name);
        }

        private static Material Clone(string original, string name, Color color, Vector2 tiling)
        {
            var mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/" + original + ".mat"));
            mat.SetColor("_BaseColor", color); mat.SetTextureScale("_BaseMap", tiling);
            mat.SetFloat("_Smoothness", 0.3f); mat.enableInstancing = true;
            return Persist(mat, name);
        }

        private static void EchoMaterial(string name, Color color)
        {
            var mat = new Material(Shader.Find("EchoLab/TemporalEcho"));
            mat.SetColor("_BaseColor", color);
            Persist(mat, name);
        }

        private static GameObject Box(string name, Vector3 position, Vector3 size, Material material, Transform parent = null, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position; go.transform.localScale = size;
            go.transform.SetParent(parent == null ? geometry : parent, true);
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Cylinder(string name, Vector3 position, Vector3 size, Material material, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name; go.transform.SetParent(parent == null ? details : parent);
            go.transform.position = position; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void BuildArchitecture()
        {
            string[] names = { "RECOVERY", "RESONANCE", "CONTROL", "CONTAINMENT", "RESEARCH", "TEMPORAL CORE", "SURFACE ACCESS" };
            for (int i = 0; i < 7; i++)
            {
                float center = i * 8 + 4;
                Box("Floor • " + names[i], new Vector3(0, -0.15f, center), new Vector3(12.4f, 0.3f, 8), floor);
                Box("Ceiling", new Vector3(0, 3.65f, center), new Vector3(12.4f, 0.25f, 8), wall);
                Box("Left wall", new Vector3(-6.2f, 1.75f, center), new Vector3(0.4f, 3.5f, 8), wall);
                Box("Right wall", new Vector3(6.2f, 1.75f, center), new Vector3(0.4f, 3.5f, 8), wall);
                for (int side = -1; side <= 1; side += 2)
                {
                    Box("Wall dado", new Vector3(side * 5.98f, 0.8f, center), new Vector3(0.07f, 0.58f, 7.85f), metal, details, false);
                    Box("Floor guidance strip", new Vector3(side * 5.7f, 0.015f, center), new Vector3(0.045f, 0.015f, 7.75f), i == 3 ? amber : cyan, details, false);
                    Box("Toe rail", new Vector3(side * 5.93f, 0.12f, center), new Vector3(0.12f, 0.16f, 8), dark, details, false);
                }
                Box("Ceiling spine", new Vector3(0, 3.42f, center), new Vector3(2.1f, 0.2f, 7.9f), dark, details, false);
                for (int fixture = 0; fixture < 2; fixture++)
                {
                    float z = center - 1.9f + fixture * 3.8f;
                    Box("Light housing", new Vector3(0, 3.27f, z), new Vector3(2.4f, 0.13f, 0.5f), metal, details, false);
                    Box("Diffuser", new Vector3(0, 3.19f, z), new Vector3(2.1f, 0.025f, 0.32f), i == 3 ? amber : white, details, false);
                    Light practical = LightAt("Practical", new Vector3(0, 2.95f, z), i == 3 ? new Color(1, 0.5f, 0.2f) : new Color(0.55f, 0.85f, 0.9f), i == 3 ? 3f : 4.2f, 8);
                    if (fixture == 0 && (i == 0 || i == 1 || i == 3 || i == 5))
                    {
                        practical.type = LightType.Spot; practical.spotAngle = 145; practical.innerSpotAngle = 110;
                        practical.transform.rotation = Quaternion.Euler(90, 0, 0);
                        practical.shadows = LightShadows.Soft; practical.shadowStrength = 0.7f;
                        var lightData = new SerializedObject(practical.GetUniversalAdditionalLightData());
                        lightData.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = 0;
                        lightData.ApplyModifiedPropertiesWithoutUndo();
                    }
                    var pulse = practical.gameObject.AddComponent<AtmospherePulse>();
                    pulse.target = practical; pulse.baseIntensity = practical.intensity; pulse.unstable = i == 3; pulse.seed = i * 2 + fixture;
                }
                Sign("0" + (i + 1) + " / " + names[i], new Vector3(-5.93f, 2.17f, center), new Vector3(0, 90, 0), 0.1f, 54, cyan);
                // Ceiling service pipe with repeat brackets; these details remain cheap and non-physical.
                for (int pipe = 0; pipe < 3; pipe++)
                {
                    var tube = Cylinder("Service conduit", new Vector3(-4.6f + pipe * 0.26f, 3.23f, center), new Vector3(0.09f, 4, 0.09f), metal);
                    tube.transform.rotation = Quaternion.Euler(90, 0, 0);
                }
            }
            Box("Starting bulkhead", new Vector3(0, 1.75f, -0.2f), new Vector3(12.4f, 3.5f, 0.4f), wall);
            Box("Exit bulkhead", new Vector3(0, 1.75f, 56.2f), new Vector3(12.4f, 3.5f, 0.4f), wall);
            for (int i = 1; i < 7; i++)
            {
                float z = i * 8;
                if (i == 3)
                {
                    // Separate service opening lets the creature approach the alarm without crossing the quiet route.
                    Box("Service bulkhead L", new Vector3(-5.7f, 1.75f, z), new Vector3(0.6f, 3.5f, 0.42f), wall);
                    Box("Service bulkhead R", new Vector3(-2.75f, 1.75f, z), new Vector3(1.7f, 3.5f, 0.42f), wall);
                    Box("Service lintel", new Vector3(-4.5f, 3f, z), new Vector3(1.8f, 1f, 0.42f), wall);
                }
                else Box("Bulkhead L", new Vector3(-3.95f, 1.75f, z), new Vector3(4.1f, 3.5f, 0.42f), wall);
                Box("Bulkhead R", new Vector3(3.95f, 1.75f, z), new Vector3(4.1f, 3.5f, 0.42f), wall);
                Box("Lintel", new Vector3(0, 3.24f, z), new Vector3(3.9f, 0.6f, 0.5f), metal);
                Box("Frame L", new Vector3(-1.95f, 1.45f, z), new Vector3(0.14f, 2.9f, 0.6f), metal);
                Box("Frame R", new Vector3(1.95f, 1.45f, z), new Vector3(0.14f, 2.9f, 0.6f), metal);
                Box("Door strip L", new Vector3(-1.84f, 1.45f, z - 0.32f), new Vector3(0.035f, 2.75f, 0.025f), i == 3 || i == 4 ? amber : cyan, details, false);
                Box("Door strip R", new Vector3(1.84f, 1.45f, z - 0.32f), new Vector3(0.035f, 2.75f, 0.025f), i == 3 || i == 4 ? amber : cyan, details, false);
                Sign("0" + (i + 1) + "   " + names[i], new Vector3(0, 3.23f, z - 0.29f), Vector3.zero, 0.055f, 54, white);
            }
            for (int i = 0; i < 15; i++)
            {
                float z = i * 4;
                Box("Structural rib", new Vector3(0, 3.44f, z), new Vector3(12, 0.16f, 0.18f), metal, details, false);
                Box("Pilaster L", new Vector3(-5.89f, 1.6f, z), new Vector3(0.22f, 3.2f, 0.22f), metal);
                Box("Pilaster R", new Vector3(5.89f, 1.6f, z), new Vector3(0.22f, 3.2f, 0.22f), metal);
            }
        }

        private static void DressRooms()
        {
            Fit("Environment/Props/PF_HospitalBed", new Vector3(-4.4f, 0, 2.2f), 1.35f, 90);
            Fit("Environment/Props/PF_Generator", new Vector3(-4.7f, 0, 5.5f), 1.7f, 90);
            Fit("Environment/Props/PF_HospitalTable", new Vector3(3.5f, 0, 4.6f), 0.9f, 0);
            Fit("Environment/Props/PF_HospitalCabinet01", new Vector3(5.3f, 0, 6.4f), 1.9f, 270);
            Fit("Environment/Props/PF_HospitalChair", new Vector3(3.9f, 0, 2.8f), 1, 175);
            Sign("RESTORE POWER  /  FIND YOUR KEYCARD", new Vector3(0, 2.65f, 7.4f), Vector3.zero, 0.052f, 50, white);
            Sign("ECHO DIVISION\nTEMPORAL RESEARCH\nEST. 1994", new Vector3(0, 1.8f, 0.03f), new Vector3(0, 180, 0), 0.08f, 64, cyan);
            Sign("01\nSTAND HERE\nHOLD R TO RECORD", new Vector3(-3.6f, 1.7f, 15.69f), Vector3.zero, 0.055f, 54, cyan);
            Fit("Environment/Props/PF_HospitalBench", new Vector3(4.7f, 0, 11.5f), 0.85f, 270);
            Fit("Environment/Props/PF_HospitalCabinet02", new Vector3(-5.2f, 0, 19.2f), 1.85f, 90);
            Fit("Environment/Props/PF_HospitalTable", new Vector3(4.1f, 0, 19.7f), 0.9f, 0);
            Fit("Environment/Props/PF_HospitalWheelchair", new Vector3(4.7f, 0, 22.5f), 1.1f, 205);
            Sign("SOUND ATTRACTS THE SUBJECT", new Vector3(0, 2.7f, 23.5f), Vector3.zero, 0.055f, 48, amber);
            Sign("ALARM  ←     →  QUIET ROUTE", new Vector3(0, 1.95f, 23.55f), Vector3.zero, 0.052f, 46, cyan);

            // Two occluding equipment islands make a real stealth route; NavMesh bakes their colliders.
            Box("Containment partition", new Vector3(-0.9f, 1.18f, 28.7f), new Vector3(2.8f, 2.36f, 2.5f), metal);
            Box("Research partition", new Vector3(-0.9f, 1.18f, 35), new Vector3(2.8f, 2.36f, 2.5f), metal);
            for (int i = 0; i < 2; i++)
            {
                float z = 28.7f + i * 6.3f;
                Box("Equipment ribs", new Vector3(-0.9f, 2.4f, z), new Vector3(3f, 0.1f, 2.7f), dark, details, false);
                Box("Hazard light", new Vector3(0.54f, 1.3f, z), new Vector3(0.035f, 0.05f, 2.2f), amber, details, false);
                for (int vent = 0; vent < 7; vent++)
                    Box("Cooling vent", new Vector3(0.52f, 0.4f + vent * 0.2f, z), new Vector3(0.02f, 0.04f, 1.9f), dark, details, false);
            }
            for (int i = 0; i < 5; i++)
            {
                float z = 26.3f + i * 2.6f;
                Box("Safe route dash", new Vector3(3.8f, 0.021f, z), new Vector3(0.07f, 0.01f, 1.25f), cyan, details, false);
            }
            Fit("Environment/Props/PF_HospitalBed", new Vector3(-4.7f, 0, 36.8f), 1.3f, 0);
            Fit("Environment/Props/PF_HospitalCabinet03", new Vector3(5.2f, 0, 35.7f), 1.8f, 270);
            Fit("Environment/Props/PF_HospitalIVBagHolder", new Vector3(-3.8f, 0, 38), 1.9f, 0);
            Sign("A", new Vector3(-3.5f, 1.3f, 47.69f), Vector3.zero, 0.16f, 68, cyan);
            Sign("B", new Vector3(3.5f, 1.3f, 47.69f), Vector3.zero, 0.16f, 68, cyan);
            Sign("TWO ECHOES HOLD  /  YOU SYNCHRONIZE", new Vector3(0, 2.73f, 47.6f), Vector3.zero, 0.048f, 50, white);
            Cylinder("Core plinth", new Vector3(0, 0.22f, 46.2f), new Vector3(1.6f, 0.22f, 1.6f), metal);
            Cylinder("Core column", new Vector3(0, 1.7f, 46.2f), new Vector3(0.7f, 1.3f, 0.7f), glass);
            for (int ring = 0; ring < 7; ring++)
                Cylinder("Resonance collar", new Vector3(0, 0.7f + ring * 0.34f, 46.2f), new Vector3(1.1f, 0.025f, 1.1f), ring % 2 == 0 ? cyan : metal);
            LightAt("Core radiance", new Vector3(0, 2, 45.3f), new Color(0.1f, 0.9f, 1), 4.5f, 6);
            Sign("YOU ARE THE MISSING OBSERVER", new Vector3(0, 2.2f, 55.9f), Vector3.zero, 0.07f, 48, white);
            Box("Exit portal", new Vector3(0, 1.6f, 55.85f), new Vector3(3, 3.2f, 0.04f), white, details, false);
            LightAt("Surface spill", new Vector3(0, 2.2f, 53.8f), new Color(0.7f, 0.95f, 1), 8, 9);
        }

        private static void Devices()
        {
            var generator = Device("GENERATOR", DeviceKind.Generator, "Máy phát điện", new Vector3(-3.8f, 1.15f, 5.4f), new Vector3(0.55f, 0.6f, 0.3f), 0);
            Sign("POWER\n[E] START", new Vector3(-3.8f, 1.9f, 5.21f), Vector3.zero, 0.042f, 46, cyan);
            var card = Device("KEYCARD", DeviceKind.Keycard, "Thẻ từ an ninh", new Vector3(3.5f, 1.12f, 4.35f), new Vector3(0.55f, 0.08f, 0.35f), 0);
            card.GetComponent<Renderer>().sharedMaterial = cyan;
            Sign("SECURITY PASS", new Vector3(3.5f, 1.5f, 4.4f), Vector3.zero, 0.03f, 40, white);
            Device("READER", DeviceKind.Reader, "Đầu đọc thẻ", new Vector3(2.25f, 1.3f, 7.63f), new Vector3(0.48f, 0.7f, 0.16f), 0);
            var alarm = Device("ALARM", DeviceKind.Alarm, "Báo động khu cách ly", new Vector3(-4.55f, 1.25f, 23.42f), new Vector3(0.8f, 0.9f, 0.35f), 0);
            alarm.offMaterial = red;
            alarm.indicator.sharedMaterial = red;
            Sign("DISTRACTION\n[E] ALARM", new Vector3(-4.55f, 2.18f, 23.2f), Vector3.zero, 0.043f, 46, amber);
            var terminal = Device("TERMINAL", DeviceKind.Terminal, "Máy tính đồng bộ", new Vector3(0, 1.17f, 44.6f), new Vector3(1.1f, 0.75f, 0.35f), 0);
            Box("Terminal pedestal", new Vector3(0, 0.5f, 44.65f), new Vector3(0.45f, 1f, 0.45f), metal);
            Sign("E - 09\nSYNCHRONIZE", new Vector3(0, 1.2f, 44.405f), Vector3.zero, 0.023f, 44, cyan);
            Journal("LOG_01", "Ghi chú của người quan sát", new Vector3(4.6f, 1.3f, 7.62f),
                "Nếu bạn đang đọc dòng này, thí nghiệm lại thất bại.\n\nMọi thứ trở lại sau 90 giây. Chỉ dữ liệu người quan sát được giữ trong lõi. Đừng chạy theo đồng hồ: hãy để một phiên bản của mình đứng lại, để phiên bản tiếp theo có thể bước qua.\n\nKhởi động nguồn. Nhặt thẻ. Đi đến buồng cộng hưởng.\n— Tiến sĩ An, dự án E–09");
            Journal("LOG_02", "Quy trình tái lập", new Vector3(4.7f, 1.3f, 15.68f),
                "Giữ R khi đứng trên bàn đạp. Bản sao sẽ đi đến đây và giữ vị trí cuối đến hết vòng.\n\nBa kênh lưu trữ, ba Echo. Đừng xóa bản ghi giữ cửa khi đang cần nó. Bạn có thể bỏ bản ghi mới nhất trong menu tạm dừng.\n\nCơ thể không được lưu. Nếu bị bắt, chỉ bản ghi đang dở bị mất. Hãy thử lại.");
            Journal("LOG_03", "Sự cố khu cách ly", new Vector3(4.5f, 1.3f, 23.67f),
                "Đối tượng phản ứng mạnh với âm thanh. Thiết bị báo động bên trái có thể giữ nó bận rộn, nhưng không khiến nó mất thị giác.\n\nTuyến bên phải có các vách máy chắn tầm nhìn. Đi bộ. Nếu thấy cảnh báo, núp sau vách trước khi nó nhận ra bạn.\n\nLõi cần hai bàn đạp A và B được giữ đồng thời. Người thứ ba sẽ dùng thẻ tại máy tính.");
            Journal("LOG_04", "Sự thật về E–09", new Vector3(4.65f, 1.3f, 47.68f),
                "Chúng ta không quay ngược cả vũ trụ. Lõi chỉ phục dựng trạng thái của cơ sở.\n\nNó sao chép cả người quan sát. Những hình người phát sáng không phải đồng nghiệp của chúng ta. Chúng là các phiên bản của chính bạn.\n\nKhi ba kênh cộng hưởng cùng hoạt động, lõi có thể tự ngắt. Hai Echo giữ A và B. Bạn là người còn lại.\n\nLần này, xin hãy thoát ra.");
        }

        private static LoopInteractable Device(string id, DeviceKind kind, string display, Vector3 position, Vector3 size, float yaw)
        {
            var go = Box(display, position, size, dark, details);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var device = go.AddComponent<LoopInteractable>();
            device.deviceId = id; device.kind = kind; device.displayName = display;
            var indicator = Box("Status LED", position + new Vector3(0, size.y * 0.29f, -size.z * 0.5f - 0.015f),
                new Vector3(size.x * 0.65f, 0.045f, 0.025f), cyan, go.transform, false);
            // Reparenting preserves world position but not scale, so primitives keep deliberate world dimensions.
            device.indicator = indicator.GetComponent<Renderer>();
            device.offMaterial = cyan; device.onMaterial = plateActive;
            return device;
        }

        private static void Journal(string id, string title, Vector3 position, string content)
        {
            var device = Device(id, DeviceKind.Journal, title, position, new Vector3(0.62f, 0.8f, 0.1f), 0);
            device.content = content;
            Sign("ARCHIVE\n[E] READ", position + new Vector3(0, -0.02f, -0.065f), Vector3.zero, 0.02f, 45, white);
        }

        private static LoopPlate CreatePlate(string id, Vector3 position, string label)
        {
            var root = new GameObject("Pressure plate " + id);
            root.transform.position = position;
            root.transform.SetParent(details);
            Box("Plate rim", position + Vector3.up * 0.03f, new Vector3(1.85f, 0.06f, 1.85f), metal, root.transform, false);
            var surface = Box("Plate contact", position + Vector3.up * 0.075f, new Vector3(1.65f, 0.04f, 1.65f), plateIdle, root.transform, false);
            for (int side = -1; side <= 1; side += 2)
                Box("Contact strip", position + new Vector3(side * 0.85f, 0.07f, 0), new Vector3(0.045f, 0.025f, 1.7f), cyan, root.transform, false);
            Sign(label, position + new Vector3(0, 0.105f, 0), new Vector3(90, 0, 0), 0.12f, 62, white);
            var plate = root.AddComponent<LoopPlate>();
            plate.plateId = id; plate.surface = surface.GetComponent<Renderer>(); plate.idleMaterial = plateIdle; plate.activeMaterial = plateActive;
            return plate;
        }

        private static void Door(float z, DoorRule rule, LoopPlate plate)
        {
            var root = new GameObject("Door • " + rule);
            root.transform.position = new Vector3(0, 0, z);
            var left = Box("Left sliding leaf", new Vector3(-0.92f, 1.45f, z), new Vector3(1.82f, 2.9f, 0.18f), metal, root.transform, false);
            var right = Box("Right sliding leaf", new Vector3(0.92f, 1.45f, z), new Vector3(1.82f, 2.9f, 0.18f), metal, root.transform, false);
            Box("Leaf light L", new Vector3(-0.09f, 1.45f, z - 0.11f), new Vector3(0.035f, 2.72f, 0.02f), cyan, left.transform, false);
            Box("Leaf light R", new Vector3(0.09f, 1.45f, z - 0.11f), new Vector3(0.035f, 2.72f, 0.02f), cyan, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.22f);
            var door = root.AddComponent<LoopDoor>(); door.rule = rule; door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier; door.plate = plate;
        }

        private static void PostProcessing()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.38f); bloom.threshold.Override(1.15f); bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.65f); color.contrast.Override(12f); color.saturation.Override(-12f);
            var vignette = profile.Add<Vignette>(); vignette.intensity.Override(0.24f); vignette.smoothness.Override(0.6f);
            var grain = profile.Add<FilmGrain>(); grain.intensity.Override(0.13f); grain.response.Override(0.75f);
            string path = Generated + "/FacilityAtmosphere.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(profile, path);
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            }
            else
            {
                // Reuse the asset so scene references survive repeated builds.
                foreach (var c in existing.components) Object.DestroyImmediate(c, true);
                existing.components.Clear();
                foreach (var c in profile.components) { existing.components.Add(c); AssetDatabase.AddObjectToAsset(c, existing); }
                Object.DestroyImmediate(profile);
                profile = existing;
            }
            var volume = new GameObject("Global atmosphere").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = profile;
        }

        private static void BuildNavigation(EchoGame game)
        {
            var surface = geometry.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f;
            surface.BuildNavMesh();
            var data = surface.navMeshData;
            string path = Generated + "/FacilityNavigation.asset";
            var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (existing != null)
            {
                // NavMeshData is a native object; copy serialization preserves the stable GUID.
                EditorUtility.CopySerialized(data, existing);
                surface.RemoveData(); surface.navMeshData = existing; surface.AddData();
            }
            else AssetDatabase.CreateAsset(data, path);
            var creature = Spawn(Root + "/Prefabs/Characters/PF_MonsterWalk.prefab", new Vector3(-3.7f, 0.05f, 30), details);
            creature.name = "The Observer • NavMesh creature";
            SetLayer(creature, 9);
            var agent = creature.AddComponent<NavMeshAgent>(); agent.radius = 0.35f; agent.height = 2f; agent.speed = 1.45f;
            agent.acceleration = 12f; agent.angularSpeed = 240; agent.stoppingDistance = 0.45f; agent.autoBraking = true;
            game.monster = creature.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Monster home", new Vector3(-3.7f, 0.05f, 30));
            game.monster.patrolPoints = new[] { Marker("Patrol 1", new Vector3(-3.7f, 0, 29)), Marker("Patrol 2", new Vector3(0, 0, 32)),
                Marker("Patrol 3", new Vector3(3.2f, 0, 36.5f)), Marker("Patrol 4", new Vector3(-3.8f, 0, 37.5f)) };
        }

        private static void ConfigureProject()
        {
            PlayerSettings.companyName = "EchoLab Student Project";
            PlayerSettings.productName = "ECHO LAB";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.shadowDistance = 35;
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers"); layers.GetArrayElementAtIndex(8).stringValue = "Player"; layers.GetArrayElementAtIndex(9).stringValue = "Creature";
            tags.ApplyModifiedPropertiesWithoutUndo();
            // A small shared shadow atlas is sufficient because only four ceiling lights cast shadows.
            var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                var serialized = new SerializedObject(pipeline);
                var additional = serialized.FindProperty("m_AdditionalLightsShadowmapResolution");
                if (additional != null) additional.intValue = 2048;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static GameObject Spawn(string path, Vector3 position, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null) throw new FileNotFoundException("Missing required prefab: " + path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.transform.SetParent(parent); go.transform.position = position;
            return go;
        }

        private static void Fit(string relative, Vector3 position, float height, float yaw)
        {
            var go = Spawn(Root + "/Prefabs/" + relative + ".prefab", Vector3.zero, geometry);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            Bounds bounds = BoundsOf(go);
            if (bounds.size.y > 0.01f) go.transform.localScale *= height / bounds.size.y;
            bounds = BoundsOf(go);
            go.transform.position += position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        private static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        private static Light LightAt(string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name); go.transform.SetParent(details); go.transform.position = position;
            var light = go.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.intensity = intensity; light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private static void Sign(string text, Vector3 position, Vector3 angles, float scale, int size, Material material)
        {
            var go = new GameObject(text); go.transform.SetParent(details); go.transform.position = position; go.transform.eulerAngles = angles;
            signFont.RequestCharactersInTexture(text, size, FontStyle.Normal);
            var mesh = go.AddComponent<TextMesh>(); mesh.text = text; mesh.font = signFont; mesh.fontSize = size;
            mesh.characterSize = 1f;
            mesh.anchor = TextAnchor.MiddleCenter; mesh.alignment = TextAlignment.Center;
            mesh.color = material == amber ? new Color(1, 0.67f, 0.32f) : material == white ? new Color(0.88f, 0.95f, 0.95f) : new Color(0.3f, 0.95f, 0.88f);
            go.GetComponent<MeshRenderer>().sharedMaterial = signMaterial;
            // Size by measured glyph bounds so font raster size never determines world-space signage size.
            var bounds = go.GetComponent<MeshRenderer>().localBounds;
            float height = text.Length <= 2 ? 0.6f : text.Contains("\n") ? 0.55f : 0.22f;
            float width = text.StartsWith("ARCHIVE") ? 0.48f : text.Contains("\n") ? 1.5f : text.StartsWith("0") ? 3.2f : 4.8f;
            if (bounds.size.x > 0.001f && bounds.size.y > 0.001f)
                mesh.characterSize = Mathf.Min(width / bounds.size.x, height / bounds.size.y);
        }

        private static Transform Marker(string name, Vector3 position)
        {
            var go = new GameObject(name); go.transform.position = position;
            return go.transform;
        }

        private static void SetLayer(GameObject root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
