using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 07: a flooding pump hall. Two valves, each held by an Echo, put the pressure into the safe band; the live player carries a rotor to the
    /// pump, installs it and starts the pump while both valves are still held. Water climbs in observable stages; raised pads are the safe places to stand.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelSevenPuzzle : MonoBehaviour
    {
        public const float BasePressure = 85f, ValveDrop = 22f, SafeMin = 30f, SafeMax = 60f;
        public const float DeadlyWater = 0.9f, DrownSeconds = 2.5f;
        public static readonly float[] StageTimes = { 40f, 60f, 75f };
        public static readonly float[] StageLevels = { 0.3f, 0.8f, 1.5f };
        public LoopPlate valve1, valve2;
        public LoopInteractable part, bay, startConsole;
        public Transform water, gaugeBar, pumpRotor;
        public Renderer waterRenderer, gaugeBarRenderer, pumpLamp;
        public Material okMat, warnMat, badMat, offMat;
        public TextMesh gaugeText, trainingText, levelText;
        public Light[] floodLights;
        public Rect hallRect = new Rect(-13.8f, 16.2f, 27.6f, 31.6f);
        public Rect[] safePads;
        public Vector3[] overheadPath;
        public Rect[] trainingValveStates; // unused placeholder for serialization symmetry
        public float testClockOffset;       // verification hook: shifts the water clock without waiting in real time
        public bool HasPart { get; private set; }
        public bool Installed { get; private set; }
        public bool Running { get; private set; }
        public float WaterLevel { get; private set; } = -0.1f;
        public int Stage { get; private set; }
        public float DrownProgress { get; private set; }
        public string LastMessage { get; private set; } = "CHỜ HAI VAN";
        private readonly bool[] training = new bool[2];
        private float nextStep, gaugeLeft, gaugeWidth, overheadT;
        private int overheadDir = 1;
        private int lightsOut = -1;
        private AudioSource waterVoice, pumpVoice;
        private EchoGame game;

        public bool Valve1 => valve1 != null && valve1.Occupied;
        public bool Valve2 => valve2 != null && valve2.Occupied;
        public float Pressure => BasePressure - (Valve1 ? ValveDrop : 0f) - (Valve2 ? ValveDrop : 0f);
        public bool PressureSafe => Pressure >= SafeMin && Pressure <= SafeMax;
        public float WaterClock => (game != null ? game.Elapsed : 0f) + testClockOffset;
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 51.8f && p.z < 55f;
        public bool InHall(Vector3 p) => hallRect.Contains(new Vector2(p.x, p.z));
        public bool OnSafePad(Vector3 p)
        {
            foreach (var pad in safePads) if (pad.Contains(new Vector2(p.x, p.z)) && p.y > 0.9f) return true;
            return false;
        }

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            waterVoice = gameObject.AddComponent<AudioSource>();
            waterVoice.loop = true; waterVoice.spatialBlend = 0; waterVoice.playOnAwake = false; waterVoice.volume = 0f;
            pumpVoice = pumpRotor.gameObject.AddComponent<AudioSource>();
            pumpVoice.loop = true; pumpVoice.spatialBlend = 1; pumpVoice.minDistance = 3; pumpVoice.maxDistance = 30; pumpVoice.rolloffMode = AudioRolloffMode.Linear;
            pumpVoice.playOnAwake = false; pumpVoice.volume = 0f;
            gaugeLeft = gaugeBar.position.x - gaugeBar.localScale.x * 0.5f; gaugeWidth = gaugeBar.localScale.x;
        }

        public string FailureReason()
        {
            string valves = (Valve1 ? "" : "VAN 1 chưa được giữ. ") + (Valve2 ? "" : "VAN 2 chưa được giữ. ");
            return "Áp suất " + Mathf.RoundToInt(Pressure) + " nằm ngoài vùng an toàn " + SafeMin + "–" + SafeMax + ". " + valves
                + (Pressure > SafeMax ? "Cần cả hai Echo giữ hai van." : "");
        }

        public string Prompt(LoopInteractable device)
        {
            switch (device.kind)
            {
                case DeviceKind.PumpPart: return "E  /  Nhặt rotor máy bơm (chỉ người thật mang được)";
                case DeviceKind.PumpBay:
                    return Installed ? "Rotor đã được lắp" : HasPart ? "E  /  Lắp rotor  (áp suất " + Mathf.RoundToInt(Pressure) + (PressureSafe ? " — an toàn)" : " — NGOÀI vùng an toàn)") : "Cần rotor để sửa máy bơm";
                case DeviceKind.PumpStart:
                    return Running ? "Máy bơm đang chạy" : !Installed ? "Chưa lắp rotor" : "E  /  Khởi động máy bơm  (áp suất " + Mathf.RoundToInt(Pressure) + (PressureSafe ? " — an toàn)" : " — NGOÀI vùng an toàn)");
                default: return "E  /  Thử van " + (device.relayIndex + 1) + "  (khu an toàn: " + (training[device.relayIndex] ? "đang MỞ" : "đang ĐÓNG") + ")";
            }
        }

        public bool Collect(LoopInteractable device, bool echo)
        {
            if (echo || HasPart || Installed) return false;
            HasPart = true;
            device.gameObject.SetActive(false);
            EchoAudio.Instance?.PlayAt(SoundCue.Switch, device.transform.position, 0.6f);
            LastMessage = "ĐANG MANG ROTOR";
            game.Notify("ĐÃ NHẶT ROTOR MÁY BƠM", "Chỉ người thật mang và lắp được. Mang nó đến máy bơm ở phía bắc kho, giữ hai Echo trên hai van.");
            return false;
        }

        public bool Install(LoopInteractable device, bool echo)
        {
            if (echo || Installed) return false;
            if (!HasPart) { game.Notify("CHƯA CÓ ROTOR", "Rotor nằm trên giá trong kho linh kiện phía đông. Chỉ người thật nhặt được."); return false; }
            if (!PressureSafe) { game.Notify("KHÔNG THỂ LẮP  /  ÁP SUẤT SAI", FailureReason()); EchoAudio.Instance?.PlayUI(SoundCue.Danger); return false; }
            Installed = true; HasPart = false;
            LastMessage = "ĐÃ LẮP ROTOR";
            EchoAudio.Instance?.PlayAt(SoundCue.Impact, device.transform.position, 0.6f);
            game.Notify("ĐÃ LẮP ROTOR", "Kiểm tra đồng hồ áp suất rồi bấm KHỞI ĐỘNG khi áp suất còn trong vùng an toàn.");
            return false;
        }

        public bool StartPump(LoopInteractable device, bool echo)
        {
            if (echo || Running) return false;
            if (!Installed) { game.Notify("CHƯA SỬA XONG", "Máy bơm chưa có rotor. Lắp rotor trước khi khởi động."); return false; }
            if (!PressureSafe) { game.Notify("KHÔNG THỂ KHỞI ĐỘNG  /  ÁP SUẤT SAI", FailureReason()); EchoAudio.Instance?.PlayUI(SoundCue.Danger); return false; }
            Running = true;
            game.AccessGranted = true;
            LastMessage = "MÁY BƠM ĐANG CHẠY";
            game.BeginEscape();
            return false;
        }

        public bool Training(LoopInteractable device, bool echo)
        {
            if (echo) return false;
            int i = Mathf.Clamp(device.relayIndex, 0, 1);
            training[i] = !training[i];
            EchoAudio.Instance?.PlayAt(SoundCue.Switch, device.transform.position, 0.5f);
            return false;
        }

        public void OnEscapeUnlocked()
        {
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("MÁY BƠM ĐANG CHẠY  /  MỰC NƯỚC ĐANG RÚT", "Áp suất ổn định. Cửa đến khu mô phỏng đã mở ở phía bắc kho; đi thẳng ra.");
        }

        private void Update()
        {
            if (game == null) return;
            float pressure = Pressure;
            SetText(gaugeText, "PRESSURE " + Mathf.RoundToInt(pressure) + "\nSAFE " + (int)SafeMin + "-" + (int)SafeMax);
            if (gaugeBar != null)
            {
                float fraction = Mathf.Clamp01(pressure / 100f);
                gaugeBar.localScale = new Vector3(gaugeWidth * fraction, gaugeBar.localScale.y, gaugeBar.localScale.z);
                gaugeBar.position = new Vector3(gaugeLeft + gaugeWidth * fraction * 0.5f, gaugeBar.position.y, gaugeBar.position.z);
                if (gaugeBarRenderer != null) gaugeBarRenderer.sharedMaterial = PressureSafe ? okMat : pressure > SafeMax ? badMat : warnMat;
            }
            UpdateTraining();
            if (pumpLamp != null) pumpLamp.sharedMaterial = Running ? okMat : Installed ? warnMat : offMat;
            if (pumpRotor != null && Running && game.IsPlaying) pumpRotor.Rotate(0, 0, 220f * Time.deltaTime);
            if (!game.IsPlaying)
            {
                if (waterVoice.isPlaying) waterVoice.Pause();
                if (pumpVoice.isPlaying) pumpVoice.Pause();
                return;
            }
            waterVoice.UnPause(); pumpVoice.UnPause();
            UpdateWater();
            UpdateAudio();
            Overhead();
        }

        private static void SetText(TextMesh label, string text)
        {
            if (label == null || label.text == text) return;
            label.font.RequestCharactersInTexture(text, label.fontSize, label.fontStyle);
            label.text = text;
        }

        private void UpdateTraining()
        {
            float demo = BasePressure - (training[0] ? ValveDrop : 0f) - (training[1] ? ValveDrop : 0f);
            bool safe = demo >= SafeMin && demo <= SafeMax;
            SetText(trainingText, "TRAINING GAUGE\nVALVE 1 " + (training[0] ? "OPEN" : "CLOSED") + "   VALVE 2 " + (training[1] ? "OPEN" : "CLOSED")
                + "\nPRESSURE " + Mathf.RoundToInt(demo) + (safe ? "  SAFE" : "  UNSAFE"));
        }

        private void UpdateWater()
        {
            float clock = WaterClock;
            int stage = clock >= StageTimes[2] ? 3 : clock >= StageTimes[1] ? 2 : clock >= StageTimes[0] ? 1 : 0;
            float target = Running ? -0.1f : stage == 0 ? -0.1f : StageLevels[stage - 1];
            float speed = Running ? 0.35f : 0.15f;
            WaterLevel = Mathf.MoveTowards(WaterLevel, target, speed * Time.deltaTime);
            if (stage != Stage)
            {
                Stage = stage;
                if (!Running) AnnounceStage();
            }
            if (water != null)
            {
                water.gameObject.SetActive(WaterLevel > 0.01f);
                water.position = new Vector3(water.position.x, Mathf.Max(WaterLevel, 0f), water.position.z);
            }
            SetText(levelText, "WATER MARK " + (WaterLevel > 0.9f ? "3" : WaterLevel > 0.5f ? "2" : WaterLevel > 0.15f ? "1" : "0"));
            // Electrical systems die as the water reaches them.
            int wantOut = Stage >= 2 && !Running ? 1 : 0;
            if (wantOut != lightsOut)
            {
                lightsOut = wantOut;
                for (int i = 0; i < floodLights.Length; i++) floodLights[i].enabled = wantOut == 0 || i % 2 == 0;
            }
            var player = game.Player.transform.position;
            if (WaterLevel >= DeadlyWater && InHall(player) && !OnSafePad(player))
            {
                DrownProgress += Time.deltaTime;
                if (DrownProgress >= DrownSeconds) { DrownProgress = 0f; game.Lose("Nước đã dâng quá vạch 3 và cuốn bạn đi. Khi nước lên cao, hãy đứng trên bệ an toàn có vạch vàng và chờ máy bơm khởi động."); }
            }
            else DrownProgress = Mathf.Max(0f, DrownProgress - Time.deltaTime * 2f);
        }

        private void AnnounceStage()
        {
            if (Stage == 1) game.Notify("NƯỚC DÂNG  /  VẠCH 1", "Nước đã tràn lên sàn kho. Vạch 2 ở giây 60 sẽ làm tắt đèn; vạch 3 ở giây 75 đủ sâu để nguy hiểm: hãy lên bệ an toàn.");
            else if (Stage == 2)
            {
                game.Notify("NƯỚC DÂNG  /  VẠCH 2  /  ĐÈN TẮT", "Nước chạm hệ thống điện và một nửa số đèn đã tắt. Vạch 3 ở giây 75: sàn kho sẽ quá sâu, chỉ bệ an toàn là khô.");
                EchoAudio.Instance?.PlayAt(SoundCue.Impact, game.Player.transform.position + Vector3.up * 3f, 0.7f);
            }
            else if (Stage == 3)
            {
                game.Notify("NƯỚC DÂNG  /  VẠCH 3  /  NGUY HIỂM", "Nước quá sâu. Lên bệ an toàn ngay hoặc khởi động máy bơm. Ở trong nước quá hai giây rưỡi sẽ bị cuốn đi.");
                EchoAudio.Instance?.PlayUI(SoundCue.Danger);
            }
        }

        private void UpdateAudio()
        {
            var profile = game.audioProfile;
            if (profile != null && profile.waterLoop != null && waterVoice.clip != profile.waterLoop) { waterVoice.clip = profile.waterLoop; }
            if (waterVoice.clip != null && !waterVoice.isPlaying) waterVoice.Play();
            waterVoice.volume = Mathf.Clamp01(Mathf.InverseLerp(-0.1f, 1.2f, WaterLevel)) * 0.7f;
            if (profile != null && profile.pumpLoop != null && pumpVoice.clip != profile.pumpLoop) pumpVoice.clip = profile.pumpLoop;
            if (pumpVoice.clip != null && Running && !pumpVoice.isPlaying) pumpVoice.Play();
            pumpVoice.volume = Mathf.MoveTowards(pumpVoice.volume, Running ? 0.8f : 0f, Time.deltaTime);
            if (!Running && pumpVoice.isPlaying && pumpVoice.volume <= 0.01f) pumpVoice.Stop();
        }

        /// <summary>The creature's footsteps ring along the pipes overhead; it is never seen and never reaches the player.</summary>
        private void Overhead()
        {
            if (overheadPath == null || overheadPath.Length < 2 || game.Elapsed < nextStep) return;
            nextStep = game.Elapsed + 1.45f;
            overheadT += overheadDir * 0.09f;
            if (overheadT > 1f) { overheadT = 1f; overheadDir = -1; } else if (overheadT < 0f) { overheadT = 0f; overheadDir = 1; }
            Vector3 position = Vector3.Lerp(overheadPath[0], overheadPath[1], overheadT);
            EchoAudio.Instance?.PlayAt(SoundCue.MonsterStep, position, 0.55f);
        }

        public string HudStatus()
        {
            return "VAN 1  " + (Valve1 ? "●  GIỮ" : "○  TRỐNG") + "     VAN 2  " + (Valve2 ? "●  GIỮ" : "○  TRỐNG")
                + "\nÁP SUẤT  " + Mathf.RoundToInt(Pressure) + "  (an toàn " + (int)SafeMin + "–" + (int)SafeMax + ")  " + (PressureSafe ? "ỔN" : "SAI")
                + "\nMỰC NƯỚC  vạch " + (WaterLevel > 0.9f ? "3" : WaterLevel > 0.5f ? "2" : WaterLevel > 0.15f ? "1" : "0")
                + "     ROTOR  " + (Installed ? "đã lắp" : HasPart ? "đang mang" : "chưa có");
        }

        public string WaitingText()
        {
            var p = game.Player.transform.position;
            if (DrownProgress > 0.1f) return "NƯỚC QUÁ SÂU  /  LÊN BỆ AN TOÀN  " + (DrownSeconds - DrownProgress).ToString("0.0") + "s";
            if (Running) return "MÁY BƠM ĐANG CHẠY  /  MỰC NƯỚC ĐANG RÚT";
            if (WaterLevel >= DeadlyWater && InHall(p) && !OnSafePad(p)) return "NƯỚC QUÁ SÂU  /  LÊN BỆ AN TOÀN";
            if (Stage >= 3) return "VẠCH 3  /  CHỈ BỆ AN TOÀN LÀ KHÔ";
            if (Stage == 2) return "VẠCH 2  /  ĐÈN ĐANG TẮT";
            if (Installed && !PressureSafe) return "ÁP SUẤT SAI  /  " + FailureReason();
            return "";
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 51.8f) return "CỬA ĐẾN KHU MÔ PHỎNG";
            if (p.x < -14.2f) return "PHÒNG VAN 1  /  AN TOÀN";
            if (p.x > 14.2f && p.z < 30f) return "PHÒNG VAN 2  /  AN TOÀN";
            if (p.x > 14.2f) return "KHO LINH KIỆN";
            if (p.z >= 15.5f) return OnSafePad(p) ? "BỆ AN TOÀN  /  KHO MÁY BƠM" : "KHO MÁY BƠM  /  NƯỚC ĐANG DÂNG";
            return p.z > 9f ? "HÀNH LANG" : "PHÒNG LÀM QUEN  /  VAN VÀ ÁP SUẤT";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            if (recording.frames.Count == 0) return "TUYẾN DI CHUYỂN";
            var end = recording.frames[recording.frames.Count - 1].position;
            if (valve1.Contains(end)) return "GIỮ VAN 1";
            if (valve2.Contains(end)) return "GIỮ VAN 2";
            return "TUYẾN DI CHUYỂN";
        }

        public bool HasValveRecording(int valve)
        {
            var plate = valve == 1 ? valve1 : valve2;
            foreach (var recording in game.Recordings)
                if (recording.frames.Count > 0 && plate.Contains(recording.frames[recording.frames.Count - 1].position)) return true;
            return false;
        }

        public void Objective(out string title, out string hint)
        {
            if (Running) { title = "Đi qua cửa đến khu mô phỏng"; hint = "Máy bơm đang chạy và mực nước rút. Đi thẳng về phía bắc."; }
            else if (!HasValveRecording(1)) { title = "Ghi Echo giữ van 1"; hint = "Thử van và đồng hồ áp suất ở phòng đầu. Rồi đi hành lang tây đến bệ van 1, đứng yên và giữ R."; }
            else if (!HasValveRecording(2)) { title = "Ghi Echo giữ van 2"; hint = "Echo 1 giữ van 1. Bạn đi hành lang đông (phía nam) đến bệ van 2, đứng yên và giữ R."; }
            else if (!HasPart && !Installed) { title = "Lấy rotor trong kho linh kiện"; hint = "Đi hành lang đông phía bắc đến kho linh kiện, nhặt rotor trên giá. Chỉ bạn mang được."; }
            else if (!Installed) { title = "Lắp rotor vào máy bơm"; hint = PressureSafe ? "Áp suất đã an toàn. Nhấn E ở máy bơm phía bắc kho để lắp rotor." : "Chờ cả hai Echo giữ van: áp suất phải nằm trong vùng 30–60 trước khi lắp."; }
            else { title = "Kiểm tra áp suất và khởi động máy bơm"; hint = "Đồng hồ phải nằm trong vùng an toàn. Nhấn E ở bàn khởi động cạnh máy bơm. Nước dâng theo vạch: lên bệ nếu cần."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            HasPart = Installed = Running = false;
            WaterLevel = -0.1f; Stage = 0; DrownProgress = 0f; testClockOffset = 0f; lightsOut = -1;
            overheadT = 0f; overheadDir = 1; nextStep = 0f;
            LastMessage = "CHỜ HAI VAN";
            System.Array.Clear(training, 0, 2);
            if (water != null) water.gameObject.SetActive(false);
            if (floodLights != null) foreach (var l in floodLights) if (l != null) l.enabled = true;
            if (pumpVoice != null) { pumpVoice.Stop(); pumpVoice.volume = 0f; }
        }
    }
}
