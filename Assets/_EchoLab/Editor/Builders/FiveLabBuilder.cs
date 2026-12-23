using System;
using System.Linq;
using EchoLab.Gameplay;
using EchoLab.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EchoLab.Editor
{
    public sealed partial class FiveLabBuilder
    {
        [MenuItem("ECHO LAB/Levels/Rebuild five scenes from templates")]
        public static void Generate()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("ECHO LAB", "Dựng lại 5 scene sẽ ghi đè chỉnh sửa thủ công trong các scene này.", "Dựng lại", "Hủy")) return;
            for (int i=1; i<=EchoSceneCatalog.LevelPaths.Length; i++) new FiveLabBuilder().Build(i);
            EditorBuildSettings.scenes = EchoSceneCatalog.LevelPaths.Select(p => new EditorBuildSettingsScene(p,true)).ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(EchoSceneCatalog.Level01Path);
        }

        private void Build(int level)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            game = new GameObject("00 • Game Director").AddComponent<EchoGame>();
            lab = game.Lab = game.gameObject.AddComponent<LabPuzzle>();
            plan = new LabLayout(lab, level);
            geometry = new GameObject("01 • Architecture").transform;
            detail = new GameObject("02 • Rooms & lighting").transform;
            mechanisms = new GameObject("03 • Puzzles").transform;
            actors = new GameObject("04 • Actors").transform;
            SetAtmosphere();
            FloorPlan();
            Furnish();
            PlaceDevices();
            MakeActors();
            BakeNavigation();
            game.gameObject.AddComponent<WorldSignage>();
            if (!EditorSceneManager.SaveScene(scene, EchoSceneCatalog.LevelPaths[level-1])) throw new Exception("Save scene " + level);
        }

        private void SetAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.23f,.3f,.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.026f,.053f,.064f);
            RenderSettings.fogDensity = .033f;
            var volume = detail.gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root+"Art/Generated/FacilityAtmosphere.asset");
        }

        private Vector3 Center(int index)
        {
            var p = lab.rooms[index];
            return new Vector3(p.x, 0, p.y);
        }

        private void FloorPlan()
        {
            room = geometry;
            for (int i=0; i<lab.rooms.Length; i++)
            {
                var c = lab.rooms[i];
                if (lab.roomNames[i] != "") Region(c.x-4,c.x+4,c.y-4,c.y+4);
            }
            foreach (var link in lab.links)
            {
                var a=lab.rooms[link.x]; var b=lab.rooms[link.y];
                Region(Math.Min(a.x,b.x)-2,Math.Max(a.x,b.x)+2,Math.Min(a.y,b.y)-2,Math.Max(a.y,b.y)+2);
            }
            var end = lab.rooms[plan.exit];
            Region(end.x*3/2-2, end.x*3/2+2, end.y*3/2-2, end.y*3/2+2);
            Region(Math.Min(end.x,end.x*3/2)-2, Math.Max(end.x,end.x*3/2)+2,
                Math.Min(end.y,end.y*3/2)-2, Math.Max(end.y,end.y*3/2)+2);
            Shell();
        }

        private void Furnish()
        {
            for (int i=0; i<lab.rooms.Length; i++)
            {
                if (lab.roomNames[i] == "") continue;
                room = new GameObject(lab.roomNames[i]).transform;
                room.SetParent(detail);
                var c=Center(i);
                float x=c.x, z=c.z;
                Material color = i == plan.exit ? green : (lab.level+i)%3==0 ? amber : cyan;
                Fixture(x,z,color);
                if (i == 0)
                {
                    Board("0" + lab.level + "   /   " + lab.title.ToUpperInvariant(),0,3.08f,1.15f,0,4.6f,cyan);
                    if (lab.level > 1)
                    {
                        Box("Information panel",2.6f,1.21f,1.58f,1.77f,2.42f,.42f,metal,true);
                        for(int k=0;k<lab.level;k++)
                            Box("Meter",2.05f+k*.26f,1.42f,1.355f,.16f,.55f+k*.16f,.055f,color);
                    }
                }
                if (i == plan.vault && lab.level >= 3) { /* Leave space for the instrument. */ }
                else if (i == 0 || i == plan.vault) Prop("HospitalCabinet02",x-3.2f,z-3.2f,2.25f,25);
                else if (lab.level == 1) Prop("HospitalBed",x-2.8f,z-2.9f,1.1f,72);
                else if (lab.level == 2 || lab.level == 5) Prop("Generator",x-2.75f,z-2.7f,1.7f,60);
                else Prop("HospitalWheelchair",x-2.9f,z-2.7f,1.56f,45);
                if (lab.level == 1 || i == 0 || (lab.level == 2 && i == plan.vault))
                    Prop("HospitalIVBagHolder",x+3.1f,z-3.1f,2.15f,-34);
                if (i != plan.vault) Prop("HospitalCabinet01",x-3.1f,z+3.12f,2.1f,150);
                if (lab.level == 1 && i != plan.first && i != plan.second && i != plan.vault && i != 0)
                    Prop("HospitalBench",x+2.9f,z+3.13f,1.1f,180);
                for (int k=0;k<3;k++)
                {
                    Box("Duct",x-1.1f+.27f*k,3.31f,z,.17f,.17f,7.98f,metal);
                    Box("Vent",x-3.86f,.7f+k*.19f,z+2.97f,.12f,.08f,1.55f,black);
                }
                // Door headers name the next room, never the solution.
                foreach (var edge in lab.links)
                {
                    if (edge.x!=i && edge.y!=i) continue;
                    int other = edge.x==i ? edge.y : edge.x;
                    var d=(Center(other)-c).normalized;
                    var at=c+d*3.85f;
                    Board(lab.roomNames[other].ToUpperInvariant(),at.x,2.83f,at.z,Quaternion.LookRotation(d).eulerAngles.y,3.89f,white);
                    Vector3 right = Vector3.Cross(Vector3.up,d);
                    foreach(int sign in new[]{-1,1})
                    {
                        var p=at+right*(1.94f*sign);
                        Box("Jamb",p.x,1.72f,p.z,.17f,3.42f,.17f,metal,true);
                        p-=d*.1f;
                        Box("Guide light",p.x,1.52f,p.z,.067f,2.82f,.067f,color);
                    }
                }
            }
            room = detail;
            foreach (var edge in lab.links)
            {
                var mid=(Center(edge.x)+Center(edge.y))*.5f;
                bool across = lab.rooms[edge.x].y == lab.rooms[edge.y].y;
                Fixture(mid.x,mid.z,edge.x%2==0?white:amber);
                for(int step=-3;step<=3;step+=2)
                    Strip(mid.x+(across?step:1.67f),mid.z+(across?1.67f:step),across,amber);
                for(int j=0;j<3;j++)
                {
                    float side=-1.84f+j*.20f;
                    Box("Utility pipe",mid.x+(across?0:side),3.08f,mid.z+(across?side:0),across?8f:.16f,.16f,across?.16f:8f,metal);
                }
                if(edge.x!=0)
                {
                    float side=edge.x%2==0 ? 1.42f : -1.42f;
                    Box("Service unit",mid.x+(across?0:side),.84f,mid.z+(across?side:0),across?2.1f:1.03f,1.68f,across?1.03f:2.1f,black,true);
                    Box("Stripe",mid.x+(across?0:side),1.46f,mid.z+(across?side:0),across?2.12f:1.05f,.08f,across?1.05f:2.12f,amber);
                }
            }
        }

        private Transform Marker(string name, Vector3 point)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(actors);
            t.position = point;
            return t;
        }

        private GameObject Actor(string path, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/"+path+".prefab");
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.transform.SetParent(actors);
            foreach (var child in obj.GetComponentsInChildren<Transform>(true)) child.gameObject.layer=layer;
            return obj;
        }

        private void MakeActors()
        {
            var player = Actor("Player/PF_Player",8);
            game.spawn = Marker("Player spawn",new Vector3(0,.04f,-2.5f));
            player.transform.SetPositionAndRotation(game.spawn.position,Quaternion.identity);
            game.Player = player.GetComponent<FirstPersonController>();
            game.playerCamera = player.GetComponentInChildren<Camera>();
            game.playerCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            game.playerCamera.farClipPlane = 80;
            var view = game.playerCamera.transform.Find("PF_FirstPerson_FlashlightArms");
            if (view)
            {
                view.localPosition += new Vector3(-.035f,-.055f,0);
                view.GetComponentInChildren<Light>().intensity = 9;
            }
            game.audioProfile = AssetDatabase.LoadAssetAtPath<HorrorAudioProfile>(Root+"Audio/Profiles/"+EchoSceneCatalog.SceneName(lab.level)+".asset");
            game.scarePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/Characters/PF_MonsterIdle.prefab");
            game.echoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/Characters/PF_TimeEcho.prefab");
            game.echoMaterials = new[]{Load("Echo_Cyan"),Load("Echo_Lilac"),Load("Echo_Amber")};
            var creature = Actor("Characters/PF_MonsterWalk",9);
            creature.transform.position = Center(plan.nest)+Vector3.up*.05f;
            var agent = creature.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius=.35f; agent.height=2; agent.acceleration=12; agent.angularSpeed=240; agent.stoppingDistance=.45f;
            game.monster = creature.AddComponent<MonsterBrain>();
            game.monster.home = Marker("Containment",creature.transform.position);
            int[] route = lab.level switch
            {
                3 => new[]{1,5,4,0,2,7,2,6},
                4 => new[]{4,5,1,0,2,7,3,8},
                5 => new[]{4,5,1,6,2,0,3,8},
                _ => new[]{1,plan.nest}
            };
            game.monster.patrolPoints = route.Select(i => Marker("Patrol " + i,Center(i))).ToArray();
            creature.SetActive(false);
        }

        private void BakeNavigation()
        {
            var surface = geometry.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string path=Root+"Art/Generated/DemoNav"+lab.level+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (!existing) AssetDatabase.CreateAsset(surface.navMeshData,path);
            else
            {
                EditorUtility.CopySerialized(surface.navMeshData,existing);
                surface.RemoveData();
                surface.navMeshData=existing;
                surface.AddData();
            }
        }
    }
}
