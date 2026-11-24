using System.Collections.Generic;
using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 06: a laser must travel emitter -> mirror 1 -> mirror 2 -> mirror 3 -> receiver. Mirrors 1 and 2 hold their correct angle only while
    /// their control stations are occupied (by Echoes); the player steps mirror 3. Alarm sensors punish stray beams; the receiver latches the door once charged.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelSixPuzzle : MonoBehaviour
    {
        public const float ChargeSeconds = 3f, SensorDwell = 0.6f, AlarmSeconds = 6f;
        public const int PlayerMirrorDefaultStep = 3; // 90 degrees: reflects straight back, harmless
        public LaserMirror mirror1, mirror2, mirror3, practiceMirror;
        public Transform emitter, practiceEmitter;
        public LineRenderer beamLine, practiceLine;
        public LaserSensor[] sensors;
        public LaserReceiver receiver, practiceTarget;
        public LoopPlate station1, station2;
        public Light[] alarmLights;
        public Transform slamPoint;
        public GameObject[] hiddenFigures;
        public GameObject door;
        public Material beamOk, beamWarn;
        public float CorrectFinalAngle => mirror3.correctAngle;
        public float Charge { get; private set; }
        public bool Done { get; private set; }
        public bool PracticeHit { get; private set; }
        public bool BeamReachesMirror3 { get; private set; }
        public bool BeamHitsReceiver { get; private set; }
        public LaserSensor LastTripped { get; private set; }
        public float AlarmRemaining => Mathf.Max(0, alarmUntil - game.Elapsed);
        public bool AlarmActive => AlarmRemaining > 0f;
        public int AlarmCount { get; private set; }
        public string LastBeamHit { get; private set; }
        public Vector3 LastBeamEnd { get; private set; }
        public string LastMessage { get; private set; } = "CHỜ HAI TRẠM ĐIỀU KHIỂN";
        private readonly List<Vector3> points = new List<Vector3>(), practicePoints = new List<Vector3>();
        private static readonly int Mask = ~((1 << 8) | (1 << 9) | (1 << 2) | (1 << 10));
        private float alarmUntil, nextAlarmNoise, graceUntil;
        private bool scaredThisLoop, figuresShown;
        private AudioSource hum, siren;
        private EchoGame game;

        public bool Station1 => station1 != null && station1.Occupied;
        public bool Station2 => station2 != null && station2.Occupied;
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 51.8f && p.z < 55f;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            hum = emitter.gameObject.AddComponent<AudioSource>();
            hum.spatialBlend = 1; hum.minDistance = 2; hum.maxDistance = 28; hum.loop = true; hum.rolloffMode = AudioRolloffMode.Linear; hum.playOnAwake = false; hum.volume = 0.5f;
            siren = gameObject.AddComponent<AudioSource>();
            siren.spatialBlend = 0; siren.loop = true; siren.playOnAwake = false; siren.volume = 0.5f;
        }

        private struct Trace { public bool reachedMirror3; public LaserSensor sensor; public LaserReceiver receiver; public string lastHit; }

        private Trace Cast(Transform origin, List<Vector3> output, LaserMirror last)
        {
            var result = new Trace();
            output.Clear();
            Vector3 position = origin.position, direction = origin.forward;
            output.Add(position);
            for (int bounce = 0; bounce < 9; bounce++)
            {
                if (!Physics.Raycast(position, direction, out var hit, 90f, Mask, QueryTriggerInteraction.Ignore)) { output.Add(position + direction * 90f); break; }
                output.Add(hit.point);
                result.lastHit = hit.collider.name + " (" + hit.collider.transform.root.name + ")";
                var mirror = hit.collider.GetComponentInParent<LaserMirror>();
                if (mirror != null)
                {
                    if (mirror == last) result.reachedMirror3 = true;
                    direction = Vector3.Reflect(direction, mirror.transform.forward); direction.y = 0; direction.Normalize();
                    position = hit.point + direction * 0.05f;
                    continue;
                }
                result.sensor = hit.collider.GetComponentInParent<LaserSensor>();
                result.receiver = hit.collider.GetComponentInParent<LaserReceiver>();
                break;
            }
            return result;
        }

        private void Update()
        {
            if (game == null) return;
            // Station mirrors snap to the correct angle only while the station is held.
            mirror1.SetTarget(Station1 ? mirror1.correctAngle : mirror1.restAngle);
            mirror2.SetTarget(Station2 ? mirror2.correctAngle : mirror2.restAngle);
            mirror1.SetFrameLit(Station1); mirror2.SetFrameLit(Station2);

            var main = Cast(emitter, points, mirror3);
            var practice = Cast(practiceEmitter, practicePoints, null);
            Draw(beamLine, points); Draw(practiceLine, practicePoints);
            BeamReachesMirror3 = main.reachedMirror3;
            LastBeamHit = main.lastHit; LastBeamEnd = points[points.Count - 1];
            BeamHitsReceiver = main.receiver == receiver;
            PracticeHit = practice.receiver == practiceTarget;
            if (practiceTarget != null && practiceTarget.ring != null) practiceTarget.ring.sharedMaterial = PracticeHit ? practiceTarget.full : practiceTarget.idle;
            if (beamLine != null && beamOk != null) beamLine.sharedMaterial = AlarmActive ? beamWarn : beamOk;
            if (!hum.isPlaying && game.audioProfile != null && game.audioProfile.beamHum != null) { hum.clip = game.audioProfile.beamHum; hum.Play(); }
            if (game.IsPlaying) hum.UnPause(); else hum.Pause();
            if (!game.IsPlaying) { if (siren.isPlaying) siren.Pause(); return; }
            siren.UnPause();

            if (BeamReachesMirror3 && !figuresShown) SetFigures(true);
            float dt = Time.deltaTime;
            foreach (var sensor in sensors)
            {
                // After an alarm the mirror unlocks with a short grace period so the player can turn the beam off the sensor.
                if (main.sensor == sensor && game.Elapsed >= graceUntil) sensor.Dwell += dt; else sensor.Dwell = Mathf.Max(0, sensor.Dwell - dt * 2f);
                if (sensor.Dwell >= SensorDwell && !AlarmActive) Trip(sensor);
            }
            if (AlarmActive)
            {
                Charge = 0f;
                if (game.Elapsed >= nextAlarmNoise)
                {
                    nextAlarmNoise = game.Elapsed + 1f;
                    game.EmitNoise(LastTripped != null ? LastTripped.transform.position : transform.position, 60f);
                }
            }
            else
            {
                foreach (var sensor in sensors) sensor.SetTripped(false);
                if (siren.isPlaying) siren.Stop();
                if (!Done)
                {
                    Charge = Mathf.Clamp01(Charge + (BeamHitsReceiver ? dt / ChargeSeconds : -dt * 0.5f));
                    if (Charge >= 1f) Complete();
                }
            }
            if (Done) Charge = 1f;
            UpdateReceiver();
            for (int i = 0; i < alarmLights.Length; i++)
            {
                alarmLights[i].color = AlarmActive ? new Color(1f, 0.08f, 0.04f) : Done ? new Color(0.3f, 1f, 0.6f) : new Color(0.5f, 0.85f, 0.95f);
                alarmLights[i].intensity = AlarmActive ? 2.5f + 2f * Mathf.Sin(game.Elapsed * 14f + i) : 1.6f;
            }
        }

        private static void Draw(LineRenderer line, List<Vector3> list)
        {
            if (line == null) return;
            line.positionCount = list.Count;
            for (int i = 0; i < list.Count; i++) line.SetPosition(i, list[i]);
        }

        private void SetFigures(bool shown)
        {
            figuresShown = shown;
            foreach (var figure in hiddenFigures) if (figure != null) figure.SetActive(shown);
            if (shown) game.Notify("ÁNH SÁNG LÀM LỘ RA HÌNH NGƯỜI", "Trên các tấm kính vốn trống rỗng giờ hiện dấu tay và những hình người đang nhìn bạn. Tập trung vào gương cuối.");
        }

        private void Trip(LaserSensor sensor)
        {
            LastTripped = sensor; AlarmCount++;
            alarmUntil = game.Elapsed + AlarmSeconds; nextAlarmNoise = 0f; graceUntil = alarmUntil + 2f;
            sensor.SetTripped(true);
            Charge = 0f;
            LastMessage = "BÁO ĐỘNG  /  TIA CHẠM CẢM BIẾN";
            var clip = game.audioProfile != null ? game.audioProfile.sensorAlarm : null;
            if (clip != null) { siren.clip = clip; siren.Play(); }
            var slam = game.audioProfile != null ? game.audioProfile.glassSlam : null;
            if (slam != null && slamPoint != null) AudioSource.PlayClipAtPoint(slam, slamPoint.position, 0.9f);
            else EchoAudio.Instance?.PlayAt(SoundCue.Impact, slamPoint != null ? slamPoint.position : sensor.transform.position, 0.9f);
            game.Notify("BÁO ĐỘNG  /  GƯƠNG CUỐI BỊ KHÓA " + AlarmSeconds.ToString("0") + "s", "Tia chạm cảm biến. Hệ thống khóa gương cuối và đánh thức sinh vật. Đợi báo động tắt rồi chỉnh lại. Xoay chậm: tia chỉ báo động nếu dừng trên cảm biến.");
            if (!scaredThisLoop) { scaredThisLoop = true; game.OnPlayerDetected(); }
        }

        private void Complete()
        {
            Done = true; Charge = 1f;
            game.AccessGranted = true;
            LastMessage = "BỘ THU ĐỦ NĂNG LƯỢNG  /  CỬA MỞ";
            game.BeginEscape();
        }

        public void OnEscapeUnlocked()
        {
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("BỘ THU ĐỦ NĂNG LƯỢNG  /  CỬA KHU LÀM MÁT ĐÃ MỞ", "Cửa được giữ mở đến hết vòng, bạn có thể rời gương cuối. Đi thẳng về phía bắc.");
        }

        private void UpdateReceiver()
        {
            if (receiver == null) return;
            if (receiver.ring != null) receiver.ring.sharedMaterial = Done ? receiver.full : Charge > 0.01f ? receiver.charging : receiver.idle;
            string text = Done ? "RECEIVER FULL" : AlarmActive ? "RECEIVER LOCKED" : "RECEIVER " + Mathf.RoundToInt(Charge * 100f) + "%";
            if (receiver.label != null && receiver.label.text != text) receiver.label.text = text;
        }

        public string Prompt(LoopInteractable device)
        {
            var mirror = device.GetComponent<LaserMirror>();
            if (mirror.practice) return "E  /  Xoay gương thử (chùm tia công suất thấp)  " + Mathf.RoundToInt(Mathf.Repeat(mirror.TargetAngle, 180f)) + "°";
            if (AlarmActive) return "GƯƠNG CUỐI BỊ KHÓA  /  " + AlarmRemaining.ToString("0.0") + " GIÂY";
            return "E  /  Xoay gương cuối  (đang " + Mathf.RoundToInt(Mathf.Repeat(mirror.TargetAngle, 180f)) + "°)";
        }

        /// <summary>Only the live player turns a mirror; the action is never recorded or replayed.</summary>
        public bool RotateMirror(LoopInteractable device, bool echo)
        {
            if (echo) return false;
            var mirror = device.GetComponent<LaserMirror>();
            if (mirror == null || mirror.mode != LaserMirror.Mode.Player) return false;
            if (!mirror.practice && AlarmActive) { game.Notify("GƯƠNG CUỐI BỊ KHÓA", "Báo động còn " + AlarmRemaining.ToString("0.0") + " giây."); return false; }
            if (!mirror.practice && Done) return false;
            mirror.Step();
            EchoAudio.Instance?.PlayAt(SoundCue.Switch, device.transform.position, 0.5f);
            return false;
        }

        public string HudStatus()
        {
            return "TRẠM 1 → GƯƠNG 1  " + (Station1 ? "●  ĐÚNG" : "○  LỆCH")
                + "\nTRẠM 2 → GƯƠNG 2  " + (Station2 ? "●  ĐÚNG" : "○  LỆCH")
                + "\nGƯƠNG CUỐI  " + Mathf.RoundToInt(Mathf.Repeat(mirror3.TargetAngle, 180f)) + "°     BỘ THU  " + Mathf.RoundToInt(Charge * 100f) + "%" + (AlarmActive ? "  BÁO ĐỘNG" : "");
        }

        public string WaitingText()
        {
            if (Done) return "BỘ THU ĐỦ NĂNG LƯỢNG  /  CỬA ĐƯỢC GIỮ MỞ";
            if (AlarmActive) return "BÁO ĐỘNG  /  GƯƠNG CUỐI BỊ KHÓA " + AlarmRemaining.ToString("0.0") + "s";
            if (BeamReachesMirror3 && BeamHitsReceiver) return "TIA ĐANG CHẠM BỘ THU  /  GIỮ NGUYÊN " + Mathf.RoundToInt(Charge * 100f) + "%";
            if (BeamReachesMirror3) return "TIA ĐÃ ĐẾN GƯƠNG CUỐI  /  XOAY GƯƠNG VỀ PHÍA BỘ THU";
            if (Station1 && !Station2) return "GƯƠNG 1 ĐÚNG  /  CÒN CHỜ TRẠM 2";
            if (Station2 && !Station1) return "GƯƠNG 2 ĐÚNG  /  CÒN CHỜ TRẠM 1";
            return "";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            if (recording.frames.Count == 0) return "TUYẾN DI CHUYỂN";
            var end = recording.frames[recording.frames.Count - 1].position;
            if (station1.Contains(end)) return "GIỮ TRẠM 1";
            if (station2.Contains(end)) return "GIỮ TRẠM 2";
            return "TUYẾN DI CHUYỂN";
        }

        public bool HasStationRecording(int station)
        {
            var plate = station == 1 ? station1 : station2;
            foreach (var recording in game.Recordings)
                if (recording.frames.Count > 0 && plate.Contains(recording.frames[recording.frames.Count - 1].position)) return true;
            return false;
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 51.8f) return "CỬA KHU LÀM MÁT";
            if (p.x < -14.2f) return "TRẠM ĐIỀU KHIỂN 1  /  GƯƠNG 1";
            if (p.x > 14.2f) return "TRẠM ĐIỀU KHIỂN 2  /  GƯƠNG 2";
            if (p.z >= 15.5f) return "PHÒNG QUANG HỌC  /  CẢM BIẾN BÁO ĐỘNG";
            return p.z > 9f ? "HÀNH LANG" : "PHÒNG THỬ TIA  /  CÔNG SUẤT THẤP";
        }

        public void Objective(out string title, out string hint)
        {
            if (game.AccessGranted) { title = "Đi qua cửa khu làm mát"; hint = "Bộ thu đã đủ năng lượng và cửa được giữ mở đến hết vòng. Đi thẳng về phía bắc."; }
            else if (!HasStationRecording(1)) { title = "Ghi Echo giữ trạm điều khiển 1"; hint = "Thử gương ở phòng đầu trước. Rồi đi hành lang tây đến trạm 1 (khung gương màu lam), đứng yên trên bệ và giữ R."; }
            else if (!HasStationRecording(2)) { title = "Ghi Echo giữ trạm điều khiển 2"; hint = "Echo 1 giữ trạm 1 → gương 1. Bạn đi hành lang đông đến trạm 2 (khung gương màu hổ phách), đứng yên trên bệ và giữ R."; }
            else if (!BeamReachesMirror3) { title = "Chờ hai Echo giữ hai trạm"; hint = "Vào phòng quang học và chờ gương 1 và gương 2 xoay đúng. Tia sẽ đi đến gương cuối bên phải."; }
            else { title = "Chỉnh gương cuối về phía bộ thu"; hint = "Nhấn E ở gương cuối để xoay từng nấc 22,5°. Hướng tia lên bộ thu ở tường bắc và giữ 3 giây. Tránh các cảm biến đỏ."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            Charge = 0f; Done = false; alarmUntil = graceUntil = 0f; scaredThisLoop = false; LastTripped = null;
            LastMessage = "CHỜ HAI TRẠM ĐIỀU KHIỂN";
            if (mirror1 != null) { mirror1.ResetToRest(0); mirror2.ResetToRest(0); mirror3.ResetToRest(PlayerMirrorDefaultStep); practiceMirror.ResetToRest(PlayerMirrorDefaultStep); }
            if (sensors != null) foreach (var sensor in sensors) { sensor.Dwell = 0; sensor.SetTripped(false); }
            if (siren != null) siren.Stop();
            if (hiddenFigures != null) SetFiguresQuiet();
        }

        private void SetFiguresQuiet()
        {
            figuresShown = false;
            foreach (var figure in hiddenFigures) if (figure != null) figure.SetActive(false);
        }
    }
}
