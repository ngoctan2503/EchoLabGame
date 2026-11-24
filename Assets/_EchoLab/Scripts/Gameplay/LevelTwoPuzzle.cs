using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>Level 02: ordered eight-second relays, independent practice relay, latched power and a final pursuit.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelTwoPuzzle : MonoBehaviour
    {
        public const float RelayWindow = 8f;
        public LoopInteractable[] relays;
        public LoopInteractable practice;
        public TextMesh[] relayTimers;
        public TextMesh statusDisplay;
        public Material red, amber, green;
        public Light[] warningLights;
        public Transform breachFrame;
        public bool Stable { get; private set; }
        public bool Hunting { get; private set; }
        public int SequenceStep { get; private set; }
        public string LastMessage { get; private set; } = "CHỜ RELAY A";
        private readonly float[] expires = new float[3];
        private float practiceUntil, releaseAt;
        private bool pursuing;
        private EchoGame game;
        private Vector3 closedFramePosition;
        public float EvacuationGrace => Stable ? Mathf.Max(0, releaseAt - game.Elapsed) : 0;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            if (breachFrame != null) closedFramePosition = breachFrame.localPosition;
        }

        public float Remaining(int index) => Stable ? RelayWindow : Mathf.Max(0, expires[index] - game.Elapsed);
        public bool IsActive(int index) => Stable || expires[index] > game.Elapsed;
        public bool AtExit(Vector3 point) => Stable && Mathf.Abs(point.x) < 3.5f && point.z > 70.4f && point.z < 74f;

        public string Prompt(int index)
        {
            if (Stable) return "NGUỒN ĐÃ KHÓA  /  ĐẾN THANG MÁY";
            if (IsActive(index)) return "RELAY " + (char)('A' + index) + "  /  " + Remaining(index).ToString("0.0") + " GIÂY";
            return "E  /  Kích hoạt relay " + (char)('A' + index) + "  (giữ điện 8 giây)";
        }

        public bool Activate(LoopInteractable device, bool echo)
        {
            if (device.kind == DeviceKind.PracticeRelay)
            {
                if (practiceUntil > game.Elapsed) return false;
                practiceUntil = game.Elapsed + 4;
                device.SetRelayVisual(true, amber);
                EchoAudio.Instance?.PlayAt(SoundCue.Switch, device.transform.position, 0.55f);
                if (!echo) game.Notify("RELAY MẪU  /  CHỈ 4 GIÂY", "Quan sát đèn vàng rồi đỏ. A/B/C giữ 8 giây; hãy dùng Echo, không chạy giữa các nhánh.");
                return true;
            }
            if (Stable) return false;
            ExpireRelays();
            int index = device.relayIndex;
            if (index < 0 || index > 2 || IsActive(index)) return false;
            if (index != SequenceStep)
            {
                if (!echo) game.Notify("SAI THỨ TỰ  /  CHƯA GHI HÀNH ĐỘNG", "Cần " + (char)('A' + SequenceStep) + " trước. Đồng bộ theo A → B → C trong khi đèn còn vàng.");
                return false;
            }
            expires[index] = game.Elapsed + RelayWindow;
            SequenceStep++;
            device.SetRelayVisual(true, amber);
            LastMessage = "RELAY " + (char)('A' + index) + " ĐÃ BẬT  /  " + game.Elapsed.ToString("00.0") + "s";
            EchoAudio.Instance?.PlayAt(SoundCue.Switch, device.transform.position, 0.7f);
            // Each step makes the sealed creature's presence more apparent; this sound is not an AI alarm.
            EchoAudio.Instance?.PlayAt(index == 2 ? SoundCue.Creature : SoundCue.Impact,
                new Vector3(-7, 1.4f, 47), 0.65f + index * 0.15f);
            if (SequenceStep == 3)
            {
                Stable = true;
                game.Powered = true;
                foreach (var relay in relays) relay.SetRelayVisual(true, green);
                game.BeginEscape();
            }
            else if (!echo) game.Notify(LastMessage, "Giữ R để lưu hành động này. Gợi ý: Echo A ở 25s, Echo B ở 27s; bạn dùng C ở 29s.");
            return true;
        }

        public void BeginEvacuation()
        {
            releaseAt = game.Elapsed + 3.5f;
            LastMessage = "ĐỒNG BỘ THÀNH CÔNG  /  THANG MÁY SẴN SÀNG";
            game.Notify("CỬA CHỐNG CHÁY SẮP VỠ", "Nguồn đã khóa. Giữ SHIFT chạy theo đèn xanh, qua cửa phía trước đến thang máy!");
            EchoAudio.Instance?.PlayUI(SoundCue.Alarm);
        }

        private void ExpireRelays()
        {
            if (Stable || SequenceStep == 0) return;
            for (int i = 0; i < SequenceStep; i++)
                if (expires[i] <= game.Elapsed)
                {
                    SequenceStep = 0;
                    System.Array.Clear(expires, 0, expires.Length);
                    foreach (var relay in relays) relay.SetRelayVisual(false, red);
                    LastMessage = "MẤT ĐỒNG BỘ  /  BẮT ĐẦU LẠI TỪ A";
                    game.Notify("RELAY ĐÃ HẾT 8 GIÂY", "Các nhánh ở quá xa nhau. Ghi A bằng Echo, rồi B bằng Echo khác; bạn chờ ở C. M xem kế hoạch.");
                    return;
                }
        }

        private void Update()
        {
            if (game == null || !game.IsPlaying) return;
            ExpireRelays();
            if (practiceUntil > 0 && practiceUntil <= game.Elapsed)
            {
                practiceUntil = 0;
                practice.SetRelayVisual(false, red);
            }
            if (Stable && !Hunting && game.Elapsed >= releaseAt)
            {
                Hunting = true;
                LastMessage = "CỬA ĐÃ VỠ  /  CHẠY ĐẾN THANG MÁY";
                EchoAudio.Instance?.PlayAt(SoundCue.Creature, new Vector3(-6, 1.5f, 47), 0.9f);
            }
            if (Hunting && !pursuing && game.Elapsed >= releaseAt + 0.65f)
            {
                pursuing = true;
                game.monster.BeginRelayPursuit();
            }
            if (breachFrame != null)
                breachFrame.localPosition = closedFramePosition + (Stable && !Hunting
                    ? Vector3.up * (Mathf.Sin(game.Elapsed * 47) * 0.025f) : Vector3.zero);
            for (int i = 0; i < warningLights.Length; i++)
            {
                warningLights[i].color = Stable ? (Hunting ? new Color(1, 0.14f, 0.04f) : new Color(0.1f, 1, 0.55f)) : new Color(1, 0.37f, 0.1f);
                warningLights[i].intensity = Stable ? 2.3f + 1.1f * Mathf.Sin(game.Elapsed * 9 + i) : 1.5f;
            }
            RefreshDisplays();
        }

        private void RefreshDisplays()
        {
            if (statusDisplay != null) statusDisplay.text = Stable ? "GRID LOCKED\nLIFT ONLINE" : "RELAY SEQUENCE\nA  >  B  >  C";
            for (int i = 0; i < relayTimers.Length; i++)
                if (relayTimers[i] != null)
                    relayTimers[i].text = Stable ? "LOCKED" : IsActive(i) ? Remaining(i).ToString("0.0") + " SEC" : "OFF / 8 SEC";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            for (int i = recording.events.Count - 1; i >= 0; i--)
                for (int relay = 0; relay < relays.Length; relay++)
                    if (recording.events[i].targetId == relays[relay].deviceId)
                        return "RELAY " + (char)('A' + relay) + " / " + recording.events[i].time.ToString("00.0") + "s";
            return "KHẢO SÁT TRẠM ĐIỆN";
        }

        public string HudStatus()
        {
            return "A  " + (Stable ? "KHÓA" : IsActive(0) ? Remaining(0).ToString("0.0") + "s" : "TẮT")
                + "     B  " + (Stable ? "KHÓA" : IsActive(1) ? Remaining(1).ToString("0.0") + "s" : "TẮT")
                + "     C  " + (Stable ? "KHÓA" : IsActive(2) ? Remaining(2).ToString("0.0") + "s" : "TẮT")
                + "\nĐÃ QUA  " + game.Elapsed.ToString("00.0") + "s  /  90s";
        }

        public string Zone(Vector3 position) => position.z > 67 ? "THANG MÁY  /  KHO MẪU VẬT" : position.z > 53 ? "LỐI SƠ TÁN  /  CHẠY THEO ĐÈN XANH"
            : position.z > 43 ? "NHÁNH C  /  ĐỒNG BỘ CUỐI" : position.x < -8 ? "NHÁNH A  /  BIẾN ÁP" : position.x > 8 ? "NHÁNH B  /  TỤ ĐIỆN"
            : position.z > 15 ? "HÀNH LANG C  /  ĐIỆN CAO ÁP" : "LEVEL 02  /  TRẠM PHÂN PHỐI ĐIỆN";

        public void Objective(out string title, out string hint)
        {
            if (Stable) { title = "Chạy đến thang máy!"; hint = "Giữ SHIFT, đi thẳng theo đèn xanh qua cửa cuối. Không dừng ở relay; nguồn đã được giữ."; }
            else if (!HasRelayRecording("RELAY_A")) { title = "Ghi Echo bật relay A ở giây 25"; hint = "Thử relay mẫu bên phải. Theo nhánh A bên trái, chờ ĐÃ QUA 25s rồi E; sau đó giữ R."; }
            else if (!HasRelayRecording("RELAY_B")) { title = "Ghi Echo bật relay B ngay sau A"; hint = "Đi nhánh B bên phải từ sớm. Chờ Echo bật A ở 25s, dùng B ở 27s rồi giữ R."; }
            else { title = "Chờ ở C và hoàn tất A → B → C"; hint = "Đi thẳng nhánh C. Chờ A và B sáng vàng, E tại C ở khoảng 29s. M xem sơ đồ, Esc bỏ Echo ghi sai."; }
        }

        private bool HasRelayRecording(string deviceId)
        {
            foreach (var recording in game.Recordings)
                foreach (var action in recording.events)
                    if (action.targetId == deviceId) return true;
            return false;
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            Stable = Hunting = pursuing = false;
            SequenceStep = 0;
            practiceUntil = releaseAt = 0;
            System.Array.Clear(expires, 0, expires.Length);
            LastMessage = "CHỜ RELAY A";
            foreach (var relay in relays) relay.SetRelayVisual(false, red);
            practice.SetRelayVisual(false, red);
            game.monster.StandDown();
            if (breachFrame != null) breachFrame.localPosition = closedFramePosition;
            RefreshDisplays();
        }
    }
}
