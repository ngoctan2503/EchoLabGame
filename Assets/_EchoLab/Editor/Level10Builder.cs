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
    /// <summary>Builds Level 10, the core. Never touches Levels 01-09 or MainMenu assets.</summary>
    public static class Level10Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level10";
        public const string Profile = Root + "/Audio/Profiles/Level10_KhoanhKhacCuoiCung.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<Light> hallLights = new List<Light>(), alarmLights = new List<Light>();

        [MenuItem("ECHO LAB/25 • Create Level 10")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 10.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level10-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Core architecture").transform;
            props = new GameObject("02 • Signs & lighting").transform;
            mechanisms = new GameObject("03 • Plates, panels, doors & terminal").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hallLights.Clear(); alarmLights.Clear();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.13f, 0.16f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.03f, 0.04f); RenderSettings.fogDensity = 0.022f;
            RenderSettings.reflectionIntensity = 0.2f;
            BuildFootprint();
            var cellLight = BuildCreatureCell();
            var director = new GameObject("00 • Level 10 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelTenPuzzle>();
            var player = Spawn("Player/PF_Player", new Vector3(0, 0.06f, 3.6f), props);
            player.name = "Player";
            SetLayer(player, 8);
            game.Player = player.GetComponent<FirstPersonController>();
            game.playerCamera = player.GetComponentInChildren<Camera>();
            game.playerCamera.farClipPlane = 110;
            game.playerCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            game.playerCamera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            game.spawn = Marker("Player spawn", player.transform.position);
            game.echoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab");
            game.echoMaterials = new[] { Existing("Echo_Cyan"), Existing("Echo_Lilac"), Existing("Echo_Amber") };
            game.scarePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_MonsterIdle.prefab");
            game.audioProfile = AudioProfile();
            puzzle.red = red; puzzle.amber = amber; puzzle.green = green; puzzle.cellLight = cellLight;

            BuildPrepRoom(puzzle);
            BuildPowerHall(puzzle);
            BuildAlarmHall(puzzle);
            BuildAnteroom(puzzle);
            BuildCore(puzzle);
            MakeDoor("Shutter", new Vector3(0, 0, 53), DoorRule.Core, 0, "SHUTTER  /  OPEN WHILE THE CREATURE IS LURED AWAY", amber);
            MakeDoor("Isolation rear door", new Vector3(0, 0, 73), DoorRule.Core, 1, "ISOLATION DOOR  /  OPEN WHILE THE PLATE IS HELD", amber);
            MakeDoor("Exit door", new Vector3(0, 0, 94), DoorRule.Access, 0, "EXIT  /  OPENS WHEN THE CORE IS OFFLINE", green);
            puzzle.hallLights = hallLights.ToArray(); puzzle.alarmHallLights = alarmLights.ToArray();
            game.plateA = puzzle.powerPlate; game.plateB = puzzle.isoPlate;
            BakeNavigation(game);
            var volume = new GameObject("Level 10 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level10Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level10Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level10Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level10-generation.txt", "PASS: Level 10 created independently; Levels 01-09 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level10Path + "\nPrep room with plan board, power hall, alarm hall, shutter, isolation anteroom, rear door, core chamber with authentication panels and terminal.\n");
            Debug.Log("ECHO LAB: Level 10 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);      // prep room, x -6..6, z 0..10
            Region(-1, 1, 5, 8);      // corridor, z 10..16
            Region(-5, 5, 8, 15);     // power hall, x -10..10, z 16..30
            Region(-1, 1, 15, 18);    // passage, z 30..36
            Region(-5, 5, 18, 25);    // alarm hall, z 36..50
            Region(-1, 1, 25, 28);    // passage with the shutter at z=53, z 50..56
            Region(-5, 5, 28, 35);    // isolation anteroom, z 56..70
            Region(-1, 1, 35, 38);    // passage with the rear door at z=73, z 70..76
            Region(-5, 5, 38, 45);    // core chamber, z 76..90
            Region(-1, 1, 45, 50);    // exit passage, door at z=94, z 90..100
            foreach (var cell in cells)
            {
                float x = cell.x * 2 + 1, z = cell.y * 2 + 1;
                if (!cells.Contains(cell + Vector2Int.left)) Wall(new Vector3(x - 1, 2, z), new Vector3(0.22f, 4, 2.1f));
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

        /// <summary>The creature's cell in the isolation anteroom (north-east corner), behind glass; its light calms while it is lured away.</summary>
        private static Light BuildCreatureCell()
        {
            var a = Box("Cell glass W", new Vector3(6f, 2.1f, 68f), new Vector3(0.08f, 3.8f, 4f), glass, architecture); a.layer = GlassLayer;
            var b = Box("Cell glass S", new Vector3(8f, 2.1f, 66f), new Vector3(4f, 3.8f, 0.08f), glass, architecture); b.layer = GlassLayer;
            Box("Cell frame W", new Vector3(6f, 0.1f, 68f), new Vector3(0.2f, 0.2f, 4f), metal, architecture, false);
            Box("Cell frame S", new Vector3(8f, 0.1f, 66f), new Vector3(4f, 0.2f, 0.2f), metal, architecture, false);
            var light = LightAt(new Vector3(8f, 3f, 68f), new Color(1f, 0.08f, 0.04f), 2.2f, 6.5f);
            Sign("SPECIMEN 09 / THE CORE'S KEEPER", new Vector3(5.9f, 3.3f, 68f), 270, 3.4f, 0.4f, red);
            return light;
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void BuildPrepRoom(LevelTenPuzzle puzzle)
        {
            Sign("THE CORE / PREP ROOM\nECHO DIVISION / LEVEL 10", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("ECHO 1  HOLD POWER   /   ECHO 2  ALARM ALPHA > BETA\nECHO 3  HOLD THEN RELEASE ISOLATION   /   YOU  SHUT THE CORE DOWN", new Vector3(0, 3.3f, 9.84f), 0, 5.6f, 0.9f, amber);
            // Plan board console.
            var p = new Vector3(0, 0, 6.8f);
            var root = new GameObject("PLAN_BOARD"); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Plan table", p + new Vector3(0, 0.5f, 0), new Vector3(3.4f, 1f, 1f), dark, root.transform);
            Box("Plan slope", p + new Vector3(0, 1.1f, -0.1f), new Vector3(3.0f, 0.22f, 0.7f), metal, root.transform, false);
            Box("Plan screen", p + new Vector3(0, 1.28f, -0.14f), new Vector3(2.7f, 0.04f, 0.4f), cyan, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "PLAN_BOARD"; device.kind = DeviceKind.PlanBoard; device.displayName = "Bảng kế hoạch";
            puzzle.planBoard = device;
            Sign("[E] ECHO PLAN BOARD", p + new Vector3(0, 2.0f, 0.05f), 0, 3.0f, 0.3f, white);
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 6.5f);
            Fixture(new Vector3(0, 3.6f, 13), cyan, 6f);
        }

        private static LoopPlate Plate(string name, string id, Vector3 position, out Renderer lamp, out TextMesh label, string text, Transform host)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = position;
            Box(name + " rim", position + Vector3.up * 0.03f, new Vector3(1.85f, 0.06f, 1.85f), metal, root.transform, false);
            var surface = Box(name + " contact", position + Vector3.up * 0.075f, new Vector3(1.65f, 0.04f, 1.65f), plateIdle, root.transform, false);
            var plate = root.AddComponent<LoopPlate>();
            plate.plateId = id; plate.surface = surface.GetComponent<Renderer>(); plate.idleMaterial = plateIdle; plate.activeMaterial = plateActive;
            Box(name + " column", position + new Vector3(0, 0.5f, -1.4f), new Vector3(0.2f, 1f, 0.2f), dark, root.transform, false);
            lamp = Box(name + " lamp", position + new Vector3(0, 1.15f, -1.4f), new Vector3(0.44f, 0.3f, 0.44f), red, root.transform, false).GetComponent<Renderer>();
            Box(name + " board", new Vector3(-9.9f, 2.3f, position.z), new Vector3(0.1f, 1.2f, 3.2f), dark, root.transform, false);
            label = Sign(text, new Vector3(-9.85f, 2.3f, position.z), 270, 3.0f, 0.9f, cyan);
            LightAt(position + new Vector3(0, 0.6f, 0), new Color(0.3f, 0.9f, 1f), 1.0f, 3.8f);
            return plate;
        }

        private static void BuildPowerHall(LevelTenPuzzle puzzle)
        {
            hallLights.Add(Fixture(new Vector3(-6, 3.6f, 19), cyan, 5.6f)); hallLights.Add(Fixture(new Vector3(6, 3.6f, 19), cyan, 5.6f));
            hallLights.Add(Fixture(new Vector3(-6, 3.6f, 26), cyan, 5.6f)); hallLights.Add(Fixture(new Vector3(0, 3.6f, 26), cyan, 5.6f));
            Sign("POWER HALL\nCORE POWER PLATE", new Vector3(0, 3.3f, 16.2f), 0, 4.4f, 0.7f, cyan);
            puzzle.powerPlate = Plate("Core power plate", "POWER", new Vector3(-6.5f, 0.02f, 22f), out puzzle.powerLamp, out puzzle.powerText, "CORE POWER\nEMPTY  ○", mechanisms);
        }

        private static void BuildAlarmHall(LevelTenPuzzle puzzle)
        {
            alarmLights.Add(Fixture(new Vector3(-6, 3.6f, 40), amber, 5.6f)); alarmLights.Add(Fixture(new Vector3(6, 3.6f, 40), amber, 5.6f));
            alarmLights.Add(Fixture(new Vector3(-6, 3.6f, 46), amber, 5.6f)); alarmLights.Add(Fixture(new Vector3(0, 3.6f, 46), amber, 5.6f));
            Sign("ALARM HALL\nALPHA THEN BETA WITHIN 25 SECONDS", new Vector3(0, 3.3f, 36.2f), 0, 5.2f, 0.7f, amber);
            puzzle.alarms = new LoopInteractable[2]; puzzle.alarmLamps = new Renderer[2]; puzzle.alarmTexts = new TextMesh[2];
            Panel(puzzle.alarms, puzzle.alarmLamps, puzzle.alarmTexts, 0, 40f, "ALARM_ALPHA", DeviceKind.AlarmPanel, "ALARM ALPHA\nLOCKED  ○", "Báo động α");
            Panel(puzzle.alarms, puzzle.alarmLamps, puzzle.alarmTexts, 1, 46f, "ALARM_BETA", DeviceKind.AlarmPanel, "ALARM BETA\nLOCKED  ○", "Báo động β");
        }

        private static void BuildAnteroom(LevelTenPuzzle puzzle)
        {
            hallLights.Add(Fixture(new Vector3(-6, 3.6f, 60), cyan, 5.6f)); hallLights.Add(Fixture(new Vector3(0, 3.6f, 60), cyan, 5.6f));
            hallLights.Add(Fixture(new Vector3(-6, 3.6f, 67), cyan, 5.6f)); hallLights.Add(Fixture(new Vector3(0, 3.6f, 67), amber, 5.6f));
            Sign("ISOLATION ANTEROOM\nHOLD THE PLATE, THEN RELEASE IT WHILE THE PLAYER IS INSIDE THE CORE", new Vector3(0, 3.3f, 56.2f), 0, 5.8f, 0.9f, cyan);
            puzzle.isoPlate = Plate("Isolation plate", "ISO", new Vector3(-6.5f, 0.02f, 62f), out puzzle.isoLamp, out puzzle.isoText, "ISOLATION\nEMPTY  ○", mechanisms);
        }

        private static void BuildCore(LevelTenPuzzle puzzle)
        {
            hallLights.Add(Fixture(new Vector3(-6, 3.6f, 80), cyan, 5.8f)); hallLights.Add(Fixture(new Vector3(6, 3.6f, 80), cyan, 5.8f));
            hallLights.Add(Fixture(new Vector3(-6, 3.6f, 86), cyan, 5.8f)); hallLights.Add(Fixture(new Vector3(0, 3.6f, 86), cyan, 5.8f));
            Fixture(new Vector3(0, 3.6f, 92), green, 6f); Fixture(new Vector3(0, 3.6f, 98), green, 6f);
            Sign("CORE E-09\nAUTHENTICATE WITH THE NOTEBOOK CODE, THEN SHUT DOWN", new Vector3(0, 3.3f, 76.2f), 0, 5.8f, 0.9f, white);
            puzzle.authPanels = new LoopInteractable[3]; puzzle.authLamps = new Renderer[3]; puzzle.authTexts = new TextMesh[3];
            for (int i = 0; i < 3; i++)
                Panel(puzzle.authPanels, puzzle.authLamps, puzzle.authTexts, i, 79.5f + i * 3f, "AUTH_" + (i + 1), DeviceKind.AuthPanel, "AUTH " + (i + 1) + "\n0000", "Bảng xác thực " + (i + 1));
            var p = new Vector3(0, 0, 87.6f);
            var root = new GameObject("CORE_TERMINAL"); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Core desk", p + new Vector3(0, 0.55f, 0), new Vector3(3.2f, 1.1f, 1.2f), dark, root.transform);
            Box("Core slope", p + new Vector3(0, 1.2f, -0.1f), new Vector3(2.8f, 0.25f, 0.8f), metal, root.transform, false);
            var lamp = Box("Core lamp", p + new Vector3(0, 1.38f, -0.14f), new Vector3(2.4f, 0.04f, 0.4f), red, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "CORE_TERMINAL"; device.kind = DeviceKind.CoreTerminal; device.displayName = "Máy tính lõi E–09";
            puzzle.terminal = device; puzzle.terminalLamp = lamp.GetComponent<Renderer>();
            puzzle.terminalText = Sign("CORE E-09\nLOCKED  ○", p + new Vector3(0, 2.2f, 0.05f), 0, 3.0f, 0.8f, cyan);
        }

        private static void Panel(LoopInteractable[] devices, Renderer[] lamps, TextMesh[] texts, int index, float z, string id, DeviceKind kind, string text, string name)
        {
            var p = new Vector3(9.3f, 0, z);
            var root = new GameObject(id); root.transform.SetParent(architecture); root.transform.position = p;
            Box(id + " cabinet", p + new Vector3(0, 0.95f, 0), new Vector3(0.8f, 1.9f, 1.7f), dark, root.transform);
            Box(id + " bezel", p + new Vector3(-0.42f, 1.0f, 0), new Vector3(0.06f, 0.9f, 1.2f), metal, root.transform, false);
            var lamp = Box(id + " lamp", p + new Vector3(-0.42f, 1.65f, 0.55f), new Vector3(0.05f, 0.22f, 0.22f), amber, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = id; device.kind = kind; device.relayIndex = index; device.displayName = name;
            devices[index] = device; lamps[index] = lamp.GetComponent<Renderer>();
            texts[index] = Sign(text, p + new Vector3(-0.46f, 2.7f, 0), 90, 1.5f, 0.55f, cyan);
        }

        private static void MakeDoor(string name, Vector3 p, DoorRule rule, int index, string caption, Material accent)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), accent, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), accent, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.24f);
            var door = root.AddComponent<LoopDoor>(); door.rule = rule; door.chamberIndex = index;
            door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier;
            Sign(caption, p + new Vector3(0, 3.3f, -0.2f), 0, 3.8f, 0.5f, accent);
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/CoreNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(8f, 0.05f, 68f), props);
            actor.name = "Specimen 09 / the keeper"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(8f, 0.05f, 68f));
            game.monster.patrolPoints = new[] { Marker("Cell 1", new Vector3(8f, 0, 66.9f)), Marker("Cell 2", new Vector3(9f, 0, 68f)), Marker("Cell 3", new Vector3(7.2f, 0, 69.1f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/CoreAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.9f); color.contrast.Override(15); color.saturation.Override(-5);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.5f); bloom.threshold.Override(1.05f);
            profile.Add<Vignette>().intensity.Override(0.34f);
            profile.Add<FilmGrain>().intensity.Override(0.18f);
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
            profile.levelTitle = "Level 10 • Khoảnh khắc cuối cùng";
            profile.roomTone = Clip("L10_RoomTone", true); profile.tensionBed = Clip("L10_Tension", true); profile.pursuitBed = Clip("L10_Pursuit", true);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.36f; profile.tensionVolume = 0.4f; profile.pursuitVolume = 0.52f; profile.scareVolume = 0.88f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level10/" + name + ".wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new FileNotFoundException(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.85f; settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings; importer.forceToMono = false; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static Light Fixture(Vector3 p, Material accent, float intensity)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            return LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.55f, 0.25f) : new Color(0.52f, 0.82f, 0.9f), intensity, 8.5f);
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
            var item = new GameObject("Simulation practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
