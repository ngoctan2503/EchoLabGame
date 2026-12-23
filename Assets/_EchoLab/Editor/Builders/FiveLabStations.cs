using System.Collections.Generic;
using EchoLab.Gameplay;
using UnityEngine;

namespace EchoLab.Editor
{
    public sealed partial class FiveLabBuilder
    {
        private void Device(GameObject obj, LabDeviceType kind, string label, int index=0)
        {
            var device = obj.AddComponent<LabDevice>();
            device.kind=kind;
            device.label=label;
            device.index=index;
            devices.Add(device);
        }

        private void PlaceDevices()
        {
            room = mechanisms;
            lab.idle=amber;
            lab.green=green;
            Note(plan.first,0);
            Note(plan.second,1);
            if (lab.level <= 2)
            {
                var cabinet = new GameObject("Tủ bảo mật").transform;
                cabinet.SetParent(mechanisms);
                room = cabinet;
                Locker();
                cabinet.RotateAround(Center(plan.vault),Vector3.up,lab.level==1 ? -90 : 90);
            }
            else BuildInstruments();

            if (lab.level >= 2) BuildCabinets();
            room = mechanisms;
            // All stations sit off the main crossing so both paths remain walkable.
            lab.consoleStatus = Console(0,"ECHO",LabDeviceType.Recorder,"Lắp "+lab.item+"  /  Ghi vòng 90 s");
            lab.consoleStatus.text="– "+lab.item.ToUpperInvariant();
            lab.gateStatus = Console(plan.release,"LIÊN ĐỘNG",LabDeviceType.Release,"Mở khóa liên động");
            if (plan.speaker>=0) Console(plan.speaker,"LOA",LabDeviceType.Speaker,"Phát xung").text=lab.PulseDuration+" s";
            if (plan.inlet>=0)
            {
                Console(plan.inlet,"VAN NẠP",LabDeviceType.Valve,"Mở van nạp",0).text="14 s";
                Console(plan.outlet,"VAN LỌC",LabDeviceType.Valve,"Mở van lọc",1).text="UV";
            }
            lab.plates = new LoopPlate[plan.pads.Length];
            for(int i=0; i<plan.pads.Length; i++)
            {
                var c=Center(plan.pads[i]);
                string id=i==0 ? "A" : "B";
                var t = new GameObject("Bệ " + id).transform;
                t.SetParent(room);
                t.position = c;
                var plate=lab.plates[i]=t.gameObject.AddComponent<LoopPlate>();
                plate.plateId=id;
                plate.halfSize=new Vector2(1.15f,1.15f);
                plate.idleMaterial=Load("PlateIdle");
                plate.activeMaterial=green;
                var tile=Box("Plate",c.x,.025f,c.z,2.32f,.05f,2.32f,plate.idleMaterial);
                tile.transform.SetParent(t,true);
                plate.surface=tile.GetComponent<Renderer>();
                foreach(int side in new[]{-1,1})
                {
                    Box("Rim",c.x+side*1.16f,.035f,c.z,.055f,.04f,2.32f,amber).transform.SetParent(t,true);
                    Box("Rim",c.x,.035f,c.z+side*1.16f,2.32f,.04f,.055f,amber).transform.SetParent(t,true);
                }
                var letter=Text(id,c.x,.06f,c.z,0,1.3f,1.25f,white);
                letter.transform.rotation=Quaternion.Euler(90,0,0);
                letter.transform.SetParent(t,true);
                Board("BỆ  /  "+id,c.x,2.74f,c.z+1.38f,0,2.12f,amber);
                Board("BỆ  /  "+id,c.x,2.74f,c.z+1.53f,180,2.12f,amber);
            }
            ExitDoor();
            lab.devices=devices.ToArray();
        }

        private void Note(int index,int number)
        {
            var c=Center(index);
            float x=c.x+2.68f,z=c.z+1.5f;
            Box("Files",x,.53f,z,1.65f,1.06f,.82f,metal,true);
            Device(Box("Report",x,1.34f,z,.64f,.53f,.09f,white,true),LabDeviceType.Note,"Đọc phiếu 0"+(number+1),number);
            for(int j=0;j<4;j++) Box("Line",x,1.22f+j*.071f,z-.05f,.39f,.014f,.01f,black);
            Board("HỒ SƠ   0"+(number+1),x,1.99f,z+.07f,0,1.98f,cyan);
        }

