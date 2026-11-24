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
    /// <summary>Builds Level 05, the control center with three data screens and two decoder stations. Never touches Levels 01-04.</summary>
    public static class Level05Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level05";
        public const string Profile = Root + "/Audio/Profiles/Level05_NhungConSoBiCheGiau.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();

        [MenuItem("ECHO LAB/13 • Create Level 05")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 05.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level05-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Control center architecture").transform;
            props = new GameObject("02 • Screens, cameras & lighting").transform;
            mechanisms = new GameObject("03 • Decoder stations & computer").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.21f, 0.24f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.04f); RenderSettings.fogDensity = 0.016f;
            RenderSettings.reflectionIntensity = 0.22f;
            BuildFootprint();
            BuildCreatureCell();
            var director = new GameObject("00 • Level 05 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelFivePuzzle>();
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

            puzzle.station1 = Plate("1", new Vector3(-26f, 0.02f, 23f));
            puzzle.station2 = Plate("2", new Vector3(26f, 0.02f, 23f));
            game.plateA = puzzle.station1; game.plateB = puzzle.station2;
            DressBriefing();
            DressHub(puzzle);
            DressDecoderRooms();
            BuildTerminal(puzzle);
            MakeDoor("Optics lab door", new Vector3(0, 0, 34));
            BuildCameras();
            var figure = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab");
            var replay = (GameObject)PrefabUtility.InstantiatePrefab(figure);
            replay.name = "Replay figure behind the player";
            replay.transform.SetParent(mechanisms);
            replay.transform.SetPositionAndRotation(new Vector3(0, 0.05f, 18f), Quaternion.Euler(0, 0, 0));
            replay.AddComponent<StaticEcho>().palette = Existing("Echo_Cyan");
            LightAt(new Vector3(0, 2.4f, 18.5f), new Color(0.3f, 0.9f, 1f), 1.3f, 4.6f).transform.SetParent(replay.transform, true);
            replay.SetActive(false);
            puzzle.replayFigure = replay;
            BakeNavigation(game);
            var volume = new GameObject("Level 05 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level05Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level05Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level05Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level05-generation.txt", "PASS: Level 05 created independently; Levels 01-04 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level05Path + "\nDocument room with example, control hub with three screens and keypad computer, two far decoder rooms, caged creature, cameras.\n");
            Debug.Log("ECHO LAB: Level 05 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);       // document room, x -6..6, z 0..10
            Region(-1, 1, 5, 8);       // south corridor, z 10..16
            Region(-5, 5, 8, 16);      // control hub, x -10..10, z 16..32
            Region(-11, -5, 11, 13);   // west corridor, x -22..-10, z 22..26
            Region(-15, -11, 9, 14);   // decoder room 1, x -30..-22, z 18..28
            Region(5, 11, 11, 13);     // east corridor, x 10..22
            Region(11, 15, 9, 14);     // decoder room 2, x 22..30
            Region(-7, -5, 14, 16);    // specimen cell, x -14..-10, z 28..32 (glass-fronted onto the hub)
            Region(-1, 1, 16, 19);     // north passage to the optics lab, z 32..38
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

        /// <summary>The creature's cell is closed off by a glass wall in the hub's west side and is not connected by any walkable route.</summary>
        private static void BuildCreatureCell()
        {
            Box("Cell sill", new Vector3(-10f, 0.45f, 30f), new Vector3(0.3f, 0.9f, 4f), wall, architecture);
            Box("Cell lintel", new Vector3(-10f, 3.65f, 30f), new Vector3(0.3f, 0.7f, 4f), wall, architecture);
            var pane = Box("Cell glass", new Vector3(-10f, 2.1f, 30f), new Vector3(0.08f, 2.5f, 4f), glass, architecture);
            pane.layer = GlassLayer;
            for (int i = 0; i <= 2; i++) Box("Glass frame", new Vector3(-10f, 2.1f, 28f + i * 2f), new Vector3(0.14f, 2.5f, 0.08f), metal, architecture, false);
            LightAt(new Vector3(-12f, 3f, 30f), new Color(1f, 0.08f, 0.04f), 1.9f, 6.5f);
            Sign("SPECIMEN 06 / OBSERVED", new Vector3(-9.75f, 3.35f, 30f), 270, 3.2f, 0.4f, red);
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void DressBriefing()
        {
            Sign("CONTROL CENTER ARCHIVE\nECHO DIVISION / LEVEL 05", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            // Example board on the east wall (readers look east).
            Box("Example board", new Vector3(5.88f, 2.2f, 5f), new Vector3(0.1f, 2.6f, 6.4f), dark, props, false);
            Box("Example board frame", new Vector3(5.82f, 2.2f, 5f), new Vector3(0.04f, 2.7f, 6.5f), cyan, props, false);
            Sign("VÍ DỤ GIẢI MÃ", new Vector3(5.74f, 3.2f, 5f), 270, 3.2f, 0.4f, cyan);
            Sign("MÀN 1  A:3  B:8  C:1  D:6  E:5  F:2\nMÀN 2  ĐỌC: D > C > A > F > B > E\nMÀN 3  LỖI: C  E  (BỎ QUA)\nĐỌC D C A F B E, BỎ C VÀ E\nD=6  A=3  F=2  B=8   ->   MÃ 6328",
                new Vector3(5.74f, 2.15f, 5f), 270, 5.9f, 1.55f, white);
            // Journal console on the west wall.
            var root = new GameObject("DECODE_GUIDE"); root.transform.SetParent(architecture); root.transform.position = new Vector3(-5.5f, 1.1f, 5f);
            Box("Journal console", new Vector3(-5.5f, 0.7f, 5f), new Vector3(0.8f, 1.4f, 1.6f), dark, root.transform);
            Box("Journal screen", new Vector3(-5.08f, 1.15f, 5f), new Vector3(0.03f, 0.55f, 1.2f), cyan, root.transform, false);
            var journal = root.AddComponent<LoopInteractable>();
            journal.deviceId = "DECODE_GUIDE"; journal.kind = DeviceKind.Journal; journal.displayName = "Nhật ký giải mã trung tâm điều khiển";
            journal.content = "Nhật ký kỹ sư / 21:44\n\nBa màn hình trong trung tâm điều khiển chỉ hiện đủ khi hai trạm giải mã ở phòng tây và phòng đông cùng được giữ. Chúng nằm quá xa nhau để một người giữ cả hai.\n\n"
                + "Màn 1 liệt kê sáu chữ số, mỗi số có một chữ cái. Màn 2 cho thứ tự đọc các chữ cái. Màn 3 liệt kê những chữ cái bị lỗi: bỏ chúng đi. Còn lại bốn chữ số theo thứ tự đọc. Đó là mã.\n\n"
                + "Ví dụ: A:3 B:8 C:1 D:6 E:5 F:2, đọc D C A F B E, lỗi C và E. Mã là 6 3 2 8.\n\nCamera trong khu này cứ quay theo người đi qua. Tôi đã ngừng nhìn lại chúng.";
            Sign("[E] DECODING LOG", new Vector3(-5.05f, 2.2f, 5f), 90, 1.6f, 0.2f, white);
            Sign("PRACTICE ROOM\nREAD THE EXAMPLE FIRST", new Vector3(0, 3.35f, 9.84f), 0, 4.6f, 0.6f, amber);
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 7f);
            Fixture(new Vector3(0, 3.6f, 13), cyan, 6f);
        }

        private static void DressHub(LevelFivePuzzle puzzle)
        {
            // Representative widest texts: the signs are scaled once at build time; the puzzle swaps the real text at runtime.
            string[] sizing = { "MẤT TÍN HIỆU  /  TRẠM 1\nA:0     B:0     C:0\nD:0     E:0     F:0",
                "MÀN 2  /  THỨ TỰ ĐỌC\nA  >  B  >  C  >  D  >  E  >  F", "MÀN 3  /  DỮ LIỆU LỖI, BỎ QUA\nA   B   C" };
            var lights = new List<Light>();
            for (int i = 0; i < 3; i++)
            {
                float x = -6f + i * 6f;
                Box("Data screen housing", new Vector3(x, 2.5f, 31.88f), new Vector3(4.6f, 2.1f, 0.16f), dark, props, false);
                Box("Data screen frame", new Vector3(x, 2.5f, 31.78f), new Vector3(4.4f, 1.9f, 0.04f), cyan, props, false);
                Box("Data screen panel", new Vector3(x, 2.5f, 31.74f), new Vector3(4.2f, 1.7f, 0.03f), dark, props, false);
                var label = Sign(sizing[i], new Vector3(x, 2.5f, 31.68f), 0, 3.8f, 1.35f, cyan);
                if (i == 0) puzzle.digitsScreen = label; else if (i == 1) puzzle.orderScreen = label; else puzzle.faultScreen = label;
                lights.Add(LightAt(new Vector3(x, 2.4f, 30.6f), new Color(0.4f, 0.9f, 1f), 0.5f, 5.5f));
            }
            puzzle.screenLights = lights.ToArray();
            Sign("SCREEN 1: DIGITS  /  SCREEN 2: READ ORDER  /  SCREEN 3: FAULTS TO SKIP", new Vector3(0, 3.7f, 31.7f), 0, 10f, 0.3f, white);
            for (int x = -8; x <= 8; x += 8)
                for (int z = 19; z <= 29; z += 5) Fixture(new Vector3(x, 3.6f, z), (x + z) % 3 == 0 ? amber : cyan, 5.8f);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Server rack", new Vector3(side * 9.2f, 1.2f, 20f), new Vector3(1f, 2.4f, 2.4f), metal, architecture);
                Box("Server rack lights", new Vector3(side * 8.68f, 1.5f, 20f), new Vector3(0.03f, 0.1f, 2f), cyan, props, false);
                Box("Server rack", new Vector3(side * 9.2f, 1.2f, 26f), new Vector3(1f, 2.4f, 2.4f), metal, architecture);
                Box("Server rack lights", new Vector3(side * 8.68f, 1.5f, 26f), new Vector3(0.03f, 0.1f, 2f), amber, props, false);
            }
            Box("Hub floor mat", new Vector3(0, 0.012f, 24f), new Vector3(8f, 0.02f, 12f), dark, props, false);
            Sign("CENTRAL COMPUTER\nBOTH DECODERS MUST BE ACTIVE", new Vector3(0, 3.1f, 16.2f), 0, 5.6f, 0.65f, amber);
            Sign("DECODER 1  <  WEST", new Vector3(-9.85f, 2.8f, 24f), 90, 3.2f, 0.4f, cyan);
            Sign("EAST  >  DECODER 2", new Vector3(9.85f, 2.8f, 24f), 270, 3.2f, 0.4f, cyan);
        }

        private static void DressDecoderRooms()
        {
            foreach (int side in new[] { -1, 1 })
            {
                float center = side * 26f;
                Fixture(new Vector3(center, 3.6f, 23f), side < 0 ? cyan : amber, 8f);
                Fixture(new Vector3(side * 16f, 3.6f, 24f), side < 0 ? cyan : amber, 6f);
                Box("Decoder console", new Vector3(side * 29.4f, 0.6f, 23f), new Vector3(1f, 1.2f, 3f), dark, architecture);
                Box("Decoder console glow", new Vector3(side * 28.88f, 1.0f, 23f), new Vector3(0.03f, 0.5f, 2.6f), side < 0 ? cyan : amber, props, false);
                Sign("DECODER " + (side < 0 ? "1" : "2") + "\nSTAND ON THE PAD TO AUTHENTICATE", new Vector3(side * 28.85f, 2.6f, 23f), side < 0 ? 270 : 90, 4.2f, 0.7f, white);
                Fit("Environment/Props/PF_HospitalCabinet0" + (side < 0 ? "1" : "3"), new Vector3(side * 23f, 0, 19f), 2.1f, side < 0 ? 90 : 270);
                LightAt(new Vector3(center, 0.5f, 23f), side < 0 ? new Color(0.3f, 0.9f, 1f) : new Color(1f, 0.6f, 0.2f), 1.2f, 4.5f);
            }
        }

        private static void BuildTerminal(LevelFivePuzzle puzzle)
        {
            var p = new Vector3(0, 0, 24.5f);
            // Parented under the architecture so the desk is carved out of the NavMesh.
            var root = new GameObject("CIPHER_TERMINAL"); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Computer desk", p + new Vector3(0, 0.5f, 0), new Vector3(2.4f, 1f, 1f), dark, root.transform);
            Box("Computer slope", p + new Vector3(0, 1.1f, 0.1f), new Vector3(2.2f, 0.25f, 0.7f), metal, root.transform, false);
            var glow = Box("Computer screen", p + new Vector3(0, 1.27f, -0.12f), new Vector3(1.9f, 0.04f, 0.4f), cyan, root.transform, false);
            // On the desk's front face (not hovering in the player's line of sight to the screens).
            var display = Sign("ENTER CODE  [E]", p + new Vector3(0, 0.62f, -0.54f), 0, 1.5f, 0.2f, cyan);
            display.transform.SetParent(root.transform, true);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "CIPHER_TERMINAL"; device.kind = DeviceKind.CipherTerminal; device.displayName = "Máy tính trung tâm";
            device.indicator = glow.GetComponent<Renderer>(); device.offMaterial = cyan; device.onMaterial = green;
            puzzle.terminal = device; puzzle.terminalDisplay = display;
            LightAt(p + new Vector3(0, 2f, -0.6f), new Color(0.5f, 0.9f, 1f), 1.2f, 4f);
        }

        private static void BuildCameras()
        {
            foreach (var spot in new[] { new Vector3(-9.2f, 3.7f, 17f), new Vector3(9.2f, 3.7f, 17f), new Vector3(-9.2f, 3.7f, 31f), new Vector3(9.2f, 3.7f, 31f),
                new Vector3(0, 3.7f, 13f), new Vector3(0, 3.7f, 9.2f), new Vector3(-16f, 3.7f, 23f), new Vector3(16f, 3.7f, 23f) })
            {
                var root = new GameObject("Surveillance camera"); root.transform.SetParent(props); root.transform.position = spot;
                Box("Camera mount", spot + Vector3.up * 0.1f, new Vector3(0.18f, 0.2f, 0.18f), metal, root.transform, false);
                var head = new GameObject("Camera head"); head.transform.SetParent(root.transform);
                head.transform.position = spot;
                head.transform.rotation = Quaternion.LookRotation(spot.x > 1 ? Vector3.left : spot.x < -1 ? Vector3.right : Vector3.back);
                var body = Box("Camera body", spot, new Vector3(0.3f, 0.26f, 0.55f), dark, head.transform, false);
                var lens = Box("Camera lens", spot + head.transform.forward * 0.3f, new Vector3(0.16f, 0.16f, 0.06f), cyan, head.transform, false);
                var lamp = Box("Camera lamp", spot + head.transform.up * 0.16f - head.transform.forward * 0.1f, new Vector3(0.06f, 0.05f, 0.06f), red, head.transform, false);
                var eye = root.AddComponent<SurveillanceEye>();
                eye.head = head.transform; eye.lamp = lamp.GetComponent<Renderer>(); eye.lampOn = red; eye.lampOff = dark;
            }
        }

        private static Light Fixture(Vector3 p, Material accent, float intensity)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            return LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.55f, 0.25f) : new Color(0.52f, 0.82f, 0.86f), intensity, 8.5f);
        }

        private static LoopPlate Plate(string id, Vector3 position)
        {
            var root = new GameObject("Decoder pad " + id);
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
            Sign("OPTICS LAB / ACCESS", p + new Vector3(0, 3.15f, -0.2f), 0, 3.2f, 0.4f, green);
            return door;
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/ControlNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(-12f, 0.05f, 30f), props);
            actor.name = "The Observed / specimen 06"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(-12f, 0.05f, 30f));
            game.monster.patrolPoints = new[] { Marker("Cell 1", new Vector3(-12f, 0, 28.8f)), Marker("Cell 2", new Vector3(-11.2f, 0, 30f)), Marker("Cell 3", new Vector3(-12.6f, 0, 31.2f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/ControlAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.95f); color.contrast.Override(12); color.saturation.Override(-10);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.36f); bloom.threshold.Override(1.05f);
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
            profile.levelTitle = "Level 05 • Những con số bị che giấu";
            profile.roomTone = Clip("L05_RoomTone", true); profile.tensionBed = Clip("L05_Tension", true); profile.pursuitBed = Clip("L05_Pursuit", true);
            profile.cipherStinger = Clip("L05_ReplayStinger", false);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.33f; profile.tensionVolume = 0.34f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level05/" + name + ".wav";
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
            var item = new GameObject("Control practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
