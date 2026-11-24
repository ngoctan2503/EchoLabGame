using UnityEngine;

namespace EchoLab.Gameplay
{
    public enum DeviceKind { Generator, Keycard, Reader, Alarm, Terminal, Journal, Relay, PracticeRelay, Speaker, SecurityReader, ChamberModel, ChamberPanel, CipherTerminal, Mirror, PumpPart, PumpBay, PumpStart, TrainingValve, AuthScanner, AuthLog, VerifyTerminal, BreakerSwitch, BreakerModel, PowerLog, AlarmPanel, AuthPanel, CoreTerminal, PlanBoard }

    public sealed class LoopInteractable : MonoBehaviour
    {
        public string deviceId;
        public DeviceKind kind;
        public string displayName;
        public int relayIndex;
        [TextArea(2, 8)] public string content;
        public Renderer indicator;
        public Material offMaterial;
        public Material onMaterial;
        public bool Activated { get; private set; }
        private float noiseAt;

        public string Prompt
        {
            get
            {
                var game = EchoGame.Instance;
                switch (kind)
                {
                    case DeviceKind.Relay: return game.Relays.Prompt(relayIndex);
                    case DeviceKind.Speaker: return game.Calls.Prompt(relayIndex);
                    case DeviceKind.ChamberModel: case DeviceKind.ChamberPanel: return game.Chamber.Prompt(this);
                    case DeviceKind.CipherTerminal: return game.Cipher.Prompt();
                    case DeviceKind.Mirror: return game.Optics.Prompt(this);
                    case DeviceKind.AuthScanner: case DeviceKind.AuthLog: case DeviceKind.VerifyTerminal: return game.Verify.Prompt(this);
                    case DeviceKind.BreakerSwitch: case DeviceKind.BreakerModel: case DeviceKind.PowerLog: return game.Breakers.Prompt(this);
                    case DeviceKind.AlarmPanel: case DeviceKind.AuthPanel: case DeviceKind.CoreTerminal: case DeviceKind.PlanBoard: return game.Core.Prompt(this);
                    case DeviceKind.PumpPart: case DeviceKind.PumpBay: case DeviceKind.PumpStart: case DeviceKind.TrainingValve: return game.Pump.Prompt(this);
                    case DeviceKind.SecurityReader: return game.AccessGranted ? "Cửa an ninh đã mở" : game.HasKeycard ? "E  /  Quét thẻ truy cập cấp cao" : "Cần thẻ truy cập cấp cao";
                    case DeviceKind.PracticeRelay: return "E  /  Thử relay mẫu (4 giây, không ảnh hưởng A/B/C)";
                    case DeviceKind.Generator: return Activated ? "Máy phát điện đang hoạt động" : "E  /  Khởi động máy phát điện";
                    case DeviceKind.Keycard: return "E  /  Nhặt thẻ từ an ninh";
                    case DeviceKind.Reader: return game != null && game.AccessGranted ? "Cửa an ninh đã mở" : "E  /  Quét thẻ từ";
                    case DeviceKind.Alarm: return Activated ? "Báo động đang thu hút sinh vật" : "E  /  Bật báo động đánh lạc hướng";
                    case DeviceKind.Terminal: return "E  /  Đồng bộ lõi thời gian";
                    default: return "E  /  Đọc " + displayName;
                }
            }
        }

