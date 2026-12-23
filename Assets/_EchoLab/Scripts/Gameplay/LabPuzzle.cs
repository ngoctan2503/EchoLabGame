using UnityEngine;

namespace EchoLab.Gameplay
{
    // Dữ liệu được lưu trong từng scene. Mỗi cánh có thể dùng cho nhiều giai đoạn.
    public sealed partial class LabPuzzle : MonoBehaviour
    {
        public int level;
        public string title, story, item;
        public string[] roomNames, notes, buttons;
        public Vector2Int[] rooms, links;
        public string answer;
        public LabDevice[] devices;
        public LoopPlate[] plates;
        public Transform lid, gate, exit;
        public TextMesh lockStatus, consoleStatus, gateStatus, coverText;
        public int PulseDuration => level == 5 ? 18 : 7;
        public Renderer[] indicators;
        public Material idle, green;
        public bool[] Found { get; } = new bool[2];
        public bool Unlocked { get; private set; }
        public bool HasItem { get; private set; }
        public bool Installed { get; private set; }
        public bool Open { get; private set; }
        public bool Hunting { get; private set; }
        public bool ActiveCreature => Hunting || level >= 3;

        private EchoGame game;
        private string input = "";
        private float alarmEnd, valveEnd, pursuitAt;
        private int valve;
        private const int ValveDuration = 14;
        public int ValveSeconds => valve == 1 ? Mathf.CeilToInt(Mathf.Max(0, valveEnd - game.Elapsed)) : 0;
        private Vector3 closedLid, closedGate;
        private string lastStatus;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            if (lid) closedLid = lid.localPosition;
            closedGate = gate.localPosition;
        }

        public string Prompt(LabDevice device)
        {
            if (!device) return "";
            if (device.kind == LabDeviceType.Cabinet)
            {
                var cabinet = device.GetComponentInParent<LabCabinet>();
                return "E   /   " + (cabinet.Open ? "Đóng " : "Mở ") + (cabinet.shelter ? "tủ trú ẩn" : "tủ đồ");
            }
            if (device.kind == LabDeviceType.Hide || device.kind == LabDeviceType.Supply)
                if (!device.GetComponentInParent<LabCabinet>().Accessible) return "";
            if (device.kind == LabDeviceType.Instrument) return InstrumentPrompt(device.index);
            if (device.kind == LabDeviceType.Recorder)
            {
                if (Installed) return "Đã đồng bộ";
                if (!HasItem) return "E   /   Kiểm tra máy ECHO";
            }
            if (device.kind == LabDeviceType.Button && Unlocked) return "Đã mở";
            return "E   /   " + device.label;
        }

        public void Use(LabDevice device)
        {
            if (!game.InControl || !device || !device.gameObject.activeInHierarchy) return;
            EchoAudio.Instance.PlayUI(SoundCue.Switch);
            switch (device.kind)
            {
                case LabDeviceType.Cabinet:
                    device.GetComponentInParent<LabCabinet>().Toggle();
                    break;
                case LabDeviceType.Hide:
                    var shelter = device.GetComponentInParent<LabCabinet>();
                    if (shelter.Accessible && shelter.shelter) game.EnterLocker(shelter);
                    break;
                case LabDeviceType.Supply:
                    if (device.GetComponentInParent<LabCabinet>().Accessible) Collect(device);
                    break;
                case LabDeviceType.Instrument:
                    Adjust(device.index);
                    break;
                case LabDeviceType.Note:
                    Found[device.index] = true;
                    if (level==1 && !Unlocked && input == "") lockStatus.text = Found[0] && Found[1] ? "READY" : "HỒ SƠ  1/2";
                    game.SetPhase(GamePhase.Notebook);
                    break;
                case LabDeviceType.Button:
                    if (!Unlocked) Press(device.index);
                    break;
                case LabDeviceType.Item:
                    if (!Unlocked) return;
                    HasItem = true;
                    device.gameObject.SetActive(false);
                    consoleStatus.text = "SẴN SÀNG";
                    game.HUD.Notify("ĐÃ NHẶT", item);
                    break;
                case LabDeviceType.Recorder:
                    if (Installed) return;
                    if (!HasItem) { game.HUD.Notify("THIẾU LINH KIỆN", item); return; }
                    Installed = true;
                    consoleStatus.text = "REC  /  90 s";
                    game.BeginLoop();
                    break;
                case LabDeviceType.Speaker:
                    if (!Installed) { Offline(); return; }
                    SoundAlarm(false);
                    game.RecordSpeaker();
                    break;
                case LabDeviceType.Valve:
                    if (!Installed) { Offline(); return; }
                    TurnValve(device.index);
                    break;
                case LabDeviceType.Release:
                    if (!Installed) { Offline(); return; }
                    if (Ready()) UnlockExit();
                    else game.HUD.Notify("KHÓA LIÊN ĐỘNG", Status());
                    break;
            }
        }

        private void Offline() => game.HUD.Notify("NGOẠI TUYẾN", "Chưa có tín hiệu từ máy ECHO.");

