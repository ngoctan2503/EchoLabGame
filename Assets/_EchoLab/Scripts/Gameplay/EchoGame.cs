using System.Collections.Generic;
using EchoLab.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EchoLab.Gameplay
{
    public enum GamePhase { Menu, Briefing, Playing, Paused, Help, Journal, Rewinding, GameOver, Victory, Scare, Code }

    [DefaultExecutionOrder(-30)]
    public sealed class EchoGame : MonoBehaviour
    {
        public static EchoGame Instance { get; private set; }
        public FirstPersonController Player;
        public Camera playerCamera;
        public Transform spawn;
        public GameObject echoPrefab;
        public Material[] echoMaterials;
        public LoopPlate entryPlate, plateA, plateB;
        public MonsterBrain monster;
        [Header("Level presentation")]
        public HorrorAudioProfile audioProfile;
        public GameObject scarePrefab;
        public PlayerJumpscare Scares { get; private set; }
        public LevelTwoPuzzle Relays { get; private set; }
        public LevelThreePuzzle Calls { get; private set; }
        public LevelFourPuzzle Chamber { get; private set; }
        public LevelFivePuzzle Cipher { get; private set; }
        public LevelSixPuzzle Optics { get; private set; }
        public LevelSevenPuzzle Pump { get; private set; }
        public LevelEightPuzzle Verify { get; private set; }
        public LevelNinePuzzle Breakers { get; private set; }
        public LevelTenPuzzle Core { get; private set; }
        public int LevelNumber => Relays != null ? 2 : Calls != null ? 3 : Chamber != null ? 4 : Cipher != null ? 5 : Optics != null ? 6 : Pump != null ? 7 : Verify != null ? 8 : Breakers != null ? 9 : Core != null ? 10 : 1;
        /// <summary>Levels where the creature is only scenery behind glass: it never hears, chases or catches the player.</summary>
        public bool CreatureSealed => Chamber != null || Cipher != null || Optics != null || Pump != null || Verify != null || Breakers != null || Core != null;
        /// <summary>Levels whose 90-second clock keeps running and whose creature stays lethal after the exit unlocks.</summary>
        public bool ContinuousLevel => Relays != null || Calls != null || Chamber != null || Cipher != null || Optics != null || Pump != null || Verify != null || Breakers != null || Core != null;
        public float loopDuration = 90f;
        public const int MaxEchoes = 3;
        public GamePhase Phase { get; private set; }
        public bool IsPlaying => Phase == GamePhase.Playing;
#if UNITY_EDITOR
        // Set only by the editor verification runner; player builds always pause on focus loss.
        public bool VerificationInProgress { get; set; }
#endif
        public bool Powered { get; set; }
        public bool HasKeycard { get; set; }
        public bool AccessGranted { get; set; }
        public bool EscapeUnlocked { get; private set; }
        public bool CanSynchronize => Relays != null ? Relays.Stable : Chamber != null ? Chamber.Sealed : Cipher != null ? Cipher.Solved : Optics != null ? Optics.Done : Pump != null ? Pump.Running : Verify != null ? AccessGranted : Breakers != null ? AccessGranted : Core != null ? AccessGranted : Calls == null && Powered && HasKeycard && plateA.Occupied && plateB.Occupied;
        public bool Guided => PlayerPrefs.GetInt("EchoLab.Guided", 1) == 1;
        public float Elapsed { get; private set; }
        public float Remaining => Mathf.Max(0, loopDuration - Elapsed);
        public int LoopNumber { get; private set; } = 1;
        public int FurthestZone { get; private set; }
        public float RewindProgress { get; private set; }
        public string JournalTitle { get; private set; }
        public string JournalBody { get; private set; }
        public LoopInteractable FocusedDevice { get; private set; }
        public readonly List<EchoPlayback> Echoes = new List<EchoPlayback>();
        public readonly List<LoopRecording> Recordings = new List<LoopRecording>();
        public EchoHUD HUD { get; private set; }
        public LoopRecording CurrentRecording => recording;
        private readonly Dictionary<string, LoopInteractable> devices = new Dictionary<string, LoopInteractable>();
        private LoopInteractable[] resetDevices;
        private LoopDoor[] doors;
        private LoopPlate[] plates;
        private LoopRecording recording;
        private GamePhase returnPhase;
        private float nextSample, resetHold, rewindAt;
        private Vector3 stepOrigin;
        private bool rewindSave;
        private float sessionSeconds;

        private void Awake()
        {
            Instance = this;
            Relays = GetComponent<LevelTwoPuzzle>();
            Calls = GetComponent<LevelThreePuzzle>();
            Chamber = GetComponent<LevelFourPuzzle>();
            Cipher = GetComponent<LevelFivePuzzle>();
            Optics = GetComponent<LevelSixPuzzle>();
            Pump = GetComponent<LevelSevenPuzzle>();
            Verify = GetComponent<LevelEightPuzzle>();
            Breakers = GetComponent<LevelNinePuzzle>();
            Core = GetComponent<LevelTenPuzzle>();
            Application.targetFrameRate = 90;
            Time.timeScale = 1f;
            resetDevices = FindObjectsByType<LoopInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            doors = FindObjectsByType<LoopDoor>(FindObjectsSortMode.None);
            plates = FindObjectsByType<LoopPlate>(FindObjectsSortMode.None);
            foreach (var device in resetDevices)
            {
                if (string.IsNullOrEmpty(device.deviceId) || devices.ContainsKey(device.deviceId))
                    Debug.LogError("Device IDs must be unique: " + device.name);
                else devices.Add(device.deviceId, device);
            }
            Phase = SceneManager.GetActiveScene().name == "MainMenu" ? GamePhase.Menu : GamePhase.Briefing;
        }

        private void Start()
        {
            Player.HandlesEscape = false;
            HUD = gameObject.AddComponent<EchoHUD>();
            HUD.Initialize(this);
            if (EchoAudio.Instance == null) gameObject.AddComponent<EchoAudio>();
            EchoAudio.Instance.Initialize(audioProfile);
            Scares = gameObject.AddComponent<PlayerJumpscare>();
            Scares.Initialize(this, scarePrefab);
            ApplySettings();
            ResetWorld();
            SetPhase(Phase);
        }

        public void StartNewGame()
        {
            StartLevel(LevelNumber);
        }

        public void StartLevel(int number)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(number == 10 ? EchoSceneCatalog.Level10 : number == 9 ? EchoSceneCatalog.Level09 : number == 8 ? EchoSceneCatalog.Level08 : number == 7 ? EchoSceneCatalog.Level07 : number == 6 ? EchoSceneCatalog.Level06 : number == 5 ? EchoSceneCatalog.Level05 : number == 4 ? EchoSceneCatalog.Level04 : number == 3 ? EchoSceneCatalog.Level03 : number == 2 ? EchoSceneCatalog.Level02 : EchoSceneCatalog.Level01);
        }

        public void BeginFirstLoop()
        {
            ResetWorld();
            SetPhase(GamePhase.Playing);
            if (Core != null) Notify("LEVEL 10  /  KHOẢNH KHẮC CUỐI CÙNG", "Đọc bảng kế hoạch ở phòng đầu (E). Mã xác thực nằm trong sổ tay (H, trang 4).");
            else if (Breakers != null) Notify("LEVEL 09  /  TẮT TỪNG NHỊP THỞ", "Xem mô hình bộ ngắt ở phòng đầu (E). M mở sơ đồ và kế hoạch ba Echo.");
            else if (Verify != null) Notify("LEVEL 08  /  NGƯỜI QUAN SÁT GIẢ", "Quét thử hai hình chiếu ở phòng đầu (E). M mở sơ đồ và kế hoạch hai Echo.");
            else if (Pump != null) Notify("LEVEL 07  /  DƯỚI MỰC NƯỚC", "Thử van ở phòng đầu (E). M mở sơ đồ và kế hoạch hai Echo giữ van.");
            else if (Optics != null) Notify("LEVEL 06  /  HÀNH LANG ÁNH SÁNG", "Thử gương ở phòng đầu (E). M mở sơ đồ và kế hoạch hai Echo.");
            else if (Cipher != null) Notify("LEVEL 05  /  NHỮNG CON SỐ BỊ CHE GIẤU", "Đọc bảng ví dụ và nhật ký ở phòng tư liệu. M mở sơ đồ và kế hoạch hai Echo giữ hai trạm giải mã.");
            else if (Chamber != null) Notify("LEVEL 04  /  BUỒNG CÁCH LY", "Xem mô hình cửa cách ly ở phòng chuẩn bị. M mở sơ đồ và kế hoạch giữ A 18–28s, giữ B 32–44s.");
            else if (Calls != null) Notify("LEVEL 03  /  TIẾNG GỌI TRONG BÓNG TỐI", "Thử loa A ở hành lang kỹ thuật và quan sát sinh vật qua cửa sổ. M mở sơ đồ và kế hoạch.");
            else if (Relays != null) Notify("LEVEL 02  /  DÒNG ĐIỆN CUỐI CÙNG", "Thử relay mẫu bên phải. M mở sơ đồ và kế hoạch A 25s → B 27s → C 29s.");
            else Notify("VÒNG 01  /  TỈNH THỨC", "Khởi động máy phát điện ở bên trái. Nhìn vào thiết bị và nhấn E.");
        }

        private void Update()
        {
            if (HUD == null) return;
            if (Phase == GamePhase.Rewinding)
            {
                RewindProgress = Mathf.Clamp01((Time.unscaledTime - rewindAt) / 1.25f);
                if (RewindProgress >= 1f) FinishRewind();
                return;
            }
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    if (IsPlaying) Pause();
                    else if (Phase == GamePhase.Paused) Resume();
                    else if (Phase == GamePhase.Code) CloseCode();
                    else if (Phase == GamePhase.Help || Phase == GamePhase.Journal) CloseOverlay();
                }
                if (keyboard.hKey.wasPressedThisFrame && (IsPlaying || Phase == GamePhase.Paused || Phase == GamePhase.Code)) OpenHelp();
            }
            if (!IsPlaying) return;
            sessionSeconds += Time.deltaTime;
            if (!EscapeUnlocked || ContinuousLevel) Elapsed += Time.deltaTime;
            if (Elapsed >= loopDuration) { RequestRewind(true); return; }
            if (Player.transform.position.y < -5) { Lose("Bạn đã rời khỏi vùng ổn định."); return; }
            if (EscapeUnlocked && (Core != null ? Core.AtExit(Player.transform.position) : Breakers != null ? Breakers.AtExit(Player.transform.position) : Verify != null ? Verify.AtExit(Player.transform.position) : Pump != null ? Pump.AtExit(Player.transform.position) : Optics != null ? Optics.AtExit(Player.transform.position) : Cipher != null ? Cipher.AtExit(Player.transform.position) : Chamber != null ? Chamber.AtExit(Player.transform.position) : Calls != null ? Calls.AtExit(Player.transform.position) : Relays != null ? Relays.AtExit(Player.transform.position) : Player.transform.position.z > 53f)) { Win(); return; }
            int zone = Mathf.Clamp(Mathf.FloorToInt(Player.transform.position.z / 8), 0, 6);
            if (LevelNumber == 1 && zone > FurthestZone)
            {
                FurthestZone = zone;
                EchoAudio.Instance?.PlayUI(SoundCue.Confirm);
                if (zone == 1) Notify("02  /  BUỒNG CỘNG HƯỞNG", "Đứng trên bàn đạp 01. Giữ R để lưu Echo ở vị trí này.");
                if (zone == 3) Notify("04  /  KHU CÁCH LY", "Bật báo động bên trái, sau đó đi bộ theo lối bên phải.");
                if (zone == 5) Notify("06  /  LÕI THỜI GIAN", "Để hai Echo giữ A và B. Bạn dùng thẻ từ tại máy tính ở giữa.");
            }
            UpdateFocus();
            if (keyboard != null && Player.HasControl)
            {
                if (keyboard.eKey.wasPressedThisFrame && FocusedDevice != null) TryInteract(FocusedDevice);
                resetHold = keyboard.rKey.isPressed && (!EscapeUnlocked || ContinuousLevel) ? resetHold + Time.deltaTime : 0f;
                if (resetHold >= 1.1f) { resetHold = 0f; RequestRewind(true); return; }
            }
            else resetHold = 0;
            if (Elapsed >= nextSample)
            {
                CaptureFrame();
                nextSample = Elapsed + 0.05f;
            }
            if (Vector3.Distance(stepOrigin, Player.transform.position) > (Player.IsSprinting ? 1.65f : 1.35f))
            {
                stepOrigin = Player.transform.position;
                EmitNoise(stepOrigin, Player.IsSprinting ? 13f : 3.5f);
                EchoAudio.Instance?.PlayAt(SoundCue.Footstep, stepOrigin, Player.IsSprinting ? 0.45f : 0.22f);
            }
        }

        private void UpdateFocus()
        {
            FocusedDevice = null;
            if (!Player.HasControl) return;
            if (Physics.Raycast(playerCamera.transform.position, playerCamera.transform.forward, out RaycastHit hit, 3.2f,
                ~(1 << 2), QueryTriggerInteraction.Ignore))
                FocusedDevice = hit.collider.GetComponentInParent<LoopInteractable>();
        }

        public bool TryInteract(LoopInteractable device)
        {
            if (!IsPlaying || device == null) return false;
            if (!device.Activate()) return false;
            // Only successful interactions are replayed. Keycards remain real inventory items.
            if (device.kind != DeviceKind.Keycard)
                recording.events.Add(new EchoEvent { time = Elapsed, targetId = device.deviceId });
            return true;
        }

        public void ReplayEvent(string targetId)
        {
            if (devices.TryGetValue(targetId, out var device)) device.Activate(true);
        }

        public void CaptureFrame()
        {
            if (recording == null || Player == null) return;
            var frame = new EchoFrame { time = Elapsed, position = Player.transform.position, rotation = Player.transform.rotation,
                pitch = Player.ViewPitch, sprinting = Player.IsSprinting };
            // Replace a same-timestamp sample (manual rewind) instead of introducing a zero-length interval.
            if (recording.frames.Count > 0 && Mathf.Abs(recording.frames[recording.frames.Count - 1].time - Elapsed) < 0.001f)
                recording.frames[recording.frames.Count - 1] = frame;
            else recording.frames.Add(frame);
        }

        public void RequestRewind(bool save)
        {
            if (!IsPlaying) return;
            CaptureFrame();
            rewindSave = save;
            rewindAt = Time.unscaledTime;
            RewindProgress = 0f;
            SetPhase(GamePhase.Rewinding);
            EchoAudio.Instance?.PlayUI(SoundCue.Rewind);
        }

        public void FinishRewind()
        {
            if (rewindSave && recording != null && recording.frames.Count >= 2 && Elapsed >= 0.5f && Recordings.Count < MaxEchoes)
            {
                recording.duration = Elapsed;
                recording.label = Core != null ? Core.RecordingLabel(recording) : Breakers != null ? Breakers.RecordingLabel(recording) : Verify != null ? Verify.RecordingLabel(recording) : Pump != null ? Pump.RecordingLabel(recording) : Optics != null ? Optics.RecordingLabel(recording) : Cipher != null ? Cipher.RecordingLabel(recording) : Chamber != null ? Chamber.RecordingLabel(recording) : Calls != null ? Calls.RecordingLabel(recording) : Relays != null ? Relays.RecordingLabel(recording)
                    : entryPlate.Contains(Player.transform.position) ? "GIỮ CỬA 02"
                    : plateA.Contains(Player.transform.position) ? "GIỮ BÀN ĐẠP A"
                    : plateB.Contains(Player.transform.position) ? "GIỮ BÀN ĐẠP B" : "TUYẾN DI CHUYỂN";
                Recordings.Add(recording);
                CreateEcho(recording, Recordings.Count - 1);
            }
            LoopNumber++;
            ResetWorld();
            SetPhase(GamePhase.Playing);
            Notify("VÒNG " + LoopNumber.ToString("00") + "  /  TÁI LẬP", Recordings.Count == MaxEchoes
                ? "Đã đủ 3 Echo. Các lần reset tiếp theo giữ nguyên cả 3 bản ghi."
                : "Echo sẽ lặp lại hành động, rồi đứng yên tại vị trí cuối bản ghi.");
        }

        private void CreateEcho(LoopRecording data, int slot)
        {
            GameObject actor = Instantiate(echoPrefab);
            actor.name = "Time Echo " + (slot + 1);
            actor.AddComponent<EchoAppearance>().Apply(echoMaterials[slot % echoMaterials.Length]);
            var playback = actor.AddComponent<EchoPlayback>();
            playback.Initialize(data, slot);
            Echoes.Add(playback);
        }

        public void ResetWorld()
        {
            Scares?.ResetForLoop();
            EchoAudio.Instance?.ResetForLoop();
            Powered = HasKeycard = AccessGranted = EscapeUnlocked = false;
            Elapsed = nextSample = resetHold = 0f;
            FocusedDevice = null;
            foreach (var device in resetDevices) device.ResetForLoop();
            foreach (var plate in plates) plate.SetOccupied(false);
            foreach (var door in doors) door.ResetForLoop();
            Player.Teleport(spawn.position, spawn.rotation);
            stepOrigin = spawn.position;
            var torch = Player.GetComponentInChildren<FlashlightController>();
            if (torch != null) torch.SetLightEnabled(true);
            monster?.ResetForLoop();
            Relays?.ResetForLoop();
            Calls?.ResetForLoop();
            Chamber?.ResetForLoop();
            Cipher?.ResetForLoop();
            Optics?.ResetForLoop();
            Pump?.ResetForLoop();
            Verify?.ResetForLoop();
            Breakers?.ResetForLoop();
            Core?.ResetForLoop();
            foreach (var echo in Echoes) echo.Restart();
            recording = new LoopRecording();
            CaptureFrame();
            Physics.SyncTransforms();
        }

        public void UndoLastEcho()
        {
            if (Recordings.Count == 0) return;
            int i = Recordings.Count - 1;
            Destroy(Echoes[i].gameObject);
            Echoes.RemoveAt(i);
            Recordings.RemoveAt(i);
            LoopNumber++;
            ResetWorld();
            Resume();
            Notify("ĐÃ BỎ ECHO CUỐI", "Vòng chơi đã reset. Ghi lại một hành động mới.");
        }

        public void Retry()
        {
            LoopNumber++;
            ResetWorld();
            SetPhase(GamePhase.Playing);
            Notify("THỬ LẠI", "Các Echo đã lưu vẫn được giữ. Bản ghi lúc bị bắt đã bị bỏ.");
        }

        public void BeginEscape()
        {
            if (EscapeUnlocked) return;
            EscapeUnlocked = true;
            if (Core != null) { Core.OnEscapeUnlocked(); return; }
            if (Breakers != null) { Breakers.OnEscapeUnlocked(); return; }
            if (Verify != null) { Verify.OnEscapeUnlocked(); return; }
            if (Pump != null) { Pump.OnEscapeUnlocked(); return; }
            if (Optics != null) { Optics.OnEscapeUnlocked(); return; }
            if (Cipher != null) { Cipher.OnEscapeUnlocked(); return; }
            if (Chamber != null) { Chamber.OnEscapeUnlocked(); return; }
            if (Calls != null) { Calls.OnEscapeUnlocked(); return; }
            if (Relays != null) { Relays.BeginEvacuation(); return; }
            monster?.StandDown();
            Notify("ĐỒNG BỘ THÀNH CÔNG", "Vòng lặp đã dừng. Đi qua cánh cửa màu trắng để thoát.");
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
        }

        public void Lose(string reason)
        {
            if (!IsPlaying || (EscapeUnlocked && !ContinuousLevel)) return;
            JournalBody = reason;
            if (Scares != null && Scares.TryPlay(true)) SetPhase(GamePhase.Scare);
            else SetPhase(GamePhase.GameOver);
        }

        public void OnPlayerDetected()
        {
            if (!IsPlaying || (EscapeUnlocked && !ContinuousLevel) || Scares == null) return;
            if (Scares.TryPlay(false)) SetPhase(GamePhase.Scare);
        }

        public void CompleteScare(bool fatal)
        {
            if (Phase != GamePhase.Scare) return;
            SetPhase(fatal ? GamePhase.GameOver : GamePhase.Playing);
            if (!fatal) Notify("BẠN ĐÃ BỊ PHÁT HIỆN", Core != null || Breakers != null || Verify != null ? "Quay lại và thử lại." : Pump != null ? "Quay lại bệ an toàn và thử lại." : Optics != null ? "Báo động đã bật. Đợi gương cuối mở khóa rồi chỉnh lại, xoay từng nấc." : Cipher != null ? "Camera đã ghi lại bạn. Quay lại bệ và thử lại." : Chamber != null ? "Quay lại bên trong buồng và thử lại. Sinh vật ngoài lớp kính không vào được."
                : Calls != null
                ? "Chạy ra xa khỏi tầm nhìn và nấp sau dãy tủ. Tiếng loa chỉ kéo sinh vật, không che mắt nó."
                : Relays != null
                ? "Giữ SHIFT chạy theo đèn xanh đến thang máy. Nguồn đã khóa; đừng dừng lại ở relay."
                : "Chạy đến khu an toàn hoặc nấp sau vách máy để cắt tầm nhìn.");
        }

        public void Win()
        {
            if (!IsPlaying) return;
            SetPhase(GamePhase.Victory);
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
        }

        /// <summary>Opens the central computer's keypad. The loop clock and Echoes stay frozen like any other overlay.</summary>
        public void OpenCode()
        {
            if (!IsPlaying || Cipher == null) return;
            returnPhase = GamePhase.Playing;
            SetPhase(GamePhase.Code);
        }
        public void CloseCode() { if (Phase == GamePhase.Code) SetPhase(GamePhase.Playing); }

        public void Pause() { if (IsPlaying) SetPhase(GamePhase.Paused); }
        public void Resume() { SetPhase(GamePhase.Playing); }
        public void OpenHelp()
        {
            returnPhase = Phase;
            SetPhase(GamePhase.Help);
        }
        public void ShowJournal(string title, string body)
        {
            returnPhase = Phase;
            JournalTitle = title;
            JournalBody = body;
            SetPhase(GamePhase.Journal);
        }
        public void CloseOverlay() { SetPhase(returnPhase); }
        public void ReturnToMenu()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("MainMenu");
        }

        private void SetPhase(GamePhase phase)
        {
            Phase = phase;
            Time.timeScale = phase == GamePhase.Playing ? 1f : 0f;
            if (Player != null) Player.SetControlEnabled(phase == GamePhase.Playing);
            if (phase != GamePhase.Playing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            HUD?.RefreshPhase();
        }

        public void Notify(string title, string message) { HUD?.Notify(title, message); }
        public void EmitNoise(Vector3 position, float radius) { monster?.Hear(position, radius); }
        public float ResetHoldProgress => Mathf.Clamp01(resetHold / 1.1f);
        public string SessionTime => Mathf.FloorToInt(sessionSeconds / 60).ToString("00") + ":" + Mathf.FloorToInt(sessionSeconds % 60).ToString("00");

        public void ApplySettings()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("EchoLab.Volume", 0.7f);
            Player.SetMouseSensitivity(PlayerPrefs.GetFloat("EchoLab.Sensitivity", 0.08f));
            playerCamera.fieldOfView = PlayerPrefs.GetFloat("EchoLab.FOV", 72f);
            if (monster != null) monster.assistMode = Guided;
            QualitySettings.vSyncCount = 1;
        }

        private void OnApplicationFocus(bool focus)
        {
#if UNITY_EDITOR
            if (VerificationInProgress) return;
#endif
            if (!focus && IsPlaying) Pause();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }
    }
}