        public bool Activate(bool echo = false)
        {
            var game = EchoGame.Instance;
            if (game == null || !game.IsPlaying) return false;
            if (kind == DeviceKind.Relay || kind == DeviceKind.PracticeRelay)
                return game.Relays != null && game.Relays.Activate(this, echo);
            if (kind == DeviceKind.AlarmPanel) return game.Core != null && game.Core.Alarm(this, echo);
            if (kind == DeviceKind.AuthPanel) return game.Core != null && game.Core.Auth(this, echo);
            if (kind == DeviceKind.CoreTerminal) return game.Core != null && game.Core.Shutdown(this, echo);
            if (kind == DeviceKind.PlanBoard) return game.Core != null && game.Core.ReadPlan(this, echo);
            if (kind == DeviceKind.BreakerSwitch) return game.Breakers != null && game.Breakers.ThrowBreaker(this, echo);
            if (kind == DeviceKind.BreakerModel) return game.Breakers != null && game.Breakers.PlayModel(this, echo);
            if (kind == DeviceKind.PowerLog) return game.Breakers != null && game.Breakers.OpenLog(this, echo);
            if (kind == DeviceKind.AuthScanner) return game.Verify != null && game.Verify.Scan(this, echo);
            if (kind == DeviceKind.AuthLog) return game.Verify != null && game.Verify.OpenLog(this, echo);
            if (kind == DeviceKind.VerifyTerminal) return game.Verify != null && game.Verify.UseTerminal(this, echo);
            if (kind == DeviceKind.PumpPart) return game.Pump != null && game.Pump.Collect(this, echo);
            if (kind == DeviceKind.PumpBay) return game.Pump != null && game.Pump.Install(this, echo);
            if (kind == DeviceKind.PumpStart) return game.Pump != null && game.Pump.StartPump(this, echo);
            if (kind == DeviceKind.TrainingValve) return game.Pump != null && game.Pump.Training(this, echo);
            if (kind == DeviceKind.Mirror) return game.Optics != null && game.Optics.RotateMirror(this, echo);
            if (kind == DeviceKind.CipherTerminal) return game.Cipher != null && game.Cipher.OpenTerminal(echo);
            if (kind == DeviceKind.ChamberModel) return game.Chamber != null && game.Chamber.PlayModel(this, echo);
            if (kind == DeviceKind.ChamberPanel) return game.Chamber != null && game.Chamber.ScanPanel(this, echo);
            if (kind == DeviceKind.Speaker) return game.Calls != null && game.Calls.Activate(this, echo);
            if (kind == DeviceKind.SecurityReader) return game.Calls != null && game.Calls.ScanReader(this, echo);
            if (kind == DeviceKind.Journal)
            {
                if (!echo) game.ShowJournal(displayName, content);
                return false;
            }
            if (Activated && kind != DeviceKind.Terminal) return false;
            switch (kind)
            {
                case DeviceKind.Generator:
                    Activated = true;
                    game.Powered = true;
                    if (!echo) game.Notify("NGUỒN ĐÃ KHÔI PHỤC", "Lấy thẻ từ trên bàn rồi quét tại cửa 01.");
                    break;
                case DeviceKind.Keycard:
                    // Echoes replay device interactions, but never duplicate the current player's inventory.
                    if (echo) return false;
                    Activated = true;
                    game.HasKeycard = true;
                    if (game.Calls != null) game.Calls.OnCardTaken();
                    else game.Notify("ĐÃ NHẶT THẺ AN NINH", "Dùng E ở đầu đọc bên phải cửa 01.");
                    gameObject.SetActive(false);
                    break;
                case DeviceKind.Reader:
                    if (!game.Powered || (!echo && !game.HasKeycard))
                    {
                        if (!echo) game.Notify("CHƯA THỂ MỞ CỬA", !game.Powered ? "Khởi động máy phát điện trước." : "Bạn cần thẻ từ trên bàn.");
                        return false;
                    }
                    Activated = true;
                    game.AccessGranted = true;
                    break;
                case DeviceKind.Alarm:
                    Activated = true;
                    noiseAt = 0f;
                    if (!echo) game.Notify("BÁO ĐỘNG ĐÃ BẬT", "Đi bộ qua lối bên phải. Chạy sẽ tạo tiếng động lớn.");
                    break;
                case DeviceKind.Terminal:
                    if (!game.CanSynchronize)
                    {
                        if (!echo) game.Notify("CHƯA ĐỦ ĐIỀU KIỆN", "Cần nguồn điện, thẻ từ và cả hai bàn đạp A + B đang được giữ.");
                        return false;
                    }
                    if (!echo) game.BeginEscape();
                    return false;
            }
            UpdateIndicator();
            EchoAudio.Instance?.PlayAt(kind == DeviceKind.Alarm ? SoundCue.Alarm : SoundCue.Switch, transform.position);
            return true;
        }

        private void Update()
        {
            if (kind != DeviceKind.Alarm || !Activated || EchoGame.Instance == null || !EchoGame.Instance.IsPlaying) return;
            if (Time.time >= noiseAt)
            {
                noiseAt = Time.time + 2.8f;
                EchoGame.Instance.EmitNoise(transform.position, 28f);
                EchoAudio.Instance?.PlayAt(SoundCue.Alarm, transform.position, 0.6f);
            }
        }

        public void ResetForLoop()
        {
            Activated = false;
            noiseAt = 0f;
            gameObject.SetActive(true);
            UpdateIndicator();
        }

        private void UpdateIndicator()
        {
            if (indicator != null && onMaterial != null && offMaterial != null)
                indicator.sharedMaterial = Activated ? onMaterial : offMaterial;
        }

        public void SetRelayVisual(bool active, Material material)
        {
            Activated = active;
            if (indicator != null && material != null) indicator.sharedMaterial = material;
        }
    }
}
