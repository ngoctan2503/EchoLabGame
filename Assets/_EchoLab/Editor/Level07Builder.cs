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
    /// <summary>Builds Level 07, the flooding pump hall. Never touches Levels 01-06 or MainMenu assets.</summary>
    public static class Level07Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level07";
        public const string Profile = Root + "/Audio/Profiles/Level07_DuoiMucNuoc.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive, waterMaterial;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<Light> floodLights = new List<Light>();
        private static readonly List<Rect> padRects = new List<Rect>();

        [MenuItem("ECHO LAB/17 • Create Level 07")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 07.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level07-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Pump hall architecture").transform;
            props = new GameObject("02 • Pipes, gauges & lighting").transform;
            mechanisms = new GameObject("03 • Valves, pump & water").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            waterMaterial = WaterMaterial();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            floodLights.Clear(); padRects.Clear();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.13f, 0.17f, 0.2f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.04f, 0.05f); RenderSettings.fogDensity = 0.024f;
            RenderSettings.reflectionIntensity = 0.2f;
            BuildFootprint();
            BuildCreatureCell();
            var director = new GameObject("00 • Level 07 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelSevenPuzzle>();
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

            puzzle.okMat = green; puzzle.warnMat = amber; puzzle.badMat = red; puzzle.offMat = dark;
            puzzle.valve1 = Plate("1", new Vector3(-28f, 0.02f, 21f));
            puzzle.valve2 = Plate("2", new Vector3(28f, 0.02f, 21f));
            game.plateA = puzzle.valve1; game.plateB = puzzle.valve2;
            DressTraining(puzzle);
            DressHall(puzzle);
            DressValveRooms();
            BuildPartRoom(puzzle);
            BuildPump(puzzle);
            BuildGauge(puzzle);
            BuildWater(puzzle);
            BuildMarks(puzzle);
            for (int i = 0; i < 4; i++) { var pad = new Vector2(i % 2 == 0 ? -9.5f : 9.5f, i < 2 ? 26f : 40f); SafePad(pad, i % 2 == 0 ? 1 : -1); }
            puzzle.safePads = padRects.ToArray();
            puzzle.floodLights = floodLights.ToArray();
            puzzle.overheadPath = new[] { new Vector3(-11f, 5f, 34f), new Vector3(11f, 5f, 34f) };
            MakeDoor("Simulation block door", new Vector3(0, 0, 51));
            BakeNavigation(game);
            var volume = new GameObject("Level 07 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level07Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level07Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level07Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level07-generation.txt", "PASS: Level 07 created independently; Levels 01-06 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level07Path + "\nTraining room, flooding pump hall with gauge, water marks and raised safe pads, two valve rooms, rotor storage, pump and door, caged creature.\n");
            Debug.Log("ECHO LAB: Level 07 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);        // training room, x -6..6, z 0..10
            Region(-1, 1, 5, 8);        // south corridor, z 10..16
            Region(-7, 7, 8, 24);       // pump hall, x -14..14, z 16..48
            Region(-12, -7, 10, 12);    // west corridor
            Region(-16, -12, 8, 13);    // valve room 1, x -32..-24, z 16..26
            Region(7, 12, 10, 12);      // east corridor (south)
            Region(12, 16, 8, 13);      // valve room 2, x 24..32, z 16..26
            Region(7, 12, 19, 21);      // east corridor (north), x 14..24, z 38..42
            Region(12, 16, 17, 22);     // rotor storage, x 24..32, z 34..44
            Region(-1, 1, 24, 27);      // north passage, z 48..54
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
            var a = Box("Cell glass W", new Vector3(10f, 2.1f, 46f), new Vector3(0.08f, 3.8f, 4f), glass, architecture); a.layer = GlassLayer;
            var b = Box("Cell glass S", new Vector3(12f, 2.1f, 44f), new Vector3(4f, 3.8f, 0.08f), glass, architecture); b.layer = GlassLayer;
            Box("Cell frame W", new Vector3(10f, 0.1f, 46f), new Vector3(0.2f, 0.2f, 4f), metal, architecture, false);
            Box("Cell frame S", new Vector3(12f, 0.1f, 44f), new Vector3(4f, 0.2f, 0.2f), metal, architecture, false);
            LightAt(new Vector3(12f, 3f, 46f), new Color(1f, 0.08f, 0.04f), 1.9f, 6.5f);
            Sign("SPECIMEN 08 / WATER-WALKER", new Vector3(9.9f, 3.3f, 46f), 90, 3.2f, 0.4f, red);
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void DressTraining(LevelSevenPuzzle puzzle)
        {
            Sign("PUMP STATION ANNEX\nECHO DIVISION / LEVEL 07", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("TRAINING AREA / SAFE\nVALVE AND PRESSURE PRACTICE", new Vector3(3.6f, 3.3f, 9.84f), 0, 4.8f, 0.6f, amber);
            Box("Training gauge housing", new Vector3(-4f, 2.5f, 9.88f), new Vector3(3.8f, 1.6f, 0.14f), dark, props, false);
            puzzle.trainingText = Sign("TRAINING GAUGE\nVALVE 1 CLOSED   VALVE 2 CLOSED\nPRESSURE 85  UNSAFE", new Vector3(-4f, 2.5f, 9.78f), 0, 3.5f, 1.3f, cyan);
            for (int i = 0; i < 2; i++)
            {
                var p = new Vector3(-5.45f, 0, 2.6f + i * 3.2f);
                var root = new GameObject("TRAINING_VALVE_" + (i + 1)); root.transform.SetParent(architecture); root.transform.position = p;
                Box("Training valve pedestal", p + new Vector3(0, 0.55f, 0), new Vector3(0.6f, 1.1f, 1.0f), dark, root.transform);
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder); wheel.name = "Valve wheel";
                wheel.transform.SetParent(root.transform); wheel.transform.position = p + new Vector3(0.45f, 1.1f, 0); wheel.transform.rotation = Quaternion.Euler(0, 0, 90);
                wheel.transform.localScale = new Vector3(0.7f, 0.06f, 0.7f); wheel.GetComponent<Renderer>().sharedMaterial = amber; Object.DestroyImmediate(wheel.GetComponent<Collider>());
                var device = root.AddComponent<LoopInteractable>();
                device.deviceId = "TRAINING_VALVE_" + (i + 1); device.kind = DeviceKind.TrainingValve; device.relayIndex = i; device.displayName = "Van thử " + (i + 1);
                Sign("VALVE " + (i + 1), p + new Vector3(0.32f, 1.7f, 0), 90, 1.0f, 0.2f, white);
            }
            var guide = new GameObject("PUMP_GUIDE"); guide.transform.SetParent(architecture); guide.transform.position = new Vector3(5.5f, 1.1f, 5f);
            Box("Journal console", new Vector3(5.5f, 0.7f, 5f), new Vector3(0.8f, 1.4f, 1.6f), dark, guide.transform);
            Box("Journal screen", new Vector3(5.08f, 1.15f, 5f), new Vector3(0.03f, 0.55f, 1.2f), cyan, guide.transform, false);
            var journal = guide.AddComponent<LoopInteractable>();
            journal.deviceId = "PUMP_GUIDE"; journal.kind = DeviceKind.Journal; journal.displayName = "Nhật ký trạm bơm";
            journal.content = "Nhật ký kỹ sư / 04:09\n\nĐường ống chính đã vỡ và máy bơm mất rotor. Mỗi van được giữ giảm 22 đơn vị áp suất: một mình van nào cũng không đủ, phải giữ cả hai để kim nằm trong vùng an toàn 30–60.\n\n"
                + "Hai van nằm ở hai phòng xa nhau; bạn cần hai bản sao đứng yên trên hai bệ. Rotor nằm trong kho linh kiện phía đông. Chỉ người thật mang và lắp được. Lắp rồi mới khởi động, và cả hai lần đều cần áp suất an toàn.\n\n"
                + "Nước dâng theo vạch: vạch 1 ở giây 40, vạch 2 ở giây 60 (đèn tắt), vạch 3 ở giây 75. Ở vạch 3 chỉ có các bệ vàng là khô. Có thứ gì đó đang đi trên đường ống phía trên; đừng nhìn lên.";
            Sign("[E] PUMP LOG", new Vector3(5.05f, 2.2f, 5f), 270, 1.6f, 0.2f, white);
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 7f, false);
            Fixture(new Vector3(0, 3.6f, 13), cyan, 6f, false);
        }

        private static void DressHall(LevelSevenPuzzle puzzle)
        {
            for (int x = -8; x <= 8; x += 8)
                for (int z = 20; z <= 44; z += 8) Fixture(new Vector3(x, 3.6f, z), (x + z) % 3 == 0 ? amber : cyan, 5.4f, true);
            // Overhead pipes: the creature "walks" along these.
            for (int z = 22; z <= 46; z += 6)
            {
                var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pipe.name = "Overhead pipe";
                pipe.transform.SetParent(props); pipe.transform.position = new Vector3(0, 3.75f, z); pipe.transform.rotation = Quaternion.Euler(0, 0, 90);
                pipe.transform.localScale = new Vector3(0.22f, 13.5f, 0.22f); pipe.GetComponent<Renderer>().sharedMaterial = metal; Object.DestroyImmediate(pipe.GetComponent<Collider>());
            }
            var burst = Box("Burst pipe stub", new Vector3(-12.8f, 2.2f, 40f), new Vector3(0.5f, 0.5f, 0.9f), metal, architecture, false);
            LightAt(new Vector3(-12f, 1.6f, 40f), new Color(0.2f, 0.6f, 1f), 1.6f, 4.6f);
            Sign("BURST PIPE / LEVEL 1 FLOOD", new Vector3(-13.8f, 2.8f, 40f), 270, 3f, 0.4f, red);
            Sign("PUMP STATION / HALL FLOODS ON A CLOCK\nRAISED YELLOW PADS STAY DRY", new Vector3(0, 3.3f, 16.2f), 0, 6.4f, 0.65f, amber);
            Sign("SIMULATION BLOCK  >", new Vector3(0, 3.3f, 47.75f), 0, 3.4f, 0.4f, green);
            Sign("DECK ABOVE: MAINTENANCE PIPEWORK", new Vector3(0, 3.55f, 30f), 0, 5.4f, 0.3f, white);
            Fit("Environment/Props/PF_HospitalCabinet01", new Vector3(-13.1f, 0, 30f), 2.1f, 90);
            Fit("Environment/Props/PF_HospitalIVBagHolder", new Vector3(13.2f, 0, 22f), 1.8f, 270);
        }

        private static void DressValveRooms()
        {
            foreach (int side in new[] { -1, 1 })
            {
                float center = side * 28f;
                var accent = side < 0 ? cyan : amber;
                Fixture(new Vector3(center, 3.6f, 21f), accent, 8f, false);
                Fixture(new Vector3(side * 19f, 3.6f, 22f), accent, 6f, false);
                Box("Valve console", new Vector3(side * 31.4f, 0.6f, 21f), new Vector3(1f, 1.2f, 3f), dark, architecture);
                Box("Valve console glow", new Vector3(side * 30.88f, 1.0f, 21f), new Vector3(0.03f, 0.5f, 2.6f), accent, props, false);
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder); wheel.name = "Valve wheel";
                wheel.transform.SetParent(props); wheel.transform.position = new Vector3(side * 30.7f, 1.7f, 21f); wheel.transform.rotation = Quaternion.Euler(0, 0, 90);
                wheel.transform.localScale = new Vector3(1.1f, 0.09f, 1.1f); wheel.GetComponent<Renderer>().sharedMaterial = accent; Object.DestroyImmediate(wheel.GetComponent<Collider>());
                Sign("VALVE " + (side < 0 ? "1" : "2") + "\nSTAND ON THE PAD TO HOLD IT", new Vector3(side * 30.85f, 2.9f, 21f), side < 0 ? 270 : 90, 4.4f, 0.7f, accent == cyan ? cyan : amber);
                Fit("Environment/Props/PF_HospitalCabinet0" + (side < 0 ? "1" : "3"), new Vector3(side * 25.5f, 0, 17.5f), 2.1f, side < 0 ? 90 : 270);
                LightAt(new Vector3(center, 0.5f, 21f), side < 0 ? new Color(0.3f, 0.9f, 1f) : new Color(1f, 0.6f, 0.2f), 1.2f, 4.5f);
            }
        }

        private static void BuildPartRoom(LevelSevenPuzzle puzzle)
        {
            Fixture(new Vector3(28f, 3.6f, 39f), white, 7f, false);
            Fixture(new Vector3(19f, 3.6f, 40f), amber, 5f, false);
            Box("Parts shelf", new Vector3(29.6f, 0.45f, 39f), new Vector3(1.4f, 0.9f, 2.4f), metal, architecture);
            var part = Box("Pump rotor", new Vector3(29.6f, 1.2f, 39f), new Vector3(0.6f, 0.6f, 0.6f), cyan, mechanisms);
            var glow = new GameObject("Rotor glow"); glow.transform.SetParent(part.transform, false);
            var light = glow.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(0.4f, 0.9f, 1f); light.range = 3.5f; light.intensity = 1.5f; light.shadows = LightShadows.None;
            var device = part.AddComponent<LoopInteractable>();
            device.deviceId = "PUMP_ROTOR"; device.kind = DeviceKind.PumpPart; device.displayName = "Rotor máy bơm";
            puzzle.part = device;
            Sign("ROTOR STORAGE\nONLY THE LIVE PLAYER CAN CARRY PARTS", new Vector3(31.85f, 2.8f, 39f), 90, 4.4f, 0.7f, white);
            Fit("Environment/Props/PF_HospitalCabinet02", new Vector3(26f, 0, 36f), 2.1f, 0);
        }

        private static void BuildPump(LevelSevenPuzzle puzzle)
        {
            var p = new Vector3(0, 0, 45f);
            var bay = new GameObject("PUMP_BAY"); bay.transform.SetParent(architecture); bay.transform.position = p;
            Box("Pump base", p + new Vector3(0, 0.25f, 0), new Vector3(3.8f, 0.5f, 2.4f), dark, bay.transform);
            Box("Pump casing", p + new Vector3(0, 1.15f, 0.2f), new Vector3(2.4f, 1.3f, 1.4f), metal, bay.transform);
            var pivot = new GameObject("Pump rotor pivot"); pivot.transform.SetParent(props); pivot.transform.position = p + new Vector3(0, 1.3f, -0.62f);
            var rotor = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rotor.name = "Pump rotor wheel";
            rotor.transform.SetParent(pivot.transform, false); rotor.transform.localRotation = Quaternion.Euler(90, 0, 0); rotor.transform.localScale = new Vector3(0.9f, 0.08f, 0.9f);
            rotor.GetComponent<Renderer>().sharedMaterial = cyan; Object.DestroyImmediate(rotor.GetComponent<Collider>());
            for (int i = 0; i < 4; i++) Box("Rotor blade", p + new Vector3(0, 1.3f, -0.64f), new Vector3(0.9f, 0.1f, 0.04f), white, pivot.transform, false).transform.localRotation = Quaternion.Euler(0, 0, i * 45);
            var device = bay.AddComponent<LoopInteractable>();
            device.deviceId = "PUMP_BAY"; device.kind = DeviceKind.PumpBay; device.displayName = "Máy bơm";
            puzzle.bay = device; puzzle.pumpRotor = pivot.transform;
            Sign("BROKEN PUMP\nINSTALL ROTOR HERE [E]", p + new Vector3(0, 2.4f, -0.7f), 0, 3f, 0.55f, amber);
            var start = new GameObject("PUMP_START"); start.transform.SetParent(architecture); start.transform.position = new Vector3(4.2f, 0, 45f);
            Box("Start console", new Vector3(4.2f, 0.6f, 45f), new Vector3(1.2f, 1.2f, 0.9f), dark, start.transform);
            var lamp = Box("Pump status lamp", new Vector3(4.2f, 1.3f, 44.55f), new Vector3(0.9f, 0.14f, 0.05f), dark, start.transform, false);
            var startDevice = start.AddComponent<LoopInteractable>();
            startDevice.deviceId = "PUMP_START"; startDevice.kind = DeviceKind.PumpStart; startDevice.displayName = "Khởi động máy bơm";
            puzzle.startConsole = startDevice; puzzle.pumpLamp = lamp.GetComponent<Renderer>();
            Sign("START PUMP [E]", new Vector3(4.2f, 1.6f, 44.52f), 0, 1.4f, 0.22f, white);
        }

        private static void BuildGauge(LevelSevenPuzzle puzzle)
        {
            // A large, readable gauge on the north wall: bar (0-100), a green safe band (30-60) and a number.
            Box("Gauge housing", new Vector3(-7f, 2.7f, 47.9f), new Vector3(8.6f, 2.1f, 0.14f), dark, props, false);
            Box("Gauge rail", new Vector3(-7f, 2.35f, 47.78f), new Vector3(8.2f, 0.62f, 0.04f), metal, props, false);
            Box("Safe band", new Vector3(-11f + 8f * 0.45f, 2.35f, 47.74f), new Vector3(8f * 0.30f, 0.62f, 0.03f), green, props, false);
            var bar = Box("Gauge bar", new Vector3(-7f, 2.35f, 47.7f), new Vector3(8f, 0.36f, 0.04f), red, props, false);
            puzzle.gaugeBar = bar.transform; puzzle.gaugeBarRenderer = bar.GetComponent<Renderer>();
            puzzle.gaugeText = Sign("PRESSURE 85\nSAFE 30-60", new Vector3(-7f, 3.2f, 47.7f), 0, 4.2f, 0.7f, white);
            Sign("0", new Vector3(-11f, 1.85f, 47.7f), 0, 0.4f, 0.22f, white);
            Sign("100", new Vector3(-3f, 1.85f, 47.7f), 0, 0.7f, 0.22f, white);
            puzzle.levelText = Sign("WATER MARK 0", new Vector3(7f, 3.2f, 47.7f), 0, 3.6f, 0.5f, cyan);
        }

        private static void BuildWater(LevelSevenPuzzle puzzle)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name = "Flood water";
            quad.transform.SetParent(mechanisms); quad.transform.position = new Vector3(0, 0, 32f); quad.transform.rotation = Quaternion.Euler(90, 0, 0);
            quad.transform.localScale = new Vector3(27.6f, 31.6f, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = waterMaterial; quad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.SetActive(false);
            puzzle.water = quad.transform; puzzle.waterRenderer = quad.GetComponent<Renderer>();
        }

        /// <summary>Tall pillars with three coloured water marks (1, 2, 3) readable from anywhere in the hall.</summary>
        private static void BuildMarks(LevelSevenPuzzle puzzle)
        {
            float[] heights = { 0.3f, 0.8f, 1.5f };
            Material[] colours = { cyan, amber, red };
            foreach (var spot in new[] { new Vector2(13.35f, 18.4f), new Vector2(-13.35f, 18.4f), new Vector2(13.35f, 45.5f), new Vector2(-13.35f, 45.5f) })
            {
                int dir = spot.x > 0 ? -1 : 1;
                Box("Gauge pole", new Vector3(spot.x, 2f, spot.y), new Vector3(0.3f, 4f, 0.3f), white, props, false);
                for (int i = 0; i < 3; i++)
                {
                    Box("Water mark " + (i + 1), new Vector3(spot.x + dir * 0.2f, heights[i], spot.y), new Vector3(0.5f, 0.07f, 0.34f), colours[i], props, false);
                    Sign((i + 1).ToString(), new Vector3(spot.x + dir * 0.55f, heights[i] + 0.2f, spot.y), dir > 0 ? 270 : 90, 0.32f, 0.32f, colours[i]);
                }
            }
        }

        /// <summary>A raised, dry standing pad with a staircase (5 steps of 0.25 m) toward the hall centre.</summary>
        private static void SafePad(Vector2 center, int stairDir)
        {
            var top = Box("Safe pad", new Vector3(center.x, 0.625f, center.y), new Vector3(2.4f, 1.25f, 2.4f), metal, architecture);
            for (int step = 0; step < 4; step++)
            {
                float height = 1.0f - step * 0.25f;
                float x = center.x + stairDir * (1.2f + 0.25f + step * 0.5f);
                Box("Pad step", new Vector3(x, height / 2f, center.y), new Vector3(0.5f, height, 1.6f), metal, architecture);
            }
            foreach (var edge in new[] { new Vector3(0, 0, 1.15f), new Vector3(0, 0, -1.15f) })
                Box("Pad edge strip", new Vector3(center.x, 1.265f, center.y + edge.z), new Vector3(2.4f, 0.03f, 0.1f), amber, props, false);
            foreach (var edge in new[] { -1.15f, 1.15f })
                Box("Pad edge strip", new Vector3(center.x + edge, 1.265f, center.y), new Vector3(0.1f, 0.03f, 2.4f), amber, props, false);
            var label = Sign("SAFE", new Vector3(center.x, 1.29f, center.y), 0, 1.4f, 0.5f, amber);
            label.transform.rotation = Quaternion.Euler(90, stairDir > 0 ? 270 : 90, 0);
            LightAt(new Vector3(center.x, 2.2f, center.y), new Color(1f, 0.8f, 0.3f), 1.2f, 4f);
            padRects.Add(new Rect(center.x - 1.2f, center.y - 1.2f, 2.4f, 2.4f));
        }

        private static Light Fixture(Vector3 p, Material accent, float intensity, bool flood)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            var light = LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.55f, 0.25f) : new Color(0.52f, 0.82f, 0.86f), intensity, 8.5f);
            if (flood) floodLights.Add(light);
            return light;
        }

        private static LoopPlate Plate(string id, Vector3 position)
        {
            var root = new GameObject("Valve pad " + id);
            root.transform.position = position;
            root.transform.SetParent(mechanisms);
            Box("Pad rim", position + Vector3.up * 0.03f, new Vector3(1.85f, 0.06f, 1.85f), metal, root.transform, false);
            var surface = Box("Pad contact", position + Vector3.up * 0.075f, new Vector3(1.65f, 0.04f, 1.65f), plateIdle, root.transform, false);
            for (int side = -1; side <= 1; side += 2)
                Box("Contact strip", position + new Vector3(side * 0.85f, 0.07f, 0), new Vector3(0.045f, 0.025f, 1.7f), cyan, root.transform, false);
            var label = Sign(id, position + new Vector3(0, 0.105f, 0), 0, 0.9f, 0.9f, white);
            label.transform.rotation = Quaternion.Euler(90, 0, 0);
            var plate = root.AddComponent<LoopPlate>();
            plate.plateId = id; plate.surface = surface.GetComponent<Renderer>(); plate.idleMaterial = plateIdle; plate.activeMaterial = plateActive;
            return plate;
        }

        private static LoopDoor MakeDoor(string name, Vector3 p)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), green, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), green, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.24f);
            var door = root.AddComponent<LoopDoor>(); door.rule = DoorRule.Access;
            door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier;
            return door;
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/PumpNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(12f, 0.05f, 46f), props);
            actor.name = "The Walker / specimen 08"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(12f, 0.05f, 46f));
            game.monster.patrolPoints = new[] { Marker("Cell 1", new Vector3(12f, 0, 44.9f)), Marker("Cell 2", new Vector3(12.9f, 0, 46f)), Marker("Cell 3", new Vector3(11.3f, 0, 47.1f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/PumpAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.9f); color.contrast.Override(14); color.saturation.Override(-8);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.4f); bloom.threshold.Override(1.05f);
            profile.Add<Vignette>().intensity.Override(0.32f);
            profile.Add<FilmGrain>().intensity.Override(0.14f);
            AssetDatabase.CreateAsset(profile, path);
            foreach (var item in profile.components) AssetDatabase.AddObjectToAsset(item, profile);
            return profile;
        }

        private static Material WaterMaterial()
        {
            string path = Art + "/FloodWater.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = material == null;
            if (create) material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Level07 flood water" };
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", 0);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            // Brighter, slightly self-lit water so the rising level is easy to read in a dark hall.
            material.SetColor("_BaseColor", new Color(0.16f, 0.5f, 0.68f, 0.6f));
            material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", new Color(0.02f, 0.2f, 0.3f));
            material.SetFloat("_Smoothness", 0.96f); material.SetFloat("_Metallic", 0.1f);
            if (create) AssetDatabase.CreateAsset(material, path); else EditorUtility.SetDirty(material);
            return material;
        }

        private static HorrorAudioProfile AudioProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Profile);
            bool create = profile == null;
            if (create) profile = ScriptableObject.CreateInstance<HorrorAudioProfile>();
            var first = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            var second = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level02Builder.Profile);
            profile.levelTitle = "Level 07 • Dưới mực nước";
            profile.roomTone = Clip("L07_RoomTone", true); profile.tensionBed = Clip("L07_Tension", true); profile.pursuitBed = Clip("L07_Pursuit", true);
            profile.waterLoop = Clip("L07_WaterLoop", true); profile.pumpLoop = Clip("L07_PumpLoop", true);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.34f; profile.tensionVolume = 0.36f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level07/" + name + ".wav";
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
            var item = new GameObject("Pump hall practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
