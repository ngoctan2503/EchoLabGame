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
    /// <summary>Builds Level 08, the simulation block. Never touches Levels 01-07 or MainMenu assets.</summary>
    public static class Level08Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level08";
        public const string Profile = Root + "/Audio/Profiles/Level08_NguoiQuanSatGia.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<VerifyPad> pads = new List<VerifyPad>();

        [MenuItem("ECHO LAB/21 • Create Level 08")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 08.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level08-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Simulation block architecture").transform;
            props = new GameObject("02 • Signs, projections & lighting").transform;
            mechanisms = new GameObject("03 • Verification pads, gates & terminal").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            pads.Clear();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.24f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.03f, 0.05f); RenderSettings.fogDensity = 0.02f;
            RenderSettings.reflectionIntensity = 0.2f;
            BuildFootprint();
            BuildCreatureCell();
            var director = new GameObject("00 • Level 08 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelEightPuzzle>();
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

            BuildTraining(puzzle);
            // Control point 1: the real pad is on the LEFT; control point 2: the real pad is on the RIGHT.
            BuildControlPoint(0, 22f, leftIsReal: true);
            BuildControlPoint(1, 40f, leftIsReal: false);
            puzzle.pads = pads.ToArray();
            game.plateA = pads[0].plate; game.plateB = pads[1].plate;
            MakeDoor("Control gate 1", new Vector3(0, 0, 30), DoorRule.Verified, 0);
            MakeDoor("Control gate 2", new Vector3(0, 0, 48), DoorRule.Verified, 1);
            MakeDoor("Exit door", new Vector3(0, 0, 64), DoorRule.Access, 0);
            BuildMonitorRoom(puzzle);
            // One tag per possible Echo; they float above the live Echo actors.
            puzzle.echoTags = new TextMesh[3];
            for (int i = 0; i < 3; i++) puzzle.echoTags[i] = Sign("REC-AAA", new Vector3(0, -10, 0), 0, 1.15f, 0.26f, i == 0 ? cyan : i == 1 ? white : amber);
            BakeNavigation(game);
            var volume = new GameObject("Level 08 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level08Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level08Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level08Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level08-generation.txt", "PASS: Level 08 created independently; Levels 01-07 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level08Path + "\nTest room with a real Echo and a projection, two control points each with a real and a simulated pad, two verified gates, monitoring room with terminal.\n");
            Debug.Log("ECHO LAB: Level 08 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);      // test room, x -6..6, z 0..10
            Region(-1, 1, 5, 8);      // south corridor, z 10..16
            Region(-5, 5, 8, 14);     // control hall 1, x -10..10, z 16..28
            Region(-1, 1, 14, 17);    // passage to hall 2, z 28..34 (gate 1 at z=30)
            Region(-5, 5, 17, 23);    // control hall 2, z 34..46
            Region(-1, 1, 23, 26);    // passage to the monitoring room, z 46..52 (gate 2 at z=48)
            Region(-3, 3, 26, 31);    // monitoring room, x -6..6, z 52..62
            Region(-1, 1, 31, 34);    // exit passage, z 62..68 (door at z=64)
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

        private static void BuildCreatureCell()
        {
            var a = Box("Cell glass W", new Vector3(6f, 2.1f, 26f), new Vector3(0.08f, 3.8f, 4f), glass, architecture); a.layer = GlassLayer;
            var b = Box("Cell glass S", new Vector3(8f, 2.1f, 24f), new Vector3(4f, 3.8f, 0.08f), glass, architecture); b.layer = GlassLayer;
            Box("Cell frame W", new Vector3(6f, 0.1f, 26f), new Vector3(0.2f, 0.2f, 4f), metal, architecture, false);
            Box("Cell frame S", new Vector3(8f, 0.1f, 24f), new Vector3(4f, 0.2f, 0.2f), metal, architecture, false);
            LightAt(new Vector3(8f, 3f, 26f), new Color(1f, 0.08f, 0.04f), 1.9f, 6.5f);
            Sign("SPECIMEN 09 / THE OBSERVER (SIM)", new Vector3(5.9f, 3.3f, 26f), 270, 3.4f, 0.4f, red);
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static GameObject Figure(string name, Vector3 position, float yaw, Material palette, bool fake, bool watcher)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab");
            var figure = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            figure.name = name; figure.transform.SetParent(mechanisms);
            figure.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            figure.AddComponent<StaticEcho>().palette = palette;
            if (fake) { var projection = figure.AddComponent<FakeProjection>(); projection.watchPlayer = watcher; }
            return figure;
        }

        private static GameObject GlassBox(string name, Vector3 center, float width, float depth)
        {
            var root = new GameObject(name); root.transform.SetParent(architecture);
            foreach (var side in new[] { new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, -1), new Vector3(0, 0, 1) })
            {
                var pane = Box("Booth glass", center + new Vector3(side.x * width / 2, 1.5f, side.z * depth / 2),
                    new Vector3(side.x != 0 ? 0.06f : width, 3f, side.z != 0 ? 0.06f : depth), glass, root.transform);
                pane.layer = GlassLayer;
            }
            Box("Booth roof", center + new Vector3(0, 3.05f, 0), new Vector3(width + 0.1f, 0.1f, depth + 0.1f), dark, root.transform, false);
            return root;
        }

        private static void BuildTraining(LevelEightPuzzle puzzle)
        {
            Sign("SIMULATION BLOCK / TEST ROOM\nECHO DIVISION / LEVEL 08", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("LEFT: REAL ECHO  /  RIGHT: PROJECTION\nSCAN BOTH [E] BEFORE YOU ENTER", new Vector3(0, 3.3f, 9.84f), 0, 5.4f, 0.6f, amber);
            var scanners = new List<LoopInteractable>(); var screens = new List<TextMesh>(); var sensors = new List<Renderer>();
            foreach (int side in new[] { -1, 1 })
            {
                bool real = side < 0;
                var center = new Vector3(side * 4.4f, 0, 6.6f);
                GlassBox(real ? "Booth: real Echo" : "Booth: projection", center, 2.0f, 2.0f);
                Box("Demo plate", center + new Vector3(0, 0.03f, 0), new Vector3(1.4f, 0.05f, 1.4f), real ? plateActive : plateIdle, props, false);
                var figure = Figure(real ? "Demo real Echo" : "Demo projection (fake)", center + new Vector3(0, 0.06f, 0), side < 0 ? 90 : 270, Existing("Echo_Cyan"), !real, false);
                if (real)
                {
                    // Not parented to the figure: the figure's tint pass would otherwise recolour the tag's renderer too.
                    Sign("REC-DEMO", center + new Vector3(0, 2.4f, 0), 0, 1.15f, 0.26f, cyan);
                }
                var console = new GameObject(real ? "AUTH_SCANNER_REAL" : "AUTH_SCANNER_FAKE"); console.transform.SetParent(architecture);
                var p = new Vector3(side * 2.2f, 0, 6.6f); console.transform.position = p;
                Box("Scanner console", p + new Vector3(0, 0.55f, 0), new Vector3(0.8f, 1.1f, 1.5f), dark, console.transform);
                Box("Scanner glow", p + new Vector3(-side * 0.42f, 0.9f, 0), new Vector3(0.03f, 0.4f, 1.2f), cyan, props, false);
                var device = console.AddComponent<LoopInteractable>();
                device.deviceId = real ? "AUTH_SCANNER_REAL" : "AUTH_SCANNER_FAKE"; device.kind = DeviceKind.AuthScanner; device.relayIndex = real ? 0 : 1;
                device.displayName = "Máy quét thử";
                scanners.Add(device);
                screens.Add(Sign("SCANNER READY\nPRESS E", p + new Vector3(-side * 0.5f, 1.6f, 0), side < 0 ? 90 : 270, 1.6f, 0.45f, white));
                sensors.Add(console.GetComponentInChildren<Renderer>());
                LightAt(center + new Vector3(0, 2.6f, 0), real ? new Color(0.3f, 0.9f, 1f) : new Color(0.55f, 0.8f, 1f), 1.2f, 4f);
            }
            puzzle.scanners = scanners.ToArray(); puzzle.scannerScreens = screens.ToArray(); puzzle.demoSensors = sensors.ToArray();
            puzzle.sensorOn = plateActive; puzzle.sensorOff = plateIdle;
            // Authentication log console on the east wall of the test room.
            var logRoot = new GameObject("AUTH_LOG"); logRoot.transform.SetParent(architecture); logRoot.transform.position = new Vector3(5.5f, 1.1f, 2.4f);
            Box("Log console", new Vector3(5.5f, 0.7f, 2.4f), new Vector3(0.8f, 1.4f, 1.6f), dark, logRoot.transform);
            Box("Log screen", new Vector3(5.08f, 1.15f, 2.4f), new Vector3(0.03f, 0.55f, 1.2f), cyan, logRoot.transform, false);
            var log = logRoot.AddComponent<LoopInteractable>();
            log.deviceId = "AUTH_LOG"; log.kind = DeviceKind.AuthLog; log.displayName = "Nhật ký xác thực";
            puzzle.authLog = log;
            Sign("[E] AUTHENTICATION LOG", new Vector3(5.05f, 2.2f, 2.4f), 270, 2.4f, 0.2f, white);
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 6.5f);
            Fixture(new Vector3(0, 3.6f, 13), cyan, 6f);
        }

        /// <summary>A control hall: two pads on either side of the gate lane, one real (sensor, steady lamp, matching plaque) and one simulated (flickering lamp, near-miss plaque, a projection on it).</summary>
        private static void BuildControlPoint(int checkpoint, float z, bool leftIsReal)
        {
            float hallCentre = checkpoint == 0 ? 22f : 40f;
            Fixture(new Vector3(-6, 3.6f, hallCentre - 4), checkpoint == 0 ? cyan : amber, 5.6f);
            Fixture(new Vector3(6, 3.6f, hallCentre - 4), checkpoint == 0 ? cyan : amber, 5.6f);
            Fixture(new Vector3(0, 3.6f, hallCentre + 3), cyan, 5.6f);
            Sign("CONTROL POINT " + (checkpoint + 1) + "\nVERIFIED ECHO REQUIRED", new Vector3(0, 3.3f, checkpoint == 0 ? 27.8f : 45.8f), 180, 4.2f, 0.65f, amber);
            foreach (int side in new[] { -1, 1 })
            {
                bool real = (side < 0) == leftIsReal;
                var position = new Vector3(side * 6.5f, 0.02f, z);
                var palette = Existing(checkpoint == 0 ? (side < 0 ? "Echo_Lilac" : "Echo_Amber") : (side < 0 ? "Echo_Cyan" : "Echo_Lilac"));
                var root = new GameObject("Verification pad " + (checkpoint + 1) + (side < 0 ? "L" : "R") + (real ? " (real)" : " (simulated)"));
                root.transform.SetParent(mechanisms); root.transform.position = position;
                Box("Pad rim", position + Vector3.up * 0.03f, new Vector3(1.85f, 0.06f, 1.85f), metal, root.transform, false);
                var surface = Box("Pad contact", position + Vector3.up * 0.075f, new Vector3(1.65f, 0.04f, 1.65f), plateIdle, root.transform, false);
                var plate = root.AddComponent<LoopPlate>();
                plate.plateId = "P" + (checkpoint + 1) + (side < 0 ? "L" : "R"); plate.surface = surface.GetComponent<Renderer>(); plate.idleMaterial = plateIdle; plate.activeMaterial = plateActive;
                // The lamp column beside the pad: steady when real, stuttering when simulated.
                var lampPost = new Vector3(side * 6.5f, 0, z - 1.35f);
                Box("Lamp column", lampPost + new Vector3(0, 0.5f, 0), new Vector3(0.18f, 1f, 0.18f), dark, root.transform, false);
                var lamp = Box("Pad lamp", lampPost + new Vector3(0, 1.15f, 0), new Vector3(0.42f, 0.3f, 0.42f), cyan, root.transform, false);
                // The plaque stands behind the pad, facing the middle of the hall.
                var board = Box("Plaque board", new Vector3(side * 8.7f, 1.7f, z), new Vector3(0.12f, 1.1f, 2.7f), dark, root.transform, false);
                var plaque = Sign("AUTH PAD  " + (checkpoint + 1) + "\nREQUIRES  REC-AAA", new Vector3(side * 8.58f, 1.7f, z), side < 0 ? 270 : 90, 2.5f, 0.85f, real ? cyan : cyan);
                var pad = root.AddComponent<VerifyPad>();
                pad.plate = plate; pad.checkpoint = checkpoint; pad.isReal = real; pad.lamp = lamp.GetComponent<Renderer>();
                pad.lampIdle = cyan; pad.lampOk = green; pad.lampWrong = red; pad.lampOff = dark; pad.plaque = plaque;
                pads.Add(pad);
                LightAt(position + new Vector3(0, 0.5f, 0), real ? new Color(0.3f, 0.9f, 1f) : new Color(0.6f, 0.75f, 1f), 0.9f, 3.6f);
                if (!real) Figure("Projection on simulated pad " + (checkpoint + 1) + (side < 0 ? "L" : "R"), position + Vector3.up * 0.06f, side < 0 ? 90 : 270, palette, true, false);
            }
        }

        private static void BuildMonitorRoom(LevelEightPuzzle puzzle)
        {
            Fixture(new Vector3(0, 3.6f, 55), cyan, 6f);
            Fixture(new Vector3(0, 3.6f, 59), cyan, 6f);
            Sign("MONITORING ROOM\nPOWER-FEED DATA TERMINAL", new Vector3(0, 3.3f, 51.8f), 0, 4.4f, 0.65f, white);
            var p = new Vector3(0, 0, 60f);
            var root = new GameObject("VERIFY_TERMINAL"); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Terminal desk", p + new Vector3(0, 0.5f, 0), new Vector3(2.2f, 1f, 1f), dark, root.transform);
            Box("Terminal slope", p + new Vector3(0, 1.1f, 0.1f), new Vector3(2f, 0.25f, 0.7f), metal, root.transform, false);
            var lamp = Box("Terminal lamp", p + new Vector3(0, 1.27f, -0.12f), new Vector3(1.7f, 0.04f, 0.4f), red, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "VERIFY_TERMINAL"; device.kind = DeviceKind.VerifyTerminal; device.displayName = "Dữ liệu khu cấp nguồn";
            puzzle.terminal = device; puzzle.terminalLamp = lamp.GetComponent<Renderer>(); puzzle.okMat = green; puzzle.offMat = red;
            Sign("POWER-FEED DATA [E]", p + new Vector3(0, 0.6f, -0.54f), 0, 1.6f, 0.2f, cyan);
            // The projection that waits at the end of the room and turns to watch you.
            var watcher = Figure("Waiting projection", new Vector3(4.2f, 0.05f, 58.5f), 180, Existing("Echo_Lilac"), true, true);
            watcher.transform.localScale = Vector3.one;
            LightAt(new Vector3(4.2f, 2.5f, 58.5f), new Color(0.6f, 0.5f, 1f), 1.3f, 4.5f);
            Sign("SIM-OBSERVER: DO NOT APPROACH", new Vector3(4.2f, 3.3f, 61.8f), 180, 3.4f, 0.4f, red);
        }

        private static Light Fixture(Vector3 p, Material accent, float intensity)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            return LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.55f, 0.25f) : new Color(0.52f, 0.82f, 0.9f), intensity, 8.5f);
        }

        private static LoopDoor MakeDoor(string name, Vector3 p, DoorRule rule, int index)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Verified ? amber : green, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Verified ? amber : green, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.24f);
            var door = root.AddComponent<LoopDoor>(); door.rule = rule; door.chamberIndex = index;
            door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier;
            return door;
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/SimulationNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(8f, 0.05f, 26f), props);
            actor.name = "The Observer / specimen 09"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(8f, 0.05f, 26f));
            game.monster.patrolPoints = new[] { Marker("Cell 1", new Vector3(8f, 0, 24.9f)), Marker("Cell 2", new Vector3(9f, 0, 26f)), Marker("Cell 3", new Vector3(7.2f, 0, 27.1f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/SimulationAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.9f); color.contrast.Override(14); color.saturation.Override(-6);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.42f); bloom.threshold.Override(1.05f);
            profile.Add<Vignette>().intensity.Override(0.3f);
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
            profile.levelTitle = "Level 08 • Người quan sát giả";
            profile.roomTone = Clip("L08_RoomTone", true); profile.tensionBed = Clip("L08_Tension", true); profile.pursuitBed = Clip("L08_Pursuit", true);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.34f; profile.tensionVolume = 0.36f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level08/" + name + ".wav";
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
