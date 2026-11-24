using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 09: the power-feed block. A permission station must be held (by the player or an Echo) at the moment a breaker is thrown.
    /// Breaker A opens gate A; breaker B (only after A) opens gate B and closes the old west route; breaker C (only after B) isolates the last branch and unlocks the core.
    /// Every cut is a latch for the rest of the loop and darkens the branch it isolates. All state returns to the start on every loop.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelNinePuzzle : MonoBehaviour
    {
        public LoopPlate station;
        public Renderer stationLamp;
        public TextMesh stationText;
        public LoopInteractable[] breakers;        // 0 = A, 1 = B, 2 = C
        public Renderer[] breakerLamps;
        public TextMesh[] breakerTexts;
        public LoopInteractable model, powerLog;
        public Renderer[] modelLamps;              // station, A, B, C, old route
        public TextMesh modelText;
        public Light[] zone0Lights, zone1Lights, zone2Lights;
        public Light cellLight;
        public Material red, amber, green;
        public string LastMessage { get; private set; } = "CHƯA CÓ BỘ NGẮT NÀO ĐƯỢC CẮT";
        private readonly bool[] cut = new bool[3];
        private readonly float[] cutAt = new float[3];
        private readonly List<string> log = new List<string>();
        private readonly Dictionary<Light, float> baseIntensity = new Dictionary<Light, float>();
        private readonly Dictionary<Light, Color> baseColor = new Dictionary<Light, Color>();
        private float demoStart = -1f, nextFailNotice;
        private bool wasStation;
        private EchoGame game;
        private static readonly string[] Names = { "A", "B", "C" };

        public bool Cut(int index) => index >= 0 && index < 3 && cut[index];
        public bool StationHeld => station != null && station.Occupied;

        /// <summary>
        /// Used when a breaker is thrown: the plate's own flag refreshes in LateUpdate, so an Echo that arrives on the very frame its partner
        /// replays a recorded cut would be missed. Anyone within a hand's width of the plate counts as holding it at that instant.
        /// </summary>
        private bool StationReady()
        {
            if (station == null) return false;
            if (station.Occupied) return true;
            if (Near(game.Player.transform.position)) return true;
            foreach (var echo in game.Echoes) if (echo != null && echo.gameObject.activeSelf && Near(echo.transform.position)) return true;
            return false;
        }

        private bool Near(Vector3 feet)
        {
            Vector3 local = station.transform.InverseTransformPoint(feet);
            return Mathf.Abs(local.x) <= station.halfSize.x + 0.35f && Mathf.Abs(local.z) <= station.halfSize.y + 0.35f && local.y >= -0.4f && local.y < 1.1f;
        }
        /// <summary>Door 0 = gate A, door 1 = gate B, door 2 = the old west route (open until B is cut).</summary>
        public bool DoorOpen(int index) => index == 0 ? cut[0] : index == 1 ? cut[1] : !cut[1];
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 76.4f && p.z < 80f;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            foreach (var set in new[] { zone0Lights, zone1Lights, zone2Lights })
                foreach (var light in set) if (light != null) { baseIntensity[light] = light.intensity; baseColor[light] = light.color; }
        }

        private static void SetText(TextMesh label, string text)
        {
            if (label == null || label.text == text) return;
            label.font.RequestCharactersInTexture(text, label.fontSize, label.fontStyle);
            label.text = text;
        }

        private string Preview(int i)
        {
            switch (i)
            {
                case 0: return "MỞ cổng A  /  cô lập nhánh 1 (hành lang trung tâm tối)";
                case 1: return "MỞ cổng B  /  ĐÓNG tuyến cũ phía tây  /  cô lập nhánh 2";
                default: return "cô lập nhánh 3  /  MỞ lối vào lõi E-09";
            }
        }

        private string Blocker(int i)
        {
            if (cut[i]) return "";
            if (i > 0 && !cut[i - 1]) return "bộ ngắt " + Names[i - 1] + " phải được cắt trước";
            if (!StationReady()) return "trạm cho phép đang trống";
            return "";
        }

        public string Prompt(LoopInteractable device)
        {
            switch (device.kind)
            {
                case DeviceKind.BreakerModel: return demoStart >= 0 ? "MÔ HÌNH ĐANG CHẠY  /  QUAN SÁT ĐÈN" : "E  /  Xem mô hình bộ ngắt (14 giây)";
                case DeviceKind.PowerLog: return "E  /  Đọc nhật ký nguồn và trạng thái tuyến đường";
                default:
                    int i = Mathf.Clamp(device.relayIndex, 0, 2);
                    if (cut[i]) return "Bộ ngắt " + Names[i] + " đã cắt";
                    string block = Blocker(i);
                    return block != "" ? "Bộ ngắt " + Names[i] + " bị khóa  /  " + block : "E  /  Cắt bộ ngắt " + Names[i] + "  →  " + Preview(i);
            }
        }

        public bool PlayModel(LoopInteractable device, bool echo)
        {
            // The scale model is an explanation aid: it never counts as a recorded action.
            if (echo || demoStart >= 0) return false;
            demoStart = game.Elapsed;
            game.Notify("MÔ HÌNH BỘ NGẮT", "Quan sát đèn: trạm giữ → cắt A mở cổng A → cắt B mở cổng B và đóng tuyến cũ → cắt C mở lõi. Không có trạm giữ thì bộ ngắt bị khóa.");
            return false;
        }

        public bool OpenLog(LoopInteractable device, bool echo)
        {
            if (echo) return false;
            var text = new StringBuilder();
            text.AppendLine("Nhật ký nguồn / vòng " + game.LoopNumber.ToString("00") + "\n");
            text.AppendLine("TRẠM CHO PHÉP: " + (StationHeld ? "đang được giữ" : "TRỐNG"));
            for (int i = 0; i < 3; i++) text.AppendLine("Bộ ngắt " + Names[i] + ": " + (cut[i] ? "ĐÃ CẮT lúc " + cutAt[i].ToString("00") + "s" : "chưa cắt"));
            text.AppendLine("Cổng A: " + (cut[0] ? "MỞ" : "ĐÓNG") + "    Cổng B: " + (cut[1] ? "MỞ" : "ĐÓNG") + "    Tuyến cũ phía tây: " + (!cut[1] ? "MỞ" : "ĐÓNG") + "\n");
            text.AppendLine("Quy tắc: cắt A khi trạm đang được giữ. Cắt B chỉ sau A. Cắt C chỉ sau B. Trạng thái trở về ban đầu ở mỗi vòng mới; Echo giữ trạm phải đến trước.\n");
            if (log.Count == 0) text.AppendLine("(Chưa có sự kiện nào trong vòng này.)");
            foreach (var line in log) text.AppendLine(line);
            game.ShowJournal("Nhật ký nguồn", text.ToString());
            return false;
        }

        public bool ThrowBreaker(LoopInteractable device, bool echo)
        {
            int i = Mathf.Clamp(device.relayIndex, 0, 2);
            if (cut[i]) return false;
            string block = Blocker(i);
            if (block != "")
            {
                string line = echo ? "Một Echo thử cắt bộ ngắt " + Names[i] + " nhưng " + block + " → KHÔNG hiệu lực"
                    : "Bạn thử cắt bộ ngắt " + Names[i] + " nhưng " + block + " → khóa";
                AddLog(line);
                if (Time.unscaledTime > nextFailNotice)
                {
                    nextFailNotice = Time.unscaledTime + 2.5f;
                    LastMessage = "BỘ NGẮT " + Names[i] + " BỊ KHÓA  /  " + block.ToUpperInvariant();
                    game.Notify("BỘ NGẮT " + Names[i] + " BỊ KHÓA", (echo ? "Một Echo" : "Bạn") + " cắt bộ ngắt " + Names[i] + " nhưng " + block + "."
                        + (!StationHeld && !(i > 0 && !cut[i - 1]) ? " Echo giữ trạm cho phép phải đứng yên trên trạm từ trước đó." : ""));
                }
                return false;
            }
            cut[i] = true; cutAt[i] = game.Elapsed;
            AddLog("Bộ ngắt " + Names[i] + " cắt " + (echo ? "(Echo)" : "(bạn)") + " khi trạm đang được giữ → " + Preview(i));
            LastMessage = "BỘ NGẮT " + Names[i] + " ĐÃ CẮT";
            EchoAudio.Instance?.PlayAt(SoundCue.Impact, device.transform.position, 0.6f);
            if (i == 0) game.Notify("BỘ NGẮT A ĐÃ CẮT", "Cổng A mở. Hành lang trung tâm chìm vào ánh đèn khẩn cấp; trong lồng kính, sinh vật quay đầu về phía cổng vừa mở.");
            else if (i == 1) game.Notify("BỘ NGẮT B ĐÃ CẮT", "Cổng B mở. Tuyến cũ phía tây đã đóng; sơ đồ cập nhật. Nhánh 2 bị cô lập.");
            else
            {
                game.AccessGranted = true;
                game.BeginEscape();
            }
            return true;
        }

        public void OnEscapeUnlocked()
        {
            LastMessage = "NHÁNH C ĐÃ CÔ LẬP  /  LÕI E-09 MỞ";
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("NHÁNH C ĐÃ CÔ LẬP", "Cả ba nhánh nguồn đã bị cô lập theo đúng trình tự. Quyền tiếp cận lõi E–09 đã mở; đi thẳng về phía bắc.");
        }

        private void AddLog(string line)
        {
            log.Add(game.Elapsed.ToString("00") + "s  " + line);
            if (log.Count > 14) log.RemoveAt(0);
        }

        private void Update()
        {
            if (game == null) return;
            bool held = StationHeld && game.IsPlaying;
            if (held != wasStation) { wasStation = held; AddLog("Trạm cho phép " + (held ? "đang được giữ" : "bị bỏ trống")); }
            if (stationLamp != null) stationLamp.sharedMaterial = held ? green : red;
            SetText(stationText, held ? "PERMISSION STATION\nHELD  ●" : "PERMISSION STATION\nEMPTY  ○");
            for (int i = 0; i < 3; i++)
            {
                if (breakerLamps[i] != null) breakerLamps[i].sharedMaterial = cut[i] ? green : Blocker(i) != "" ? red : amber;
                SetText(breakerTexts[i], "BREAKER " + Names[i] + "\n" + (cut[i] ? "CUT  ●" : Blocker(i) != "" ? "LOCKED  ○" : "READY  ◇"));
            }
            ApplyZone(zone0Lights, cut[0], 1.4f);
            ApplyZone(zone1Lights, cut[1], 2.2f);
            ApplyZone(zone2Lights, cut[2], 3.1f);
            if (cellLight != null) cellLight.intensity = 1.6f + (cut[0] ? 0.8f : 0f) + (cut[1] ? 0.8f : 0f) + Mathf.Sin(Time.time * (3f + (cut[1] ? 4f : 0f))) * 0.3f;
            UpdateModel();
        }

        private void ApplyZone(Light[] lights, bool isolated, float phase)
        {
            if (lights == null) return;
            foreach (var light in lights)
            {
                if (light == null || !baseIntensity.TryGetValue(light, out var intensity)) continue;
                light.color = isolated ? Color.Lerp(baseColor[light], new Color(1f, 0.2f, 0.1f), 0.85f) : baseColor[light];
                light.intensity = isolated ? intensity * 0.18f * (0.8f + 0.2f * Mathf.Sin(Time.time * 2f + phase)) : intensity;
            }
        }

        private void UpdateModel()
        {
            if (modelLamps == null || modelLamps.Length < 5) return;
            if (demoStart < 0) { SetModel(false, false, false, false, false, true, "SCALE MODEL\nPRESS E"); return; }
            float t = game.Elapsed - demoStart;
            if (t >= 14f) { demoStart = -1f; SetModel(false, false, false, false, false, true, "SCALE MODEL\nPRESS E"); return; }
            if (t < 3f) SetModel(false, false, false, false, false, true, "NO STATION HELD\nBREAKERS LOCKED");
            else if (t < 6f) SetModel(true, true, false, false, false, true, "STATION HELD / A CUT\nGATE A OPEN");
            else if (t < 10f) SetModel(true, true, true, false, true, false, "B CUT (AFTER A)\nGATE B OPEN / OLD ROUTE CLOSED");
            else SetModel(true, true, true, true, true, false, "C CUT (AFTER B)\nCORE ACCESS OPEN");
        }

        private void SetModel(bool stationOn, bool a, bool b, bool c, bool gateB, bool oldRoute, string text)
        {
            if (modelText != null) modelText.text = text;
            modelLamps[0].sharedMaterial = stationOn ? green : red;
            modelLamps[1].sharedMaterial = a ? green : red;
            modelLamps[2].sharedMaterial = b ? green : red;
            modelLamps[3].sharedMaterial = c ? green : red;
            modelLamps[4].sharedMaterial = oldRoute ? green : red;
        }

        public string HudStatus()
        {
            return "TRẠM CHO PHÉP  " + (StationHeld ? "●  GIỮ" : "○  TRỐNG") + "     A  " + (cut[0] ? "✓" : "○") + "   B  " + (cut[1] ? "✓" : "○") + "   C  " + (cut[2] ? "✓" : "○")
                + "\nCỔNG A  " + (cut[0] ? "MỞ" : "ĐÓNG") + "     CỔNG B  " + (cut[1] ? "MỞ" : "ĐÓNG") + "     TUYẾN CŨ  " + (!cut[1] ? "MỞ" : "ĐÓNG")
                + "\nĐÃ QUA  " + game.Elapsed.ToString("00.0") + "s  /  90s";
        }

        public string WaitingText()
        {
            if (game.AccessGranted) return "NHÁNH C ĐÃ CÔ LẬP  /  ĐI THẲNG VÀO LÕI E–09";
            if (cut[1]) return "CỔNG B MỞ  /  TUYẾN CŨ ĐÃ ĐÓNG  /  ĐI ĐẾN BỘ NGẮT C";
            if (cut[0]) return "CỔNG A MỞ  /  CẮT B KHI TRẠM CHO PHÉP ĐANG ĐƯỢC GIỮ";
            return StationHeld ? "TRẠM CHO PHÉP ĐANG ĐƯỢC GIỮ  /  BỘ NGẮT A SẴN SÀNG" : "";
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 76.4f) return "LỐI VÀO LÕI  /  E–09";
            if (p.z > 56f) return "NHÁNH 3  /  BỘ NGẮT C";
            if (p.z > 50f) return "CỔNG B";
            if (p.z > 36f) return "NHÁNH 2  /  BỘ NGẮT B";
            if (p.z > 30f) return "CỔNG A";
            if (p.x < -10f) return "TUYẾN CŨ PHÍA TÂY";
            if (p.z > 16f) return "NHÁNH 1  /  TRẠM CHO PHÉP VÀ BỘ NGẮT A";
            return p.z > 10f ? "HÀNH LANG" : "PHÒNG CHUẨN BỊ  /  MÔ HÌNH BỘ NGẮT";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            if (recording.frames.Count == 0) return "TUYẾN DI CHUYỂN";
            var end = recording.frames[recording.frames.Count - 1].position;
            if (station != null && station.Contains(end)) return "GIỮ TRẠM CHO PHÉP";
            var parts = new List<string>();
            foreach (var e in recording.events)
                for (int i = 0; i < 3; i++)
                    if (e.targetId == "BREAKER_" + Names[i]) parts.Add("NGẮT " + Names[i] + "  " + e.time.ToString("0") + "s");
            return parts.Count > 0 ? string.Join("  /  ", parts) : "TUYẾN DI CHUYỂN";
        }

        public void Objective(out string title, out string hint)
        {
            const string rule = "Cắt A khi trạm đang được giữ; B chỉ sau A; C chỉ sau B. Mô hình ở phòng đầu và nhật ký nguồn giải thích từng bước.";
            if (game.AccessGranted) { title = "Vào lõi E–09"; hint = "Nhánh C đã cô lập. Đi thẳng về phía bắc qua cửa lõi."; }
            else if (game.Recordings.Count == 0) { title = "Ghi Echo 01 giữ trạm cho phép"; hint = "Đứng yên trên trạm ở hành lang trung tâm (bên trái), giữ R. " + rule; }
            else if (game.Recordings.Count == 1 && !cut[0]) { title = "Ghi Echo 02 cắt bộ ngắt A"; hint = "Echo 01 giữ trạm. Đến bộ ngắt A (tường bên phải) khi trạm đã có người, nhấn E rồi giữ R. " + rule; }
            else if (game.Recordings.Count == 2 && !cut[1]) { title = "Qua cổng A, ghi Echo 03 cắt bộ ngắt B"; hint = "Đợi Echo 02 cắt A, đi qua cổng A đến bộ ngắt B (nhánh 2), nhấn E rồi giữ R. Cổng B sẽ mở và tuyến cũ đóng."; }
            else if (!cut[2] && !cut[1]) { title = "Chờ ba Echo hoàn thành các bước"; hint = "Echo 01 giữ trạm, Echo 02 cắt A, Echo 03 cắt B. Đọc nhật ký nguồn nếu một bộ ngắt không hoạt động."; }
            else if (!cut[2]) { title = "Đến bộ ngắt C và cắt nhánh cuối"; hint = "Cổng B đã mở. Đi qua nhánh 3 đến bộ ngắt C (tường bên phải) và nhấn E khi trạm vẫn được giữ."; }
            else { title = "Vào lõi E–09"; hint = "Đi thẳng về phía bắc qua cửa lõi."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            for (int i = 0; i < 3; i++) { cut[i] = false; cutAt[i] = 0; }
            log.Clear(); demoStart = -1f; wasStation = false;
            LastMessage = "CHƯA CÓ BỘ NGẮT NÀO ĐƯỢC CẮT";
            foreach (var pair in baseIntensity) { if (pair.Key == null) continue; pair.Key.intensity = pair.Value; pair.Key.color = baseColor[pair.Key]; }
        }
    }
}
