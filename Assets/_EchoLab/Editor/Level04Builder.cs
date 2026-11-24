using System;
using System.Collections.Generic;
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
    /// <summary>Builds Level 04, the isolation chamber. Never touches Levels 01-03 or MainMenu assets.</summary>
    public static class Level04Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level04";
        public const string Profile = Root + "/Audio/Profiles/Level04_BuongCachLy.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<Light> chamberLights = new List<Light>();

        [MenuItem("ECHO LAB/11 • Create Level 04")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 04.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level04-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Isolation chamber architecture").transform;
            props = new GameObject("02 • Decontamination equipment & lighting").transform;
            mechanisms = new GameObject("03 • Plates, doors & panels").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            chamberLights.Clear();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.2f, 0.23f, 0.25f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.045f); RenderSettings.fogDensity = 0.016f;
            RenderSettings.reflectionIntensity = 0.22f;
            BuildFootprint();
            BuildFrames();
            Dress();
            var director = new GameObject("00 • Level 04 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelFourPuzzle>();
            var player = Spawn("Player/PF_Player", new Vector3(0, 0.06f, 3), props);
            player.name = "Player";
            SetLayer(player, 8);
            game.Player = player.GetComponent<FirstPersonController>();
            game.playerCamera = player.GetComponentInChildren<Camera>();
            game.playerCamera.farClipPlane = 100;
            game.playerCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            game.playerCamera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            game.spawn = Marker("Player spawn", player.transform.position);
            game.echoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab");
            game.echoMaterials = new[] { Existing("Echo_Cyan"), Existing("Echo_Lilac"), Existing("Echo_Amber") };
            game.scarePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_MonsterIdle.prefab");
            game.audioProfile = AudioProfile();

            // Plates: A in the prep hall beside the outer door, B inside the chamber beside the inner door. Neither is on the walking line.
            puzzle.plateA = Plate("A", new Vector3(-3.4f, 0.02f, 16.6f));
            puzzle.plateB = Plate("B", new Vector3(2.6f, 0.02f, 28.6f));
            game.plateA = puzzle.plateA; game.plateB = puzzle.plateB;
            puzzle.red = red; puzzle.amber = amber; puzzle.green = green;
            MakeDoor("Outer isolation door", new Vector3(0, 0, 20), DoorRule.Chamber, 0);
            MakeDoor("Inner isolation door", new Vector3(0, 0, 32), DoorRule.Chamber, 1);
            MakeDoor("Control center door", new Vector3(0, 0, 46), DoorRule.Access, 0);
            BuildModel(puzzle);
            BuildPanel(puzzle);
            puzzle.chamberLights = chamberLights.ToArray();
            puzzle.slamPoint = Marker("Glass slam point", new Vector3(-3.7f, 1.5f, 26f));
            BakeNavigation(game);
            var volume = new GameObject("Level 04 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level04Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level04Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level04Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level04-generation.txt", "PASS: Level 04 created independently; Levels 01-03 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level04Path + "\nPrep hall with plate A and scale model, glass isolation chamber with plate B, final room with panel, sealed creature corridor.\n");
            Debug.Log("ECHO LAB: Level 04 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 10);     // preparation hall, x -6..6, z 0..20
            Region(-2, 2, 10, 16);    // isolation chamber, x -4..4, z 20..32
            Region(-3, -2, 10, 16);   // sealed creature corridor beside the chamber glass, x -6..-4, z 20..32
            Region(-3, 3, 16, 22);    // final room, x -6..6, z 32..44
            Region(-1, 1, 22, 25);    // exit passage, x -2..2, z 44..50
            foreach (var cell in cells)
            {
                float x = cell.x * 2 + 1, z = cell.y * 2 + 1;
                if (!cells.Contains(cell + Vector2Int.left) && !IsGlassBoundary(cell)) Wall(new Vector3(x - 1, 2, z), new Vector3(0.22f, 4, 2.1f));
                if (!cells.Contains(cell + Vector2Int.right)) Wall(new Vector3(x + 1, 2, z), new Vector3(0.22f, 4, 2.1f));
                if (!cells.Contains(cell + Vector2Int.down)) Wall(new Vector3(x, 2, z - 1), new Vector3(2.1f, 4, 0.22f));
                if (!cells.Contains(cell + Vector2Int.up)) Wall(new Vector3(x, 2, z + 1), new Vector3(2.1f, 4, 0.22f));
                if (cells.Contains(cell + Vector2Int.left)) continue;
                int length = 1;
                while (cells.Contains(cell + new Vector2Int(length, 0))) length++;
                Box("Concrete floor", new Vector3(x + length - 1, -0.12f, z), new Vector3(length * 2, 0.24f, 2), floor, architecture);
                Box("Service ceiling", new Vector3(x + length - 1, 4.08f, z), new Vector3(length * 2, 0.16f, 2), dark, architecture);
            }
        }

        private static bool IsGlassBoundary(Vector2Int cell) => false;

        /// <summary>Door frames and dividers at the chamber ends, plus the glass wall separating the chamber from the creature corridor.</summary>
        private static void BuildFrames()
        {
            foreach (float z in new[] { 20f, 32f })
            {
                Box("Chamber end wall W", new Vector3(-4f, 2, z), new Vector3(4f, 4, 0.4f), wall, architecture);
                Box("Chamber end wall E", new Vector3(3f, 2, z), new Vector3(2f, 4, 0.4f), wall, architecture);
                Box("Door header", new Vector3(0, 3.55f, z), new Vector3(4f, 0.9f, 0.4f), wall, architecture);
            }
            // The creature corridor is closed off from the prep hall and the final room by these wall segments (x -6..-4 at both ends).
            Box("Corridor cap S", new Vector3(-5f, 2, 20f), new Vector3(2f, 4, 0.4f), wall, architecture);
            Box("Corridor cap N", new Vector3(-5f, 2, 32f), new Vector3(2f, 4, 0.4f), wall, architecture);
            // Glass wall (x=-4) between the chamber and the creature corridor.
            Box("Chamber sill", new Vector3(-4f, 0.45f, 26f), new Vector3(0.3f, 0.9f, 12f), wall, architecture);
            Box("Chamber lintel", new Vector3(-4f, 3.65f, 26f), new Vector3(0.3f, 0.7f, 12f), wall, architecture);
            var pane = Box("Chamber glass wall", new Vector3(-4f, 2.1f, 26f), new Vector3(0.08f, 2.5f, 12f), glass, architecture);
            pane.layer = GlassLayer;
            for (int i = 0; i <= 4; i++) Box("Glass frame", new Vector3(-4f, 2.1f, 20f + i * 3f), new Vector3(0.14f, 2.5f, 0.08f), metal, architecture, false);
            // East side of the chamber: solid concrete with vents and dark glass panels for the airlock look.
            for (int z = 22; z <= 30; z += 4)
            {
                Box("Decontamination vent", new Vector3(3.8f, 2.9f, z), new Vector3(0.1f, 0.6f, 2f), metal, props, false);
                Box("Vent slits", new Vector3(3.74f, 2.9f, z), new Vector3(0.03f, 0.12f, 1.7f), cyan, props, false);
            }
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void Dress()
        {
            Sign("ISOLATION CHAMBER\nECHO DIVISION / LEVEL 04", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("ONE DOOR OPEN AT A TIME", new Vector3(0, 3.05f, 19.78f), 0, 4.4f, 0.4f, amber);
            Sign("CHAMBER / DECONTAMINATION\nDO NOT HOLD BOTH PLATES", new Vector3(0, 3.1f, 20.25f), 180, 4.2f, 0.7f, white);
            Sign("INNER DOOR", new Vector3(0, 3.05f, 31.78f), 0, 3f, 0.4f, white);
            Sign("PANEL / CONTROL CENTER", new Vector3(0, 3.0f, 45.7f), 0, 3.4f, 0.45f, green);
            for (int z = 3; z <= 17; z += 7) Fixture(new Vector3(0, 3.6f, z), cyan, 7f);
            for (int z = 24; z <= 30; z += 6) { var light = Fixture(new Vector3(0, 3.6f, z), cyan, 2.2f); chamberLights.Add(light); }
            for (int z = 35; z <= 41; z += 6) Fixture(new Vector3(0, 3.6f, z), cyan, 6.4f);
            Fixture(new Vector3(0, 3.6f, 47), green, 5.5f);
            // Corridor dressing: the creature's cage-like service lane with a dim red light.
            LightAt(new Vector3(-5f, 3f, 26f), new Color(1f, 0.08f, 0.04f), 1.8f, 7f);
            Sign("SERVICE LANE / SEALED\nSPECIMEN 05", new Vector3(-5.85f, 2.6f, 26f), 270, 2.2f, 0.55f, red);
            for (int z = 22; z <= 30; z += 4) Box("Cage bar", new Vector3(-5.95f, 1.6f, z), new Vector3(0.05f, 3.2f, 0.05f), metal, props, false);
            Fit("Environment/Props/PF_HospitalIVBagHolder", new Vector3(5f, 0, 6f), 1.8f, 200);
            Fit("Environment/Props/PF_HospitalCabinet01", new Vector3(5.1f, 0, 14f), 2.1f, 270);
            Fit("Environment/Props/PF_HospitalBench", new Vector3(-4.9f, 0, 38f), 0.9f, 90);
            Fit("Environment/Props/PF_HospitalChair", new Vector3(4.7f, 0, 41f), 1f, 250);
        }

        private static Light Fixture(Vector3 p, Material accent, float intensity)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            return LightAt(p + Vector3.down * 0.35f, accent == green ? new Color(0.3f, 0.9f, 0.55f) : new Color(0.52f, 0.82f, 0.86f), intensity, 8.5f);
        }

        private static LoopPlate Plate(string id, Vector3 position)
        {
            var root = new GameObject("Pressure plate " + id);
            root.transform.position = position;
            root.transform.SetParent(mechanisms);
            Box("Plate rim", position + Vector3.up * 0.03f, new Vector3(1.85f, 0.06f, 1.85f), metal, root.transform, false);
            var surface = Box("Plate contact", position + Vector3.up * 0.075f, new Vector3(1.65f, 0.04f, 1.65f), plateIdle, root.transform, false);
            for (int side = -1; side <= 1; side += 2)
                Box("Contact strip", position + new Vector3(side * 0.85f, 0.07f, 0), new Vector3(0.045f, 0.025f, 1.7f), cyan, root.transform, false);
            var label = Sign(id, position + new Vector3(0, 0.105f, 0), 0, 0.9f, 0.9f, white);
            label.transform.rotation = Quaternion.Euler(90, 0, 0);
            var plate = root.AddComponent<LoopPlate>();
            plate.plateId = id; plate.surface = surface.GetComponent<Renderer>(); plate.idleMaterial = plateIdle; plate.activeMaterial = plateActive;
            return plate;
        }

        private static LoopDoor MakeDoor(string name, Vector3 p, DoorRule rule, int index)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Chamber ? amber : green, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Chamber ? amber : green, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.24f);
            var door = root.AddComponent<LoopDoor>(); door.rule = rule; door.chamberIndex = index;
            door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier;
            return door;
        }

        /// <summary>Scale model of the two doors and two plates in the preparation hall; pressing E plays a 12-second demonstration.</summary>
        private static void BuildModel(LevelFourPuzzle puzzle)
        {
            var p = new Vector3(-4.2f, 0, 7.2f);
            var root = new GameObject("CHAMBER_MODEL"); root.transform.SetParent(mechanisms); root.transform.position = p;
            Box("Model table", p + new Vector3(0, 0.55f, 0), new Vector3(1.9f, 1.1f, 1.1f), dark, root.transform);
            Box("Model board", p + new Vector3(0, 1.12f, 0), new Vector3(1.8f, 0.04f, 1f), metal, root.transform, false);
            // Two miniature doors (z-axis chain) with status lamps, and two mini plates.
            var outer = Box("Mini outer door lamp", p + new Vector3(0.45f, 1.25f, -0.15f), new Vector3(0.5f, 0.18f, 0.06f), red, root.transform, false);
            var inner = Box("Mini inner door lamp", p + new Vector3(0.45f, 1.25f, 0.2f), new Vector3(0.5f, 0.18f, 0.06f), red, root.transform, false);
            var plateA = Box("Mini plate A", p + new Vector3(-0.55f, 1.16f, -0.25f), new Vector3(0.3f, 0.04f, 0.3f), red, root.transform, false);
            var plateB = Box("Mini plate B", p + new Vector3(-0.55f, 1.16f, 0.25f), new Vector3(0.3f, 0.04f, 0.3f), red, root.transform, false);
            Sign("A", p + new Vector3(-0.55f, 1.2f, -0.25f), 0, 0.25f, 0.25f, white).transform.rotation = Quaternion.Euler(90, 0, 0);
            Sign("B", p + new Vector3(-0.55f, 1.2f, 0.25f), 0, 0.25f, 0.25f, white).transform.rotation = Quaternion.Euler(90, 0, 0);
            var display = Sign("SCALE MODEL\nPRESS E", p + new Vector3(0.97f, 1.0f, 0f), 270, 1.4f, 0.45f, cyan);
            display.transform.SetParent(root.transform, true);
            Sign("ISOLATION MODEL", p + new Vector3(0.96f, 0.7f, 0), 270, 1.3f, 0.2f, white);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "CHAMBER_MODEL"; device.kind = DeviceKind.ChamberModel; device.displayName = "Mô hình cửa cách ly";
            puzzle.model = device;
            puzzle.modelDoorLamps = new[] { outer.GetComponent<Renderer>(), inner.GetComponent<Renderer>() };
            puzzle.modelPlateLamps = new[] { plateA.GetComponent<Renderer>(), plateB.GetComponent<Renderer>() };
            puzzle.modelDisplay = display;
        }

        private static void BuildPanel(LevelFourPuzzle puzzle)
        {
            var p = new Vector3(5.75f, 1.3f, 38f);
            var root = new GameObject("CHAMBER_PANEL"); root.transform.SetParent(mechanisms); root.transform.position = p;
            Box("Panel cabinet", p, new Vector3(0.5f, 1.8f, 1.6f), dark, root.transform);
            Box("Panel face", p + new Vector3(-0.27f, 0, 0), new Vector3(0.03f, 1.55f, 1.4f), metal, root.transform, false);
            Box("Seal switch", p + new Vector3(-0.33f, -0.35f, 0), new Vector3(0.12f, 0.25f, 0.38f), amber, root.transform);
            var lamp = Box("Seal status lamp", p + new Vector3(-0.31f, 0.55f, 0), new Vector3(0.06f, 0.09f, 1.1f), red, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "CHAMBER_PANEL"; device.kind = DeviceKind.ChamberPanel; device.displayName = "Bảng điều khiển cách ly";
            device.indicator = lamp.GetComponent<Renderer>(); device.offMaterial = red; device.onMaterial = green;
            Sign("ISOLATION PANEL", p + new Vector3(-0.3f, 0.36f, 0), 90, 1.25f, 0.19f, white);
            Sign("SEAL CHAMBER", p + new Vector3(-0.3f, -0.05f, 0), 90, 1.25f, 0.17f, cyan);
            puzzle.panel = device;
            LightAt(p + new Vector3(-0.8f, 0.9f, 0), new Color(1f, 0.55f, 0.25f), 1.1f, 3.6f);
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/ChamberNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(-5f, 0.05f, 22f), props);
            actor.name = "The Watcher / service-lane specimen"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Watcher home", new Vector3(-5f, 0.05f, 22f));
            game.monster.patrolPoints = new[] { Marker("Lane 1", new Vector3(-5f, 0, 22.5f)), Marker("Lane 2", new Vector3(-5f, 0, 26f)), Marker("Lane 3", new Vector3(-5f, 0, 29.5f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/ChamberAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.95f); color.contrast.Override(12); color.saturation.Override(-12);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.34f); bloom.threshold.Override(1.1f);
            profile.Add<Vignette>().intensity.Override(0.28f);
            profile.Add<FilmGrain>().intensity.Override(0.12f);
            AssetDatabase.CreateAsset(profile, path);
            foreach (var item in profile.components) AssetDatabase.AddObjectToAsset(item, profile);
            return profile;
        }

        private static HorrorAudioProfile AudioProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Profile);
            bool create = profile == null;
            if (create) profile = ScriptableObject.CreateInstance<HorrorAudioProfile>();
            var first = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            var second = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level02Builder.Profile);
            profile.levelTitle = "Level 04 • Buồng cách ly";
            profile.roomTone = Clip("L04_RoomTone", true); profile.tensionBed = Clip("L04_Tension", true); profile.pursuitBed = Clip("L04_Pursuit", true);
            profile.steamHiss = Clip("L04_SteamHiss", true); profile.glassSlam = Clip("L04_GlassSlam", false);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.34f; profile.tensionVolume = 0.34f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level04/" + name + ".wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new FileNotFoundException(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.85f; settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings; importer.forceToMono = false; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static Material Existing(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/" + name + ".mat");
            if (material == null) throw new FileNotFoundException("Missing shared material " + name);
            return material;
        }
        private static GameObject Box(string name, Vector3 p, Vector3 size, Material material, Transform parent, bool solid = true)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube); item.name = name;
            item.transform.position = p; item.transform.localScale = size; item.transform.SetParent(parent, true);
            item.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }
        private static GameObject Spawn(string relative, Vector3 p, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + relative + ".prefab");
            if (prefab == null) throw new FileNotFoundException(relative);
            var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab); item.transform.SetParent(parent); item.transform.position = p;
            return item;
        }
        private static void Fit(string relative, Vector3 p, float height, float yaw)
        {
            var item = Spawn(relative, Vector3.zero, architecture); item.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var renderers = item.GetComponentsInChildren<Renderer>(); var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            item.transform.localScale *= height / bounds.size.y;
            bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            item.transform.position += p - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        private static TextMesh Sign(string text, Vector3 p, float yaw, float width, float height, Material color)
        {
            font.RequestCharactersInTexture(text + "0123456789./SEC LOCKED", 64);
            var item = new GameObject(text); item.transform.SetParent(props); item.transform.position = p; item.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var label = item.AddComponent<TextMesh>(); label.text = text; label.font = font; label.fontSize = 64;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center; label.characterSize = 1;
            label.color = color == amber ? new Color(1, 0.68f, 0.3f) : color == red ? new Color(1, 0.25f, 0.12f)
                : color == green ? new Color(0.35f, 1, 0.6f) : color == white ? new Color(0.9f, 0.95f, 1) : new Color(0.3f, 0.95f, 0.9f);
            var renderer = item.GetComponent<MeshRenderer>(); renderer.sharedMaterial = signs;
            var bounds = renderer.localBounds;
            if (bounds.size.x > 0 && bounds.size.y > 0) label.characterSize = Mathf.Min(width / bounds.size.x, height / bounds.size.y);
            return label;
        }
        private static Light LightAt(Vector3 p, Color color, float intensity, float range)
        {
            var item = new GameObject("Chamber practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
