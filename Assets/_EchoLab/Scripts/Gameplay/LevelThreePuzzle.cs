using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 03: two loudspeakers lure the creature. Each activation plays for twelve seconds; the real player must carry
    /// the keycard from the glass room to the far security door while Echoes (or the player) trigger the speakers.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelThreePuzzle : MonoBehaviour
    {
        public const float SpeakerSeconds = 12f;
        public LoopInteractable[] buttons;
        public Transform[] speakers;
        public Renderer[] speakerLamps;
        public TextMesh[] buttonTimers;
        public Material red, amber, green;
        public Light[] boothLights;
        public GameObject mirrorFigure;
        public LoopInteractable card;
        public Vector2 territoryMin = new Vector2(-14.6f, 15.4f), territoryMax = new Vector2(14.6f, 48f);
        public Vector2 boothMin = new Vector2(8f, 35.5f), boothMax = new Vector2(14f, 46f);
        public string LastMessage { get; private set; } = "CHƯA CÓ LOA NÀO ĐANG PHÁT";
        public bool CardTaken { get; private set; }
        private readonly float[] until = new float[2];
        private readonly float[] nextEmit = new float[2];
        private AudioSource[] voices;
        private float[] boothBase;
        private EchoGame game;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            boothBase = new float[boothLights.Length];
            for (int i = 0; i < boothLights.Length; i++) boothBase[i] = boothLights[i].intensity;
            voices = new AudioSource[speakers.Length];
            for (int i = 0; i < speakers.Length; i++)
            {
                var source = speakers[i].gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 1; source.minDistance = 3f; source.maxDistance = 48f;
                source.rolloffMode = AudioRolloffMode.Linear; source.playOnAwake = false; source.loop = false;
                voices[i] = source;
            }
        }

        /// <summary>The loudspeakers hang on the wall; the creature's destination is the floor beneath them.</summary>
        public Vector3 FloorPoint(int index)
        {
            var p = speakers[index].position;
            return new Vector3(p.x, 0.05f, p.z);
        }

        public bool IsActive(int index) => until[index] > game.Elapsed;
        public float Remaining(int index) => Mathf.Max(0, until[index] - game.Elapsed);
        public bool AnyActive => IsActive(0) || IsActive(1);
        public bool InTerritory(Vector3 p) => p.x > territoryMin.x && p.x < territoryMax.x && p.z > territoryMin.y && p.z < territoryMax.y;
        public bool InBooth(Vector3 p) => p.x > boothMin.x && p.x < boothMax.x && p.z > boothMin.y && p.z < boothMax.y;
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 50.6f && p.z < 56f;
        private static char Letter(int index) => (char)('A' + index);

        public string Prompt(int index)
        {
            if (IsActive(index)) return "LOA " + Letter(index) + " ĐANG PHÁT  /  " + Remaining(index).ToString("0.0") + " GIÂY";
            return "E  /  Bật loa " + Letter(index) + "  (phát 12 giây, kéo sinh vật về phía loa)";
        }

        public bool Activate(LoopInteractable device, bool echo)
        {
            int index = device.relayIndex;
            if (index < 0 || index >= speakers.Length || IsActive(index)) return false;
            until[index] = game.Elapsed + SpeakerSeconds;
            nextEmit[index] = 0f;
            device.SetRelayVisual(true, amber);
            if (speakerLamps[index] != null) speakerLamps[index].sharedMaterial = green;
            var clip = game.audioProfile != null ? game.audioProfile.speakerCall : null;
            if (clip != null)
            {
                voices[index].clip = clip;
                voices[index].volume = 0.95f;
                voices[index].Play();
            }
            EchoAudio.Instance?.PlayAt(SoundCue.Switch, device.transform.position, 0.7f);
            LastMessage = "LOA " + Letter(index) + " ĐÃ BẬT  /  " + game.Elapsed.ToString("00.0") + "s";
            if (!echo)
                game.Notify(LastMessage, index == 0
                    ? "Loa A ở góc xa của kho. Nhìn qua cửa sổ: sinh vật rời lối vào để tìm tiếng gọi. Giữ R nếu muốn lưu hành động này."
                    : "Loa B ở phía lối vào. Nó kéo sinh vật rời đường thoát. Tiếng loa không che mắt sinh vật: đừng đứng giữa kho.");
            return true;
        }

        public bool ScanReader(LoopInteractable device, bool echo)
        {
            // Echoes cannot carry the keycard, so only the real player can open the security door.
            if (echo || game.AccessGranted) return false;
            if (!game.HasKeycard)
            {
                game.Notify("CẦN THẺ TRUY CẬP CẤP CAO", "Thẻ nằm trong phòng kính phía đông kho. Echo không thể mang thẻ giúp bạn.");
                return false;
            }
            game.AccessGranted = true;
            device.SetRelayVisual(true, green);
            game.BeginEscape();
            return true;
        }

        public void OnCardTaken()
        {
            CardTaken = true;
            for (int i = 0; i < boothLights.Length; i++) boothLights[i].intensity = Mathf.Max(boothBase[i], 4.2f);
            if (mirrorFigure != null) mirrorFigure.SetActive(true);
            EchoAudio.Instance?.PlayAt(SoundCue.Impact, card != null ? card.transform.position : transform.position, 0.8f);
            LastMessage = "THẺ ĐÃ LẤY  /  PHÒNG KÍNH SÁNG LÊN";
            game.Notify("ĐÈN PHÒNG KÍNH ĐÃ BẬT", "Có một bóng người giống bạn trong buồng kính. Nấp sau dãy tủ và chờ đợt loa tiếp theo rồi ra cửa an ninh.");
        }

        public void OnEscapeUnlocked()
        {
            LastMessage = "CỬA AN NINH ĐÃ MỞ";
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("CỬA AN NINH ĐÃ MỞ", "Thẻ thật đã được chấp nhận. Đi thẳng qua cửa; sinh vật vẫn có thể bắt bạn nếu bạn chạy quá lâu.");
        }

        private void Update()
        {
            if (game == null) return;
            bool playing = game.IsPlaying;
            for (int i = 0; i < speakers.Length; i++)
            {
                if (!playing) { if (voices[i].isPlaying) voices[i].Pause(); continue; }
                voices[i].UnPause();
                bool active = IsActive(i);
                if (!active)
                {
                    if (voices[i].isPlaying) voices[i].Stop();
                    if (speakerLamps[i] != null && speakerLamps[i].sharedMaterial != red) speakerLamps[i].sharedMaterial = red;
                    if (buttons[i].Activated) buttons[i].SetRelayVisual(false, red);
                    continue;
                }
                if (game.Elapsed >= nextEmit[i])
                {
                    nextEmit[i] = game.Elapsed + 1f;
                    // A very large radius so the call is heard across the whole hall; it outranks footsteps.
                    game.EmitNoise(FloorPoint(i), 60f);
                }
            }
            if (playing) RefreshDisplays();
        }

        private void RefreshDisplays()
        {
            for (int i = 0; i < buttonTimers.Length; i++)
                if (buttonTimers[i] != null)
                    buttonTimers[i].text = IsActive(i) ? "SPEAKER " + Letter(i) + "  " + Remaining(i).ToString("0.0") + "s" : "SPEAKER " + Letter(i) + "  READY";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            for (int i = recording.events.Count - 1; i >= 0; i--)
                for (int s = 0; s < buttons.Length; s++)
                    if (recording.events[i].targetId == buttons[s].deviceId)
                        return "LOA " + Letter(s) + " / " + recording.events[i].time.ToString("00.0") + "s";
            return "KHẢO SÁT KHO MẪU VẬT";
        }

        public string HudStatus()
        {
            return "LOA A  " + (IsActive(0) ? Remaining(0).ToString("0.0") + "s" : "TẮT")
                + "     LOA B  " + (IsActive(1) ? Remaining(1).ToString("0.0") + "s" : "TẮT")
                + "\n" + (game.HasKeycard ? "●  THẺ TRUY CẬP" : "○  CHƯA CÓ THẺ") + "     " + (game.AccessGranted ? "●  CỬA MỞ" : "○  CỬA KHÓA");
        }

        public string Zone(Vector3 position)
        {
            if (position.z > 48f) return "CỬA AN NINH  /  KHU CÁCH LY";
            if (position.x < -14.2f) return "HÀNH LANG KỸ THUẬT  /  AN TOÀN";
            if (position.z < 15.4f) return "PHÒNG QUAN SÁT  /  AN TOÀN";
            return InBooth(position) ? "PHÒNG KÍNH  /  THẺ TRUY CẬP" : "KHO MẪU VẬT  /  SINH VẬT TUẦN TRA";
        }

        public string FailureReason(bool chasing)
        {
            if (AnyActive) return "Sinh vật bị loa kéo đi nhưng vẫn nhìn thấy bạn. Tiếng loa không che mắt: đi khuất sau dãy tủ khi băng qua kho.";
            return "Loa đã ngừng và sinh vật quay lại tìm quanh nơi nó nghe cuối cùng. Hãy nấp sau dãy tủ cho tới đợt loa tiếp theo, đừng chạy ngang kho.";
        }

        public void Objective(out string title, out string hint)
        {
            if (game.AccessGranted) { title = "Đi qua cửa an ninh"; hint = "Thẻ đã được chấp nhận. Đi thẳng qua cửa phía bắc để vào khu cách ly."; }
            else if (!HasSpeakerRecording(0)) { title = "Ghi Echo bật loa A"; hint = "Vào hành lang kỹ thuật bên trái, đứng ở nút loa A. Bật loa ở khoảng giây 10, quan sát sinh vật qua cửa sổ rồi giữ R."; }
            else if (!HasSpeakerRecording(1)) { title = "Ghi Echo bật loa B muộn hơn"; hint = "Echo 1 sẽ bật loa A ở giây 10. Bạn đến nút loa B, bật ở khoảng giây 34 rồi giữ R. M xem sơ đồ."; }
            else if (!game.HasKeycard) { title = "Lấy thẻ trong phòng kính"; hint = "Khi loa A vang lên, vào kho, đi men phía đông đến phòng kính và nhặt thẻ rồi nấp sau dãy tủ."; }
            else { title = "Chờ loa B rồi ra cửa an ninh"; hint = "Loa B vang ở giây 34. Khi sinh vật bị kéo đi, rời chỗ nấp, quét thẻ ở máy cạnh cửa phía bắc (E)."; }
        }

        private bool HasSpeakerRecording(int speaker)
        {
            foreach (var recording in game.Recordings)
                foreach (var action in recording.events)
                    if (action.targetId == buttons[speaker].deviceId) return true;
            return false;
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            CardTaken = false;
            System.Array.Clear(until, 0, until.Length);
            System.Array.Clear(nextEmit, 0, nextEmit.Length);
            for (int i = 0; i < speakers.Length; i++)
            {
                if (voices != null && voices[i] != null) voices[i].Stop();
                if (speakerLamps[i] != null) speakerLamps[i].sharedMaterial = red;
                buttons[i].SetRelayVisual(false, red);
            }
            for (int i = 0; i < boothLights.Length; i++) boothLights[i].intensity = 0f;
            if (mirrorFigure != null) mirrorFigure.SetActive(false);
            LastMessage = "CHƯA CÓ LOA NÀO ĐANG PHÁT";
            RefreshDisplays();
        }
    }
}
