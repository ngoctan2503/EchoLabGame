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
    public static class Level02Builder
    {
        private const string Root = "Assets/_EchoLab";
        private const string Art = Root + "/Art/Generated/Level02";
        public const string Profile = Root + "/Audio/Profiles/Level02_DongDienCuoiCung.asset";
        private static Transform architecture, props, mechanisms;
        private static Material wall, floor, metal, dark, cyan, amber, red, green, white, signs;
        private static Font font;
        private static readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        private static readonly List<Light> emergency = new List<Light>();

        [MenuItem("ECHO LAB/07 • Create Level 02")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating Level 02.");
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory("Library/EchoLab/SceneBackups");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty) EditorSceneManager.SaveScene(open, "Library/EchoLab/SceneBackups/" + open.name + "-before-level02-"
                    + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = new GameObject("01 • Distribution station architecture").transform;
            props = new GameObject("02 • Industrial equipment & lighting").transform;
            mechanisms = new GameObject("03 • Relay controls & doors").transform;
            wall = Existing("Wall"); floor = Existing("Floor"); metal = Existing("Metal"); dark = Existing("Carbon");
            cyan = Existing("Cyan"); amber = Existing("Amber"); red = Existing("Red"); green = Existing("PlateActive"); white = Existing("White");
            signs = Existing("WorldSigns");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.27f, 0.31f, 0.34f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.024f, 0.035f, 0.044f); RenderSettings.fogDensity = 0.018f;
            RenderSettings.reflectionIntensity = 0.25f;
            BuildFootprint();
            DressStation();
            var director = new GameObject("00 • Level 02 game director");
            var game = director.AddComponent<EchoGame>();
            var puzzle = director.AddComponent<LevelTwoPuzzle>();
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
            puzzle.red = red; puzzle.amber = amber; puzzle.green = green;
            puzzle.relays = new[] { Relay("RELAY_A", 0, new Vector3(-24, 1.3f, 26.9f)),
                Relay("RELAY_B", 1, new Vector3(24, 1.3f, 26.9f)), Relay("RELAY_C", 2, new Vector3(3.5f, 1.3f, 51.5f)) };
            puzzle.relayTimers = new TextMesh[3];
            for (int i = 0; i < 3; i++)
                puzzle.relayTimers[i] = Sign("OFF / 8 SEC", puzzle.relays[i].transform.position + new Vector3(0, 0.18f, -0.31f), 0, 1.3f, 0.17f, white);
            puzzle.practice = Relay("PRACTICE", -1, new Vector3(3.6f, 1.3f, 5.5f));
            puzzle.practice.kind = DeviceKind.PracticeRelay;
            Sign("TRAINING RELAY\n4 SEC / SAFE TEST", new Vector3(3.6f, 2.5f, 5.4f), 0, 2.7f, 0.45f, amber);
            Box("Status board", new Vector3(-3.6f, 1.8f, 7.7f), new Vector3(3.1f, 1.5f, 0.22f), dark, props, false);
            puzzle.statusDisplay = Sign("RELAY SEQUENCE\nA  >  B  >  C", new Vector3(-3.6f, 1.8f, 7.55f), 0, 2.8f, 0.7f, cyan);
            var note = Relay("OPERATIONS_NOTE", -1, new Vector3(-3.6f, 1.1f, 6.4f));
            note.kind = DeviceKind.Journal; note.displayName = "Lệnh vận hành trạm điện";
            note.content = "Nhật ký kỹ sư / 03:17\n\nCác nhánh relay giữ điện 8 giây. Phải đóng A, rồi B, rồi C trước khi A hết giờ. Khi đủ ba nhánh, mạch khóa nguồn sẽ giữ điện đến hết vòng.\n\nCác nhánh quá xa để chạy một mình. Ghi A ở 25s, B ở 27s, bạn dùng C ở 29s là một kế hoạch khả thi. M mở sơ đồ.\n\nĐừng đứng lại sau khi nguồn xanh. Khóa cửa chống cháy dùng chính nguồn điện này. Chúng tôi không chắc thứ bên trong còn là một mẫu vật.";
            Sign("[E] OPERATIONS LOG", new Vector3(-3.6f, 1.35f, 6.08f), 0, 1.3f, 0.16f, white);
            MakeDoor("Lift safety gate", new Vector3(0, 0, 54), 0, DoorRule.Escape);
            puzzle.breachFrame = MakeDoor("Fire containment gate", new Vector3(-6, 0, 48), 90, DoorRule.Breach).transform;
            puzzle.warningLights = emergency.ToArray();
            BakeNavigation(game);
            var volume = new GameObject("Level 02 atmosphere").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Atmosphere();
            director.AddComponent<WorldSignage>();
            EditorSceneManager.SaveScene(scene, EchoSceneCatalog.Level02Path);
            var entries = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!entries.Exists(s => s.path == EchoSceneCatalog.Level02Path)) entries.Add(new EditorBuildSettingsScene(EchoSceneCatalog.Level02Path, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/EchoLab/level02-generation.txt", "PASS: Level 02 created independently; Level 01 and MainMenu scene assets preserved.\n"
                + EchoSceneCatalog.Level02Path + "\nThree long branches, ordered eight-second relays, training relay, latched lift, breach chase, shared capture audio.\n");
            Debug.Log("ECHO LAB: Level 02 generated. No Windows build requested or performed.");
        }

        private static void Region(int x0, int x1, int z0, int z1)
        { for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z)); }

        private static void BuildFootprint()
        {
            cells.Clear(); emergency.Clear();
            Region(-3, 3, 0, 7); Region(-14, -3, 5, 7); Region(3, 14, 5, 7);
            Region(-14, -10, 7, 14); Region(10, 14, 7, 14);
            Region(-1, 1, 7, 22); Region(-3, 3, 22, 27);
            Region(-1, 1, 27, 34); Region(-2, 2, 34, 37); Region(-7, -3, 22, 26);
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
            Wall(new Vector3(-6, 2, 45), new Vector3(0.25f, 4, 2));
            Wall(new Vector3(-6, 2, 51), new Vector3(0.25f, 4, 2));
            Wall(new Vector3(-6, 3.5f, 48), new Vector3(0.25f, 1, 4));
            // Physical door roots stay outside architecture: NavMesh connects through gates when they open.
        }

        private static void Wall(Vector3 p, Vector3 size) => Box("Ribbed concrete wall", p, size, wall, architecture);

        private static void DressStation()
        {
            Sign("DISTRIBUTION STATION\nECHO DIVISION / LEVEL 02", new Vector3(0, 2.5f, 0.16f), 180, 5.5f, 0.6f, cyan);
            Sign("A  <     8 SEC RELAYS     >  B\nC / LIFT  STRAIGHT AHEAD", new Vector3(0, 2.95f, 11.9f), 0, 6.5f, 0.6f, white);
            Box("Suspended route board", new Vector3(0, 2.95f, 12.04f), new Vector3(7, 0.85f, 0.12f), dark, props, false);
            Box("Route board hanger L", new Vector3(-2.8f, 3.55f, 12.04f), new Vector3(0.06f, 0.9f, 0.06f), metal, props, false);
            Box("Route board hanger R", new Vector3(2.8f, 3.55f, 12.04f), new Vector3(0.06f, 0.9f, 0.06f), metal, props, false);
            for (int z = 4; z <= 68; z += 6)
            {
                Fixture(new Vector3(0, 3.6f, z), z > 52 ? green : cyan, z > 52);
                Box("Cable tray", new Vector3(-1.45f, 3.7f, z), new Vector3(0.5f, 0.12f, 5.6f), metal, props, false);
                for (int line = 0; line < 3; line++)
                    Box("Power conduit", new Vector3(-1.6f + line * 0.14f, 3.55f, z), new Vector3(0.07f, 0.07f, 5.7f), dark, props, false);
                Box("Evacuation floor strip L", new Vector3(-1.5f, 0.012f, z), new Vector3(0.08f, 0.02f, 5.5f), z > 46 ? green : cyan, props, false);
                Box("Evacuation floor strip R", new Vector3(1.5f, 0.012f, z), new Vector3(0.08f, 0.02f, 5.5f), z > 46 ? green : cyan, props, false);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int x = 8; x <= 26; x += 6)
                {
                    Fixture(new Vector3(side * x, 3.55f, 12), side < 0 ? cyan : amber, false);
                    Box("Branch route strip", new Vector3(side * x, 0.012f, 10.5f), new Vector3(5.6f, 0.02f, 0.08f), side < 0 ? cyan : amber, props, false);
                    Box("Branch overhead tray", new Vector3(side * x, 3.6f, 13.45f), new Vector3(5.6f, 0.12f, 0.4f), metal, props, false);
                }
                Fixture(new Vector3(side * 24, 3.5f, 20), side < 0 ? cyan : amber, false);
                Fixture(new Vector3(side * 24, 3.5f, 25), side < 0 ? cyan : amber, false);
                for (int z = 16; z <= 24; z += 4)
                {
                    Fit("Environment/Props/PF_Generator", new Vector3(side * 26.7f, 0, z), 2.0f, side < 0 ? 90 : 270);
                    Box("Transformer protective rail", new Vector3(side * 25.6f, 0.6f, z), new Vector3(0.07f, 0.07f, 2.8f), amber, props, false);
                    LightAt(new Vector3(side * 25.4f, 1.6f, z), new Color(1, 0.36f, 0.12f), 1.8f, 4.5f);
                }
                Sign(side < 0 ? "A / TRANSFORMERS" : "B / CAPACITORS", new Vector3(side * 24, 2.9f, 27.6f), 0, 5, 0.42f, side < 0 ? cyan : amber);
            }
            for (int z = 22; z <= 40; z += 6)
            {
                Box("HV service cabinet", new Vector3(-1.75f, 1.1f, z), new Vector3(0.3f, 2.2f, 1.6f), metal, architecture);
                Sign("HIGH VOLTAGE", new Vector3(-1.56f, 1.5f, z), 90, 1.1f, 0.15f, amber);
            }
            Fit("Environment/Props/PF_HospitalCabinet01", new Vector3(-4.8f, 0, 4.2f), 2.2f, 90);
            Fit("Environment/Props/PF_Generator", new Vector3(-3.5f, 0, 50.9f), 2.2f, 90);
            Fixture(new Vector3(3.5f, 3.6f, 49), cyan, false);
            Sign("C / GRID LOCK\nA > B > C", new Vector3(3.5f, 2.9f, 53.7f), 0, 3.6f, 0.65f, cyan);
            Sign("SEALED / SPECIMEN 04\nDO NOT RESTORE POWER", new Vector3(-5.75f, 2.5f, 48), 90, 3.3f, 0.55f, red);
            Sign("LIFT ONLINE WHEN GRID LOCKED\nKEEP MOVING", new Vector3(0, 3.2f, 53.8f), 0, 3.7f, 0.5f, green);
            Sign("LIFT / SAMPLE STORAGE", new Vector3(0, 2.8f, 73.75f), 0, 5.4f, 0.5f, white);
            for (int side = -1; side <= 1; side += 2)
                Box("Lift polished steel", new Vector3(side * 3.82f, 1.8f, 71), new Vector3(0.12f, 3.6f, 5.7f), metal, props, false);
            Box("Lift welcome strip", new Vector3(0, 0.018f, 70.6f), new Vector3(6, 0.025f, 0.14f), green, props, false);
            LightAt(new Vector3(-10.5f, 2.7f, 48), new Color(1, 0.05f, 0.02f), 1.4f, 6);
        }

        private static void Fixture(Vector3 p, Material accent, bool alarm)
        {
            Box("Light fixture", p, new Vector3(1.8f, 0.15f, 0.42f), metal, props, false);
            Box("Frosted diffuser", p + Vector3.down * 0.09f, new Vector3(1.55f, 0.025f, 0.3f), accent, props, false);
            var light = LightAt(p + Vector3.down * 0.35f, accent == amber ? new Color(1, 0.52f, 0.24f) : new Color(0.52f, 0.82f, 0.86f), 9.5f, 9.5f);
            if (Mathf.Abs(p.z - 4) < 0.1f || Mathf.Abs(p.z - 49) < 0.1f)
            {
                light.type = LightType.Spot; light.spotAngle = 145; light.innerSpotAngle = 110;
                light.transform.rotation = Quaternion.Euler(90, 0, 0);
                light.shadows = LightShadows.Soft; light.shadowStrength = 0.65f;
            }
            if (alarm) emergency.Add(light);
        }

        private static LoopInteractable Relay(string id, int index, Vector3 p)
        {
            var root = new GameObject(id); root.transform.SetParent(mechanisms); root.transform.position = p;
            Box("Breaker cabinet", p, new Vector3(1.6f, 1.8f, 0.5f), dark, root.transform);
            Box("Panel steel", p + new Vector3(0, 0, -0.26f), new Vector3(1.4f, 1.55f, 0.035f), metal, root.transform, false);
            var button = Box("Interactive breaker", p + new Vector3(0, -0.35f, -0.32f), new Vector3(0.38f, 0.25f, 0.12f), amber, root.transform);
            var lamp = Box("Relay status lamp", p + new Vector3(0, 0.55f, -0.32f), new Vector3(1.1f, 0.09f, 0.06f), red, root.transform, false);
            var device = root.AddComponent<LoopInteractable>();
            device.deviceId = id; device.kind = DeviceKind.Relay; device.relayIndex = index;
            device.displayName = index < 0 ? "Relay mẫu" : "Relay " + (char)('A' + index);
            device.indicator = lamp.GetComponent<Renderer>(); device.offMaterial = red; device.onMaterial = amber;
            Sign(index < 0 ? (id == "PRACTICE" ? "TEST" : "LOG") : "RELAY " + (char)('A' + index), p + new Vector3(0, 0.36f, -0.31f), 0, 1.25f, 0.19f, white);
            return device;
        }

        private static LoopDoor MakeDoor(string name, Vector3 p, float yaw, DoorRule rule)
        {
            var root = new GameObject(name); root.transform.SetParent(mechanisms); root.transform.position = p;
            var left = Box("Left sliding panel", p + new Vector3(-0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            var right = Box("Right sliding panel", p + new Vector3(0.92f, 1.45f, 0), new Vector3(1.82f, 2.9f, 0.2f), metal, root.transform, false);
            Box("Warning seam L", p + new Vector3(-0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Breach ? red : green, left.transform, false);
            Box("Warning seam R", p + new Vector3(0.05f, 1.4f, -0.13f), new Vector3(0.045f, 2.6f, 0.02f), rule == DoorRule.Breach ? red : green, right.transform, false);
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
            string path = Art + "/StationNavigation.asset";
            var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (previous == null) AssetDatabase.CreateAsset(surface.navMeshData, path);
            else { EditorUtility.CopySerialized(surface.navMeshData, previous); surface.RemoveData(); surface.navMeshData = previous; surface.AddData(); }
            var actor = Spawn("Characters/PF_MonsterWalk", new Vector3(-11, 0.05f, 48), props);
            actor.name = "The Observer / sealed specimen"; SetLayer(actor, 9);
            var agent = actor.AddComponent<NavMeshAgent>(); agent.radius = 0.35f; agent.height = 2;
            agent.acceleration = 14; agent.angularSpeed = 300; agent.stoppingDistance = 0.45f;
            game.monster = actor.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Specimen home", new Vector3(-11, 0.05f, 48));
            game.monster.patrolPoints = new[] { Marker("Cage 1", new Vector3(-10, 0, 47)), Marker("Cage 2", new Vector3(-12, 0, 49)), Marker("Cage 3", new Vector3(-9, 0, 49)) };
        }

        private static VolumeProfile Atmosphere()
        {
            string path = Art + "/StationAtmosphere.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(); color.postExposure.Override(1.0f); color.contrast.Override(10); color.saturation.Override(-8);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.30f); bloom.threshold.Override(1.2f);
            profile.Add<Vignette>().intensity.Override(0.22f);
            profile.Add<FilmGrain>().intensity.Override(0.10f);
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
            profile.levelTitle = "Level 02 • Dòng điện cuối cùng";
            profile.roomTone = Clip("L02_RoomTone", true); profile.tensionBed = Clip("L02_Tension", true); profile.pursuitBed = Clip("L02_Pursuit", true);
            profile.creatureCall = Clip("L02_CreatureGrowl", false); profile.distantImpact = Clip("L02_BreakerImpact", false);
            profile.detectionStinger = Clip("L02_DetectionSting", false);
            profile.captureStinger = first.captureStinger; profile.breathing = first.breathing;
            profile.rewindSweep = first.rewindSweep; profile.alarmPulse = first.alarmPulse;
            profile.roomVolume = 0.34f; profile.tensionVolume = 0.37f; profile.pursuitVolume = 0.50f; profile.scareVolume = 0.86f;
            if (create) AssetDatabase.CreateAsset(profile, Profile); else EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioClip Clip(string name, bool loop)
        {
            string path = Root + "/Audio/Level02/" + name + ".wav";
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
            var item = new GameObject("Station practical light"); item.transform.SetParent(props); item.transform.position = p;
            var light = item.AddComponent<Light>(); light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            return light;
        }
        private static Transform Marker(string name, Vector3 p)
        { var item = new GameObject(name); item.transform.SetParent(mechanisms); item.transform.position = p; return item.transform; }
        private static void SetLayer(GameObject item, int layer)
        { foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer; }
    }
}
