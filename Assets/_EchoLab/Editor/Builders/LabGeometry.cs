using System;
using System.Linq;
using System.Collections.Generic;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EchoLab.Editor
{
    public sealed partial class FiveLabBuilder
    {
        private const string Root = "Assets/_EchoLab/";
        private readonly List<LabDevice> devices = new List<LabDevice>();
        private readonly HashSet<Vector2Int> floorPlan = new HashSet<Vector2Int>();
        private readonly Material wall = Load("Wall"), floor = Load("Floor"), metal = Load("Metal"), black = Load("Carbon"),
            cyan = Load("Cyan"), amber = Load("Amber"), green = Load("PlateActive"), white = Load("White"), ink = Load("WorldSigns");
        private Transform room, geometry, detail, mechanisms, actors;
        private LabLayout plan;
        private LabPuzzle lab;
        private EchoGame game;
        private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Generated/" + name + ".mat");

        private void Region(int left,int right,int bottom,int top)
        {
            for (int x=left; x<right; x+=2)
                for (int z=bottom; z<top; z+=2) floorPlan.Add(new Vector2Int(x+1,z+1));
        }

        private void Shell()
        {
            foreach (var row in floorPlan.GroupBy(c => c.y).OrderBy(g=>g.Key))
            {
                foreach (var cell in row.OrderBy(c=>c.x))
                {
                    int x=cell.x, z=cell.y;
                    if (!floorPlan.Contains(cell + Vector2Int.left*2))
                    {
                        int count=1;
                        while (floorPlan.Contains(cell + Vector2Int.right*(2*count))) count++;
                        Box("Floor",x+count-1,-.12f,z,count*2,.24f,2,floor,true);
                        Box("Ceiling",x+count-1,3.72f,z,count*2,.24f,2,black,true);
                    }
                    foreach (var direction in new[]{Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down})
                    {
                        if (floorPlan.Contains(cell+direction*2)) continue;
                        int dx=direction.x, dz=direction.y;
                        Box("Insulated wall",x+dx,1.8f,z+dz,dx==0?2.04f:.2f,3.6f,dz==0?2.04f:.2f,wall,true);
                        Box("Skirting",x+dx*.89f,.17f,z+dz*.89f,dx==0?2.02f:.08f,.34f,dz==0?2.02f:.08f,black);
                    }
                }
            }
        }

        private void Bench(float x,float z)
        {
            Box("Worktop",x,.98f,z,3.4f,.12f,1.2f,metal,true);
            foreach(int side in new[]{-1,1}) Box("Base",x+side*1.18f,.46f,z,.82f,.92f,1.12f,black,true);
            Box("Work light",x,.96f,z-.615f,3.1f,.04f,.035f,cyan);
        }

        private void Prop(string name,float x,float z,float height,float yaw)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/Environment/Props/PF_"+name+".prefab");
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.transform.SetParent(room);
            obj.transform.rotation=Quaternion.Euler(0,yaw,0);
            var renderers=obj.GetComponentsInChildren<Renderer>();
            Bounds bounds=renderers[0].bounds;
            foreach(var r in renderers) bounds.Encapsulate(r.bounds);
            obj.transform.localScale *= Mathf.Min(height/bounds.size.y, 2.65f/Mathf.Max(bounds.size.x,bounds.size.z));
            bounds=renderers[0].bounds;
            foreach(var r in renderers) bounds.Encapsulate(r.bounds);
            obj.transform.position += new Vector3(x,0,z)-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        }

        private void Strip(float x,float z,bool across,Material accent)
        {
            Box("Floor route",x,.012f,z,across?1.91f:.075f,.018f,across?.075f:1.91f,accent);
        }

        private void Fixture(float x,float z,Material accent)
        {
            Box("Canopy",x,3.49f,z,2.9f,.18f,.55f,metal);
            Box("Diffuser",x,3.38f,z,2.65f,.044f,.4f,accent);
            var lamp=new GameObject("Practical").AddComponent<Light>();
            lamp.transform.SetParent(room);
            lamp.transform.position=new Vector3(x,3.15f,z);
            lamp.color=accent==amber?new Color(1,.55f,.27f):new Color(.53f,.85f,.94f);
            lamp.range=10f;
            lamp.intensity=10f;
            if (accent == amber)
            {
                var pulse = lamp.gameObject.AddComponent<AtmospherePulse>();
                pulse.target = lamp;
                pulse.baseIntensity = lamp.intensity;
                pulse.seed = Mathf.Abs(x+z);
                pulse.unstable = true;
            }
        }

        private void Board(string title,float x,float y,float z,float yaw,float width,Material color)
        {
            var board=Box("Wayfinding",x,y,z,width,.62f,.1f,black);
            board.transform.rotation=Quaternion.Euler(0,yaw,0);
            var p=board.transform.position-board.transform.forward*.075f;
            Text(title,p.x,p.y,p.z,yaw,width-.32f,.34f,color);
        }

        private TextMesh Text(string title,float x,float y,float z,float yaw,float width,float height,Material color)
        {
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font.RequestCharactersInTexture(title+"ABC",64);
            var label=new GameObject(title).AddComponent<TextMesh>();
            label.transform.SetParent(room);
            label.transform.SetPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));
            label.font=font;
            label.text=title;
            label.fontSize=64;
            label.characterSize=1;
            label.anchor=TextAnchor.MiddleCenter;
            label.color=color==amber?new Color(1,.74f,.36f):color==cyan?new Color(.43f,1,.95f):color==black?Color.black:Color.white;
            var renderer=label.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=ink;
            var size=renderer.localBounds.size;
            label.characterSize=Mathf.Min(width/Mathf.Max(.1f,size.x),height/Mathf.Max(.1f,size.y));
            return label;
        }

        private GameObject Box(string name,float x,float y,float z,float w,float h,float d,Material mat,bool solid=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;
            go.transform.SetParent(room);
            go.transform.position=new Vector3(x,y,z);
            go.transform.localScale=new Vector3(w,h,d);
            go.GetComponent<Renderer>().sharedMaterial=mat;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
