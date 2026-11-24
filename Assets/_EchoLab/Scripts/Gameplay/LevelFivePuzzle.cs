using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoLab.Gameplay
{
    /// <summary>
    /// Level 05: three data screens, two decoder stations and a central computer. Screen 1 shows the digits, screen 2 the reading
    /// order, screen 3 the faulty entries to skip. The stations must both be held (by Echoes) for the data to appear, and
    /// the computer checks the code and the station authentication together. The data is generated once per play of the level.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class LevelFivePuzzle : MonoBehaviour
    {
        public const int CodeLength = 4;
        public const string Ids = "ABCDEF";
        public LoopPlate station1, station2;
        public LoopInteractable terminal;
        public TextMesh digitsScreen, orderScreen, faultScreen, terminalDisplay;
        public GameObject replayFigure;
        public Light[] screenLights;
        public string Code { get; private set; }
        public string Entered { get; private set; } = "";
        public bool Solved { get; private set; }
        public string LastMessage { get; private set; } = "CHỜ HAI TRẠM GIẢI MÃ";
        private readonly int[] digits = new int[6];
        private readonly List<int> order = new List<int>();
        private readonly HashSet<int> faulty = new HashSet<int>();
        private EchoGame game;

        public bool Station1 => station1 != null && station1.Occupied;
        public bool Station2 => station2 != null && station2.Occupied;
        public bool BothStations => Station1 && Station2;
        public bool AtExit(Vector3 p) => game.AccessGranted && Mathf.Abs(p.x) < 2.6f && p.z > 34.8f && p.z < 38f;

        private void Awake()
        {
            game = GetComponent<EchoGame>();
            Generate();
        }

        /// <summary>The data stays the same across loops of one play; a fresh scene load creates a new puzzle.</summary>
        private void Generate()
        {
            var rng = new System.Random(Environment.TickCount ^ GetInstanceID());
            var pool = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            for (int i = 0; i < 6; i++) { int pick = rng.Next(pool.Count); digits[i] = pool[pick]; pool.RemoveAt(pick); }
            var items = new List<int> { 0, 1, 2, 3, 4, 5 };
            order.Clear();
            while (items.Count > 0) { int pick = rng.Next(items.Count); order.Add(items[pick]); items.RemoveAt(pick); }
            faulty.Clear();
            while (faulty.Count < 6 - CodeLength) faulty.Add(rng.Next(6));
            string code = "";
            foreach (int id in order) if (!faulty.Contains(id)) code += digits[id];
            Code = code;
        }

        public string DigitsText()
        {
            string text = "";
            for (int i = 0; i < 6; i++) text += Ids[i] + ":" + digits[i] + (i == 2 ? "\n" : "     ");
            return text.TrimEnd();
        }

        public string OrderText()
        {
            string text = "";
            for (int i = 0; i < order.Count; i++) text += Ids[order[i]] + (i < order.Count - 1 ? "  >  " : "");
            return text;
        }

        public string FaultText()
        {
            string text = "";
            foreach (int id in faulty) text += Ids[id] + "   ";
            return text.TrimEnd();
        }

        public string ScreenText(int index)
        {
            if (Solved) return index == 0 ? "PHÁT LẠI  /  CAMERA 03" : index == 1 ? "BẠN BƯỚC VÀO PHÒNG\nCÓ NGƯỜI THỨ HAI PHÍA SAU" : "MÃ ĐÃ ĐƯỢC LƯU\nVÀO SỔ TAY";
            if (index == 0) return Station1 ? "MÀN 1  /  CHỮ SỐ\n" + DigitsText() : "MÀN 1  /  CHỮ SỐ\nMẤT TÍN HIỆU  /  TRẠM 1";
            if (index == 1) return Station2 ? "MÀN 2  /  THỨ TỰ ĐỌC\n" + OrderText() : "MÀN 2  /  THỨ TỰ ĐỌC\nMẤT TÍN HIỆU  /  TRẠM 2";
            return BothStations ? "MÀN 3  /  DỮ LIỆU LỖI, BỎ QUA\n" + FaultText() : "MÀN 3  /  DỮ LIỆU LỖI\nCẦN CẢ HAI TRẠM";
        }

        private static void SetText(TextMesh label, string text)
        {
            if (label == null || label.text == text) return;
            label.font.RequestCharactersInTexture(text, label.fontSize, label.fontStyle);
            label.text = text;
        }

        private void Update()
        {
            if (game == null) return;
            SetText(digitsScreen, ScreenText(0));
            SetText(orderScreen, ScreenText(1));
            SetText(faultScreen, ScreenText(2));
            SetText(terminalDisplay, Solved ? "ACCESS GRANTED" : "ENTER CODE  [E]");
            for (int i = 0; i < screenLights.Length; i++)
                screenLights[i].intensity = (i == 0 ? Station1 : i == 1 ? Station2 : BothStations) || Solved ? 1.8f : 0.45f;
        }

        public string Prompt()
        {
            if (Solved) return "Máy tính đã cấp quyền truy cập khu quang học";
            return "E  /  Nhập mã tại máy tính trung tâm  (" + (BothStations ? "hai trạm đang xác thực" : "CHƯA đủ hai trạm") + ")";
        }

        public bool OpenTerminal(bool echo)
        {
            if (echo || Solved) return false;
            Entered = "";
            game.OpenCode();
            return false;
        }

        public void PressDigit(int digit)
        {
            if (Solved || Entered.Length >= CodeLength) return;
            Entered += digit.ToString();
            EchoAudio.Instance?.PlayUI(SoundCue.Switch);
            game.HUD?.RefreshPhase();
        }

        public void Backspace()
        {
            if (Entered.Length == 0) return;
            Entered = Entered.Substring(0, Entered.Length - 1);
            game.HUD?.RefreshPhase();
        }

        public void ClearEntry() { Entered = ""; game.HUD?.RefreshPhase(); }

        public bool Submit()
        {
            if (Solved) return false;
            if (Entered.Length != CodeLength) { game.Notify("CHƯA ĐỦ MÃ", "Mã gồm " + CodeLength + " chữ số."); return false; }
            if (!BothStations)
            {
                Entered = "";
                LastMessage = "TRẠM CHƯA XÁC THỰC";
                game.Notify("TRẠM CHƯA XÁC THỰC", "Máy tính chỉ nhận mã khi cả hai trạm giải mã đang được giữ. Trạm 1: " + (Station1 ? "đang giữ" : "trống")
                    + ", trạm 2: " + (Station2 ? "đang giữ" : "trống") + ".");
                EchoAudio.Instance?.PlayUI(SoundCue.Danger);
                game.CloseCode();
                return false;
            }
            if (Entered != Code)
            {
                Entered = "";
                LastMessage = "SAI MÃ";
                game.Notify("SAI MÃ", "Đối chiếu lại ba màn hình: lấy chữ số theo thứ tự đọc và bỏ các mục lỗi.");
                EchoAudio.Instance?.PlayUI(SoundCue.Danger);
                game.HUD?.RefreshPhase();
                return false;
            }
            Solved = true;
            game.AccessGranted = true;
            terminal.SetRelayVisual(true, null);
            PlayerPrefs.SetString("EchoLab.Notebook.Level5", Code); PlayerPrefs.Save();
            game.CloseCode();
            game.BeginEscape();
            return true;
        }

        public void OnEscapeUnlocked()
        {
            LastMessage = "MÃ CHÍNH XÁC  /  KHU QUANG HỌC MỞ";
            if (replayFigure != null) replayFigure.SetActive(true);
            EchoAudio.Instance?.PlayUI(SoundCue.Success);
            var clip = game.audioProfile != null ? game.audioProfile.cipherStinger : null;
            if (clip != null) EchoAudio.Instance?.PlayUIClip(clip, 0.9f);
            game.Notify("MÃ CHÍNH XÁC  /  ĐÃ LƯU VÀO SỔ TAY", "Màn hình phát lại camera: bạn bước vào phòng, và có một người giống bạn đứng ngay phía sau. Đi qua cửa phía bắc.");
        }

        public string HudStatus()
        {
            return "TRẠM 1  " + (Station1 ? "●  XÁC THỰC" : "○  TRỐNG") + "     TRẠM 2  " + (Station2 ? "●  XÁC THỰC" : "○  TRỐNG")
                + "\nMÃ  " + (Solved ? Code : "????") + "     ĐÃ QUA  " + game.Elapsed.ToString("00.0") + "s  /  90s";
        }

        public string Zone(Vector3 p)
        {
            if (p.z > 34.8f) return "KHU QUANG HỌC  /  LỐI VÀO";
            if (p.x < -11f) return "TRẠM GIẢI MÃ 1  /  PHÒNG TÂY";
            if (p.x > 11f) return "TRẠM GIẢI MÃ 2  /  PHÒNG ĐÔNG";
            if (p.z >= 16f) return "TRUNG TÂM ĐIỀU KHIỂN  /  BA MÀN HÌNH";
            return p.z > 9f ? "HÀNH LANG  /  CAMERA GIÁM SÁT" : "PHÒNG TƯ LIỆU  /  VÍ DỤ GIẢI MÃ";
        }

        public string WaitingText()
        {
            if (Solved || game.Phase != GamePhase.Playing) return "";
            if (BothStations) return "HAI TRẠM ĐANG XÁC THỰC  /  ĐỌC BA MÀN HÌNH VÀ NHẬP MÃ";
            if (game.Player.transform.position.z > 16f && game.Player.transform.position.x > -11f && game.Player.transform.position.x < 11f)
                return "ĐANG CHỜ " + (Station1 ? "TRẠM 2" : Station2 ? "TRẠM 1" : "CẢ HAI TRẠM") + "  /  ECHO PHẢI ĐỨNG TRÊN BỆ";
            return "";
        }

        public string RecordingLabel(LoopRecording recording)
        {
            if (recording.frames.Count == 0) return "TUYẾN DI CHUYỂN";
            var end = recording.frames[recording.frames.Count - 1].position;
            if (station1.Contains(end)) return "GIỮ TRẠM 1  /  từ " + FirstTimeOn(recording, station1).ToString("0") + "s";
            if (station2.Contains(end)) return "GIỮ TRẠM 2  /  từ " + FirstTimeOn(recording, station2).ToString("0") + "s";
            return "TUYẾN DI CHUYỂN";
        }

        private static float FirstTimeOn(LoopRecording recording, LoopPlate plate)
        {
            foreach (var frame in recording.frames) if (plate.Contains(frame.position)) return frame.time;
            return 0f;
        }

        public bool HasStationRecording(int station)
        {
            var plate = station == 1 ? station1 : station2;
            foreach (var recording in game.Recordings)
                if (recording.frames.Count > 0 && plate.Contains(recording.frames[recording.frames.Count - 1].position)) return true;
            return false;
        }

        public void Objective(out string title, out string hint)
        {
            if (game.AccessGranted) { title = "Đi qua cửa vào khu quang học"; hint = "Mã đã đúng và được lưu vào sổ tay. Đi thẳng về phía bắc."; }
            else if (!HasStationRecording(1)) { title = "Ghi Echo giữ trạm giải mã 1"; hint = "Đi theo hành lang bên trái đến trạm 1 (bệ ở phòng phía tây). Đứng yên trên bệ rồi giữ R. Echo sẽ ở lại giữ trạm."; }
            else if (!HasStationRecording(2)) { title = "Ghi Echo giữ trạm giải mã 2"; hint = "Echo 1 giữ trạm 1. Bạn đi hành lang bên phải đến trạm 2 (phòng phía đông), đứng yên trên bệ rồi giữ R."; }
            else if (!BothStations) { title = "Chờ hai Echo vào đúng trạm"; hint = "Về trung tâm điều khiển và chờ HUD báo cả hai trạm xác thực. Hai Echo cần vài giây để đi đến bệ."; }
            else { title = "Giải mã và nhập mã"; hint = "Màn 1: chữ số. Màn 2: thứ tự đọc. Màn 3: mục lỗi cần bỏ. Lấy chữ số theo thứ tự, bỏ mục lỗi, nhập 4 số ở máy tính (E)."; }
        }

        public void ResetForLoop()
        {
            if (game == null) game = GetComponent<EchoGame>();
            Solved = false;
            Entered = "";
            LastMessage = "CHỜ HAI TRẠM GIẢI MÃ";
            if (terminal != null) terminal.SetRelayVisual(false, null);
            if (replayFigure != null) replayFigure.SetActive(false);
        }
    }
}