        // Khóa dòng điện nhận hai nhánh theo bất kỳ thứ tự nào.
        private void Press(int index)
        {
            if (level == 2 && !collected[0])
            {
                game.HUD.Notify("MẠCH HỞ", "Thiếu tay gạt dự phòng.");
                return;
            }
            if (level == 1 && (!Found[0] || !Found[1]))
            {
                lockStatus.text = "HỒ SƠ  " + ((Found[0] ? 1 : 0) + (Found[1] ? 1 : 0)) + "/2";
                return;
            }
            string key = ((char)('A' + index)).ToString();
            if (input.Contains(key)) input = "";
            input += key;
            lockStatus.text = input;
            if (input.Length == answer.Length)
            {
                Unlocked = input == answer || level == 2 && input[0] == answer[1] && input[1] == answer[0];
                lockStatus.text = Unlocked ? "MỞ" : "SAI";
                if (Unlocked)
                {
                    coverText.text = "ĐÃ MỞ";
                    game.HUD.Notify("TỦ ĐÃ MỞ", item);
                }
                EchoAudio.Instance.PlayUI(Unlocked ? SoundCue.Success : SoundCue.Danger);
                if (!Unlocked) input = "";
            }
            for (int i = 0; i < indicators.Length; i++)
                indicators[i].sharedMaterial = Unlocked || input.Contains(((char)('A' + i)).ToString()) ? green : idle;
        }

        public void ResetLoop()
        {
            Open = Hunting = false;
            valve = 0;
            valveEnd = alarmEnd = 0;
            gate.localPosition = closedGate;
            foreach (var plate in plates) plate.SetOccupied(false);
            ResetPatrol();
        }

        public void ResetPatrol()
        {
            game.monster.gameObject.SetActive(ActiveCreature);
            if (ActiveCreature) game.monster.ResetForLoop();
        }

        public string RoleAt(Vector3 feet, bool sounded)
        {
            foreach (var plate in plates)
                if (plate.Contains(feet)) return plate.plateId;
            return sounded ? "LOA" : null;
        }

        public void SoundAlarm(bool replay)
        {
            if (!game.IsPlaying || Open) return;
            if (replay)
            {
                alarmEnd = game.Elapsed + PulseDuration;
                game.HUD.Notify("TÍN HIỆU ECHO", "Xung âm   /   " + PulseDuration + " s");
            }
            var speaker = System.Array.Find(devices, d => d.kind == LabDeviceType.Speaker);
            EchoAudio.Instance.PlayAt(SoundCue.Alarm, speaker.transform.position, 1);
            game.EmitNoise(speaker.transform.position, 80);
        }

        private void TurnValve(int index)
        {
            if (!plates[0].Occupied) { game.HUD.Notify("ÁP SUẤT THẤP", "Mất tiếp xúc tại bệ kín."); return; }
            if (valve == 2) { game.HUD.Notify("BUỒNG KHÍ", "Đã lọc khí."); return; }
            if (index == 0)
            {
                valve = 1;
                valveEnd = game.Elapsed + ValveDuration;
                game.HUD.Notify("ĐÃ NẠP ÁP SUẤT", "Van lọc chỉ nhận áp trong " + ValveDuration + " giây.");
            }
            else if (ValveSeconds > 0)
            {
                valve = 2;
                game.HUD.Notify("BUỒNG KHÍ", "Đã lọc khí. Khóa liên động sẵn sàng.");
            }
            else game.HUD.Notify("CHƯA CÓ ÁP SUẤT", "Van lọc chưa nhận được áp từ van nạp.");
        }

        private bool Ready()
        {
            if (!Installed) return false;
            foreach (var plate in plates) if (!plate.Occupied) return false;
            if (level == 3 || level == 5) return alarmEnd > game.Elapsed;
            if (level == 4) return valve == 2;
            return true;
        }

        private string Status()
        {
            if (Open) return "ĐÃ MỞ";
            if (!Installed) return "MẤT ĐIỆN";
            if (level == 3) return alarmEnd > game.Elapsed ? "SÓNG  " + Mathf.CeilToInt(alarmEnd - game.Elapsed) : "MẤT SÓNG";
            if (level == 5 && plates[0].Occupied && plates[1].Occupied && alarmEnd <= game.Elapsed) return "MẤT SÓNG";
            if (level == 4 && valve == 1) return "ÁP  " + ValveSeconds + " s";
            if (Ready()) return "SẴN SÀNG";
            if (level == 4 && plates[0].Occupied) return "CHƯA LỌC";
            return plates.Length == 1 ? "BỆ  A  –" :
                "A  " + (plates[0].Occupied ? "+" : "–") + "     B  " + (plates[1].Occupied ? "+" : "–");
        }

        private void UnlockExit()
        {
            if (Open) return;
            Open = true;
            pursuitAt = Time.time + 1.4f;

            EchoAudio.Instance.PlayUI(SoundCue.Door);
        }

        private void Update()
        {
            if (!game.InControl) return;
            if (level == 3 && !HasItem) ScanRadio();
            if (lid && Unlocked) lid.localPosition = Vector3.MoveTowards(lid.localPosition, closedLid + Vector3.up * 1.2f, 3 * Time.deltaTime);
            if (valve == 1 && ValveSeconds == 0)
            {
                valve = 0;
                game.HUD.Notify("ĐÃ XẢ ÁP", "Có thể nạp lại ngay trong vòng này.");
            }
            string status = Status();
            if (status != lastStatus) gateStatus.text = lastStatus = status;
            if (!Open) return;
            gate.localPosition = Vector3.MoveTowards(gate.localPosition, closedGate + Vector3.up * 3.65f, 4 * Time.deltaTime);
            if (level == 2 && !Hunting && Time.time >= pursuitAt)
            {
                Hunting = true;
                ResetPatrol();
                game.monster.Hear(gateStatus.transform.position, 80f);
            }
            if (Vector3.Distance(game.Player.transform.position, exit.position) < 1.95f)
            {
                EchoAudio.Instance.PlayUI(SoundCue.Success);
                game.SetPhase(GamePhase.Victory);
            }
        }
    }
}
