using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 10: the core. Echo 1 holds the core power plate. Echo 2 runs the alarm chain (alpha, then beta within 25 s) which draws the creature away and opens the shutter for 30 s.
    /// Echo 3 holds the isolation plate (the rear door stays open) and then releases it: if the player is inside the core at that moment the core is sealed behind them.
    /// The core terminal only shuts the core down while power, seal and authentication are all valid, within 25 s of the seal.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelTenPuzzle : MonoBehaviour
    {
        public const float ChainWindow = 25f, LureSeconds = 30f, SyncWindow = 25f;
        public LoopPlate powerPlate, isoPlate;
        public Renderer powerLamp, isoLamp;
        public TextMesh powerText, isoText;
        public LoopInteractable[] alarms;           // 0 = alpha, 1 = beta
        public Renderer[] alarmLamps;
        public TextMesh[] alarmTexts;
        public LoopInteractable[] authPanels;       // three consoles, one matches the notebook code
        public TextMesh[] authTexts;
        public Renderer[] authLamps;
        public LoopInteractable terminal, planBoard;
        public Renderer terminalLamp;
        public TextMesh terminalText;
        public Light[] hallLights;                  // all hall lights, dimmed when the core is shut down
        public Light[] alarmHallLights;             // pulse red while the alarm chain runs
        public Light cellLight;
        public Transform coreMinMarker;
        public Material red, amber, green;
        public float coreMinZ = 76f;
        public string LastMessage { get; private set; } = "NGUỒN LÕI CHƯA ĐƯỢC GIỮ";
        private readonly string[] codes = new string[3];
        private int correct;
        private readonly List<string> log = new List<string>();
        private readonly Dictionary<Light, float> baseIntensity = new Dictionary<Light, float>();
        private readonly Dictionary<Light, Color> baseColor = new Dictionary<Light, Color>();
        private bool alphaDone, betaDone, sealedCore, authed, shutDown, wasIsoHeld, isoWasOpen, wasPower, returnNotified;
        private float alphaAt, betaAt, sealedAt, shutAt, nextFail;
        private EchoGame game;

        public string AuthCode => codes[correct];
        public bool PowerOn => powerPlate != null && powerPlate.Occupied;
        public bool IsoHeld => isoPlate != null && isoPlate.Occupied;
        public bool Sealed => sealedCore;
        public bool Authed => authed;
        public bool Lured => betaDone && game.Elapsed - betaAt <= LureSeconds;
        public bool ChainOpen => alphaDone && !betaDone && game.Elapsed - alphaAt <= ChainWindow;
        public bool WindowOpen => sealedCore && !shutDown && game.Elapsed - sealedAt <= SyncWindow;
        public float WindowLeft => sealedCore ? Mathf.Max(0f, SyncWindow - (game.Elapsed - sealedAt)) : 0f;
        /// <summary>Door 0 = shutter (open while the creature is lured away), door 1 = isolation rear door (open while the isolation plate is held).</summary>
        public bool DoorOpen(int index) => index == 0 ? Lured : IsoHeld && !sealedCore;
        public bool InCore(Vector3 p) => p.z > coreMinZ && Mathf.Abs(p.x) < 10.5f;
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 96.4f && p.z < 100f;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            var rng = new System.Random(System.Environment.TickCount ^ GetInstanceID());
            var used = new HashSet<int>();
            for (int i = 0; i < 3; i++)
            {
                int value;
                do value = rng.Next(1000, 10000); while (!used.Add(value));
                codes[i] = value.ToString();
            }
            correct = rng.Next(0, 3);
            for (int i = 0; i < authTexts.Length; i++) SetText(authTexts[i], "AUTH " + (i + 1) + "\n" + codes[i]);
            foreach (var light in hallLights) if (light != null) { baseIntensity[light] = light.intensity; baseColor[light] = light.color; }
            foreach (var light in alarmHallLights) if (light != null) { baseIntensity[light] = light.intensity; baseColor[light] = light.color; }
        }

        private static void SetText(TextMesh label, string text)
        {
            if (label == null || label.text == text) return;
            label.font.RequestCharactersInTexture(text, label.fontSize, label.fontStyle);
            label.text = text;
        }

        private void AddLog(string line)
        {
            log.Add(game.Elapsed.ToString("00") + "s  " + line);
            if (log.Count > 16) log.RemoveAt(0);
        }

        private void Fail(string title, string body, bool echo)
        {
            AddLog((echo ? "Echo: " : "Bạn: ") + body);
            if (Time.unscaledTime < nextFail) return;
            // Echoes failing while the plan is still being recorded would only be noise; the player's own failures and the final run are always explained.
            if (echo && game.Recordings.Count < 3) return;
            nextFail = Time.unscaledTime + 2.5f;
            LastMessage = title;
            game.Notify(title, body);
        }

        public string Prompt(LoopInteractable device)
        {
            switch (device.kind)
            {
                case DeviceKind.PlanBoard: return "E  /  Đọc bảng kế hoạch ba Echo";
                case DeviceKind.AlarmPanel:
                    if (device.relayIndex == 0) return alphaDone ? "Báo động α đã bật" : PowerOn ? "E  /  Bật báo động α  →  mở cửa sổ 25 giây cho báo động β" : "Báo động α bị khóa  /  nguồn lõi chưa được giữ";
                    return betaDone ? "Báo động β đã bật" : !alphaDone ? "Báo động β bị khóa  /  bật α trước" : !ChainOpen ? "Báo động β bị khóa  /  đã quá 25 giây sau α"
                        : PowerOn ? "E  /  Bật báo động β  →  sinh vật rời tuyến, cửa chắn mở 30 giây" : "Báo động β bị khóa  /  nguồn lõi chưa được giữ";
                case DeviceKind.AuthPanel: return authed ? "Xác thực đã được chấp nhận" : "E  /  Nhập mã " + codes[Mathf.Clamp(device.relayIndex, 0, 2)] + " (so với mã trong sổ tay)";
                default:
                    if (shutDown) return "Lõi E–09 đã ngừng hoạt động";
                    string block = TerminalBlocker();
                    return block != "" ? "Máy tính bị khóa  /  " + block : "E  /  Ngắt lõi E–09 (còn " + WindowLeft.ToString("0") + " giây)";
            }
        }

        private string TerminalBlocker()
        {
            if (!PowerOn) return "nguồn lõi chưa được giữ";
            if (!sealedCore) return "cửa cách ly chưa đóng sau lưng bạn";
            if (!authed) return "chưa xác thực bằng mã trong sổ tay";
            if (!WindowOpen) return "cửa sổ đồng bộ đã hết";
            return "";
        }

        public bool ReadPlan(LoopInteractable device, bool echo)
        {
            if (echo) return false;
            var text = new StringBuilder();
            text.AppendLine("Bảng kế hoạch Echo / vòng " + game.LoopNumber.ToString("00") + "\n");
            text.AppendLine("Echo 1: giữ nguồn lõi trên bệ NGUỒN đến hết vòng (điểm cuối phải nằm trên bệ).");
            text.AppendLine("Echo 2: bật báo động α rồi β trong 25 giây. Cửa chắn mở 30 giây sau β.");
            text.AppendLine("Echo 3: giữ bệ CÁCH LY (cửa sau mở) rồi bước ra: cửa sau đóng. Bạn phải đang ở trong lõi lúc đó. Bản ghi phải kết thúc sau bước nhả.");
            text.AppendLine("Bạn: qua cửa chắn khi nó mở, vào lõi trước lúc Echo 3 nhả, xác thực bằng mã trong sổ tay (H, trang 4), rồi ngắt lõi trong 25 giây sau khi cửa đóng.\n");
            for (int i = 0; i < game.Recordings.Count; i++) text.AppendLine("ECHO 0" + (i + 1) + " ghi được: " + game.Recordings[i].label);
            text.AppendLine();
            if (log.Count == 0) text.AppendLine("(Chưa có sự kiện nào trong vòng này.)");
            foreach (var line in log) text.AppendLine(line);
            game.ShowJournal("Bảng kế hoạch lõi", text.ToString());
            return false;
        }

        public bool Alarm(LoopInteractable device, bool echo)
        {
            int i = Mathf.Clamp(device.relayIndex, 0, 1);
            if (i == 0 ? alphaDone : betaDone) return false;
            if (!PowerOn) { Fail("BÁO ĐỘNG " + (i == 0 ? "α" : "β") + " BỊ KHÓA", "báo động cần nguồn lõi nhưng bệ NGUỒN đang trống. Echo giữ nguồn phải đến bệ trước.", echo); return false; }
            if (i == 1 && !alphaDone) { Fail("BÁO ĐỘNG β BỊ KHÓA", "β chỉ hoạt động sau α.", echo); return false; }
            if (i == 1 && !ChainOpen) { Fail("BÁO ĐỘNG β QUÁ HẠN", "đã quá 25 giây sau α, chuỗi báo động đã ngắt. Làm lại vòng để bật α sớm hơn.", echo); return false; }
            if (i == 0) { alphaDone = true; alphaAt = game.Elapsed; AddLog("Báo động α bật. Có 25 giây để bật β."); game.Notify("BÁO ĐỘNG α", "Còi vang khắp khu lõi. Bật β trong 25 giây để dẫn sinh vật rời tuyến."); }
            else
            {
                betaDone = true; betaAt = game.Elapsed;
                AddLog("Báo động β bật: sinh vật rời tuyến, cửa chắn mở trong 30 giây.");
                game.Notify("BÁO ĐỘNG β", "Sinh vật bị dẫn đi. Cửa chắn mở trong 30 giây; đi qua nhanh.");
            }
            EchoAudio.Instance?.PlayAt(SoundCue.Alarm, device.transform.position, 0.7f);
            return true;
        }

        public bool Auth(LoopInteractable device, bool echo)
        {
            if (authed) return false;
            int i = Mathf.Clamp(device.relayIndex, 0, 2);
            if (i != correct)
            {
                AddLog((echo ? "Echo: " : "Bạn: ") + "mã " + codes[i] + " KHÔNG khớp sổ tay.");
                if (!echo) { LastMessage = "MÃ KHÔNG KHỚP SỔ TAY"; game.Notify("MÃ KHÔNG KHỚP", "Mã " + codes[i] + " không phải mã trong sổ tay (H, trang 4). Thử bảng khác."); }
                EchoAudio.Instance?.PlayUI(SoundCue.Danger);
                return false;
            }
            authed = true;
            AddLog("Xác thực: mã " + codes[i] + " khớp sổ tay.");
            game.Notify("XÁC THỰC THÀNH CÔNG", "Mã khớp sổ tay. Giờ có thể ngắt lõi nếu nguồn còn được giữ và cửa sổ đồng bộ chưa hết.");
            return true;
        }

        public bool Shutdown(LoopInteractable device, bool echo)
        {
            if (echo || shutDown) return false;
            string block = TerminalBlocker();
            if (block != "")
            {
                string why = !PowerOn ? "Nguồn lõi đã mất: Echo 1 phải đứng yên trên bệ NGUỒN đến hết vòng."
                    : !sealedCore ? "Cửa cách ly chưa đóng sau lưng bạn: Echo 3 phải nhả bệ CÁCH LY khi bạn đã ở trong lõi."
                    : !authed ? "Chưa xác thực: so mã trong sổ tay (H, trang 4) với bảng AUTH 1–3 và nhấn E ở bảng khớp."
                    : "Cửa sổ đồng bộ 25 giây sau khi cửa đóng đã hết. Giữ R để làm lại vòng.";
                Fail("MÁY TÍNH BỊ KHÓA", why, false);
                nextFail = 0f;
                LastMessage = "MÁY TÍNH BỊ KHÓA  /  " + block.ToUpperInvariant();
                return false;
            }
            shutDown = true; shutAt = game.Elapsed;
            game.AccessGranted = true;
            AddLog("Lõi E–09 ngừng hoạt động.");
            game.BeginEscape();
            return true;
        }

        public void OnEscapeUnlocked()
        {
            LastMessage = "LÕI E–09 ĐÃ NGỪNG HOẠT ĐỘNG";
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("LÕI ĐÃ NGỪNG HOẠT ĐỘNG", "Hình ảnh và âm thanh của các vòng trước chồng lên nhau; các Echo mất ổn định. Lối thoát đã mở.");
        }

        private void Update()
        {
            if (game == null) return;
            bool playing = game.IsPlaying;
            bool power = PowerOn && playing, iso = IsoHeld && playing;
            if (power != wasPower) { wasPower = power; AddLog("Nguồn lõi " + (power ? "đang được giữ" : "bị bỏ trống")); }
            if (iso) isoWasOpen = true;
            // Isolation: released while the rear door was open and the player stands in the core -> sealed.
            if (playing && wasIsoHeld && !iso && isoWasOpen && !sealedCore)
            {
                if (InCore(game.Player.transform.position))
                {
                    sealedCore = true; sealedAt = game.Elapsed;
                    AddLog("Bệ cách ly được nhả: cửa sau đóng, lõi đã bịt kín. Cửa sổ đồng bộ 25 giây.");
                    game.Notify("CỬA CÁCH LY ĐÃ ĐÓNG", "Bạn đang ở trong lõi và cửa sau đã khép lại. Xác thực rồi ngắt lõi trong 25 giây.");
                    EchoAudio.Instance?.PlayAt(SoundCue.Impact, new Vector3(0, 1.5f, 73f), 0.9f);
                }
                else
                {
                    AddLog("Bệ cách ly được nhả khi bạn chưa vào lõi: cửa sau đã đóng, lõi không được bịt kín.");
                    if (game.Recordings.Count >= 3) Fail("CỬA CÁCH LY ĐÓNG KHI BẠN CHƯA VÀO LÕI", "bệ cách ly được nhả trước khi bạn qua cửa sau. Vào lõi sớm hơn hoặc ghi lại bước nhả của Echo 3 muộn hơn.", false);
                }
            }
            wasIsoHeld = iso;
            if (playing && betaDone && !Lured && !returnNotified && !shutDown)
            {
                returnNotified = true;
                game.Notify("SINH VẬT QUAY LẠI", "Báo động đã ngừng, sinh vật quay về tuyến và cửa chắn đóng lại.");
            }
            if (powerLamp != null) powerLamp.sharedMaterial = power ? green : red;
            if (isoLamp != null) isoLamp.sharedMaterial = sealedCore ? green : iso ? amber : red;
            SetText(powerText, power ? "CORE POWER\nHELD  ●" : "CORE POWER\nEMPTY  ○");
            SetText(isoText, sealedCore ? "ISOLATION\nSEALED  ●" : iso ? "ISOLATION\nHELD (DOOR OPEN)" : "ISOLATION\nEMPTY  ○");
            for (int i = 0; i < 2; i++)
            {
                bool done = i == 0 ? alphaDone : betaDone;
                string state = done ? "ON  ●" : !power ? "LOCKED  ○" : i == 1 && !ChainOpen ? "LOCKED  ○" : "READY  ◇";
                if (alarmLamps[i] != null) alarmLamps[i].sharedMaterial = done ? green : state == "READY  ◇" ? amber : red;
                SetText(alarmTexts[i], "ALARM " + (i == 0 ? "ALPHA" : "BETA") + "\n" + state);
            }
            for (int i = 0; i < authLamps.Length; i++) if (authLamps[i] != null) authLamps[i].sharedMaterial = authed && i == correct ? green : amber;
            if (terminalLamp != null) terminalLamp.sharedMaterial = shutDown ? green : TerminalBlocker() == "" ? amber : red;
            SetText(terminalText, shutDown ? "CORE E-09\nOFFLINE" : TerminalBlocker() == "" ? "CORE E-09\nSHUTDOWN READY  " + WindowLeft.ToString("0") + "s" : "CORE E-09\nLOCKED  ○");
            // Lighting: the alarm hall pulses red during the chain/lure; every light dims once the core is shut down.
            bool alarming = ChainOpen || Lured;
            foreach (var light in alarmHallLights)
            {
                if (light == null || !baseIntensity.ContainsKey(light)) continue;
                light.color = alarming ? Color.Lerp(baseColor[light], new Color(1f, 0.1f, 0.05f), 0.8f) : baseColor[light];
                light.intensity = baseIntensity[light] * (alarming ? 0.7f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 4f)) : 1f);
            }
            float dim = shutDown ? Mathf.Lerp(1f, 0.2f, Mathf.Clamp01((game.Elapsed - shutAt) / 2f)) : 1f;
            foreach (var light in hallLights) if (light != null && baseIntensity.ContainsKey(light)) light.intensity = baseIntensity[light] * dim;
            if (cellLight != null) cellLight.intensity = Lured ? 0.5f : 2.2f + 0.5f * Mathf.Sin(Time.time * 5f);
            if (shutDown) GlitchEchoes();
        }

        private void GlitchEchoes()
        {
            float t = game.Elapsed - shutAt;
            foreach (var echo in game.Echoes)
            {
                if (echo == null) continue;
                float scale = t > 3f ? 0.001f : Mathf.Lerp(1f, 0.001f, t / 3f) * (0.8f + 0.2f * Mathf.Sin(t * 40f));
                echo.transform.localScale = Vector3.one * Mathf.Max(0.001f, scale);
            }
        }

        public string HudStatus()
        {
            return "NGUỒN LÕI  " + (PowerOn ? "●  GIỮ" : "○  TRỐNG") + "     CÁCH LY  " + (sealedCore ? "●  ĐÃ ĐÓNG" : IsoHeld ? "◐  CỬA SAU MỞ" : "○  TRỐNG")
                + "\nBÁO ĐỘNG  α " + (alphaDone ? "✓" : "○") + "   β " + (betaDone ? "✓" : "○") + "     CỬA CHẮN  " + (Lured ? "MỞ " + Mathf.Max(0f, LureSeconds - (game.Elapsed - betaAt)).ToString("0") + "s" : "ĐÓNG")
                + "\nXÁC THỰC  " + (authed ? "✓" : "○") + "     ĐỒNG BỘ  " + (sealedCore && !shutDown ? WindowLeft.ToString("0") + "s" : "—") + "     " + game.Elapsed.ToString("00.0") + "s / 90s";
        }

        public string WaitingText()
        {
            if (game.AccessGranted) return "LÕI ĐÃ NGỪNG HOẠT ĐỘNG  /  LỐI THOÁT MỞ";
            if (sealedCore) return WindowOpen ? "ĐÃ BỊT KÍN  /  XÁC THỰC VÀ NGẮT LÕI TRONG " + WindowLeft.ToString("0") + " GIÂY" : "CỬA SỔ ĐỒNG BỘ ĐÃ HẾT  /  GIỮ R ĐỂ LÀM LẠI";
            if (betaDone && !Lured) return "SINH VẬT QUAY LẠI  /  CỬA CHẮN ĐÃ ĐÓNG";
            if (Lured) return "SINH VẬT BỊ DẪN ĐI  /  CỬA CHẮN MỞ " + Mathf.Max(0f, LureSeconds - (game.Elapsed - betaAt)).ToString("0") + " GIÂY";
            if (ChainOpen) return "BÁO ĐỘNG α ĐANG CHẠY  /  BẬT β TRONG " + Mathf.Max(0f, ChainWindow - (game.Elapsed - alphaAt)).ToString("0") + " GIÂY";
            return "";
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 96.4f) return "LỐI THOÁT  /  SAU LÕI";
            if (p.z > coreMinZ) return "LÕI E–09  /  MÁY TÍNH";
            if (p.z > 70f) return "CỬA CÁCH LY";
            if (p.z > 56f) return "TIỀN SẢNH LÕI  /  BỆ CÁCH LY";
            if (p.z > 50f) return "CỬA CHẮN";
            if (p.z > 36f) return "SẢNH BÁO ĐỘNG  /  α VÀ β";
            if (p.z > 30f) return "HÀNH LANG";
            if (p.z > 16f) return "SẢNH NGUỒN  /  BỆ NGUỒN LÕI";
            return p.z > 10f ? "HÀNH LANG" : "PHÒNG CHUẨN BỊ  /  BẢNG KẾ HOẠCH";
        }

        /// <summary>Longest continuous stay on a plate and whether the actor stepped off before the end of the recording.</summary>
        private static bool HoldSpan(LoopRecording recording, LoopPlate plate, out float from, out float to, out bool steppedOff)
        {
            from = to = 0; steppedOff = false;
            float bestStart = 0, bestEnd = 0, start = -1;
            for (int i = 0; i < recording.frames.Count; i++)
            {
                bool inside = plate.Contains(recording.frames[i].position);
                if (inside && start < 0) start = recording.frames[i].time;
                if ((!inside || i == recording.frames.Count - 1) && start >= 0)
                {
                    float end = inside ? recording.frames[i].time : recording.frames[i - 1].time;
                    if (end - start > bestEnd - bestStart) { bestStart = start; bestEnd = end; }
                    start = -1;
                }
            }
            from = bestStart; to = bestEnd;
            if (bestEnd - bestStart < 1f) return false;
            steppedOff = !plate.Contains(recording.frames[recording.frames.Count - 1].position);
            return true;
        }

        public string RecordingLabel(LoopRecording recording)
        {
            if (recording.frames.Count == 0) return "TUYẾN DI CHUYỂN";
            if (HoldSpan(recording, powerPlate, out float p0, out float p1, out bool pOff))
                return pOff ? "NGUỒN  " + p0.ToString("0") + "–" + p1.ToString("0") + "s  (đã nhả)" : "GIỮ NGUỒN LÕI  " + p0.ToString("0") + "s → hết vòng";
            if (HoldSpan(recording, isoPlate, out float i0, out float i1, out bool iOff))
                return iOff ? "GIỮ RỒI NHẢ CÁCH LY  " + i0.ToString("0") + "–" + i1.ToString("0") + "s" : "GIỮ CÁCH LY  " + i0.ToString("0") + "s → hết vòng (chưa nhả)";
            var parts = new List<string>();
            foreach (var e in recording.events)
            {
                if (e.targetId == "ALARM_ALPHA") parts.Add("BÁO ĐỘNG α  " + e.time.ToString("0") + "s");
                else if (e.targetId == "ALARM_BETA") parts.Add("BÁO ĐỘNG β  " + e.time.ToString("0") + "s");
                else if (e.targetId == "CORE_TERMINAL") parts.Add("NGẮT LÕI  " + e.time.ToString("0") + "s");
            }
            return parts.Count > 0 ? string.Join("  →  ", parts) : "TUYẾN DI CHUYỂN";
        }

        public void Objective(out string title, out string hint)
        {
            const string rule = "Echo 1 giữ nguồn; Echo 2 bật α rồi β; Echo 3 giữ rồi nhả cách ly khi bạn đã vào lõi. Bảng kế hoạch ở phòng đầu (E) tóm tắt vai trò.";
            int n = game.Recordings.Count;
            if (game.AccessGranted) { title = "Thoát khỏi lõi"; hint = "Lõi đã ngừng hoạt động. Đi thẳng về phía bắc."; }
            else if (n == 0) { title = "Ghi Echo 01 giữ nguồn lõi"; hint = "Đứng yên trên bệ NGUỒN ở sảnh nguồn (bên trái), giữ R. Điểm cuối bản ghi phải nằm trên bệ. " + rule; }
            else if (n == 1) { title = "Ghi Echo 02 bật báo động α rồi β"; hint = "Echo 01 giữ nguồn. Đến sảnh báo động, bật α rồi β trong 25 giây, rồi giữ R. " + rule; }
            else if (n == 2) { title = "Ghi Echo 03 giữ rồi nhả bệ cách ly"; hint = "Đi qua cửa chắn khi nó mở (30 giây sau β), đứng trên bệ CÁCH LY, đợi đến khoảng giây 35, bước ra rồi giữ R."; }
            else if (!sealedCore) { title = "Vào lõi trước khi Echo 03 nhả bệ"; hint = "Qua cửa chắn khi nó mở, vào cửa cách ly khi Echo 03 giữ bệ, rồi đứng trong lõi. Echo 03 nhả bệ sẽ đóng cửa sau lưng bạn."; }
            else if (!authed) { title = "Xác thực bằng mã trong sổ tay"; hint = "Mở sổ tay (H, trang 4), đọc mã, rồi nhấn E ở bảng AUTH có cùng mã. Còn " + WindowLeft.ToString("0") + " giây."; }
            else { title = "Ngắt lõi E–09"; hint = "Nhấn E ở máy tính cuối lõi trong " + WindowLeft.ToString("0") + " giây khi Echo 01 vẫn giữ nguồn."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            alphaDone = betaDone = sealedCore = authed = shutDown = wasIsoHeld = isoWasOpen = wasPower = returnNotified = false;
            alphaAt = betaAt = sealedAt = shutAt = 0f; nextFail = 0f;
            log.Clear();
            LastMessage = "NGUỒN LÕI CHƯA ĐƯỢC GIỮ";
            foreach (var pair in baseIntensity) { if (pair.Key == null) continue; pair.Key.intensity = pair.Value; pair.Key.color = baseColor[pair.Key]; }
        }
    }
}
