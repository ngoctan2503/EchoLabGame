using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EchoLab.Gameplay
{
    /// <summary>Resolution-independent Vietnamese UI; all runtime screens use the same Canvas and input module.</summary>
    public sealed partial class EchoHUD : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.025f, 0.045f, 0.065f, 0.96f);
        private static readonly Color Cyan = new Color(0.33f, 0.92f, 0.88f);
        private static readonly Color Muted = new Color(0.57f, 0.68f, 0.73f);
        private static readonly Color White = new Color(0.91f, 0.95f, 0.94f);
        private static readonly Color Amber = new Color(1f, 0.7f, 0.36f);
        private EchoGame game;
        private Font font;
        private RectTransform canvas, hud, overlay;
        private CanvasScaler scaler;
        private Image screenVeil;
        private Text timer, prompt, noticeTitle, noticeBody;
        private RectTransform toast;
        private float noticeUntil;
        private bool controls;
        private Text finalClock, finalStatus, finalLine;
        private RectTransform finalProgress;
        private float endingStart;
        private int lastSecond;

        public void Initialize(EchoGame owner)
        {
            game = owner;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "DejaVu Sans" }, 24);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = new GameObject("ECHO LAB • Interface", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = root.GetComponent<RectTransform>();
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.GetComponent<Canvas>().sortingOrder = 100;
            scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = Screen.width / (float)Screen.height >= 16f / 9f ? 1f : 0f;
            var veil = new GameObject("Full screen menu veil", typeof(RectTransform), typeof(Image));
            veil.transform.SetParent(canvas, false);
            var veilRect = veil.GetComponent<RectTransform>();
            veilRect.anchorMin = Vector2.zero; veilRect.anchorMax = Vector2.one; veilRect.sizeDelta = Vector2.zero;
            screenVeil = veil.GetComponent<Image>(); screenVeil.color = new Color(0.015f, 0.025f, 0.04f, 0.5f); screenVeil.raycastTarget = false;
            var frame = Panel(canvas, "1920x1080 safe composition", 0, 0, 1920, 1080, Color.clear);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one * 0.5f;
            frame.anchoredPosition = Vector2.zero;
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            hud = Panel(frame, "Playing HUD", 0, 0, 1920, 1080, Color.clear);
            overlay = Panel(frame, "Overlay", 0, 0, 1920, 1080, Color.clear);
            ImageAt(hud, "Sight", 957, 537, 6, 6, White);
            timer = Label(hud, "", 1270, 44, 570, 52, 31, Cyan, FontStyle.Bold, TextAnchor.MiddleRight);
            prompt = Label(hud, "", 460, 604, 1000, 60, 27, White, FontStyle.Bold, TextAnchor.MiddleCenter);
            toast = Panel(hud, "Event", 500, 805, 920, 145, Ink);
            ImageAt(toast, "Edge", 0, 0, 5, 145, Amber);
            noticeTitle = Label(toast, "", 32, 18, 850, 40, 25, Amber, FontStyle.Bold);
            noticeBody = Label(toast, "", 32, 61, 850, 75, 25, White);
            toast.gameObject.SetActive(false);
        }

        public void Notify(string title, string body)
        {
            noticeTitle.text = title;
            noticeBody.text = body;
            noticeUntil = Time.time + 4;
            toast.gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (game.Phase == GamePhase.Victory && finalClock)
            {
                UpdateFinalClock();
                return;
            }
            if (!game.InControl) return;
            if (toast.gameObject.activeSelf && Time.time >= noticeUntil) toast.gameObject.SetActive(false);
            prompt.text = game.Hideout ? "E   /   Rời tủ" : game.Lab.Prompt(game.Focus);
            if (game.ResetHoldProgress > 0)
                prompt.text = "TUA   /   " + Mathf.RoundToInt(100 * game.ResetHoldProgress) + "%";
            timer.text = game.IsPlaying && !game.EscapeUnlocked
                ? "REC    " + Mathf.CeilToInt(game.Remaining) + " s     /     " + game.Echoes.Count + " ECHO" : "";
            if (game.IsPlaying && !game.EscapeUnlocked && game.Lab.level == 4)
            {
                timer.text += " / 1";
                if (game.Lab.ValveSeconds > 0)
                    timer.text = "ÁP  " + game.Lab.ValveSeconds + " s     /     REC  " + Mathf.CeilToInt(game.Remaining) + " s";
            }
            timer.color = game.Remaining < 15 || game.Lab.ValveSeconds > 0 ? Amber : Cyan;
        }

        public void OpenIntro()
        {
            controls = true;
            game.SetPhase(GamePhase.Notebook);
        }

        public void RefreshPhase()
        {
            foreach (Transform child in overlay) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            screenVeil.enabled = !game.InControl;
            if (game.Phase == GamePhase.Notebook || game.Phase == GamePhase.Victory) toast.gameObject.SetActive(false);
            hud.gameObject.SetActive(game.InControl);
            if (game.InControl) { controls = false; return; }
            switch (game.Phase)
            {
                case GamePhase.DifficultyMenu: DifficultyMenu(); break;
                case GamePhase.Notebook: Notebook(); break;
                case GamePhase.Map: Map(); break;
                case GamePhase.Paused: Pause(); break;
                case GamePhase.Victory: Ending(true); break;
                case GamePhase.GameOver: Ending(false); break;
                case GamePhase.Rewinding:
                    Label(overlay, "T U A   N G Ư Ợ C", 0, 492, 1920, 96, 42, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                    break;
            }
        }

        private static readonly Color PaperInk = new Color(.1f, .16f, .18f);
        private static readonly Color Stamp = new Color(.53f, .16f, .10f);

        // Chỉ thu nhỏ phần văn bản dài khi phông chữ trên máy cần thêm chỗ.
        private void Paragraph(string text, int x, int y, int width, int height, int size)
        {
            var line = Label(overlay, text, x, y, width, height, size, PaperInk);
            line.resizeTextMinSize = 21;
            line.resizeTextMaxSize = size;
            line.resizeTextForBestFit = true;
        }

        private void Notebook()
        {
            var lab = game.Lab;
            var paper = new Color(.91f, .88f, .78f);
            int count = (lab.Found[0] ? 1 : 0) + (lab.Found[1] ? 1 : 0);

            Panel(overlay, "Binding", 163, 106, 1594, 868, Ink);
            Panel(overlay, "Left", 180, 123, 774, 834, paper);
            Panel(overlay, "Right", 966, 123, 774, 834, paper);
            foreach (int x in new[] { 238, 1024 })
            {
                Panel(overlay, "Rule", x, 244, 658, 2, Stamp);
                Panel(overlay, "Rule", x, 804, 658, 2, new Color(.62f,.58f,.48f));
            }

            Label(overlay, "E C H O   /   NHẬT KÝ CA ĐÊM", 238, 176, 660, 48, 25, Stamp, FontStyle.Bold);
            Label(overlay, lab.title, 238, 273, 660, 82, 44, PaperInk, FontStyle.Bold);
            Paragraph(lab.story, 238, 370, 656, 270, 30);
            Label(overlay, "VẬT DỤNG", 238, 664, 600, 42, 23, Stamp, FontStyle.Bold);
            string item = lab.Installed ? lab.item + "   /   Đã lắp vào máy ECHO" : lab.HasItem ? lab.item : lab.SupplySummary;
            Paragraph(item, 238, 718, 656, 72, 28);
            Label(overlay, $"MÀN   {lab.level:00} / {EchoSceneCatalog.LevelPaths.Length:00}", 238, 858, 300, 45, 23, PaperInk, FontStyle.Bold);
            Label(overlay, $"HỒ SƠ   {count} / 2", 606, 858, 285, 45, 23, PaperInk, FontStyle.Bold, TextAnchor.UpperRight);

            if (controls) DrawControls();
            else
            {
                Label(overlay, "HỒ SƠ THU THẬP", 1024, 176, 654, 48, 25, Stamp, FontStyle.Bold);
                for (int i = 0; i < 2; i++)
                {
                    int y = 280 + i * 260;
                    Label(overlay, "PHIẾU   0" + (i + 1), 1024, y, 650, 42, 24, Stamp, FontStyle.Bold);
                    Paragraph(lab.Found[i] ? lab.notes[i] : "Chưa thu thập.", 1024, y + 54, 650, 192, 29);
                }
            }

            Button(overlay, controls ? "XEM HỒ SƠ" : "PHÍM ĐIỀU KHIỂN", 1024, 842, 325, 66, () =>
            {
                controls = !controls;
                RefreshPhase();
            });
            Button(overlay, "ĐÓNG SỔ    /    H", 1370, 842, 312, 66, game.Resume);
        }

        private void DrawControls()
        {
            Label(overlay, "ĐIỀU KHIỂN", 1024, 176, 650, 48, 25, Stamp, FontStyle.Bold);
            string[] keys = { "WASD", "Chuột", "Shift trái", "F", "E", "H", "M", "Esc", "Giữ R" };
            string[] actions = { "Di chuyển", "Nhìn quanh", "Chạy", "Bật hoặc tắt đèn pin",
                "Đọc, nhặt hoặc tương tác", "Mở hoặc đóng sổ", "Xem sơ đồ", "Đóng sổ hoặc tạm dừng", "Tua vòng sau một giây" };
            for (int i = 0; i < keys.Length; i++)
            {
                int y = 265 + i * 40;
                Label(overlay, keys[i], 1024, y, 151, 39, 25, Stamp, FontStyle.Bold);
                Label(overlay, actions[i], 1190, y, 490, 39, 26, PaperInk);
            }
            if (game.Lab.level == 1)
                Paragraph("Đọc hai phiếu để giải mã tủ. Lắp thẻ vào máy ECHO để bắt đầu vòng 90 giây. Giữ R khi đứng trên bệ để Echo giữ bệ thay bạn. Tủ có khe nhìn dùng để trốn. Esc để bỏ Echo cuối.", 1024, 641, 654, 150, 25);
            else
                Paragraph("Tủ vàng chứa đồ. Với tủ xanh, nhấn E để mở rồi nhìn vào trong và nhấn E để nấp. Nhấn E lần nữa để ra. Tiếng chạy có thể thu hút sinh vật ngay cả khi nó quay lưng.", 1024, 641, 654, 150, 25);
        }

        private Vector2 MapPoint(Vector2 point) => new Vector2(960 + point.x * 24, 530 - point.y * 17);

        private void Map()
        {
            var lab = game.Lab;
            Panel(overlay, "Map", 235, 75, 1450, 925, Ink);
            Label(overlay, "SƠ ĐỒ    /    " + lab.title.ToUpper(), 306, 119, 1050, 60, 34, White, FontStyle.Bold);
            foreach (var link in lab.links)
            {
                Vector2 a = MapPoint(lab.rooms[link.x]), b = MapPoint(lab.rooms[link.y]);
                ImageAt(overlay, "Hall", Mathf.Min(a.x,b.x), Mathf.Min(a.y,b.y), Mathf.Abs(a.x-b.x)+4, Mathf.Abs(a.y-b.y)+4, Muted);
            }
            for (int i = 0; i < lab.rooms.Length; i++)
            {
                if (string.IsNullOrEmpty(lab.roomNames[i])) continue;
                var p = MapPoint(lab.rooms[i]);
                Panel(overlay, "Room", p.x-143, p.y-42, 286, 84, new Color(.08f,.19f,.22f));
                Label(overlay, lab.roomNames[i], p.x-139, p.y-42, 278, 84, 24, White, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            var pos = game.Player.transform.position;
            Vector2 here = MapPoint(new Vector2(pos.x,pos.z));
            float py = Mathf.Clamp(here.y,192,870);
            foreach (var room in lab.rooms)
            {
                var center = MapPoint(room);
                if (Mathf.Abs(here.x-center.x)<142 && Mathf.Abs(py-center.y)<40) py=center.y+30;
            }
            ImageAt(overlay, "Player", Mathf.Clamp(here.x,280,1620)-8, py-7, 14, 14, Amber);
            Label(overlay, "Chấm cam    /    Bạn đang ở đây", 305, 907, 820, 58, 23, Amber);
            Button(overlay, "ĐÓNG    /    M", 1310, 886, 301, 60, game.Resume);
        }

        private void DifficultyMenu()
        {
            Panel(overlay, "Intro", 0, 0, 1920, 1080, new Color(.009f,.026f,.036f,.84f));
            Label(overlay, "E C H O    L A B     /     KHU THỬ NGHIỆM", 168, 145, 1500, 54, 26, Cyan, FontStyle.Bold);
            Label(overlay, "Chọn độ khó", 160, 231, 1500, 120, 80, White, FontStyle.Bold);
            Label(overlay, "Bạn chạy được " + game.Player.SprintSpeed.ToString("0.0") + " m/s. Tốc độ dưới đây là khi sinh vật đuổi theo bạn.", 168, 370, 1600, 75, 30, Muted);
            string[] titles = { "DỄ", "TRUNG BÌNH", "KHÓ" };
            string[] descriptions = { "Bạn có thể chạy xa dần.", "Giữ khoảng cách và cắt tầm nhìn.", "Cần tìm chỗ nấp trước khi bị bắt kịp." };
            for (int i=0; i<3; i++)
            {
                int x = 166 + 539*i;
                Difficulty mode = (Difficulty)i;
                Color accent = i==0 ? Cyan : i==1 ? White : Amber;
                Panel(overlay, "Mode", x, 490, 501, 360, Ink);
                ImageAt(overlay, "Rule", x, 490, 501, 4, accent);
                Label(overlay, MonsterBrain.ChaseSpeed(game.Player.SprintSpeed,mode).ToString("0.0")+" m/s", x+32, 534, 427, 76, 52, accent, FontStyle.Bold);
                Label(overlay, descriptions[i], x+32, 628, 434, 90, 26, White);
                Button(overlay, titles[i], x+30, 741, 441, 75, () => game.SelectDifficulty(mode), i==1);
            }
            Label(overlay, "Bạn có thể đổi độ khó trong menu tạm dừng.", 168, 912, 1600, 55, 24, Muted);
        }

        private void Pause()
        {
            Panel(overlay, "Pause", 0, 0, 1920, 1080, Ink);
            Label(overlay, "ECHO LAB     /     TẠM DỪNG", 130, 97, 1500, 75, 48, White, FontStyle.Bold);
            Button(overlay, "TIẾP TỤC", 130, 216, 374, 68, game.Resume, true);
            Button(overlay, "SỔ TAY", 524, 216, 300, 68, () => game.SetPhase(GamePhase.Notebook));
            Button(overlay, "SƠ ĐỒ", 844, 216, 300, 68, () => game.SetPhase(GamePhase.Map));
            if (game.Echoes.Count > 0) Button(overlay, "BỎ ECHO CUỐI", 1164, 216, 416, 68, game.Undo);
            if (game.Lab.level == 4 && game.Lab.Installed && !game.EscapeUnlocked)
                Button(overlay, "TUA LẠI VÒNG   /   GIỮ ECHO", 746, 841, 580, 59, game.Retry);
            SettingSlider("Âm lượng", "EchoLab.Volume", 0, 1, .7f, 362, false);
            SettingSlider("Độ nhạy chuột", "EchoLab.Sensitivity", .02f, .25f, .08f, 451, false);
            SettingSlider("Góc nhìn", "EchoLab.FOV", 60, 95, 72, 540, true);
            Label(overlay, "CHỌN MÀN    /    BẮT ĐẦU LẠI MÀN ĐÃ CHỌN", 130, 670, 1420, 55, 25, Muted);
            for (int n = 1; n <= EchoSceneCatalog.LevelPaths.Length; n++)
            {
                int level = n;
                Button(overlay, "MÀN   0" + n, 130+(n-1)*245, 743, 220, 70, () => game.StartLevel(level), n == game.Lab.level);
            }
            string[] modes = { "DỄ", "TRUNG BÌNH", "KHÓ" };
            Button(overlay, "ĐỔI ĐỘ KHÓ   /   " + modes[(int)EchoGame.Mode], 130, 841, 580, 59, game.ChangeDifficulty);
            Button(overlay, "THOÁT GAME", 1390, 743, 318, 70, Quit);
            Label(overlay, "Tài nguyên    /    Axel Kulomaa, Madduck, bitkiln, Quaternius, City Building Game Art, codeinfernogames, nisu, Mixamo, NaturesTemper", 130, 933, 1680, 60, 20, Muted);
        }

        private void Ending(bool won)
        {
            if (won && game.Lab.level == EchoSceneCatalog.LevelPaths.Length)
            {
                Epilogue();
                return;
            }
            Panel(overlay, "End", 0, 0, 1920, 1080, Ink);
            string lostTitle = game.Lab.Installed ? "MẤT TÍN HIỆU" : "BỊ BẮT";
            string title = !won ? lostTitle : "ĐÃ QUA CỬA CÁCH LY";
            Label(overlay, title, 190, 340, 1630, 108, 64, White, FontStyle.Bold);
            string retryMessage = game.Lab.Installed ? "Bản ghi vẫn an toàn." : "Bạn vẫn giữ vật phẩm và tiến độ giải đố.";
            string body = !won ? retryMessage : game.Lab.title;
            Label(overlay, body, 190, 487, 1480, 126, 31, Muted);
            if (!won) Button(overlay, "THỬ LẠI", 190, 685, 500, 70, game.Retry, true);
            else Button(overlay, "SANG MÀN TIẾP THEO", 190, 685, 500, 70, () => game.StartLevel(game.Lab.level + 1), true);
            Button(overlay, "THOÁT GAME", 720, 685, 410, 70, Quit);
        }

        private void Epilogue()
        {
            Panel(overlay, "Epilogue", 0, 0, 1920, 1080, Ink);
            Label(overlay, "E C H O   L A B     /     HỒ SƠ SỰ CỐ     07", 144, 95, 1120, 52, 25, Cyan, FontStyle.Bold);
            Label(overlay, "ĐÃ THOÁT KHỎI PHÒNG THÍ NGHIỆM", 1100, 95, 676, 52, 24, Cyan, FontStyle.Bold, TextAnchor.UpperRight);
            Panel(overlay, "Rule", 144, 159, 1632, 2, new Color(.15f,.32f,.33f));
            Label(overlay, "Giây thứ 91", 140, 192, 1040, 132, 85, White, FontStyle.Bold);

            string[] story =
            {
                "02:17. Buồng thử vỡ. Tôi nhớ ra rồi. Người nằm trên bàn thí nghiệm, bệnh nhân số 07 trong hồ sơ ở khu y tế, chính là tôi.",
                "ECHO được thiết kế để cứu tôi. Nếu tôi còn ở trong khu cách ly sau 90 giây, máy sẽ tua ngược thời gian. Nhưng vụ nổ đã làm cửa khóa chặt. Cứ thế, tôi tỉnh dậy ở cùng một nơi.",
                "Máy vẫn lưu từng bước chân, từng tiếng gọi cứu của tôi. Giọng người trực đêm trên kênh 47 là giọng tôi từ một vòng trước.",
                "Lần này, hai bản sao giữ hai bệ. Bản thứ ba phát tín hiệu. Tôi mở khóa từ phòng điều khiển và bước ra ngoài. Lần đầu tiên, ECHO không còn ai để cứu."
            };
            int y = 344;
            foreach (string entry in story)
            {
                var line = Label(overlay, entry, 146, y, 1010, 160, 30, White);
                line.lineSpacing = 1.09f;
                float height = Mathf.Ceil(line.preferredHeight);
                line.rectTransform.sizeDelta = new Vector2(1010, height + 5);
                y += (int)height + 23;
            }

            Panel(overlay, "Recorder", 1220, 235, 556, 548, new Color(.045f,.105f,.119f));
            Panel(overlay, "Signal", 1220, 235, 556, 4, Amber);
            Label(overlay, "ĐỒNG HỒ   /   BỆNH NHÂN 07", 1266, 297, 464, 52, 24, Muted, FontStyle.Bold);
            finalClock = Label(overlay, "", 1259, 344, 478, 146, 103, Amber, FontStyle.Bold);
            Panel(overlay, "Seconds", 1266, 513, 464, 6, new Color(.1f,.24f,.25f));
            finalProgress = Panel(overlay, "Elapsed", 1266, 513, 0, 6, Cyan);
            Panel(overlay, "90 seconds", 1614, 501, 3, 30, Amber);
            finalStatus = Label(overlay, "", 1266, 563, 468, 62, 28, Cyan, FontStyle.Bold);
            finalLine = Label(overlay, "", 1266, 636, 464, 115, 29, White);
            endingStart = Time.unscaledTime;
            lastSecond = -1;
            UpdateFinalClock();
            Button(overlay, "CHƠI LẠI", 144, 906, 365, 74, () => game.StartLevel(1), true);
            Button(overlay, "THOÁT GAME", 538, 906, 334, 74, Quit);
        }

        // Đồng hồ kể lại khoảnh khắc thoát. Game vẫn dừng ở màn chiến thắng.
        private void UpdateFinalClock()
        {
            float seconds = Mathf.Min(4, Time.unscaledTime - endingStart);
            finalProgress.sizeDelta = new Vector2(464 * seconds / 4, 6);
            int current = 87 + Mathf.FloorToInt(seconds);
            if (lastSecond == current) return;
            lastSecond = current;
            bool escaped = current > 90;
            finalClock.text = "01:" + (current - 60);
            finalClock.color = escaped ? Cyan : Amber;
            finalStatus.text = escaped ? "VÒNG LẶP ĐÃ DỪNG" : "MỐC TUA LẠI    01:30";
            finalLine.text = escaped ? "Nắng chạm vào tay tôi.\nTôi vẫn đứng ngoài cửa." : "Tôi nhắm mắt, chờ tiếng còi quen thuộc…";
        }

        private void SettingSlider(string label, string key, float min, float max, float initial, int y, bool whole)
        {
            Label(overlay, label, 130, y, 600, 40, 28, White);
            var rect = Panel(overlay, label + " slider", 800, y + 6, 800, 36, Color.clear);
            // The slider only receives pointer events through a raycast target; HUD images are non-raycast by default,
            // so an invisible hit area covers the whole track and the handle accepts the pointer too.
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0.004f); hitArea.raycastTarget = true;
            var slider = rect.gameObject.AddComponent<Slider>();
            ImageAt(rect, "Rail", 0, 14, 800, 6, new Color(0.1f, 0.21f, 0.26f));
            var area = Panel(rect, "Handle area", 13, 0, 774, 36, Color.clear);
            var handle = ImageAt(area, "Handle", 0, 0, 26, 36, Cyan);
            handle.rectTransform.pivot = Vector2.one * 0.5f;
            handle.rectTransform.sizeDelta = new Vector2(22, 0);
            handle.rectTransform.anchoredPosition = Vector2.zero;
            handle.raycastTarget = true;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = min; slider.maxValue = max; slider.wholeNumbers = whole;
            slider.value = PlayerPrefs.GetFloat(key, initial);
            var value = Label(overlay, slider.value.ToString(whole ? "0" : "0.00"), 1650, y, 130, 40, 25, Cyan);
            slider.onValueChanged.AddListener(v => { PlayerPrefs.SetFloat(key, v); PlayerPrefs.Save(); game.ApplySettings(); value.text = v.ToString(whole ? "0" : "0.00"); });
        }

        private static void Quit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        private static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var rt = Rect(parent, name, x, y, width, height);
            if (color.a > 0) { var image = rt.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; }
            return rt;
        }

        private static Image ImageAt(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false;
            return image;
        }

        private Text Label(Transform parent, string text, float x, float y, float width, float height, int size, Color color,
            FontStyle style = FontStyle.Normal, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var label = Rect(parent, "Text", x, y, width, height).gameObject.AddComponent<Text>();
            label.font = font; label.text = text; label.fontSize = size; label.color = color;
            label.fontStyle = style; label.alignment = alignment; label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            return label;
        }

        private void Button(Transform parent, string text, int x, int y, int width, int height, Action action, bool primary = false)
        {
            var rect = Rect(parent, text, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>(); image.color = primary ? Cyan : new Color(0.065f, 0.115f, 0.15f);
            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.7f, 0.95f, 1f);
            colors.pressedColor = new Color(0.45f, 0.75f, 0.8f);
            button.colors = colors;
            button.targetGraphic = image;
            Label(rect, text, 24, 0, width - 48, height, primary ? 24 : 21, primary ? Ink : White, FontStyle.Bold, TextAnchor.MiddleLeft);
            button.onClick.AddListener(() => { EchoAudio.Instance?.PlayUI(SoundCue.Switch); action(); });
        }
    }
}
