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
    /// <summary>Builds Level 03, the specimen storage hall. Never touches Level 01, Level 02 or MainMenu assets.</summary>
    public static class Level03Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level03";
        public const string Profile = Root + "/Audio/Profiles/Level03_TiengGoiTrongBongToi.asset";
        private const int GlassLayer = 10;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();

        [MenuItem("ECHO LAB/09 • Create Level 03")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 03.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level03-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Specimen storage architecture").transform;
            props = new GameObject("02 • Specimen cases & lighting").transform;
            mechanisms = new GameObject("03 • Speakers, card & security door").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            signs = Existing("WorldSigns");
            glass = GlassMaterial();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.2f, 0.22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.035f); RenderSettings.fogDensity = 0.02f;
            RenderSettings.reflectionIntensity = 0.2f;
            BuildFootprint();
            BuildDivider();
            DressStorage();
            var director = new GameObject("00 • Level 03 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelThreePuzzle>();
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

            // Safe observation room: orientation sign and the entrance to the technical corridor.
            Sign("SPECIMEN STORAGE\nECHO DIVISION / LEVEL 03", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("TECHNICAL CORRIDOR  <  SAFE\nSTORAGE HALL  ^  CREATURE ACTIVE", new Vector3(0, 3.35f, 9.84f), 0, 5.2f, 0.5f, white);

            // Speaker controls in the safe corridor (west wall, facing the observation windows), loudspeakers in the hall.
            var buttonA = Console("SPEAKER_A", 0, new Vector3(-17.75f, 1.3f, 21f), out var timerA);
            var buttonB = Console("SPEAKER_B", 1, new Vector3(-17.75f, 1.3f, 36f), out var timerB);
            var speakerA = Loudspeaker("Loudspeaker A", new Vector3(-13.75f, 3.1f, 42f), 90);
            var speakerB = Loudspeaker("Loudspeaker B", new Vector3(13.75f, 3.1f, 20f), 270);
            puzzle.buttons = new[] { buttonA, buttonB };
            puzzle.speakers = new[] { speakerA.transform, speakerB.transform };
            puzzle.speakerLamps = new[] { speakerA.transform.Find("Horn lamp").GetComponent<Renderer>(), speakerB.transform.Find("Horn lamp").GetComponent<Renderer>() };
            puzzle.buttonTimers = new[] { timerA, timerB };
            puzzle.red = red; puzzle.amber = amber; puzzle.green = green;
            Sign("OBSERVATION WINDOW\nLOUDSPEAKER A: NORTH-WEST", new Vector3(-17.9f, 2.7f, 25.6f), 270, 3.6f, 0.55f, cyan);
            Sign("LOUDSPEAKER B: SOUTH-EAST\nLURES FROM THE EXIT", new Vector3(-17.9f, 2.7f, 40.6f), 270, 3.6f, 0.55f, amber);

            // Glass room with the keycard.
            var cardRoom = BuildCardRoom(puzzle);
            puzzle.card = cardRoom;
            BuildMirrorCell(puzzle);

            // Security reader and door at the far end.
            MakeDoor("Security door", new Vector3(0, 0, 50), 0, DoorRule.Access);
            BuildReader();
            BakeNavigation(game);
            var volume = new GameObject("Level 03 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level03Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level03Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level03Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level03-generation.txt", "PASS: Level 03 created independently; Level 01, Level 02 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level03Path + "\nSafe corridor with two lure speakers, patrolled specimen hall, glass keycard room, security door.\n");
            Debug.Log("ECHO LAB: Level 03 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);      // observation room
            Region(-1, 1, 5, 8);      // entrance passage
            Region(-7, 7, 8, 24);     // storage hall, x -14..14, z 16..48
            Region(-1, 1, 24, 28);    // security vestibule, z 48..56
            Region(-9, -3, 1, 3);     // technical corridor, horizontal
            Region(-9, -7, 3, 24);    // technical corridor, vertical (adjacent to the hall; separated by the window divider)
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

        /// <summary>The wall between the safe technical corridor and the hall, with two observation windows.</summary>
        private static void BuildDivider()
        {
            const float x = -14f;
            DividerWall(16f, 18.5f); DividerWall(24f, 33f); DividerWall(39f, 48f);
            foreach (var window in new[] { new Vector2(18.5f, 24f), new Vector2(33f, 39f) })
            {
                float z = (window.x + window.y) / 2, length = window.y - window.x;
                Box("Window sill", new Vector3(x, 0.45f, z), new Vector3(0.3f, 0.9f, length), wall, architecture);
                Box("Window lintel", new Vector3(x, 3.65f, z), new Vector3(0.3f, 0.7f, length), wall, architecture);
                var pane = Box("Observation glass", new Vector3(x, 2.1f, z), new Vector3(0.08f, 2.5f, length), glass, architecture);
                pane.layer = GlassLayer;
                for (int i = 0; i <= 2; i++)
                    Box("Window frame", new Vector3(x, 2.1f, window.x + length * i / 2), new Vector3(0.14f, 2.5f, 0.08f), metal, architecture, false);
            }
        }

        private static void DividerWall(float z0, float z1)
            => Box("Observation divider", new Vector3(-14f, 2, (z0 + z1) / 2), new Vector3(0.3f, 4, z1 - z0), wall, architecture);

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void DressStorage()
        {
            // Dim overhead lights: safe rooms cool, hall sparse and amber/cyan so the flashlight matters.
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 8f);
            Fixture(new Vector3(-16, 3.6f, 4), cyan, 7f);
            for (int z = 10; z <= 44; z += 6) Fixture(new Vector3(-16, 3.6f, z), green, 7f);
            for (int z = 20; z <= 44; z += 12)
                for (int x = -8; x <= 8; x += 8) Fixture(new Vector3(x, 3.6f, z), (x + z) % 3 == 0 ? amber : cyan, 6.2f);
            Fixture(new Vector3(0, 3.6f, 51), cyan, 6f);

            // Specimen cabinet rows; they cut sight lines and make the hiding places.
            Cabinet("Specimen cabinets W1", -8f, 22f, 8f, false);
            Cabinet("Specimen cabinets E1", 8f, 22f, 8f, false);
            Cabinet("Specimen cabinets W2", -8f, 30f, 7f, false);
            Cabinet("Specimen cabinets E2", 5.5f, 30.5f, 5f, false);
            Cabinet("Specimen cabinets W3", -6f, 38f, 6f, false);
            Cabinet("Specimen cabinets N1", 5f, 43.5f, 5f, false);
            Cabinet("Specimen cabinets N2", -7f, 45f, 4f, false);
            // Specimen tanks along the east wall and a few props.
            for (int z = 24; z <= 32; z += 4)
            {
                Box("Specimen tank base", new Vector3(13f, 0.25f, z), new Vector3(1.2f, 0.5f, 2.2f), dark, architecture);
                var tank = Box("Specimen tank glass", new Vector3(13f, 1.6f, z), new Vector3(1f, 2.2f, 2f), glass, architecture);
                tank.layer = GlassLayer;
                LightAt(new Vector3(12.4f, 1.8f, z), new Color(0.2f, 1f, 0.55f), 1.1f, 3.5f);
            }
            Fit("Environment/Props/PF_HospitalBed", new Vector3(-10f, 0, 26.5f), 1.1f, 20);
            Fit("Environment/Props/PF_HospitalWheelchair", new Vector3(2.5f, 0, 33.8f), 1.1f, 160);
            Fit("Environment/Props/PF_HospitalCabinet02", new Vector3(-12.5f, 0, 18f), 2.1f, 90);
            Sign("SPECIMEN STORAGE / SECTOR 3", new Vector3(0, 3.3f, 16.2f), 0, 5.4f, 0.5f, white);
            Sign("SECURITY\nKEYCARD REQUIRED", new Vector3(0, 3.1f, 47.8f), 0, 4.2f, 0.7f, amber);
            Sign("GLASS ROOM / ACCESS CARD", new Vector3(7.8f, 3.1f, 41.8f), 90, 3.6f, 0.45f, white);
            Sign("SAMPLE CRY-STORAGE", new Vector3(-13.8f, 3.2f, 28f), 270, 3.4f, 0.45f, cyan);
        }

        private static void Cabinet(string name, float x, float z, float length, bool alongZ)
        {
            var size = alongZ ? new Vector3(0.9f, 2.4f, length) : new Vector3(length, 2.4f, 0.9f);
            Box(name, new Vector3(x, 1.2f, z), size, metal, architecture);
            Box(name + " lamp strip", new Vector3(x, 2.3f, z + (alongZ ? 0 : -0.47f)),
                alongZ ? new Vector3(0.02f, 0.08f, length - 0.2f) : new Vector3(length - 0.2f, 0.08f, 0.02f), cyan, props, false);
        }

        private static void Fixture(Vector3 p, Material accent, float intensity)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.52f, 0.24f) : accent == green ? new Color(0.3f, 0.9f, 0.55f) : new Color(0.52f, 0.82f, 0.86f), intensity, 8.5f);
        }

        private static LoopInteractable Console(string id, int index, Vector3 p, out TextMesh timer)
        {
            var root = new GameObject(id + " console"); root.transform.SetParent(mechanisms); root.transform.position = p;
            Box("Console cabinet", p, new Vector3(0.5f, 1.8f, 1.6f), dark, root.transform);
            Box("Console face", p + new Vector3(0.27f, 0, 0), new Vector3(0.03f, 1.55f, 1.4f), metal, root.transform, false);
            Box("Interactive speaker switch", p + new Vector3(0.33f, -0.35f, 0), new Vector3(0.12f, 0.25f, 0.38f), amber, root.transform);
            var lamp = Box("Speaker status lamp", p + new Vector3(0.31f, 0.55f, 0), new Vector3(0.06f, 0.09f, 1.1f), red, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = id; device.kind = DeviceKind.Speaker; device.relayIndex = index;
            device.displayName = "Loa " + (char)('A' + index);
            device.indicator = lamp.GetComponent<Renderer>(); device.offMaterial = red; device.onMaterial = amber;
            Sign("LOUDSPEAKER " + (char)('A' + index), p + new Vector3(0.3f, 0.36f, 0), 270, 1.25f, 0.19f, white);
            timer = Sign("SPEAKER " + (char)('A' + index) + "  READY", p + new Vector3(0.3f, -0.05f, 0), 270, 1.25f, 0.17f, cyan);
            timer.transform.SetParent(root.transform, true);
            return device;
        }

        private static GameObject Loudspeaker(string name, Vector3 p, float yaw)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var horn = Box("Horn housing", p, new Vector3(0.5f, 0.8f, 1.1f), dark, root.transform, false);
            horn.transform.rotation = root.transform.rotation;
            var cone = Box("Horn lamp", p + root.transform.forward * 0.3f, new Vector3(0.12f, 0.3f, 0.7f), red, root.transform, false);
            cone.transform.rotation = root.transform.rotation;
            return root;
        }

        private static LoopInteractable BuildCardRoom(LevelThreePuzzle puzzle)
        {
            // Booth interior x 8.5..13.5, z 36..45. Doorway in the west wall at z 37..39.5; glass window in the south wall.
            Box("Glass room west wall A", new Vector3(8f, 2, 36.5f - 0.5f + 0.5f), new Vector3(0.22f, 4, 1f), wall, architecture);
            Box("Glass room west wall B", new Vector3(8f, 2, 42.25f), new Vector3(0.22f, 4, 5.5f), wall, architecture);
            Box("Glass room door lintel", new Vector3(8f, 3.45f, 38.25f), new Vector3(0.22f, 1.1f, 2.5f), wall, architecture);
            Box("Glass room north wall", new Vector3(11.25f, 2, 45f), new Vector3(6.5f, 4, 0.22f), wall, architecture);
            Box("Glass room south sill", new Vector3(11.25f, 0.45f, 35.5f), new Vector3(6.5f, 0.9f, 0.22f), wall, architecture);
            Box("Glass room south lintel", new Vector3(11.25f, 3.65f, 35.5f), new Vector3(6.5f, 0.7f, 0.22f), wall, architecture);
            var south = Box("Glass room south window", new Vector3(11.25f, 2.1f, 35.5f), new Vector3(6.5f, 2.5f, 0.08f), glass, architecture);
            south.layer = GlassLayer;
            Box("Glass room floor mat", new Vector3(11, 0.012f, 40.5f), new Vector3(5, 0.02f, 8.5f), dark, props, false);
            Box("Sample table", new Vector3(11.4f, 0.4f, 42.2f), new Vector3(2.2f, 0.8f, 1f), metal, architecture);
            Box("Table light strip", new Vector3(11.4f, 0.82f, 41.7f), new Vector3(2f, 0.02f, 0.04f), cyan, props, false);
            var lights = new List<Light>();
            lights.Add(LightAt(new Vector3(11f, 3.4f, 40f), new Color(1f, 0.9f, 0.72f), 0f, 9f));
            lights.Add(LightAt(new Vector3(11.4f, 1.6f, 42.2f), new Color(0.5f, 0.95f, 1f), 0f, 5f));
            puzzle.boothLights = lights.ToArray();
            Sign("SECURITY CARD  /  LEVEL 5", new Vector3(11.4f, 1.55f, 44.85f), 180, 3.2f, 0.4f, cyan);

            var card = Box("Security keycard", new Vector3(11.4f, 0.865f, 42.2f), new Vector3(0.55f, 0.04f, 0.35f), green, mechanisms);
            var device = card.AddComponent<LoopInteractable>();
            device.deviceId = "KEYCARD_L3"; device.kind = DeviceKind.Keycard; device.displayName = "Thẻ truy cập cấp cao";
            var glow = new GameObject("Keycard glow"); glow.transform.SetParent(card.transform, false);
            var light = glow.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(0.35f, 1f, 0.6f);
            light.range = 3.4f; light.intensity = 1.4f; light.shadows = LightShadows.None;
            return device;
        }

        private static void BuildMirrorCell(LevelThreePuzzle puzzle)
        {
            // Glass cell on the hall's west side: x -13.7..-10.3, z 30.5..34.5. The figure appears when the card is taken.
            Box("Mirror cell back", new Vector3(-13.8f, 2, 32.5f), new Vector3(0.2f, 4, 4.4f), wall, architecture);
            Box("Mirror cell north", new Vector3(-12f, 2, 34.6f), new Vector3(3.6f, 4, 0.2f), wall, architecture);
            Box("Mirror cell south", new Vector3(-12f, 2, 30.4f), new Vector3(3.6f, 4, 0.2f), wall, architecture);
            var front = Box("Mirror cell glass", new Vector3(-10.2f, 2f, 32.5f), new Vector3(0.08f, 3.8f, 4f), glass, architecture);
            front.layer = GlassLayer;
            Box("Mirror cell roof", new Vector3(-12f, 3.95f, 32.5f), new Vector3(3.6f, 0.2f, 4f), dark, props, false);
            Box("Mirror cell floor strip", new Vector3(-12f, 0.012f, 32.5f), new Vector3(3.2f, 0.02f, 3.6f), cyan, props, false);
            Sign("OBSERVATION CELL\nSUBJECT: YOU", new Vector3(-10.1f, 3.3f, 32.5f), 90, 3.2f, 0.65f, cyan);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab");
            var figure = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            figure.name = "Mirror figure";
            figure.transform.SetParent(mechanisms);
            figure.transform.SetPositionAndRotation(new Vector3(-12.2f, 0.05f, 32.5f), Quaternion.Euler(0, 90, 0));
            figure.AddComponent<StaticEcho>().palette = Existing("Echo_Cyan");
            figure.SetActive(false);
            LightAt(new Vector3(-11.8f, 2.4f, 32.5f), new Color(0.3f, 0.9f, 1f), 1.2f, 4.2f).transform.SetParent(figure.transform, true);
            puzzle.mirrorFigure = figure;
        }

        private static void BuildReader()
        {
            var p = new Vector3(3.3f, 0, 46.6f);
            var root = new GameObject("SECURITY_READER"); root.transform.SetParent(mechanisms); root.transform.position = p;
            Box("Reader pedestal", p + new Vector3(0, 0.6f, 0), new Vector3(0.55f, 1.2f, 0.55f), dark, root.transform);
            var screen = Box("Reader screen", p + new Vector3(0, 1.1f, -0.29f), new Vector3(0.42f, 0.28f, 0.04f), red, root.transform);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = "SECURITY_READER"; device.kind = DeviceKind.SecurityReader; device.displayName = "Đầu đọc an ninh";
            device.indicator = screen.GetComponent<Renderer>(); device.offMaterial = red; device.onMaterial = green;
            Sign("SCAN CARD", p + new Vector3(0, 1.5f, -0.3f), 0, 1.25f, 0.2f, white);
            LightAt(p + new Vector3(0, 1.6f, -0.6f), new Color(1f, 0.25f, 0.15f), 1.1f, 3.4f);
        }

        private static LoopDoor MakeDoor(string name, Vector3 p, float yaw, DoorRule rule)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), amber, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), amber, right.transform, false);
            var barrier = root.AddComponent<BoxCollider>(); barrier.center = new Vector3(0, 1.45f, 0); barrier.size = new Vector3(3.8f, 2.9f, 0.24f);
            var door = root.AddComponent<LoopDoor>(); door.rule = rule; door.leftPanel = left.transform; door.rightPanel = right.transform; door.barrier = barrier;
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            return door;
        }

        private static void BakeNavigation(EchoGame game)
        {
            var surface = architecture.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.12f; surface.BuildNavMesh();
            string path = Art + "/StorageNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(0, 0.05f, 21), props);
            actor.name = "The Warden / storage specimen"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.35f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.45f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Warden home", new Vector3(0, 0.05f, 21));
            game.monster.patrolPoints = new[]
            {
                Marker("Patrol 1 entrance", new Vector3(0, 0, 20)), Marker("Patrol 2", new Vector3(-5, 0, 26)), Marker("Patrol 3", new Vector3(2.5f, 0, 27)),
                Marker("Patrol 4", new Vector3(-3, 0, 34)), Marker("Patrol 5 booth door", new Vector3(5, 0, 38.5f)), Marker("Patrol 6 exit", new Vector3(-1, 0, 43.5f))
            };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/StorageAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.9f); color.contrast.Override(14); color.saturation.Override(-14);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.34f); bloom.threshold.Override(1.1f);
            profile.Add<Vignette>().intensity.Override(0.3f);
            profile.Add<FilmGrain>().intensity.Override(0.14f);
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
            profile.levelTitle = "Level 03 • Tiếng gọi trong bóng tối";
            profile.roomTone = Clip("L03_RoomTone", true); profile.tensionBed = Clip("L03_Tension", true); profile.pursuitBed = Clip("L03_Pursuit", true);
            profile.speakerCall = Clip("L03_SpeakerCall", false);
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.34f; profile.tensionVolume = 0.36f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level03/" + name + ".wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new FileNotFoundException(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.85f; settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings; importer.forceToMono = false; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static Material GlassMaterial()
        {
            string path = Art + "/Glass.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Level03 glass" };
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", 0);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", new Color(0.45f, 0.7f, 0.75f, 0.16f));
            material.SetFloat("_Smoothness", 0.92f); material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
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
            var item = new GameObject("Storage practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
