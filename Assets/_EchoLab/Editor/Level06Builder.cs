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
    /// <summary>Builds Level 06, the optics lab. Never touches Levels 01-05 or MainMenu assets.</summary>
    public static class Level06Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level06";
        public const string Profile = Root + "/Audio/Profiles/Level06_HanhLangAnhSang.asset";
        private const int GlassLayer = 10;
        private const float BeamHeight = 1.4f;
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs, glass, plateIdle, plateActive, beamCyan, beamRed, beamAmber;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<Light> alarmLights = new List<Light>();

        [MenuItem("ECHO LAB/15 • Create Level 06")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 06.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level06-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Optics lab architecture").transform;
            props = new GameObject("02 • Beams, sensors & lighting").transform;
            mechanisms = new GameObject("03 • Control stations & door").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            plateIdle = Existing("PlateIdle"); plateActive = Existing("PlateActive");
            signs = Existing("WorldSigns");
            glass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Generated/Level03/Glass.mat");
            if (glass == null) throw new FileNotFoundException("Level03 glass material is required; generate Level 03 first.");
            beamCyan = BeamMaterial("Beam_Cyan", new Color(0.2f, 2.6f, 3.4f)); beamRed = BeamMaterial("Beam_Red", new Color(4f, 0.3f, 0.2f)); beamAmber = BeamMaterial("Beam_Amber", new Color(3.2f, 1.7f, 0.3f));
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            alarmLights.Clear();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.15f, 0.19f, 0.22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.04f); RenderSettings.fogDensity = 0.022f;
            RenderSettings.reflectionIntensity = 0.2f;
            BuildFootprint();
            BuildCreatureCell();
            var director = new GameObject("00 • Level 06 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelSixPuzzle>();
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

            puzzle.beamOk = beamCyan; puzzle.beamWarn = beamRed;
            // Practice bench (safe, low power): emitter -> practice mirror -> target on the north wall.
            puzzle.practiceEmitter = Emitter("Practice emitter", new Vector3(-5.3f, BeamHeight, 2f), new Vector3(-5.75f, BeamHeight, 2f));
            puzzle.practiceMirror = Mirror("Practice mirror", new Vector3(3f, 0, 2f), LaserMirror.Mode.Player, 0, 90f, 45f, true, white, null);
            puzzle.practiceLine = BeamLine("Practice beam", beamAmber, 0.035f);
            puzzle.practiceTarget = Receiver("Practice target", new Vector3(3f, BeamHeight, 9.8f), true);
            DressBriefing();

            // Optics hall: emitter on the west wall, three mirrors, a receiver on the north wall and four alarm sensors.
            puzzle.emitter = Emitter("Main emitter", new Vector3(-13.15f, BeamHeight, 28f), new Vector3(-13.6f, BeamHeight, 28f));
            puzzle.mirror1 = Mirror("Mirror 1", new Vector3(-6f, 0, 28f), LaserMirror.Mode.Station, 1, 90f, 45f, false, cyan, metal);
            puzzle.mirror2 = Mirror("Mirror 2", new Vector3(-6f, 0, 42f), LaserMirror.Mode.Station, 2, 0f, 45f, false, amber, metal);
            puzzle.mirror3 = Mirror("Final mirror", new Vector3(9f, 0, 42f), LaserMirror.Mode.Player, 0, 90f, 45f, false, green, null);
            puzzle.beamLine = BeamLine("Main beam", beamCyan, 0.07f);
            puzzle.receiver = Receiver("Main receiver", new Vector3(9f, BeamHeight, 47.85f), false);
            puzzle.sensors = new[]
            {
                Sensor("Sensor NE", new Vector3(13.85f, BeamHeight, 47f), new Vector3(0.3f, 0.7f, 1.0f)),
                Sensor("Sensor N", new Vector3(3f, BeamHeight, 47.85f), new Vector3(1.0f, 0.7f, 0.3f)),
                Sensor("Sensor S", new Vector3(9f, BeamHeight, 16.2f), new Vector3(0.8f, 0.7f, 0.3f)),
                Sensor("Sensor E", new Vector3(13.85f, BeamHeight, 37f), new Vector3(0.3f, 0.7f, 1.0f))
            };
            puzzle.station1 = Plate("1", new Vector3(-28f, 0.02f, 21f));
            puzzle.station2 = Plate("2", new Vector3(28f, 0.02f, 21f));
            game.plateA = puzzle.station1; game.plateB = puzzle.station2;
            DressHall(puzzle);
            DressStations();
            puzzle.alarmLights = alarmLights.ToArray();
            puzzle.slamPoint = Marker("Cell slam point", new Vector3(-10.5f, 1.5f, 46f));
            MakeDoor("Cooling systems door", new Vector3(0, 0, 51));
            BuildHiddenFigures(puzzle);
            BakeNavigation(game);
            var volume = new GameObject("Level 06 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level06Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level06Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level06Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level06-generation.txt", "PASS: Level 06 created independently; Levels 01-05 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level06Path + "\nPractice bench, optics hall with emitter, three mirrors, receiver and four alarm sensors, two control stations, caged creature.\n");
            Debug.Log("ECHO LAB: Level 06 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear();
            Region(-3, 3, 0, 5);        // practice room, x -6..6, z 0..10
            Region(-1, 1, 5, 8);        // south corridor, z 10..16
            Region(-7, 7, 8, 24);       // optics hall, x -14..14, z 16..48
            Region(-12, -7, 10, 12);    // west corridor, x -24..-14, z 20..24
            Region(-16, -12, 8, 13);    // station room 1, x -32..-24, z 16..26
            Region(7, 12, 10, 12);      // east corridor, x 14..24
            Region(12, 16, 8, 13);      // station room 2, x 24..32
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

        /// <summary>The caged creature: a glass enclosure in the hall's north-west corner with no walkable route to the player.</summary>
        private static void BuildCreatureCell()
        {
            var a = Box("Cell glass E", new Vector3(-10f, 2.1f, 46f), new Vector3(0.08f, 3.8f, 4f), glass, architecture); a.layer = GlassLayer;
            var b = Box("Cell glass S", new Vector3(-12f, 2.1f, 44f), new Vector3(4f, 3.8f, 0.08f), glass, architecture); b.layer = GlassLayer;
            Box("Cell frame E", new Vector3(-10f, 0.1f, 46f), new Vector3(0.2f, 0.2f, 4f), metal, architecture, false);
            Box("Cell frame S", new Vector3(-12f, 0.1f, 44f), new Vector3(4f, 0.2f, 0.2f), metal, architecture, false);
            LightAt(new Vector3(-12f, 3f, 46f), new Color(1f, 0.08f, 0.04f), 1.9f, 6.5f);
            Sign("SPECIMEN 07 / LIGHT-SENSITIVE", new Vector3(-9.9f, 3.3f, 46f), 270, 3.2f, 0.4f, red);
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void DressBriefing()
        {
            Sign("OPTICS LAB ANNEX\nECHO DIVISION / LEVEL 06", new Vector3(0, 2.6f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("LOW-POWER TEST BENCH\nTURN THE MIRROR (E): HIT THE TARGET", new Vector3(-3.3f, 3.2f, 9.84f), 0, 4.8f, 0.6f, amber);
            Sign("PRACTICE BEAM IS HARMLESS", new Vector3(-4.2f, 2.5f, 1.8f), 90, 2.4f, 0.3f, white);
            Box("Practice bench", new Vector3(-5.2f, 0.35f, 2f), new Vector3(1.2f, 0.7f, 0.9f), dark, architecture);
            Box("Practice target backing", new Vector3(3f, 1.4f, 9.88f), new Vector3(1.5f, 1.5f, 0.1f), dark, props, false);
            var root = new GameObject("OPTICS_GUIDE"); root.transform.SetParent(architecture); root.transform.position = new Vector3(5.5f, 1.1f, 5f);
            Box("Journal console", new Vector3(5.5f, 0.7f, 5f), new Vector3(0.8f, 1.4f, 1.6f), dark, root.transform);
            Box("Journal screen", new Vector3(5.08f, 1.15f, 5f), new Vector3(0.03f, 0.55f, 1.2f), cyan, root.transform, false);
            var journal = root.AddComponent<LoopInteractable>();
            journal.deviceId = "OPTICS_GUIDE"; journal.kind = DeviceKind.Journal; journal.displayName = "Nhật ký phòng quang học";
            journal.content = "Nhật ký kỹ sư / 02:51\n\nTia laser đi thẳng cho đến khi chạm gương. Gương bẻ tia theo góc đối xứng: gương đặt chéo 45° làm tia đang đi về phía đông rẽ sang phía bắc, và tia đi về phía bắc rẽ sang phía đông.\n\n"
                + "Trong phòng quang học, tia đi từ máy phát qua gương 1 và gương 2 rồi đến gương cuối. Gương 1 và 2 chỉ giữ đúng góc khi trạm điều khiển của chúng đang được vận hành; hai trạm nằm quá xa nhau để một người giữ cả hai. Gương cuối thì phải do chính bạn xoay.\n\n"
                + "Cảm biến báo động chỉ kêu khi tia dừng trên chúng hơn nửa giây. Xoay gương cuối từng nấc, đừng chần chừ ở góc sai. Nếu báo động kêu, gương cuối bị khóa vài giây.\n\nTôi nghĩ những tấm kính ở đó không trống rỗng. Chúng chỉ chờ đủ ánh sáng.";
            Sign("[E] OPTICS LOG", new Vector3(5.05f, 2.2f, 5f), 270, 1.6f, 0.2f, white);
            for (int z = 3; z <= 7; z += 4) Fixture(new Vector3(0, 3.6f, z), cyan, 7f, false);
            Fixture(new Vector3(0, 3.6f, 13), cyan, 6f, false);
        }

        private static void DressHall(LevelSixPuzzle puzzle)
        {
            Box("Emitter housing", new Vector3(-13.65f, BeamHeight, 28f), new Vector3(0.7f, 0.7f, 0.7f), dark, architecture);
            Box("Emitter lens", new Vector3(-13.28f, BeamHeight, 28f), new Vector3(0.06f, 0.3f, 0.3f), cyan, props, false);
            Sign("EMITTER", new Vector3(-13.75f, 2.3f, 28f), 270, 1.3f, 0.2f, white);
            Sign("MIRROR 1  (CYAN FRAME)\nSTATION 1", new Vector3(-6f, 2.95f, 28f), 0, 2.4f, 0.4f, cyan);
            Sign("MIRROR 2  (AMBER FRAME)\nSTATION 2", new Vector3(-6f, 2.95f, 42f), 0, 2.4f, 0.4f, amber);
            Sign("FINAL MIRROR\nTURN WITH E", new Vector3(9f, 3.3f, 42f), 0, 2.2f, 0.4f, green);
            Sign("RECEIVER", new Vector3(9f, 2.75f, 47.75f), 0, 1.4f, 0.22f, amber);
            Sign("DO NOT LET THE BEAM REST ON A RED SENSOR", new Vector3(0, 3.3f, 16.2f), 0, 6f, 0.45f, red);
            Sign("COOLING SYSTEMS  >", new Vector3(0, 3.3f, 47.75f), 0, 3.4f, 0.4f, green);
            for (int x = -8; x <= 8; x += 8)
                for (int z = 19; z <= 44; z += 8) Fixture(new Vector3(x, 3.6f, z), (x + z) % 3 == 0 ? amber : cyan, 5f, true);
            // Low cabinets along the south and a few benches; kept clear of every beam line.
            Cabinet(-9f, 19f, 6f); Cabinet(-3f, 19f, 4f); Cabinet(-9f, 35f, 4f);
            Fit("Environment/Props/PF_HospitalBench", new Vector3(11f, 0, 29.4f), 0.9f, 270);
        }

        private static void Cabinet(float x, float z, float length)
        {
            Box("Optics cabinet", new Vector3(x, 1.0f, z), new Vector3(length, 2.0f, 0.9f), metal, architecture);
            Box("Optics cabinet lamp strip", new Vector3(x, 1.9f, z - 0.47f), new Vector3(length - 0.2f, 0.06f, 0.02f), cyan, props, false);
        }

        private static void DressStations()
        {
            foreach (int side in new[] { -1, 1 })
            {
                float center = side * 28f;
                var accent = side < 0 ? cyan : amber;
                Fixture(new Vector3(center, 3.6f, 21f), accent, 8f, false);
                Fixture(new Vector3(side * 19f, 3.6f, 22f), accent, 6f, false);
                Box("Station console", new Vector3(side * 31.4f, 0.6f, 21f), new Vector3(1f, 1.2f, 3f), dark, architecture);
                Box("Station console glow", new Vector3(side * 30.88f, 1.0f, 21f), new Vector3(0.03f, 0.5f, 2.6f), accent, props, false);
                Box("Station mirror badge", new Vector3(side * 30.86f, 1.55f, 21f), new Vector3(0.03f, 0.2f, 1.6f), accent, props, false);
                Sign("STATION " + (side < 0 ? "1" : "2") + "  >  MIRROR " + (side < 0 ? "1  (CYAN FRAME)" : "2  (AMBER FRAME)") + "\nSTAND ON THE PAD TO HOLD THE ANGLE",
                    new Vector3(side * 30.85f, 2.6f, 21f), side < 0 ? 270 : 90, 5.2f, 0.7f, accent == cyan ? cyan : amber);
                Fit("Environment/Props/PF_HospitalCabinet0" + (side < 0 ? "1" : "3"), new Vector3(side * 25.5f, 0, 17.5f), 2.1f, side < 0 ? 90 : 270);
                LightAt(new Vector3(center, 0.5f, 21f), side < 0 ? new Color(0.3f, 0.9f, 1f) : new Color(1f, 0.6f, 0.2f), 1.2f, 4.5f);
            }
        }

        /// <summary>Hand prints and silhouettes in two glass cases; they appear once the beam reaches the final mirror.</summary>
        private static void BuildHiddenFigures(LevelSixPuzzle puzzle)
        {
            var hidden = new List<GameObject>();
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 12.4f;
                var caseGlass = Box("Specimen case glass", new Vector3(side * 10.9f, 2.0f, 33f), new Vector3(0.08f, 3.6f, 4f), glass, architecture); caseGlass.layer = GlassLayer;
                Box("Specimen case back", new Vector3(side * 13.9f, 2.0f, 33f), new Vector3(0.2f, 4f, 4f), wall, architecture);
                Box("Specimen case side S", new Vector3(side * 12.4f, 2.0f, 31f), new Vector3(3f, 4f, 0.2f), wall, architecture);
                Box("Specimen case side N", new Vector3(side * 12.4f, 2.0f, 35f), new Vector3(3f, 4f, 0.2f), wall, architecture);
                Box("Specimen case floor mat", new Vector3(x, 0.012f, 33f), new Vector3(2.6f, 0.02f, 3.6f), dark, props, false);
                var figure = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Characters/PF_TimeEcho.prefab"));
                figure.name = "Revealed figure " + (side < 0 ? "W" : "E");
                figure.transform.SetParent(mechanisms);
                figure.transform.SetPositionAndRotation(new Vector3(x, 0.05f, 33f), Quaternion.Euler(0, side < 0 ? 90 : 270, 0));
                figure.AddComponent<StaticEcho>().palette = Existing("Echo_Cyan");
                LightAt(new Vector3(x, 2.4f, 33f), new Color(0.3f, 0.9f, 1f), 1.4f, 4.4f).transform.SetParent(figure.transform, true);
                figure.SetActive(false);
                hidden.Add(figure);
                var prints = new GameObject("Hand prints " + (side < 0 ? "W" : "E")); prints.transform.SetParent(mechanisms);
                for (int i = 0; i < 2; i++)
                {
                    var origin = new Vector3(side * 10.84f, 1.35f + i * 0.5f, 32.2f + i * 1.2f);
                    Box("Palm", origin, new Vector3(0.02f, 0.18f, 0.14f), white, prints.transform, false);
                    for (int f = 0; f < 4; f++) Box("Finger", origin + new Vector3(0, 0.15f, -0.055f + f * 0.037f), new Vector3(0.02f, 0.13f, 0.025f), white, prints.transform, false);
                    Box("Thumb", origin + new Vector3(0, 0.03f, 0.1f), new Vector3(0.02f, 0.05f, 0.1f), white, prints.transform, false);
                }
                prints.SetActive(false);
                hidden.Add(prints);
            }
            puzzle.hiddenFigures = hidden.ToArray();
        }

        private static Light Fixture(Vector3 p, Material accent, float intensity, bool alarm)
        {
            Box("Light fixture", p, new Vector3(1.6f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.35f, 0.025f, 0.3f), accent, props, false);
            var light = LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.55f, 0.25f) : new Color(0.52f, 0.82f, 0.86f), intensity, 8.5f);
            if (alarm) alarmLights.Add(light);
            return light;
        }

        private static Transform Emitter(string name, Vector3 nose, Vector3 housing)
        {
            var item = new GameObject(name); item.transform.SetParent(props);
            item.transform.position = nose; item.transform.rotation = Quaternion.LookRotation(Vector3.right);
            if (!name.StartsWith("Main"))
            {
                Box("Practice emitter housing", housing, new Vector3(0.6f, 0.6f, 0.6f), dark, architecture);
                Box("Practice emitter lens", nose + Vector3.left * 0.02f, new Vector3(0.05f, 0.25f, 0.25f), amber, props, false);
            }
            return item.transform;
        }

        private static LaserMirror Mirror(string name, Vector3 p, LaserMirror.Mode mode, int station, float rest, float correct, bool practice, Material frameColor, Material dimColor)
        {
            var root = new GameObject(name); root.transform.SetParent(architecture); root.transform.position = p;
            // The panel and its collider are children, so the root can rotate freely; local X is the mirror line, local Z is its normal.
            var panel = Box("Mirror panel", p + new Vector3(0, 1.2f, 0), new Vector3(1.5f, 1.9f, 0.06f), metal, root.transform);
            panel.GetComponent<Renderer>().sharedMaterial = Existing("White");
            Box("Mirror foot", p + new Vector3(0, 0.12f, 0), new Vector3(0.5f, 0.24f, 0.5f), dark, root.transform, false);
            var top = Box("Mirror frame bar", p + new Vector3(0, 2.2f, 0), new Vector3(1.6f, 0.08f, 0.1f), frameColor, root.transform, false);
            Box("Mirror frame bar low", p + new Vector3(0, 0.22f, 0), new Vector3(1.6f, 0.08f, 0.1f), frameColor, root.transform, false);
            var mirror = root.AddComponent<LaserMirror>();
            mirror.mode = mode; mirror.station = station; mirror.restAngle = rest; mirror.correctAngle = correct; mirror.practice = practice;
            mirror.frame = top.GetComponent<Renderer>(); mirror.frameLit = frameColor; mirror.frameDim = dimColor != null ? dimColor : frameColor;
            if (mode == LaserMirror.Mode.Player)
            {
                var device = root.AddComponent<LoopInteractable>();
                device.deviceId = practice ? "PRACTICE_MIRROR" : "FINAL_MIRROR"; device.kind = DeviceKind.Mirror;
                device.displayName = practice ? "Gương thử" : "Gương cuối";
                // Parented to the props group (not the mirror) so it stays level and readable while the panel turns.
                mirror.angleLabel = Sign("ANGLE 180°", p + new Vector3(0, 2.55f, 0), 0, 1.5f, 0.25f, practice ? white : green);
            }
            return mirror;
        }

        private static LineRenderer BeamLine(string name, Material material, float width)
        {
            var item = new GameObject(name); item.transform.SetParent(props);
            var line = item.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.widthMultiplier = width; line.numCapVertices = 6; line.numCornerVertices = 4;
            line.sharedMaterial = material; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.positionCount = 2; line.SetPosition(0, Vector3.zero); line.SetPosition(1, Vector3.forward);
            return line;
        }

        private static LaserReceiver Receiver(string name, Vector3 p, bool practice)
        {
            var root = new GameObject(name); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Receiver body", p + new Vector3(0, 0, 0.12f), new Vector3(practice ? 1.0f : 1.3f, practice ? 1.0f : 1.3f, 0.25f), dark, root.transform);
            var ring = Box("Receiver lens", p + new Vector3(0, 0, -0.03f), new Vector3(practice ? 0.7f : 0.9f, practice ? 0.7f : 0.9f, 0.03f), red, root.transform, false);
            var receiver = root.AddComponent<LaserReceiver>();
            receiver.ring = ring.GetComponent<Renderer>(); receiver.idle = red; receiver.charging = amber; receiver.full = green; receiver.practice = practice;
            if (practice) { var tag = Sign("TARGET", p + new Vector3(0, 0.85f, -0.15f), 0, 1.1f, 0.2f, white); tag.transform.SetParent(root.transform, true); }
            else
            {
                var label = Sign("RECEIVER LOCKED", p + new Vector3(0, -1.0f, -0.2f), 0, 1.7f, 0.22f, amber);
                label.transform.SetParent(root.transform, true); receiver.label = label;
            }
            return receiver;
        }

        private static LaserSensor Sensor(string name, Vector3 p, Vector3 size)
        {
            var root = new GameObject(name); root.transform.SetParent(architecture); root.transform.position = p;
            Box("Sensor body", p, size, dark, root.transform);
            var lamp = Box("Sensor lamp", p + new Vector3(0, size.y * 0.55f, 0), new Vector3(size.x * 0.7f, 0.12f, size.z * 0.7f), red, root.transform, false);
            var sensor = root.AddComponent<LaserSensor>();
            sensor.lamp = lamp.GetComponent<Renderer>(); sensor.idle = amber; sensor.tripped = red;
            sensor.SetTripped(false);
            LightAt(p + new Vector3(0, 0.6f, 0), new Color(1f, 0.35f, 0.1f), 0.6f, 2.6f);
            return sensor;
        }

        private static LoopPlate Plate(string id, Vector3 position)
        {
            var root = new GameObject("Control station pad " + id);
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
            string path = Art + "/OpticsNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(-12f, 0.05f, 46f), props);
            actor.name = "The Sleeper / specimen 07"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.3f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(-12f, 0.05f, 46f));
            game.monster.patrolPoints = new[] { Marker("Cell 1", new Vector3(-12f, 0, 44.9f)), Marker("Cell 2", new Vector3(-11.1f, 0, 46f)), Marker("Cell 3", new Vector3(-12.7f, 0, 47.1f)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/OpticsAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(0.9f); color.contrast.Override(14); color.saturation.Override(-10);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.55f); bloom.threshold.Override(1.0f);
            profile.Add<Vignette>().intensity.Override(0.3f);
            profile.Add<FilmGrain>().intensity.Override(0.12f);
            AssetDatabase.CreateAsset(profile, path);
            foreach (var item in profile.components) AssetDatabase.AddObjectToAsset(item, profile);
            return profile;
        }

        private static Material BeamMaterial(string name, Color color)
        {
            string path = Art + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static HorrorAudioProfile AudioProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Profile);
            bool create = profile == null;
            if (create) profile = ScriptableObject.CreateInstance<HorrorAudioProfile>();
            var first = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level01Upgrade.ProfilePath);
            var second = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level02Builder.Profile);
            var fourth = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Level04Builder.Profile);
            profile.levelTitle = "Level 06 • Hành lang ánh sáng";
            profile.roomTone = Clip("L06_RoomTone", true); profile.tensionBed = Clip("L06_Tension", true); profile.pursuitBed = Clip("L06_Pursuit", true);
            profile.beamHum = Clip("L06_BeamHum", true); profile.sensorAlarm = Clip("L06_SensorAlarm", true);
            profile.glassSlam = fourth.glassSlam;
            profile.creatureCall = second.creatureCall; profile.distantImpact = second.distantImpact; profile.detectionStinger = second.detectionStinger;
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.33f; profile.tensionVolume = 0.34f; profile.pursuitVolume = 0.5f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level06/" + name + ".wav";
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
            var item = new GameObject("Optics practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
