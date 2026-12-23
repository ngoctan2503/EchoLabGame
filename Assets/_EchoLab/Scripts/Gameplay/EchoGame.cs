using System.Collections.Generic;
using EchoLab.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EchoLab.Gameplay
{
    public enum Difficulty { Easy, Normal, Hard }
    public enum GamePhase { DifficultyMenu, Exploring, Playing, Notebook, Map, Paused, Rewinding, Scare, GameOver, Victory }

    [DefaultExecutionOrder(-30)]
    public sealed class EchoGame : MonoBehaviour
    {
        public static EchoGame Instance { get; private set; }
        public FirstPersonController Player;
        public Camera playerCamera;
        public Transform spawn;
        public MonsterBrain monster;
        public HorrorAudioProfile audioProfile;
        public GameObject echoPrefab, scarePrefab;
        public Material[] echoMaterials;
        public LabPuzzle Lab;
        public EchoHUD HUD { get; private set; }
        public GamePhase Phase { get; private set; }
        public bool IsPlaying => Phase == GamePhase.Playing;
        public bool InControl => IsPlaying || Phase == GamePhase.Exploring;
        public bool EscapeUnlocked => Lab.Open;
        public float Elapsed { get; private set; }
        public float Remaining => Mathf.Max(0, 90 - Elapsed);
        public readonly List<EchoPlayback> Echoes = new List<EchoPlayback>();
        public float ResetHoldProgress => Mathf.Clamp01(resetHold);
        public float RewindProgress { get; private set; }
        public LabDevice Focus { get; private set; }

        public static Difficulty Mode { get; private set; }
        public LabCabinet Hideout { get; private set; }
        private static bool readIntro, selected;
        private bool changingMode;
        private bool waitForRelease;
        private PlayerJumpscare scares;
        private LoopRecording recording;
        private Vector3 stepOrigin;
        private float resetHold, rewindAt, nextSample;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void NewSession() => readIntro = selected = false;
        private void Awake() => Instance = this;

        private void Start()
        {
            Player.HandlesEscape = false;
            gameObject.AddComponent<EchoAudio>().Initialize(audioProfile);
            scares = gameObject.AddComponent<PlayerJumpscare>();
            scares.Initialize(this, scarePrefab);
            HUD = gameObject.AddComponent<EchoHUD>();
            HUD.Initialize(this);
            ApplySettings();
            monster.gameObject.SetActive(false);
            stepOrigin = Player.transform.position;
            if (selected) EnterLevel();
            else SetPhase(GamePhase.DifficultyMenu);
        }

        public void SelectDifficulty(Difficulty mode)
        {
            Mode = mode;
            selected = true;
            if (changingMode) { changingMode = false; SetPhase(GamePhase.Paused); }
            else EnterLevel();
        }

        public void ChangeDifficulty()
        {
            changingMode = true;
            SetPhase(GamePhase.DifficultyMenu);
        }

        private void EnterLevel()
        {
            Lab.ResetPatrol();
            SetPhase(GamePhase.Exploring);
            if (Lab.level == 1 && !readIntro)
            {
                readIntro = true;
                HUD.OpenIntro();
            }
            else HUD.Notify(Lab.title, Lab.story);
        }

        public void StartLevel(int level)
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(EchoSceneCatalog.SceneName(level));
        }

        public void SetPhase(GamePhase phase)
        {
            Phase = phase;
            Time.timeScale = InControl ? 1 : 0;
            Player.SetControlEnabled(InControl);
            resetHold = 0;
            HUD.RefreshPhase();
        }

        public void Resume() => SetPhase(Lab.Installed ? GamePhase.Playing : GamePhase.Exploring);

        private void Update()
        {
            if (Phase == GamePhase.Rewinding)
            {
                RewindProgress = Mathf.Clamp01((Time.unscaledTime - rewindAt) / .9f);
                if (RewindProgress >= 1) Retry();
                return;
            }
            var keys = Keyboard.current;
            if (keys != null && HandleMenus(keys)) return;
            if (!InControl) return;
            if (Player.transform.position.y < -4) Player.Teleport(spawn.position, spawn.rotation);
            if (Hideout)
            {
                if (keys != null && Player.HasControl && keys.eKey.wasPressedThisFrame) LeaveLocker();
            }
            else UpdateFocus();
            if (!Hideout && keys != null && Player.HasControl && keys.eKey.wasPressedThisFrame && Focus)
                Lab.Use(Focus);
            if (!InControl) return;
            if (!Hideout) Footsteps();
            if (!IsPlaying) return;
            if (!EscapeUnlocked) Elapsed += Time.deltaTime;

            bool holding = keys != null && keys.rKey.isPressed && Player.HasControl;
            if (!holding) waitForRelease = false;
            if (EscapeUnlocked) return;
            resetHold = holding && !waitForRelease ? resetHold + Time.deltaTime : 0;
            if (Elapsed >= 90 || resetHold >= 1) Rewind();
        }

        // Lấy mẫu sau khi CharacterController cập nhật, tối đa 60 mẫu mỗi giây.
        private void LateUpdate()
        {
            if (!IsPlaying || EscapeUnlocked || Elapsed < nextSample) return;
            CaptureFrame();
            nextSample = Mathf.Max(nextSample + 1f / 60f, Elapsed);
        }

        public void EnterLocker(LabCabinet cabinet)
        {
            Hideout = cabinet;
            Focus = null;
            Player.InsideLocker = true;
            cabinet.Enter(this);
        }

        public void LeaveLocker()
        {
            if (!Hideout) return;
            Hideout.Leave(this);
            Hideout = null;
            Focus = null;
            Player.InsideLocker = false;
            stepOrigin = Player.transform.position;
        }

        private bool HandleMenus(Keyboard keys)
        {
            bool esc = keys.escapeKey.wasPressedThisFrame;
            bool book = keys.hKey.wasPressedThisFrame;
            bool map = keys.mKey.wasPressedThisFrame;
            if (Phase == GamePhase.DifficultyMenu && esc && changingMode)
            {
                changingMode = false;
                SetPhase(GamePhase.Paused);
                return true;
            }
            if (Phase == GamePhase.Notebook || Phase == GamePhase.Map)
            {
                if (esc || book || map) Resume();
                return true;
            }
            if (Phase == GamePhase.Paused && esc) { Resume(); return true; }
            if (!InControl || !(esc || book || map)) return false;
            if (esc) SetPhase(GamePhase.Paused);
            else SetPhase(book ? GamePhase.Notebook : GamePhase.Map);
            return true;
        }

        public void UpdateFocus()
        {
            Focus = null;
            Transform eye = playerCamera.transform;
            if (Physics.Raycast(eye.position, eye.forward, out var hit, 3.2f, ~(1 << 2 | 1 << 8), QueryTriggerInteraction.Ignore))
                Focus = hit.collider.GetComponentInParent<LabDevice>();
            if (Focus && Focus.kind == LabDeviceType.Hide)
            {
                var cabinet = Focus.GetComponentInParent<LabCabinet>();
                if (!cabinet.Accessible) Focus = cabinet.GetComponent<LabDevice>();
            }
        }

        private void Footsteps()
        {
            if (Vector3.Distance(stepOrigin, Player.transform.position) > (Player.IsSprinting ? 1.65f : 1.35f))
            {
                stepOrigin = Player.transform.position;
                EmitNoise(stepOrigin, Player.IsSprinting ? 13f : 3.5f);
                EchoAudio.Instance?.PlayAt(SoundCue.Footstep, stepOrigin, Player.IsSprinting ? 0.45f : 0.22f);
            }
        }

        public void BeginLoop() => Retry();

        public void Retry()
        {
            if (Hideout) LeaveLocker();
            scares.ResetForLoop();
            EchoAudio.Instance.ResetForLoop();
            Player.Teleport(spawn.position, spawn.rotation);
            stepOrigin = spawn.position;
            Focus = null;
            Elapsed = nextSample = 0;
            Lab.ResetLoop();
            // Khi bị bắt lúc khảo sát, giữ vật phẩm và tiến độ câu đố. Chỉ máy ECHO mới bắt đầu ghi.
            if (!Lab.Installed)
            {
                Resume();
                return;
            }
            foreach (var echo in Echoes) echo.Restart();
            recording = new LoopRecording();
            CaptureFrame();
            SetPhase(GamePhase.Playing);
        }

        public void RecordSpeaker() => recording.events.Add(new EchoEvent { time = Elapsed, targetId = "Speaker" });
        public void ReplayEvent(string id)
        {
            if (id == "Speaker") Lab.SoundAlarm(true);
        }

        public void CaptureFrame()
        {
            if (recording == null || Player == null) return;
            var frame = new EchoFrame { time = Elapsed, position = Player.transform.position, rotation = Player.transform.rotation,
                pitch = Player.ViewPitch, sprinting = Player.IsSprinting, hidden = Hideout != null };
            // Replace a same-timestamp sample (manual rewind) instead of introducing a zero-length interval.
            if (recording.frames.Count > 0 && Mathf.Abs(recording.frames[recording.frames.Count - 1].time - Elapsed) < 0.001f)
                recording.frames[recording.frames.Count - 1] = frame;
            else recording.frames.Add(frame);
        }

        // Chỉ lưu thao tác có ích. Đặt lại vòng không làm mất vật phẩm hay ghi chú.
        public void Rewind()
        {
            if (!IsPlaying || EscapeUnlocked) return;
            string role = Lab.RoleAt(Player.transform.position, recording.events.Count > 0);
            // Màn 4 chỉ có bệ A. Giữ R ở van không được làm mất lượt nạp đang chạy.
            if (Lab.level == 4 && Remaining > 0 && (role == null || Echoes.Count > 0))
            {
                waitForRelease = true;
                resetHold = 0;
                if (Echoes.Count == 0)
                    HUD.Notify("CHƯA LƯU ECHO", "Cần đứng trên bệ A khi giữ R. Vòng hiện tại vẫn tiếp tục.");
                else
                    HUD.Notify("ĐÃ ĐỦ ECHO   •   1/1", "Echo giữ bệ A. Bạn tự vận hành hai van trong cùng một vòng.");
                return;
            }

            CaptureFrame();
            // Mỗi Echo giữ một kênh. Tiếp điểm và loa phải là hai bản ghi độc lập.
            if (role != "LOA") recording.events.Clear();
            if (role != null && !Echoes.Exists(e => e.Recording.label == role))
            {
                recording.label = role;
                recording.duration = Elapsed;
                CreateEcho(recording, Echoes.Count);
                if (Lab.level == 4)
                    HUD.Notify("ĐÃ LƯU ECHO   •   1/1", "Echo sẽ giữ bệ A. Các van cần được vận hành bằng tay.");
            }
            else if (Lab.level == 4)
                HUD.Notify("HẾT GIỜ", Echoes.Count > 0 ? "Vòng mới bắt đầu. Echo bệ A vẫn được giữ." : "Vòng mới bắt đầu. Chưa lưu được Echo trên bệ A.");
            else HUD.Notify("TUA LẠI", role == null ? "Không có tín hiệu để lưu." : "Kênh đã có bản ghi.");
            waitForRelease = true;
            RewindProgress = 0;
            rewindAt = Time.unscaledTime;
            SetPhase(GamePhase.Rewinding);
            EchoAudio.Instance.PlayUI(SoundCue.Rewind);
        }

        public void Undo()
        {
            if (Echoes.Count == 0) return;
            int last = Echoes.Count - 1;
            Destroy(Echoes[last].gameObject);
            Echoes.RemoveAt(last);
            Retry();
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

        public void Lose()
        {
            if (!InControl || Hideout) return;
            SetPhase(scares.TryPlay(true) ? GamePhase.Scare : GamePhase.GameOver);
        }

        public void OnPlayerDetected()
        {
            if (InControl && scares.TryPlay(false)) SetPhase(GamePhase.Scare);
        }
        public void CompleteScare(bool fatal)
        {
            if (fatal) SetPhase(GamePhase.GameOver);
            else Resume();
        }
        public void EmitNoise(Vector3 position, float radius) => monster.Hear(position, radius);

        public void ApplySettings()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("EchoLab.Volume", 0.7f);
            Player.SetMouseSensitivity(PlayerPrefs.GetFloat("EchoLab.Sensitivity", 0.08f));
            playerCamera.fieldOfView = PlayerPrefs.GetFloat("EchoLab.FOV", 72f);

            QualitySettings.vSyncCount = 1;
        }

#if UNITY_EDITOR
        public bool VerificationInProgress;
#endif
        private void OnApplicationFocus(bool focus)
        {
#if UNITY_EDITOR
            if (Application.isBatchMode || VerificationInProgress) return;
#endif
            // Windows có thể gửi sự kiện mất tiêu điểm trước khi Start tạo HUD.
            if (!focus && HUD && InControl) SetPhase(GamePhase.Paused);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }
    }
}
