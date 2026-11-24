using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 04: an airlock-style isolation chamber. Plate A holds the outer door open and locks the inner door; plate B can open
    /// the inner door only once A is free; B must be released again so the chamber seals before the final panel works.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelFourPuzzle : MonoBehaviour
    {
        public LoopPlate plateA, plateB;
        public LoopInteractable model, panel;
        public Renderer[] modelPlateLamps, modelDoorLamps;
        public TextMesh modelDisplay;
        public Material red, amber, green;
        public Light[] chamberLights;
        public Transform slamPoint;
        public float chamberMinZ = 20.2f, chamberMaxZ = 31.8f, innerLineZ = 32.2f;
        public string LastMessage { get; private set; } = "CẢ HAI CỬA ĐANG ĐÓNG";
        private AudioSource steamVoice, slamVoice;
        private float demoStart = -1f;
        private bool wasOuter, wasInner, innerOpenedForPlayer, outerClosedOnPlayer;
        private float steamLevel;
        private EchoGame game;

        public bool OuterOpen => plateA != null && plateA.Occupied;
        public bool InnerOpen => plateB != null && plateB.Occupied && !plateA.Occupied;
        public bool DoorOpen(int index) => index == 0 ? OuterOpen : InnerOpen;
        public bool InChamber(Vector3 p) => Mathf.Abs(p.x) < 4f && p.z > chamberMinZ && p.z < chamberMaxZ;
        public bool Beyond(Vector3 p) => p.z > innerLineZ;
        public bool Sealed => !OuterOpen && !InnerOpen && Beyond(game.Player.transform.position);
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 46.8f && p.z < 50f;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            var hub = new GameObject("Chamber audio");
            hub.transform.SetParent(transform);
            hub.transform.position = new Vector3(0, 1.5f, (chamberMinZ + chamberMaxZ) / 2);
            steamVoice = hub.AddComponent<AudioSource>();
            steamVoice.spatialBlend = 1; steamVoice.minDistance = 3; steamVoice.maxDistance = 30; steamVoice.loop = true;
            steamVoice.rolloffMode = AudioRolloffMode.Linear; steamVoice.playOnAwake = false; steamVoice.volume = 0f;
            slamVoice = hub.AddComponent<AudioSource>();
            slamVoice.spatialBlend = 1; slamVoice.minDistance = 2; slamVoice.maxDistance = 40;
            slamVoice.rolloffMode = AudioRolloffMode.Linear; slamVoice.playOnAwake = false;
        }

        public string Prompt(LoopInteractable device)
        {
            if (device.kind == DeviceKind.ChamberModel) return demoStart >= 0 ? "MÔ HÌNH ĐANG CHẠY  /  QUAN SÁT ĐÈN" : "E  /  Xem mô hình cửa cách ly (12 giây)";
            if (game.AccessGranted) return "Bảng điều khiển đã xác nhận cách ly";
            return Sealed ? "E  /  Xác nhận buồng đã cách ly" : "Bảng điều khiển đang khóa  /  chờ cả hai cửa đóng";
        }

        public bool PlayModel(LoopInteractable device, bool echo)
        {
            // The scale model is an explanation aid: it never counts as a recorded action.
            if (echo || demoStart >= 0) return false;
            demoStart = game.Elapsed;
            game.Notify("MÔ HÌNH CỬA CÁCH LY", "Quan sát đèn: A mở cửa ngoài, nhả A rồi B mới mở cửa trong, nhả B để buồng đóng kín.");
            return false;
        }

        public bool ScanPanel(LoopInteractable device, bool echo)
        {
            if (echo || game.AccessGranted) return false;
            if (!Sealed)
            {
                game.Notify("BUỒNG CHƯA CÁCH LY", OuterOpen ? "Cửa ngoài vẫn mở vì A đang được giữ."
                    : InnerOpen ? "Cửa trong vẫn mở vì B đang được giữ. Chờ Echo B bước ra khỏi B."
                    : "Bạn phải ở phòng cuối sau cửa trong khi cả hai cửa đã đóng.");
                return false;
            }
            game.AccessGranted = true;
            panel.SetRelayVisual(true, green);
            game.BeginEscape();
            return true;
        }

        public void OnEscapeUnlocked()
        {
            LastMessage = "BUỒNG ĐÃ CÁCH LY  /  LỐI RA MỞ";
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            game.Notify("CÁCH LY HOÀN TẤT", "Cả hai cửa đã đóng. Lối đến trung tâm điều khiển đã mở; sinh vật ngoài lớp kính không vào được.");
        }

        private void Slam(string title, string body, float volume)
        {
            var clip = game.audioProfile != null ? game.audioProfile.glassSlam : null;
            if (clip != null && slamPoint != null) { slamVoice.transform.position = slamPoint.position; slamVoice.PlayOneShot(clip, volume); }
            else EchoAudio.Instance?.PlayAt(SoundCue.Impact, slamPoint != null ? slamPoint.position : transform.position, volume);
            game.Notify(title, body);
        }

        private void Update()
        {
            if (game == null) return;
            if (!game.IsPlaying)
            {
                if (steamVoice.isPlaying) steamVoice.Pause();
                return;
            }
            steamVoice.UnPause();
            Vector3 player = game.Player.transform.position;
            bool outer = OuterOpen, inner = InnerOpen;
            if (wasOuter && !outer && InChamber(player))
            {
                outerClosedOnPlayer = true;
                LastMessage = "CỬA SAU ĐÃ ĐÓNG  /  KHỬ NHIỄM";
                Slam("CỬA SAU ĐÃ ĐÓNG", "Hơi khử nhiễm tràn vào buồng. Bên ngoài lớp kính, sinh vật đập vào tường. Chờ Echo B giữ bàn đạp B.", 0.9f);
            }
            if (!wasInner && inner && Beyond(player) == false) innerOpenedForPlayer = true;
            if (wasInner && !inner && Beyond(player))
            {
                LastMessage = "CỬA TRONG ĐÃ ĐÓNG  /  BUỒNG CÁCH LY";
                Slam("CỬA TRONG ĐÃ ĐÓNG", "Hệ thống: ‘Cách ly hoàn tất.’ Một giọng nói giống bạn từ vòng trước lặp lại câu đó chậm hơn nửa nhịp.", 1f);
            }
            wasOuter = outer; wasInner = inner;
            bool decon = InChamber(player) && !outer && !inner && outerClosedOnPlayer;
            steamLevel = Mathf.MoveTowards(steamLevel, decon ? 1f : 0f, Time.deltaTime * 0.7f);
            var steamClip = game.audioProfile != null ? game.audioProfile.steamHiss : null;
            if (steamClip != null && steamVoice.clip != steamClip) { steamVoice.clip = steamClip; }
            if (steamClip != null && !steamVoice.isPlaying) steamVoice.Play();
            steamVoice.volume = steamLevel * 0.8f;
            for (int i = 0; i < chamberLights.Length; i++)
            {
                chamberLights[i].color = outer || inner ? new Color(0.35f, 1f, 0.6f) : Color.Lerp(new Color(0.5f, 0.85f, 0.95f), new Color(1f, 0.45f, 0.15f), steamLevel);
                chamberLights[i].intensity = 2.2f + steamLevel * 1.2f * Mathf.Sin(game.Elapsed * 8f + i);
            }
            UpdateModel();
        }

        private void UpdateModel()
        {
            if (demoStart < 0)
            {
                SetModel(false, false, "SCALE MODEL\nPRESS E");
                return;
            }
            float t = game.Elapsed - demoStart;
            if (t >= 12f) { demoStart = -1f; SetModel(false, false, "SCALE MODEL\nPRESS E"); return; }
            if (t < 3f) SetModel(true, false, "A HELD\nOUTER OPEN / INNER LOCKED", 0);
            else if (t < 6f) SetModel(false, false, "A RELEASED\nBOTH DOORS CLOSED", 0);
            else if (t < 9f) SetModel(false, true, "B HELD (A FREE)\nINNER OPEN", 1);
            else SetModel(false, false, "B RELEASED\nSEALED / PANEL READY");
        }

        private void SetModel(bool outerOpen, bool innerOpen, string text, int heldPlate = -1)
        {
            if (modelDisplay != null) modelDisplay.text = text;
            if (modelDoorLamps != null && modelDoorLamps.Length == 2)
            {
                modelDoorLamps[0].sharedMaterial = outerOpen ? green : red;
                modelDoorLamps[1].sharedMaterial = innerOpen ? green : red;
            }
            if (modelPlateLamps != null && modelPlateLamps.Length == 2)
            {
                modelPlateLamps[0].sharedMaterial = heldPlate == 0 ? amber : red;
                modelPlateLamps[1].sharedMaterial = heldPlate == 1 ? amber : red;
            }
        }

        public string HudStatus()
        {
            return "A  " + (plateA.Occupied ? "●  GIỮ" : "○  TRỐNG") + "     B  " + (plateB.Occupied ? "●  GIỮ" : "○  TRỐNG")
                + "\nCỬA NGOÀI  " + (OuterOpen ? "MỞ" : "ĐÓNG") + "     CỬA TRONG  " + (InnerOpen ? "MỞ" : plateA.Occupied && plateB.Occupied ? "KHÓA" : "ĐÓNG");
        }

        public string WaitingText()
        {
            Vector3 p = game.Player.transform.position;
            if (game.AccessGranted) return "";
            if (InChamber(p))
            {
                if (plateA.Occupied && plateB.Occupied) return "A ĐANG GIỮ  /  CỬA TRONG ĐANG KHÓA  /  CHỜ A ĐƯỢC NHẢ";
                if (plateA.Occupied) return "ĐANG CHỜ A ĐƯỢC NHẢ  /  CỬA TRONG ĐANG KHÓA";
                if (plateB.Occupied) return "B ĐANG GIỮ  /  CỬA TRONG MỞ  /  ĐI QUA NGAY";
                return outerClosedOnPlayer ? "CỬA SAU ĐÃ ĐÓNG  /  ĐANG CHỜ B ĐƯỢC GIỮ" : "";
            }
            if (Beyond(p))
            {
                if (plateB.Occupied) return "ĐANG CHỜ B ĐƯỢC NHẢ  /  CỬA SAU CHƯA ĐÓNG";
                return Sealed ? "BUỒNG ĐÃ CÁCH LY  /  DÙNG BẢNG ĐIỀU KHIỂN" : "";
            }
            return "";
        }

        /// <summary>Longest continuous stay on a plate, and the time span of that stay; also tells whether the actor stepped off at the end.</summary>
        public bool HoldSpan(LoopRecording recording, LoopPlate plate, out float from, out float to, out bool steppedOff)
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
            if (HoldSpan(recording, plateA, out float a0, out float a1, out _))
                return "GIỮ A  " + a0.ToString("0") + "–" + a1.ToString("0") + "s";
            if (HoldSpan(recording, plateB, out float b0, out float b1, out _))
                return "GIỮ B  " + b0.ToString("0") + "–" + b1.ToString("0") + "s";
            return "TUYẾN DI CHUYỂN";
        }

        private bool HasRelease(LoopPlate plate)
        {
            foreach (var recording in game.Recordings)
                if (HoldSpan(recording, plate, out _, out float end, out bool stepped) && stepped && end < recording.duration - 0.2f) return true;
            return false;
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 46.8f) return "LỐI RA  /  TRUNG TÂM ĐIỀU KHIỂN";
            if (Beyond(p)) return "PHÒNG CUỐI  /  BẢNG ĐIỀU KHIỂN";
            if (InChamber(p)) return "BUỒNG CÁCH LY  /  KHỬ NHIỄM";
            return p.z > 9f ? "TIỀN SẢNH  /  BÀN ĐẠP A" : "PHÒNG CHUẨN BỊ  /  MÔ HÌNH CỬA";
        }

        public void Objective(out string title, out string hint)
        {
            Vector3 p = game.Player.transform.position;
            if (game.AccessGranted) { title = "Đi qua cửa ra"; hint = "Bảng điều khiển đã xác nhận. Đi thẳng đến trung tâm điều khiển."; }
            else if (!HasRelease(plateA)) { title = "Ghi Echo giữ bàn đạp A"; hint = "Đứng trên A ở giây 18, giữ đến 28, bước ra ở giây 29 rồi giữ R. Phải ghi cả bước ra. Có thể xem mô hình cửa nhỏ trước."; }
            else if (!HasRelease(plateB)) { title = "Ghi Echo giữ bàn đạp B"; hint = "Echo A mở cửa ngoài từ 18 đến 28. Vào buồng, đứng trên B từ 32 đến 44, bước ra ở 45 rồi giữ R."; }
            else if (!Beyond(p) && !Sealed) { title = "Qua hai cửa nhờ hai Echo"; hint = "Qua cửa ngoài khi Echo A giữ A (18–28s). Chờ cửa trong khi Echo B giữ B (32–44s) rồi đi qua."; }
            else if (!Sealed) { title = "Chờ cửa sau đóng"; hint = "Đứng ở phòng cuối. Khi Echo B bước ra khỏi B (giây 45), buồng đóng kín và bảng điều khiển mở."; }
            else { title = "Dùng bảng điều khiển cuối"; hint = "Cả hai cửa đã đóng. Nhấn E ở bảng bên phải phòng cuối để hoàn tất cách ly."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            demoStart = -1f; wasOuter = wasInner = innerOpenedForPlayer = outerClosedOnPlayer = false;
            steamLevel = 0f;
            if (steamVoice != null) steamVoice.volume = 0f;
            LastMessage = "CẢ HAI CỬA ĐANG ĐÓNG";
            if (panel != null) panel.SetRelayVisual(false, red);
            SetModel(false, false, "SCALE MODEL\nPRESS E");
        }
    }
}
