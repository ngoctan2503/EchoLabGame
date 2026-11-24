using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 08: the simulation block. Each real Echo carries a code (shown on the HUD and on a tag above its head). Two control points each have a real
    /// verification pad (sensor, steady lamp, plaque that matches an Echo code) beside a simulated pad (flickering lamp, wrong code, a projection standing on it).
    /// A gate opens while a real Echo with the right code stands on its real pad. Colour is never the discriminator: projections copy the Echo colours.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelEightPuzzle : MonoBehaviour
    {
        public VerifyPad[] pads;
        public LoopInteractable[] scanners;       // 0 = real demo Echo, 1 = simulated projection
        public TextMesh[] scannerScreens;
        public Renderer[] demoSensors;            // plate under each demo figure
        public Material sensorOn, sensorOff;
        public TextMesh[] echoTags;               // one tag per possible Echo, moved above the live Echo actor
        public LoopInteractable terminal, authLog;
        public Renderer terminalLamp;
        public Material okMat, offMat;
        public Transform[] demoTags;
        public string LastMessage { get; private set; } = "CHƯA CÓ ECHO NÀO TRÊN BỆ";
        private readonly string[] codes = new string[3];
        private readonly bool[] gateOpen = new bool[2];
        private readonly float[] scanUntil = new float[2];
        private readonly string[] scanText = new string[2];
        private readonly List<string> log = new List<string>();
        private readonly Dictionary<VerifyPad, string> padState = new Dictionary<VerifyPad, string>();
        private float nextFakeNotice;
        private EchoGame game;

        public bool GateOpen(int index) => index >= 0 && index < 2 && gateOpen[index];
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 64.8f && p.z < 68f;
        public string Code(int slot) => codes[Mathf.Clamp(slot, 0, 2)];

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            var rng = new System.Random(Environment.TickCount ^ GetInstanceID());
            var used = new HashSet<int>();
            for (int i = 0; i < 3; i++)
            {
                int value;
                do value = rng.Next(0x100, 0x1000); while (!used.Add(value));
                codes[i] = value.ToString("X3");
            }
            // Real pads show the Echo code they accept; simulated pads show a near-miss that no Echo will ever carry.
            foreach (var pad in pads)
            {
                string good = Code(pad.checkpoint);
                pad.requirement = pad.isReal ? good : NearMiss(good, used);
                if (!pad.isReal) used.Add(Convert.ToInt32(pad.requirement, 16));
                SetText(pad.plaque, "AUTH PAD  " + (pad.checkpoint + 1) + "\nREQUIRES  REC-" + pad.requirement);
            }
            for (int i = 0; i < echoTags.Length; i++) { SetText(echoTags[i], "REC-" + Code(i)); echoTags[i].gameObject.SetActive(false); }
        }

        private static string NearMiss(string code, HashSet<int> used)
        {
            int value = Convert.ToInt32(code, 16);
            for (int bit = 0; bit < 12; bit += 4)
            {
                int candidate = value ^ (1 << bit);
                if (candidate >= 0x100 && !used.Contains(candidate)) return candidate.ToString("X3");
            }
            return ((value + 7) % 0xE00 + 0x100).ToString("X3");
        }

        private static void SetText(TextMesh label, string text)
        {
            if (label == null || label.text == text) return;
            label.font.RequestCharactersInTexture(text, label.fontSize, label.fontStyle);
            label.text = text;
        }

        private EchoPlayback EchoOn(VerifyPad pad)
        {
            foreach (var echo in game.Echoes)
                if (echo != null && echo.gameObject.activeSelf && pad.plate.Contains(echo.transform.position)) return echo;
            return null;
        }

        private void Update()
        {
            if (game == null) return;
            bool playing = game.IsPlaying;
            var player = game.Player.transform.position;
            gateOpen[0] = gateOpen[1] = false;
            foreach (var pad in pads)
            {
                var echo = playing ? EchoOn(pad) : null;
                pad.Occupant = echo != null ? Code(echo.Slot) : "";
                pad.Valid = pad.isReal && echo != null && pad.Occupant == pad.requirement;
                pad.Mismatch = pad.isReal && echo != null && !pad.Valid;
                if (pad.Valid) gateOpen[pad.checkpoint] = true;
                pad.RefreshLamp(Time.unscaledTime);
                string state = pad.Valid ? "valid" : pad.Mismatch ? "mismatch:" + pad.Occupant : echo != null ? "fake:" + pad.Occupant : "";
                padState.TryGetValue(pad, out var previous);
                if ((previous ?? "") != state)
                {
                    padState[pad] = state;
                    if (state.StartsWith("valid")) AddLog(pad.Name + ": REC-" + pad.Occupant + " khớp mã yêu cầu → CỬA " + (pad.checkpoint + 1) + " MỞ");
                    else if (state.StartsWith("mismatch")) AddLog(pad.Name + ": REC-" + pad.Occupant + " KHÔNG khớp REC-" + pad.requirement + " → cửa đóng");
                    else if (state.StartsWith("fake")) AddLog(pad.Name + ": REC-" + pad.Occupant + " đứng trên bệ nhưng KHÔNG có tín hiệu cảm biến (bệ mô phỏng)");
                }
                if (playing && !pad.isReal && pad.plate.Contains(player) && Time.unscaledTime > nextFakeNotice)
                {
                    nextFakeNotice = Time.unscaledTime + 6f;
                    LastMessage = "BỆ MÔ PHỎNG  /  KHÔNG CÓ CẢM BIẾN";
                    game.Notify("BỆ MÔ PHỎNG", "Đèn bệ này chớp tắt và mã không khớp bất kỳ bản ghi nào của bạn. Không có cảm biến ở đây: hãy dùng bệ có đèn ổn định và mã khớp HUD.");
                }
            }
            for (int i = 0; i < scannerScreens.Length; i++)
            {
                bool showing = Time.unscaledTime < scanUntil[i];
                SetText(scannerScreens[i], showing ? scanText[i] : "SCANNER READY\nPRESS E");
            }
            // Live Echoes carry their code in a tag above the head; the tags are fixed scene objects moved here each frame.
            var camera = game.playerCamera;
            for (int i = 0; i < echoTags.Length; i++)
            {
                var tag = echoTags[i];
                EchoPlayback owner = null;
                foreach (var echo in game.Echoes) if (echo != null && echo.Slot == i) { owner = echo; break; }
                tag.gameObject.SetActive(owner != null);
                if (owner == null) continue;
                tag.transform.position = owner.transform.position + Vector3.up * 2.35f;
                if (camera != null) tag.transform.rotation = Quaternion.LookRotation(tag.transform.position - camera.transform.position);
            }
            if (terminalLamp != null) terminalLamp.sharedMaterial = game.AccessGranted ? okMat : offMat;
        }

        private void AddLog(string line)
        {
            log.Add(game.Elapsed.ToString("00") + "s  " + line);
            if (log.Count > 14) log.RemoveAt(0);
        }

        public string Prompt(LoopInteractable device)
        {
            switch (device.kind)
            {
                case DeviceKind.AuthScanner: return "E  /  Quét " + (device.relayIndex == 0 ? "hình chiếu bên trái" : "hình chiếu bên phải");
                case DeviceKind.AuthLog: return "E  /  Đọc nhật ký xác thực";
                default: return game.AccessGranted ? "Cửa ra đã mở" : "E  /  Truy cập dữ liệu khu cấp nguồn";
            }
        }

        public bool Scan(LoopInteractable device, bool echo)
        {
            if (echo) return false;
            int i = Mathf.Clamp(device.relayIndex, 0, 1);
            scanUntil[i] = Time.unscaledTime + 12f;
            scanText[i] = i == 0
                ? "AUTH OK\nREC-DEMO  (mã xác thực)\nSENSOR  ACTIVE  ●"
                : "NO AUTH CODE\nSIM FLAG  (hình chiếu)\nSENSOR  NONE  ○";
            EchoAudio.Instance?.PlayUI(i == 0 ? SoundCue.Confirm : SoundCue.Danger);
            AddLog("Máy quét thử: " + (i == 0 ? "hình chiếu trái có mã REC-DEMO và kích hoạt cảm biến" : "hình chiếu phải không có mã và không kích hoạt cảm biến"));
            return false;
        }

        public bool OpenLog(LoopInteractable device, bool echo)
        {
            if (echo) return false;
            var text = new StringBuilder();
            text.AppendLine("Nhật ký thiết bị xác thực / vòng " + game.LoopNumber.ToString("00") + "\n");
            text.AppendLine("Mã sẽ cấp: ECHO 01 = REC-" + Code(0) + "   ECHO 02 = REC-" + Code(1) + "   ECHO 03 = REC-" + Code(2) + "\n");
            text.AppendLine("Quy tắc: một cổng chỉ mở khi Echo THẬT có mã khớp bảng đứng trên bệ THẬT (đèn ổn định). Hình chiếu giả luôn thiếu mã hoặc không kích hoạt cảm biến; màu sắc không dùng để xác thực.\n");
            if (log.Count == 0) text.AppendLine("(Chưa có sự kiện xác thực nào trong vòng này.)");
            foreach (var line in log) text.AppendLine(line);
            game.ShowJournal("Nhật ký xác thực", text.ToString());
            return false;
        }

        public bool UseTerminal(LoopInteractable device, bool echo)
        {
            if (echo || game.AccessGranted) return false;
            game.AccessGranted = true;
            PlayerPrefs.SetString("EchoLab.Notebook.Level8", "Khu cấp nguồn E-09: ba bộ ngắt điện ở ba nhánh; cô lập lần lượt từng nhánh."); PlayerPrefs.Save();
            game.BeginEscape();
            return false;
        }

        public void OnEscapeUnlocked()
        {
            LastMessage = "PHÒNG GIÁM SÁT  /  DỮ LIỆU KHU CẤP NGUỒN";
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("DỮ LIỆU KHU CẤP NGUỒN ĐÃ LƯU", "Khu cấp nguồn E–09 có ba bộ ngắt điện ở ba nhánh. Thông tin đã vào sổ tay chiến dịch; cửa ra đã mở.");
        }

        public string HudStatus()
        {
            return "ĐIỂM KIỂM SOÁT 1  " + (gateOpen[0] ? "●  CỬA MỞ" : "○  ĐÓNG") + "     ĐIỂM KIỂM SOÁT 2  " + (gateOpen[1] ? "●  CỬA MỞ" : "○  ĐÓNG")
                + "\nMÃ ECHO  REC-" + Code(0) + "  ·  REC-" + Code(1) + "  ·  REC-" + Code(2)
                + "\nĐÃ QUA  " + game.Elapsed.ToString("00.0") + "s  /  90s";
        }

        public string WaitingText()
        {
            var p = game.Player.transform.position;
            foreach (var pad in pads)
                if (pad.Mismatch) return pad.Name + "  /  MÃ REC-" + pad.Occupant + " KHÔNG KHỚP REC-" + pad.requirement;
            if (gateOpen[0] && gateOpen[1]) return "HAI ĐIỂM KIỂM SOÁT ĐÃ MỞ  /  ĐI THẲNG ĐẾN PHÒNG GIÁM SÁT";
            return "";
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 64.8f) return "LỐI RA  /  KHU CẤP NGUỒN";
            if (p.z > 52f) return "PHÒNG GIÁM SÁT  /  HÌNH CHIẾU";
            if (p.z > 34f) return "KHU KIỂM SOÁT 2  /  BỆ XÁC THỰC";
            if (p.z > 16f) return "KHU KIỂM SOÁT 1  /  BỆ XÁC THỰC";
            return p.z > 10f ? "HÀNH LANG" : "PHÒNG KIỂM CHỨNG  /  ECHO THẬT VÀ GIẢ";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            if (recording.frames.Count == 0) return "TUYẾN DI CHUYỂN";
            int slot = game.Recordings.IndexOf(recording);
            if (slot < 0) slot = game.Recordings.Count;
            string prefix = "REC-" + Code(slot);
            var end = recording.frames[recording.frames.Count - 1].position;
            foreach (var pad in pads) if (pad.plate.Contains(end)) return prefix + "  /  " + pad.Name;
            return prefix + "  /  TUYẾN DI CHUYỂN";
        }

        public void Objective(out string title, out string hint)
        {
            const string rule = "So mã trên bảng bệ với mã ECHO trên HUD; bệ thật có đèn ổn định, bệ giả chớp tắt và có hình chiếu đứng trên.";
            if (game.AccessGranted) { title = "Đi qua cửa ra"; hint = "Dữ liệu khu cấp nguồn đã vào sổ tay. Đi thẳng về phía bắc."; }
            else if (gateOpen[0] && gateOpen[1]) { title = "Vào phòng giám sát"; hint = "Cả hai cổng đã mở. Đến máy tính ở phòng giám sát (E) để lấy dữ liệu khu cấp nguồn."; }
            else if (game.Recordings.Count == 0) { title = "Ghi Echo 01 lên bệ THẬT của điểm kiểm soát 1"; hint = rule + " Quét thử hai hình chiếu ở phòng đầu nếu cần."; }
            else if (!gateOpen[0] && game.Recordings.Count < 2) { title = "Cổng 1 chưa mở: kiểm tra bệ và mã"; hint = "Echo 01 phải đứng trên bệ thật có bảng REC-" + Code(0) + ". " + rule + " ESC → Bỏ Echo cuối để ghi lại."; }
            else if (!gateOpen[0]) { title = "Cổng 1 chưa mở: kiểm tra bệ và mã"; hint = "Echo 01 phải đứng trên bệ thật có bảng REC-" + Code(0) + ". Đọc nhật ký xác thực để xem lý do. ESC → Bỏ Echo cuối để ghi lại."; }
            else if (game.Recordings.Count < 2) { title = "Qua cổng 1, ghi Echo 02 lên bệ THẬT của điểm 2"; hint = "Echo 02 mang mã REC-" + Code(1) + ". " + rule; }
            else { title = "Chờ cả hai Echo vào đúng bệ thật"; hint = "Echo 01 giữ điểm 1 và Echo 02 giữ điểm 2. Nếu cổng không mở, đọc nhật ký xác thực."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            gateOpen[0] = gateOpen[1] = false;
            padState.Clear(); log.Clear();
            Array.Clear(scanUntil, 0, scanUntil.Length);
            LastMessage = "CHƯA CÓ ECHO NÀO TRÊN BỆ";
            if (pads != null) foreach (var pad in pads) { pad.Occupant = ""; pad.Valid = pad.Mismatch = false; }
        }
    }
}
