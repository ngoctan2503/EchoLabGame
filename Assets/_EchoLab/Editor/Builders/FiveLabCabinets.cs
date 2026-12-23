using EchoLab.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace EchoLab.Editor
{
    public sealed partial class FiveLabBuilder
    {
        private void BuildCabinets()
        {
            int[] stock = lab.level switch
            {
                2 => new[]{3},
                3 => new[]{5},
                4 => new[]{1,2},
                _ => new[]{5,6,8}
            };
            for(int i=1; i<lab.rooms.Length; i++)
            {
                if(string.IsNullOrEmpty(lab.roomNames[i])) continue;
                if(i != plan.vault || lab.level == 5)
                    Cabinet(i, false, System.Array.IndexOf(stock,i));
                if(i!=plan.first && i!=plan.second && i!=plan.vault &&
                   !(lab.level==5 && (i==2 || i==4)))
                    Cabinet(i, true, -1);
            }
        }

        private void Cabinet(int index, bool shelter, int supply)
        {
            var obj = new GameObject((shelter ? "Tủ trú ẩn • " : "Tủ đồ • ") + lab.roomNames[index]);
            room = obj.transform;
            room.SetParent(mechanisms);
            var unit = obj.AddComponent<LabCabinet>();
            unit.shelter = shelter;
            Device(obj,LabDeviceType.Cabinet,"Khung tủ",index);
            unit.roomIndex = index;
            var accent = shelter ? cyan : amber;
            var back = Box("Back",0,1.26f,.65f,1.66f,2.52f,.12f,black,true);
            foreach(int side in new[]{-1,1})
            {
                Box("Frame",side*.79f,1.26f,0,.1f,2.52f,1.4f,metal,true);
                Box("Edge",side*.79f,1.34f,-.72f,.044f,2.29f,.045f,accent);
            }
            Box("Roof",0,2.49f,0,1.66f,.08f,1.4f,black,true);
            Box("Sill",0,.06f,-.65f,1.56f,.12f,.14f,metal);
            var handle = Box("Switch",0,2.36f,-.72f,1.45f,.28f,.16f,black,true);
            Device(handle,LabDeviceType.Cabinet,"Cửa tủ",index);
            Text(shelter?"TRÚ ẨN":"TỦ ĐỒ",0,2.36f,-.82f,0,1.27f,.18f,accent);
            var door = unit.door = new GameObject("Rolling door").transform;
            door.SetParent(room,false);
            Device(door.gameObject,LabDeviceType.Cabinet,"Cửa tủ",index);
            var parent=room;
            room=door;
            Box("Shutter",0,.72f,-.715f,1.48f,1.44f,.075f,metal,true);
            Box("Header",0,2.03f,-.715f,1.48f,.37f,.075f,metal,true);
            if(shelter)
            {
                for(int i=0;i<2;i++)
                    Box("Slat",0,1.47f+i*.34f,-.72f,1.48f,.045f,.09f,black,true);
            }
            else Box("Panel",0,1.65f,-.715f,1.48f,.43f,.075f,metal,true);
            Box("Pull",0,1.08f,-.8f,.52f,.09f,.12f,black,true);
            Box("Mark",0,1.24f,-.76f,.62f,.035f,.02f,accent);
            for(int i=0;i<4;i++) Box("Slot",0,.22f+i*.09f,-.76f,1.04f,.04f,.02f,black);
            room=parent;
            if(shelter)
            {
                Device(back,LabDeviceType.Hide,"Vào tủ và đóng cửa",index);
                // Bậc chắn để người chơi dùng E thay vì đi xuyên cửa đang đóng.
                Box("Threshold",0,.32f,-.56f,1.48f,.64f,.09f,black,true);
                unit.inside = back.GetComponent<LabDevice>();
            }
            else
            {
                Box("Rail",0,.58f,-.61f,1.48f,.12f,.09f,metal,true);
                foreach(float y in new[]{.36f,.96f,1.78f})
                    Box("Shelf",0,y,0,1.54f,.07f,1.23f,metal,true);
                for(int i=0;i<3;i++)
                    Box("Case",-.41f+i*.36f,.56f,.12f,.31f,.32f,.57f,black,true);
                if(supply>=0)
                {
                    string name=lab.supplies[supply];
                    var parcel = new GameObject(name);
                    parcel.transform.SetParent(room);
                    parcel.transform.position = new Vector3(0,1.22f,-.32f);
                    parcel.AddComponent<BoxCollider>().size = new Vector3(.92f,.47f,.49f);
                    Device(parcel,LabDeviceType.Supply,"Nhặt "+name,supply);
                    unit.inside=parcel.GetComponent<LabDevice>();
                    DrawSupply(parcel.transform, supply);
                    Text(name,0,.95f,-.634f,0,1.22f,.115f,cyan).transform.SetParent(parcel.transform,true);

                }
            }
            var obstacle=obj.AddComponent<NavMeshObstacle>();
            obstacle.shape=NavMeshObstacleShape.Box;
            obstacle.size=new Vector3(1.66f,2.5f,1.43f);
            obstacle.center=Vector3.up*1.25f;
            obstacle.carving=true;
            room.position=Center(index)+new Vector3(2.94f,0,shelter?3.07f:-3.07f);
            if(!shelter) room.rotation=Quaternion.Euler(0,180,0);
            room=mechanisms;
        }

        // Hình riêng cho từng vật tư. Chỉ vật cha nhận tương tác.
        private void DrawSupply(Transform parcel, int index)
        {
            Transform parent = room;
            room = parcel;
            if(lab.level==2)
            {
                Box("Mount",0,1.05f,-.26f,.53f,.1f,.36f,black);
                Box("Stem",0,1.22f,-.26f,.065f,.32f,.065f,metal);
                Box("Grip",0,1.38f,-.26f,.54f,.095f,.12f,amber);
            }
            else if(lab.level==3)
            {
                Box("Cassette",0,1.2f,-.32f,.77f,.4f,.14f,black);
                Box("Strip",0,1.34f,-.399f,.7f,.04f,.02f,white);
                foreach(int sign in new[]{-1,1})
                {
                    Box("Reel",sign*.19f,1.2f,-.4f,.145f,.145f,.025f,white).transform.Rotate(0,0,45);
                    Box("Hub",sign*.19f,1.2f,-.42f,.064f,.064f,.025f,black);
                }
            }
            else if(lab.level==4 && index==0)
            {
                Box("Filter",0,1.2f,-.31f,.76f,.41f,.24f,metal);
                for(int i=-4;i<=4;i++) Box("Pleat",i*.074f,1.2f,-.44f,.035f,.34f,.04f,white);
            }
            else if(lab.level==4)
            {
                Box("Pipe",0,1.13f,-.32f,.78f,.19f,.19f,metal);
                foreach(int sign in new[]{-1,1}) Box("Coupling",sign*.33f,1.13f,-.32f,.075f,.255f,.255f,amber);
            }
            else
            {
                Box("Card",0,1.18f,-.32f,.61f,.36f,.055f,white);
                Box("Chip",-.17f,1.18f,-.357f,.13f,.1f,.02f,amber);
                Box("Band",0,1.29f,-.357f,.61f,.055f,.02f,black);
                Text(lab.supplies[index].Substring(4),.1f,1.15f,-.36f,0,.23f,.17f,black);
            }
            Box("Pickup",0,1.008f,-.54f,.8f,.023f,.06f,green);
            room = parent;
        }

        private void BuildInstruments()
        {
            lab.readouts = new TextMesh[3];
            if (lab.level == 5)
            {
                int[] stations={4,3,2};
                for(int i=0;i<3;i++)
                {
                    var p=Center(stations[i]);
                    float x=p.x+2.8f, z=p.z+2.84f;
                    Box("Card reader",x,1.1f,z,1.7f,2.2f,.52f,black,true);
                    Device(Box("Scan",x,1.36f,z-.31f,1.53f,.64f,.12f,metal,true),LabDeviceType.Instrument,lab.supplies[i],i);
                    lab.readouts[i]=Text("ĐÃ XÁC THỰC",x,1.36f,z-.39f,0,1.32f,.19f,amber);
                    lab.readouts[i].text="THIẾU THẺ";
                    Board("TRẠM  "+lab.supplies[i].Substring(4),x,2.4f,z,0,1.86f,cyan);
                }
                return;
            }
            room=new GameObject(lab.level==3?"Phòng thu • Chỉnh sóng":"Kiểm định • Chênh áp").transform;
            room.SetParent(mechanisms);
            Box("Equipment",0,1.18f,2.92f,4.92f,2.36f,.76f,black,true);
            bool radio=lab.level==3;
            string[] labels=radio?new[]{"DÒ SÓNG","GIỮ KÊNH","GHI BĂNG"}:new[]{"TRÁI","PHẢI","GHÉP LỌC"};
            Board(radio?"MÁY GHI   /   KÊNH":"MÁY GHÉP   /   BAR",0,2.76f,2.75f,0,4.69f,cyan);
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*1.58f;
                var pad=Box(labels[i],x,1.43f,2.46f,1.44f,.89f,.2f,metal,true);
                Device(pad,LabDeviceType.Instrument,labels[i],i);
                Text(labels[i],x,2.1f,2.49f,0,1.37f,.23f,white);
                lab.readouts[i]=Text("HOÀN TẤT",x,1.43f,2.34f,0,1.31f,.29f,amber);
                lab.readouts[i].text=radio ? (i==0?"DÒ":i==1?"40":"GHI") : (i==2?"TỔNG 0":"0 bar");

                for(int k=0;k<6;k++)
                    Box("Scale",x-.5f+k*.2f,.76f,2.5f,.063f,.11f+k*.047f,.09f,i==2?green:cyan);
            }
            room.position=Center(plan.vault);
            if(!radio) room.rotation=Quaternion.Euler(0,180,0);
            room=mechanisms;
        }
    }
}