        private TextMesh Console(int index,string name,LabDeviceType kind,string label,int number=0)
        {
            var c=Center(index);
            float x=c.x-2.54f, z=c.z+.82f;
            Box(name,x,.87f,z,1.72f,1.74f,.63f,black,true);
            Box("Trim",x,.33f,z-.32f,1.52f,.064f,.09f,metal);
            Device(Box("Switch",x,1.37f,z-.36f,1.38f,.56f,.14f,metal,true),kind,label,number);
            Box("Power",x,.88f,z-.33f,1.18f,.06f,.07f,cyan);
            Board(name,x,2.12f,z,0,2.35f,cyan);
            var display=Text("– CẦU CHÌ     ",x,1.37f,z-.45f,0,1.22f,.215f,white);
            display.text="OFFLINE";
            return display;
        }

        private void Locker()
        {
            var c=Center(plan.vault);
            float x=c.x,z=c.z+2.72f;
            Box("Vault",x,1.35f,z,5.82f,2.7f,.27f,black,true);
            Box("Shelf",x,.62f,z-.44f,5.9f,.15f,.73f,metal,true);
            lab.indicators = new Renderer[3];
            for(int i=0;i<3;i++)
            {
                float buttonX=x+(i-1)*1.91f;
                string name=((char)('A'+i))+"  /  "+lab.buttons[i];
                Device(Box(name,buttonX,1.8f,z-.25f,1.76f,.69f,.23f,metal,true),LabDeviceType.Button,name,i);
                lab.indicators[i]=Box("Selection",buttonX,2.2f,z-.27f,1.73f,.055f,.2f,amber).GetComponent<Renderer>();
                Text(name,buttonX,1.8f,z-.39f,0,1.6f,.27f,white);
            }
            lab.lockStatus=Text(lab.level==1?"HỒ SƠ  0/2":"MẠCH HỞ",x,2.46f,z-.24f,0,2.3f,.24f,cyan);
            lab.lid=Box("Cover",x,1.05f,z-.86f,2.48f,.76f,.09f,black,true).transform;
            lab.coverText = Text("KHÓA",x,1.05f,z-.93f,0,1.1f,.19f,amber);
            lab.coverText.transform.SetParent(lab.lid,true);
            foreach(int side in new[]{-1,1}) Box("Panel",x+side*1.30f,1.04f,z-.48f,.17f,.77f,.78f,black,true);
            var item=Box(lab.item,x,.97f,z-.48f,.68f,.31f,.28f,green,true);
            Device(item,LabDeviceType.Item,"Nhặt "+lab.item);
            foreach (var side in new[]{-1,1})
                Box("Contact",x+.29f*side,.97f,z-.48f,.11f,.34f,.35f,metal).transform.SetParent(item.transform,true);
            Board("TỦ  /  "+lab.item.ToUpperInvariant(),x,3.02f,z,0,4.25f,amber);
        }

        private void ExitDoor()
        {
            Vector3 d=Center(plan.exit).normalized;
            var at=d*20.3f;
            float yaw=Quaternion.LookRotation(d).eulerAngles.y;
            lab.gate=Box("Exit shutter",at.x,1.79f,at.z,4.06f,3.6f,.34f,metal,true).transform;
            lab.gate.rotation=Quaternion.Euler(0,yaw,0);
            var label=at-d*.34f;
            Text("EXIT   /   0"+lab.level,label.x,1.68f,label.z,yaw,3.22f,.54f,white).transform.SetParent(lab.gate,true);
            var header=at-d*.61f;
            Board("LỐI THOÁT",header.x,3.02f,header.z,yaw,3.9f,green);
            lab.exit=Marker("Exit sensor",d*24);
            Fixture(d.x*23,d.z*23,green);
            for(int i=-1;i<=1;i++)
            {
                var p=d*25.84f+Vector3.Cross(Vector3.up,d)*i;
                Box("Daylight",p.x,1.76f,p.z,.91f,3.44f,.15f,lab.level==5?white:green).transform.rotation=lab.gate.rotation;
            }
        }
    }
}
