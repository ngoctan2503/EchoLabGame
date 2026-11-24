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
    /// <summary>Builds Level 09, the power-feed block. Never touches Levels 01-08 or MainMenu assets.</summary>
    public static class Level09Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level09";
        public const string Profile = Root + "/Audio/Profiles/Level09_TatTungNhipTho.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<Light> zone0 = new List<Light>(), zone1 = new List<Light>(), zone2 = new List<Light>();

        [MenuItem("ECHO LAB/23 • Create Level 09")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 09.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level09-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Power-feed block architecture").transform;
            props = new GameObject("02 • Signs & lighting").transform;
            mechanisms = new GameObject("03 • Station, breakers & gates").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            zone0.Clear(); zone1.Clear(); zone2.Clear();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.15f, 0.2f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.04f, 0.03f, 0.04f); RenderSettings.fogDensity = 0.02f;
            RenderSettings.reflectionIntensity = 0.2f;
            BuildFootprint();
            var cellLight = BuildCreatureCell();
            var director = new GameObject("00 • Level 09 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelNinePuzzle>();
            var player = Spawn("Player/PF_Player", new Vector3(0, 0.06f, 3.6f), props);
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
            puzzle.red = red; puzzle.amber = amber; puzzle.green = green; puzzle.cellLight = cellLight;

            BuildPrepRoom(puzzle);
            BuildHub(puzzle);
            BuildBranch(puzzle, 1, 44f, 40f, 46f, zone1);
            BuildBranch(puzzle, 2, 63f, 60f, 66f, zone2);
            MakeDoor("Gate A", new Vector3(0, 0, 33), DoorRule.Branch, 0, "GATE A  /  OPENS WHEN BREAKER A IS CUT");
            MakeDoor("Gate B", new Vector3(0, 0, 53), DoorRule.Branch, 1, "GATE B  /  OPENS WHEN BREAKER B IS CUT");
            MakeDoor("Old west route", new Vector3(-12, 0, 12), DoorRule.Branch, 2, "OLD ROUTE  /  CLOSES WHEN BREAKER B IS CUT");
            MakeDoor("Core door", new Vector3(0, 0, 74), DoorRule.Access, 0, "CORE E-09  /  OPENS WHEN BRANCH C IS ISOLATED");
            puzzle.zone0Lights = zone0.ToArray(); puzzle.zone1Lights = zone1.ToArray(); puzzle.zone2Lights = zone2.ToArray();
            game.plateA = puzzle.station; game.plateB = puzzle.station;
            BakeNavigation(game);
            var volume = new GameObject("Level 09 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level09Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level09Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level09Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level09-generation.txt", "PASS: Level 09 created independently; Levels 01-08 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level09Path + "\nPrep room with scale model and power log, hub with permission station and breaker A, branches 2 and 3 with breakers B and C, gates A/B, old west route, core door.\n");
            Debug.Log("ECHO LAB: Level 09 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);      // prep room, x -6..6, z 0..10
            Region(-1, 1, 5, 8);      // main corridor, z 10..16
            Region(-5, 5, 8, 15);     // hub (branch 1), x -10..10, z 16..30
            Region(-6, -3, 2, 4);     // old route connector, x -12..-6, z 4..8
            Region(-7, -5, 2, 10);    // old route corridor, x -14..-10, z 4..20 (door at z=12)
            Region(-1, 1, 15, 18);    // passage to branch 2, z 30..36 (gate A at z=33)
            Region(-5, 5, 18, 25);    // branch 2, z 36..50
            Region(-1, 1, 25, 28);    // passage to branch 3, z 50..56 (gate B at z=53)
            Region(-5, 5, 28, 35);    // branch 3, z 56..70
            Region(-1, 1, 35, 40);    // core passage, z 70..80 (door at z=74)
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

        private static Light BuildCreatureCell()
        {
            var a = Box("Cell glass W", new Vector3(6f, 2.1f, 28f), new Vector3(0.08f, 3.8f, 4f), glass, architecture); a.layer = GlassLayer;
            var b = Box("Cell glass S", new Vector3(8f, 2.1f, 26f), new Vector3(4f, 3.8f, 0.08f), glass, architecture); b.layer = GlassLayer;
            Box("Cell frame W", new Vector3(6f, 0.1f, 28f), new Vector3(0.2f, 0.2f, 4f), metal, architecture, false);
            Box("Cell frame S", new Vector3(8f, 0.1f, 26f), new Vector3(4f, 0.2f, 0.2f), metal, architecture, false);
            var light = LightAt(new Vector3(8f, 3f, 28f), new Color(1f, 0.08f, 0.04f), 1.8f, 6.5f);
            Sign("SPECIMEN 09 / WATCHING THE BREAKERS", new Vector3(5.9f, 3.3f, 28f), 270, 3.6f, 0.4f, red);
            return light;
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void BuildPrepRoom(LevelNinePuzzle puzzle)
        {
            Sign("POWER-FEED BLOCK / PREP ROOM\nECHO DIVISION / LEVEL 09", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("ECHO 1  HOLD THE STATION\nECHO 2  CUT A   /   ECHO 3  CUT B\nYOU  CUT C", new Vector3(0, 3.3f, 9.84f), 0, 5.4f, 0.9f, amber);
            // Scale model: five lamps (station, A, B, C, old route) and a caption that follows the demonstration.
            var table = new Vector3(0, 0, 6.6f);
            var root = new GameObject("BREAKER_MODEL"); root.transform.SetParent(architecture); root.transform.position = table;
            Box("Model table", table + new Vector3(0, 0.45f, 0), new Vector3(4.2f, 0.9f, 1.1f), dark, root.transform);
            var lamps = new List<Renderer>();
            string[] names = { "STN", "A", "B", "C", "OLD" };
            for (int i = 0; i < 5; i++)
            {
                float x = -1.6f + i * 0.8f;
                var lamp = Box("Model lamp " + names[i], table + new Vector3(x, 0.98f, -0.1f), new Vector3(0.4f, 0.14f, 0.4f), red, root.transform, false);
                lamps.Add(lamp.GetComponent<Renderer>());
                Sign(names[i], table + new Vector3(x, 0.95f, -0.62f), 0, 0.5f, 0.18f, white);
            }
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "BREAKER_MODEL"; device.kind = DeviceKind.BreakerModel; device.displayName = "Mô hình bộ ngắt";
            puzzle.model = device; puzzle.modelLamps = lamps.ToArray();
            puzzle.modelText = Sign("SCALE MODEL\nPRESS E", table + new Vector3(0, 2.0f, 0.1f), 0, 3.6f, 0.8f, cyan);
            // Power log console on the east wall.
            var logRoot = new GameObject("POWER_LOG"); logRoot.transform.SetParent(architecture); logRoot.transform.position = new Vector3(5.5f, 1.1f, 2.4f);
            Box("Log console", new Vector3(5.5f, 0.7f, 2.4f), new Vector3(0.8f, 1.4f, 1.6f), dark, logRoot.transform);
            Box("Log screen", new Vector3(5.08f, 1.15f, 2.4f), new Vector3(0.03f, 0.55f, 1.2f), cyan, logRoot.transform, false);
            var log = logRoot.AddComponent<LoopInteractable>();
            log.deviceId = "POWER_LOG"; log.kind = DeviceKind.PowerLog; log.displayName = "Nhật ký nguồn";
            puzzle.powerLog = log;
            Sign("[E] POWER LOG", new Vector3(5.05f, 2.2f, 2.4f), 270, 2.0f, 0.2f, white);
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 6.5f);
            Fixture(new Vector3(0, 3.6f, 13), cyan, 6f);
            // Old west route entrance (open at the start; the door itself is built with the other doors).
            Fixture(new Vector3(-9, 3.6f, 6), amber, 5f);
            Fixture(new Vector3(-12, 3.6f, 10), amber, 5f);
            Fixture(new Vector3(-12, 3.6f, 16), amber, 5f);
            Sign("OLD ROUTE  →  HUB\n(closes after breaker B)", new Vector3(-6.2f, 2.8f, 6f), 90, 3.2f, 0.7f, amber);
        }

        private static void BuildHub(LevelNinePuzzle puzzle)
        {
            zone0.Add(Fixture(new Vector3(-6, 3.6f, 19), cyan, 5.6f));
            zone0.Add(Fixture(new Vector3(0, 3.6f, 19), cyan, 5.6f));
            zone0.Add(Fixture(new Vector3(-6, 3.6f, 26), cyan, 5.6f));
            zone0.Add(Fixture(new Vector3(0, 3.6f, 26), cyan, 5.6f));
            Sign("BRANCH 1  /  CENTRAL HALL\nPERMISSION STATION + BREAKER A", new Vector3(0, 3.3f, 16.2f), 0, 5.2f, 0.7f, cyan);
            // Permission station: a pad, a lamp column and a status sign on the west wall.
            var position = new Vector3(-6.5f, 0.02f, 22f);
            var root = new GameObject("Permission station"); root.transform.SetParent(mechanisms); root.transform.position = position;
            Box("Station rim", position + Vector3.up * 0.03f, new Vector3(1.85f, 0.06f, 1.85f), metal, root.transform, false);
            var surface = Box("Station contact", position + Vector3.up * 0.075f, new Vector3(1.65f, 0.04f, 1.65f), plateIdle, root.transform, false);
            var plate = root.AddComponent<LoopPlate>();
            plate.plateId = "STATION"; plate.surface = surface.GetComponent<Renderer>(); plate.idleMaterial = plateIdle; plate.activeMaterial = plateActive;
            Box("Station column", new Vector3(-6.5f, 0.5f, 20.6f), new Vector3(0.2f, 1f, 0.2f), dark, root.transform, false);
            var lamp = Box("Station lamp", new Vector3(-6.5f, 1.15f, 20.6f), new Vector3(0.44f, 0.3f, 0.44f), red, root.transform, false);
            puzzle.station = plate; puzzle.stationLamp = lamp.GetComponent<Renderer>();
            puzzle.stationText = Sign("PERMISSION STATION\nEMPTY  ○", new Vector3(-9.85f, 2.3f, 22f), 270, 3.0f, 0.9f, cyan);
            Box("Station board", new Vector3(-9.9f, 2.3f, 22f), new Vector3(0.1f, 1.2f, 3.2f), dark, root.transform, false);
            LightAt(position + new Vector3(0, 0.6f, 0), new Color(0.3f, 0.9f, 1f), 1.0f, 3.8f);
            // Breaker A on the east wall.
            var breakers = new LoopInteractable[3]; var lamps = new Renderer[3]; var texts = new TextMesh[3];
            Breaker(puzzle, breakers, lamps, texts, 0, 22f);
            puzzle.breakers = breakers; puzzle.breakerLamps = lamps; puzzle.breakerTexts = texts;
        }

        /// <summary>Branches 2 and 3: a hall with lights that go red when isolated and one breaker on the east wall.</summary>
        private static void BuildBranch(LevelNinePuzzle puzzle, int index, float breakerZ, float lightZ0, float lightZ1, List<Light> zone)
        {
            zone.Add(Fixture(new Vector3(-6, 3.6f, lightZ0), index == 1 ? amber : cyan, 5.6f));
            zone.Add(Fixture(new Vector3(6, 3.6f, lightZ0), index == 1 ? amber : cyan, 5.6f));
            zone.Add(Fixture(new Vector3(-6, 3.6f, lightZ1), index == 1 ? amber : cyan, 5.6f));
            zone.Add(Fixture(new Vector3(0, 3.6f, lightZ1), index == 1 ? amber : cyan, 5.6f));
            Sign("BRANCH " + (index + 1) + "\nBREAKER " + (index == 1 ? "B" : "C") + " (AFTER " + (index == 1 ? "A" : "B") + ")", new Vector3(0, 3.3f, index == 1 ? 36.2f : 56.2f), 0, 4.6f, 0.7f, amber);
            Breaker(puzzle, puzzle.breakers, puzzle.breakerLamps, puzzle.breakerTexts, index, breakerZ);
            if (index == 2)
            {
                Fixture(new Vector3(0, 3.6f, 72), green, 6f); Fixture(new Vector3(0, 3.6f, 78), green, 6f);
                Sign("CORE E-09 ACCESS\nOPENS WHEN BRANCH C IS ISOLATED", new Vector3(0, 3.3f, 70.2f), 0, 5.0f, 0.7f, green);
            }
        }

        private static void Breaker(LevelNinePuzzle puzzle, LoopInteractable[] breakers, Renderer[] lamps, TextMesh[] texts, int index, float z)
        {
            string name = index == 0 ? "A" : index == 1 ? "B" : "C";
            var p = new Vector3(9.3f, 0, z);
            var root = new GameObject("BREAKER_" + name); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Breaker cabinet", p + new Vector3(0, 0.95f, 0), new Vector3(0.8f, 1.9f, 1.7f), dark, root.transform);
            Box("Breaker lever slot", p + new Vector3(-0.42f, 1.0f, 0), new Vector3(0.06f, 0.9f, 0.2f), metal, root.transform, false);
            Box("Breaker lever", p + new Vector3(-0.5f, 1.25f, 0), new Vector3(0.1f, 0.3f, 0.12f), amber, root.transform, false);
            var lamp = Box("Breaker lamp", p + new Vector3(-0.42f, 1.65f, 0.55f), new Vector3(0.05f, 0.22f, 0.22f), amber, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "BREAKER_" + name; device.kind = DeviceKind.BreakerSwitch; device.relayIndex = index; device.displayName = "Bộ ngắt " + name;
            breakers[index] = device; lamps[index] = lamp.GetComponent<Renderer>();
            texts[index] = Sign("BREAKER " + name + "\nREADY  ◇", p + new Vector3(-0.46f, 2.9f, 0), 90, 1.4f, 0.5f, cyan);
        }

        private static void MakeDoor(string name, Vector3 p, DoorRule rule, int index, string caption)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Branch ? amber : green, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Branch ? amber : green, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.24f);
            var door = root.AddComponent<LoopDoor>(); door.rule = rule; door.chamberIndex = index;
            door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier;
            Sign(caption, p + new Vector3(0, 3.3f, -0.2f), 0, 3.6f, 0.5f, rule == DoorRule.Branch ? amber : green);
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/PowerNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(8f, 0.05f, 28f), props);
            actor.name = "Specimen 09 / the watcher"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(8f, 0.05f, 28f));
            game.monster.patrolPoints = new[] { Marker("Cell 1", new Vector3(8f, 0, 26.9f)), Marker("Cell 2", new Vector3(9f, 0, 28f)), Marker("Cell 3", new Vector3(7.2f, 0, 29.1f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/PowerAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.9f); color.contrast.Override(14); color.saturation.Override(-4);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.45f); bloom.threshold.Override(1.05f);
            profile.Add<Vignette>().intensity.Override(0.32f);
            profile.Add<FilmGrain>().intensity.Override(0.16f);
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
            profile.levelTitle = "Level 09 • Tắt từng nhịp thở";
            profile.roomTone = Clip("L09_RoomTone", true); profile.tensionBed = Clip("L09_Tension", true); profile.pursuitBed = Clip("L09_Pursuit", true);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.36f; profile.tensionVolume = 0.36f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level09/" + name + ".wav";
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
