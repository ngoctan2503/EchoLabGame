using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EchoLab.Gameplay
{
    /// <summary>Resolution-independent Vietnamese UI; all runtime screens use the same Canvas and input module.</summary>
    public sealed class EchoHUD : MonoBehaviour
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
        private Text timer, loop, task, hint, prompt, zone, threat, noticeTitle, noticeBody, equipment, reset;
        private Text[] echoLabels = new Text[3];
        private Image timerFill, resetFill, damage;
        private RectTransform toast;
        private float noticeUntil;
        private int helpPage;
        private string menuPage = "main";
        private GamePhase previousPhase = (GamePhase)(-1);
        private readonly string[] zones = { "01  /  PHÒNG TỈNH", "02  /  BUỒNG CỘNG HƯỞNG", "03  /  PHÒNG ĐIỀU KHIỂN",
            "04  /  KHU CÁCH LY", "05  /  PHÒNG NGHIÊN CỨU", "06  /  LÕI THỜI GIAN", "07  /  LỐI THOÁT" };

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
            ImageAt(hud, "Upper fade", 0, 0, 1920, 138, new Color(0.015f, 0.025f, 0.04f, 0.77f));
            Label(hud, "ECHO LAB   /   TEMPORAL RESEARCH DIVISION", 55, 26, 800, 24, 17, Cyan, FontStyle.Bold);
            zone = Label(hud, "", 55, 59, 850, 37, 24, White, FontStyle.Bold);
            loop = Label(hud, "", 1355, 32, 230, 24, 18, Muted);
            timer = Label(hud, "01:30", 1590, 18, 275, 72, 52, Cyan, FontStyle.Bold, TextAnchor.MiddleRight);
            ImageAt(hud, "Time rail", 1360, 104, 505, 3, new Color(1, 1, 1, 0.12f));
            timerFill = ImageAt(hud, "Time remaining", 1360, 104, 505, 3, Cyan);
            timerFill.type = Image.Type.Filled;
            timerFill.fillMethod = Image.FillMethod.Horizontal;
            timerFill.sprite = WhiteSprite();
            Label(hud, "+", 942, 517, 36, 36, 27, new Color(1, 1, 1, 0.75f), FontStyle.Normal, TextAnchor.MiddleCenter);
            prompt = Label(hud, "", 560, 590, 800, 58, 25, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
            threat = Label(hud, "", 600, 145, 720, 40, 22, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
            ImageAt(hud, "Objective accent", 55, 775, 3, 103, Cyan);
            Label(hud, "MỤC TIÊU HIỆN TẠI", 75, 772, 790, 24, 16, Cyan, FontStyle.Bold);
            task = Label(hud, "", 75, 804, 960, 38, 28, White, FontStyle.Bold);
            hint = Label(hud, "", 75, 850, 990, 59, 20, White);
            equipment = Label(hud, "", 1330, 810, 530, 90, 20, White, FontStyle.Normal, TextAnchor.MiddleRight);
            for (int i = 0; i < 3; i++)
            {
                int x = 55 + i * 330;
                ImageAt(hud, "Echo slot " + i, x, 935, 310, 70, new Color(0.025f, 0.05f, 0.07f, 0.85f));
                ImageAt(hud, "Echo accent " + i, x, 935, 310, 2, i == 1 ? new Color(0.8f, 0.65f, 1) : i == 2 ? Amber : Cyan);
                echoLabels[i] = Label(hud, "", x + 14, 947, 288, 50, 17, Muted);
            }
            Label(hud, "WASD  Di chuyển     SHIFT  Chạy     E  Tương tác     F  Đèn pin", 55, 1030, 1080, 25, 17, Muted);
            Label(hud, "H  Hướng dẫn     M  Sơ đồ     ESC  Tạm dừng", 1240, 1030, 625, 25, 17, Muted, FontStyle.Normal, TextAnchor.MiddleRight);
            reset = Label(hud, "GIỮ R  /  LƯU ECHO & LẶP LẠI", 1280, 943, 585, 30, 19, Cyan, FontStyle.Bold, TextAnchor.MiddleRight);
            resetFill = ImageAt(hud, "Rewind hold", 1390, 987, 475, 3, Cyan);
            resetFill.sprite = WhiteSprite(); resetFill.type = Image.Type.Filled; resetFill.fillMethod = Image.FillMethod.Horizontal;
            toast = Panel(hud, "Notice", 570, 222, 780, 105, new Color(0.015f, 0.035f, 0.055f, 0.93f));
            ImageAt(toast, "Accent", 0, 0, 3, 105, Cyan);
            noticeTitle = Label(toast, "", 25, 14, 730, 28, 20, Cyan, FontStyle.Bold);
            noticeBody = Label(toast, "", 25, 49, 730, 45, 19, White);
            damage = ImageAt(hud, "Threat wash", 0, 0, 1920, 1080, Color.clear);
            damage.transform.SetAsFirstSibling();
            overlay = Panel(frame, "Menus", 0, 0, 1920, 1080, Color.clear);
            RefreshPhase();
        }

        private static Sprite whiteSprite;
        private static Sprite WhiteSprite()
        {
            if (whiteSprite == null) whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f);
            return whiteSprite;
        }

        public void Notify(string title, string body)
        {
            if (noticeTitle == null) return;
            noticeTitle.text = title;
            noticeBody.text = body;
            noticeUntil = Time.unscaledTime + 6;
        }

        private void Update()
        {
            if (game == null || canvas == null) return;
            scaler.matchWidthOrHeight = Screen.width / (float)Screen.height >= 16f / 9f ? 1f : 0f;
            if (previousPhase != game.Phase) RefreshPhase();
            if (game.Phase == GamePhase.Code) HandleCodeKeys();
            if (!game.IsPlaying) return;
            var key = UnityEngine.InputSystem.Keyboard.current;
            if (key != null && key.mKey.wasPressedThisFrame) { helpPage = 3; game.OpenHelp(); return; }
            int z = Mathf.Clamp(Mathf.FloorToInt(game.Player.transform.position.z / 8), 0, 6);
            zone.text = game.Core != null ? game.Core.Zone(game.Player.transform.position) : game.Breakers != null ? game.Breakers.Zone(game.Player.transform.position) : game.Verify != null ? game.Verify.Zone(game.Player.transform.position) : game.Pump != null ? game.Pump.Zone(game.Player.transform.position) : game.Optics != null ? game.Optics.Zone(game.Player.transform.position) : game.Cipher != null ? game.Cipher.Zone(game.Player.transform.position) : game.Chamber != null ? game.Chamber.Zone(game.Player.transform.position) : game.Calls != null ? game.Calls.Zone(game.Player.transform.position) : game.Relays != null ? game.Relays.Zone(game.Player.transform.position) : zones[z];
            loop.text = "VÒNG " + game.LoopNumber.ToString("00") + "   /   " + game.Recordings.Count + " ECHO";
            int seconds = Mathf.CeilToInt(game.Remaining);
            timer.text = game.EscapeUnlocked && !game.ContinuousLevel ? "ỔN ĐỊNH" : (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            timer.color = game.Remaining < 15 && (!game.EscapeUnlocked || game.ContinuousLevel) ? Amber : Cyan;
            timerFill.fillAmount = game.Remaining / game.loopDuration;
            prompt.text = game.FocusedDevice != null ? game.FocusedDevice.Prompt : !game.Player.HasControl ? "Nhấp chuột để điều khiển" : "";
            equipment.text = game.Core != null ? game.Core.HudStatus() : game.Breakers != null ? game.Breakers.HudStatus() : game.Verify != null ? game.Verify.HudStatus() : game.Pump != null ? game.Pump.HudStatus() : game.Optics != null ? game.Optics.HudStatus() : game.Cipher != null ? game.Cipher.HudStatus() : game.Chamber != null ? game.Chamber.HudStatus() : game.Calls != null ? game.Calls.HudStatus() : game.Relays != null ? game.Relays.HudStatus() : (game.Powered ? "●  NGUỒN ĐIỆN" : "○  MẤT NGUỒN") + "     " + (game.HasKeycard ? "●  THẺ TỪ" : "○  CHƯA CÓ THẺ")
                + "\n" + (game.plateA.Occupied ? "●" : "○") + "  A       " + (game.plateB.Occupied ? "●" : "○") + "  B";
            for (int i = 0; i < 3; i++)
            {
                bool exists = game.Recordings.Count > i;
                echoLabels[i].text = exists ? "ECHO 0" + (i + 1) + "   /   " + game.Recordings[i].label + "\n"
                    + (game.Elapsed >= game.Recordings[i].duration ? (game.ContinuousLevel ? "ĐÃ PHÁT XONG  /  ĐỨNG CHỜ" : "ĐANG GIỮ VỊ TRÍ CUỐI") : "ĐANG PHÁT LẠI  •  " + Mathf.FloorToInt(game.Elapsed) + "s")
                    : "ECHO 0" + (i + 1) + "   /   CHƯA CÓ BẢN GHI\n" + (game.Core != null ? (i == 0 ? "Vai trò gợi ý: giữ nguồn lõi rồi giữ R" : i == 1 ? "Vai trò gợi ý: bật báo động α rồi β rồi giữ R" : "Vai trò gợi ý: giữ rồi nhả bệ cách ly rồi giữ R") : game.Breakers != null ? (i == 0 ? "Vai trò gợi ý: giữ trạm cho phép rồi giữ R" : i == 1 ? "Vai trò gợi ý: cắt bộ ngắt A rồi giữ R" : "Vai trò gợi ý: cắt bộ ngắt B rồi giữ R") : game.Verify != null ? "Mã sẽ cấp  REC-" + game.Verify.Code(i) + "  /  đứng lên bệ thật rồi giữ R" : game.Pump != null ? "Đứng yên trên bệ van rồi giữ R" : game.Optics != null ? "Đứng yên trên bệ trạm rồi giữ R" : game.Cipher != null ? "Đứng yên trên bệ trạm rồi giữ R" : game.Chamber != null ? "Giữ bàn đạp, bước ra rồi giữ R" : game.Calls != null ? "Bật loa đúng lúc rồi giữ R" : game.Relays != null ? "Bật relay đúng lúc rồi giữ R" : "Đứng vào vị trí rồi giữ R");
                echoLabels[i].color = exists ? White : Muted;
            }
            resetFill.fillAmount = game.ResetHoldProgress;
            reset.text = game.Recordings.Count >= EchoGame.MaxEchoes ? "GIỮ R  /  RESET VỚI 3 ECHO HIỆN CÓ" : "GIỮ R  /  LƯU ECHO & LẶP LẠI";
            toast.gameObject.SetActive(Time.unscaledTime < noticeUntil);
            threat.text = game.monster.State == MonsterState.Chase ? "ĐÃ BỊ PHÁT HIỆN  /  CHẠY ĐẾN KHU AN TOÀN"
                : game.monster.Suspicion > 0.1f ? "SINH VẬT ĐANG NHÌN THẤY BẠN  /  NÚP SAU VẬT CẢN"
                : game.monster.IsDistracted && z >= 2 && z <= 4 ? "SINH VẬT ĐANG ĐIỀU TRA TIẾNG ĐỘNG" : "";
            if (game.Core != null) threat.text = game.Core.WaitingText();
            else if (game.Breakers != null) threat.text = game.Breakers.WaitingText();
            else if (game.Verify != null) threat.text = game.Verify.WaitingText();
            else if (game.Pump != null) threat.text = game.Pump.WaitingText();
            else if (game.Optics != null) threat.text = game.Optics.WaitingText();
            else if (game.Cipher != null) threat.text = game.Cipher.WaitingText();
            else if (game.Chamber != null) threat.text = game.Chamber.WaitingText();
            else if (game.Calls != null && game.Calls.AnyActive && game.monster.State == MonsterState.Investigate)
                threat.text = "LOA ĐANG KÉO SINH VẬT  /  ĐI KHUẤT SAU DÃY TỦ";
            if (game.Relays != null && game.Relays.Stable)
                threat.text = game.Relays.Hunting ? "CỬA ĐÃ VỠ  /  SHIFT CHẠY TỚI THANG MÁY"
                    : "CỬA SẮP VỠ  /  " + game.Relays.EvacuationGrace.ToString("0.0") + "s  /  CHẠY NGAY";
            damage.color = new Color(0.55f, 0.04f, 0.025f, game.monster.Suspicion * 0.1f);
            UpdateObjective(z);
        }

        private void UpdateObjective(int z)
        {
            string title, detail;
            if (game.Core != null)
            {
                game.Core.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Nguồn, báo động, cách ly, xác thực rồi ngắt lõi trong 25 giây. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Breakers != null)
            {
                game.Breakers.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Cắt A khi trạm đang được giữ; B chỉ sau A; C chỉ sau B. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Verify != null)
            {
                game.Verify.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Echo thật có mã REC khớp bệ thật; hình chiếu giả không mở được cổng. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Pump != null)
            {
                game.Pump.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Hai Echo giữ hai van; bạn mang rotor sửa máy bơm. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Optics != null)
            {
                game.Optics.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Hai Echo giữ gương 1 và 2; bạn chỉnh gương cuối. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Cipher != null)
            {
                game.Cipher.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Hai Echo giữ hai trạm; đọc ba màn hình rồi nhập mã. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Chamber != null)
            {
                game.Chamber.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "A giữ cửa ngoài; B chỉ mở cửa trong khi A đã nhả. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Calls != null)
            {
                game.Calls.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "Loa A → loa B  /  mỗi loa phát 12 giây. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.Relays != null)
            {
                game.Relays.Objective(out title, out detail);
                task.text = title;
                hint.text = game.Guided ? detail : "A → B → C  /  cửa sổ 8 giây. M xem kế hoạch; giữ R để lưu Echo.";
                return;
            }
            if (game.EscapeUnlocked) { title = "Thoát khỏi phòng thí nghiệm"; detail = "Đi về phía ánh sáng qua cửa 07. Vòng lặp đã bị phá vỡ."; }
            else if (!game.Powered) { title = "Khôi phục nguồn điện"; detail = "Máy phát điện nằm bên trái phòng đầu tiên. Nhìn vào nút xanh và nhấn E."; }
            else if (!game.HasKeycard) { title = "Tìm thẻ từ an ninh"; detail = "Thẻ từ phát sáng trên bàn trong phòng đầu tiên. Thẻ sẽ trở lại chỗ cũ ở mỗi vòng."; }
            else if (!game.AccessGranted) { title = "Mở cửa an ninh 01"; detail = "Nhấn E ở đầu đọc bên phải cửa. Cần cả nguồn điện lẫn thẻ từ."; }
            else if (game.Recordings.Count == 0 && z <= 2) { title = "Tạo Echo giữ cửa 02"; detail = "Đứng lên bàn đạp 01 màu xanh, giữ R. Ở vòng sau Echo sẽ giữ cửa cho bạn."; }
            else if (z <= 1) { title = "Đi qua cửa cộng hưởng"; detail = "Chờ Echo đến bàn đạp 01 rồi đi qua cửa 02. Nhớ bật báo động ở phòng kế tiếp."; }
            else if (z <= 4) { title = "Vượt khu cách ly"; detail = "Bật báo động bên trái. Đi bộ qua lối bên phải, dùng các khối che khuất tầm nhìn."; }
            else if (!game.plateA.Occupied || !game.plateB.Occupied)
            {
                title = "Phối hợp Echo giữ hai bàn đạp A + B";
                detail = game.Recordings.Count < 3 ? "Đứng trên bàn đạp chưa có Echo, giữ R. Cần một bản ghi cho A và một bản ghi cho B."
                    : "Chờ Echo đến A và B. Nếu ghi sai, mở ESC → Bỏ Echo cuối để ghi lại.";
            }
            else { title = "Đồng bộ lõi thời gian"; detail = "Hai bàn đạp đang được giữ. Dùng E ở máy tính giữa phòng để mở lối thoát."; }
            task.text = title;
            hint.text = game.Guided ? detail : "H để mở sổ tay. M để xem sơ đồ. Giữ R để lưu hành động của vòng này.";
        }

        public void RefreshPhase()
        {
            if (overlay == null) return;
            previousPhase = game.Phase;
            bool scare = game.Phase == GamePhase.Scare;
            hud.gameObject.SetActive(game.IsPlaying);
            screenVeil.gameObject.SetActive(!game.IsPlaying && !scare);
            foreach (Transform child in overlay) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            overlay.gameObject.SetActive(!game.IsPlaying && !scare);
            if (scare) return;
            if (game.IsPlaying) { menuPage = "main"; return; }
            if (game.Phase == GamePhase.Rewinding)
            {
                Panel(overlay, "Rewind veil", 0, 0, 1920, 1080, new Color(0.01f, 0.12f, 0.15f, 0.96f));
                Label(overlay, "TÁI LẬP THỜI GIAN", 400, 440, 1120, 100, 62, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "MỌI THỨ TRỞ VỀ BAN ĐẦU. HÀNH ĐỘNG CỦA BẠN Ở LẠI.", 350, 570, 1220, 50, 22, White, FontStyle.Normal, TextAnchor.MiddleCenter);
                return;
            }
            Panel(overlay, "Backdrop", 0, 0, 1920, 1080, new Color(0.012f, 0.025f, 0.04f, 0.91f));
            ImageAt(overlay, "Top edge", 100, 89, 1720, 2, new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f));
            Label(overlay, "ECHO LAB     /     DỰ ÁN CỘNG HƯỞNG THỜI GIAN", 100, 48, 1300, 30, 18, Cyan, FontStyle.Bold);
            Label(overlay, "CƠ SỞ 07     •     TẦNG −" + game.LevelNumber.ToString("00"), 1400, 48, 420, 30, 17, Muted, FontStyle.Normal, TextAnchor.MiddleRight);
            Label(overlay, "UNITY 6  /  FIRST-PERSON HORROR PUZZLE", 100, 1017, 1200, 25, 16, Muted);
            Label(overlay, "KHÔNG AI THOÁT KHỎI ĐÂY MỘT MÌNH.", 1200, 1017, 620, 25, 16, Muted, FontStyle.Normal, TextAnchor.MiddleRight);
            if (game.Phase == GamePhase.Help) { DrawGuide(); return; }
            if (game.Phase == GamePhase.Code) { DrawCodePanel(); return; }
            if (game.Phase == GamePhase.Journal) { DrawJournal(); return; }
            if (game.Phase == GamePhase.Briefing) { DrawBriefing(); return; }
            if (game.Phase == GamePhase.GameOver) { DrawEnding(false); return; }
            if (game.Phase == GamePhase.Victory) { DrawEnding(true); return; }
            if (menuPage == "settings") { DrawSettings(); return; }
            if (menuPage == "credits") { DrawCredits(); return; }
            if (menuPage == "levels") { DrawLevelSelect(); return; }
            DrawMain();
        }

        private void DrawMain()
        {
            bool paused = game.Phase == GamePhase.Paused;
            Label(overlay, paused ? "VÒNG " + game.LoopNumber.ToString("00") + " / TẠM DỪNG" : "A TIME-LOOP HORROR EXPERIENCE", 130, 160, 850, 30, 19, Cyan, FontStyle.Bold);
            Label(overlay, paused ? "THỜI GIAN\nĐANG CHỜ." : "ECHO\nLAB", 120, 210, 950, 330, paused ? 94 : 130, White, FontStyle.Bold);
            Label(overlay, paused ? "Hít thở. Quan sát. Lên kế hoạch cho phiên bản tiếp theo." : "90 giây. Ba bản sao. Một cơ hội thoát khỏi vòng lặp.", 130, 530, 915, 55, 25, Muted);
            Button(overlay, paused ? "TIẾP TỤC VÒNG CHƠI     →" : "BẮT ĐẦU THÍ NGHIỆM     →", 130, 627, 695, 68,
                paused ? (Action)game.Resume : game.StartNewGame, true);
            Button(overlay, "SỔ TAY NGƯỜI MỚI", 130, 713, 335, 57, () => { helpPage = 0; game.OpenHelp(); });
            Button(overlay, "CÀI ĐẶT", 490, 713, 335, 57, () => { menuPage = "settings"; RefreshPhase(); });
            if (paused)
            {
                Button(overlay, "BỎ ECHO CUỐI & GHI LẠI", 130, 790, 695, 57, game.UndoLastEcho);
                Button(overlay, "VỀ MENU CHÍNH", 130, 866, 695, 57, game.ReturnToMenu);
            }
            else
            {
                Button(overlay, "CHỌN MÀN", 130, 790, 215, 57, () => { menuPage = "levels"; RefreshPhase(); });
                Button(overlay, "THÔNG TIN", 370, 790, 215, 57, () => { menuPage = "credits"; RefreshPhase(); });
                Button(overlay, "THOÁT GAME", 610, 790, 215, 57, Quit);
            }
            DrawDossier();
        }

        private void DrawLevelSelect()
        {
            Label(overlay, "CHỌN CHƯƠNG THÍ NGHIỆM", 130, 36, 1600, 70, 44, White, FontStyle.Bold);
            Label(overlay, "Mỗi level có bộ Echo riêng. Bắt đầu màn sẽ tạo một phiên mới.", 130, 96, 1600, 36, 20, Muted);
            string[] titles = { "01  /  TỈNH THỨC    →", "02  /  DÒNG ĐIỆN CUỐI CÙNG    →", "03  /  TIẾNG GỌI TRONG BÓNG TỐI    →", "04  /  BUỒNG CÁCH LY    →",
                "05  /  NHỮNG CON SỐ BỊ CHE GIẤU    →", "06  /  HÀNH LANG ÁNH SÁNG    →", "07  /  DƯỚI MỰC NƯỚC    →", "08  /  NGƯỜI QUAN SÁT GIẢ    →", "09  /  TẮT TỪNG NHỊP THỞ    →",
                "10  /  KHOẢNH KHẮC CUỐI CÙNG    →" };
            string[] notes = { "Học vòng lặp 90 giây, giữ bàn đạp và phối hợp ba Echo để mở lõi.",
                "Đồng bộ relay A → B → C trong cửa sổ 8 giây, rồi chạy tới thang máy.",
                "Dùng hai loa để dẫn sinh vật đi chỗ khác, lấy thẻ truy cập rồi mở cửa an ninh.",
                "Giữ và nhả hai bàn đạp đúng thứ tự để đi qua hai cửa của buồng cách ly.",
                "Giữ hai trạm giải mã bằng Echo, đọc ba màn hình rồi nhập mã truy cập.",
                "Hai Echo giữ hai gương đúng góc; bạn chỉnh gương cuối để tia laser tới bộ thu.",
                "Hai Echo giữ hai van, bạn mang rotor sửa máy bơm trước khi nước dâng quá vạch 3.",
                "Phân biệt Echo thật với hình chiếu giả bằng mã xác thực, rồi mở hai điểm kiểm soát.",
                "Một Echo giữ trạm, hai Echo cắt A và B, bạn cắt C để cô lập từng nhánh nguồn.",
                "Ba Echo giữ nguồn, dẫn sinh vật đi và nhả cách ly; bạn xác thực rồi ngắt lõi E–09." };
            for (int i = 0; i < 10; i++)
            {
                int level = i + 1;
                Button(overlay, titles[i], 130, 140 + i * 77, 1600, 46, () => game.StartLevel(level), true);
                Label(overlay, notes[i], 155, 189 + i * 77, 1550, 26, 16, White);
            }
            Button(overlay, "←  QUAY LẠI", 130, 928, 610, 58, () => { menuPage = "main"; RefreshPhase(); });
        }
        private void DrawBreakerBriefing()
        {
            Label(overlay, "LEVEL 09  /  TẮT TỪNG NHỊP THỞ", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Mỗi lần ngắt điện,\nđường đi lại đổi.", 130, 225, 1600, 180, 62, White, FontStyle.Bold);
            Label(overlay, "Giữ trạm cho phép, cắt ba bộ ngắt theo thứ tự A, B, C để cô lập từng nhánh nguồn và mở lối vào lõi E–09.", 130, 446, 1600, 50, 28, White);
            GuideStep(130, 570, "01", "TRẠM CHO PHÉP", "Có người hoặc Echo đứng trên trạm thì các\nbộ ngắt mới hoạt động.");
            GuideStep(710, 570, "02", "A  →  B  →  C", "A mở cổng A. B mở cổng B và đóng tuyến\ncũ. C mở lối vào lõi.");
            GuideStep(1290, 570, "03", "XEM TRƯỚC KHI CẮT", "Nhìn vào bộ ngắt: bảng báo cửa nào mở, cửa\nnào đóng và nhánh nào tắt đèn.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO KHU CẤP NGUỒN    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: bộ ngắt, mô hình, nhật ký  /  giữ R: lưu Echo  /  H: sổ tay  /  M: sơ đồ. Đọc sổ tay không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawBreakerGuide()
        {
            string[] titles = { "Điều khiển & trạm cho phép", "Chuỗi bộ ngắt", "Kế hoạch bốn vòng", "Sơ đồ khu cấp nguồn" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 09   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("TRẠM CHO PHÉP", "Bệ ở hành lang trung tâm. Nó phải có người hoặc Echo đứng yên trên đó vào lúc bạn cắt một bộ ngắt. Bạn không thể vừa giữ trạm vừa cắt bộ ngắt ở xa, nên cần Echo giữ trạm.", 355);
                TextBlock("MÔ HÌNH VÀ NHẬT KÝ", "Phòng đầu có mô hình nhỏ (E) chạy 14 giây và nhật ký nguồn cho biết trạng thái từng cổng. Cả hai không mất thời gian khi đọc và không bị ghi vào Echo.", 515);
                TextBlock("THỬ LẠI KHÔNG MẤT GÌ", "Giữ R để lưu Echo hoặc làm lại vòng. ESC → Bỏ Echo cuối nếu ghi sai. Trạng thái bộ ngắt, cổng và đèn trở về ban đầu ở mỗi vòng.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("BỘ NGẮT A", "Cắt khi trạm đang được giữ. Mở cổng A và đưa nhánh 1 vào ánh đèn khẩn cấp. Đây là bước đầu tiên của chuỗi.", 355);
                TextBlock("BỘ NGẮT B  (CHỈ SAU A)", "Mở cổng B, đóng tuyến cũ phía tây và cô lập nhánh 2. Cắt B trước A sẽ bị khóa. Tuyến cũ đóng không làm bạn mắc kẹt vì hành lang chính vẫn mở.", 515);
                TextBlock("BỘ NGẮT C  (CHỈ SAU B)", "Cô lập nhánh cuối và mở lối vào lõi E–09. Trạm cho phép vẫn phải được giữ vào lúc cắt C.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO 01 GIỮ TRẠM", "Đi đến trạm cho phép ở hành lang trung tâm, đứng yên đến hết vòng rồi giữ R. Điểm cuối bản ghi phải nằm trên trạm.", 355);
                TextBlock("VÒNG 2  /  ECHO 02 CẮT A", "Echo 01 giữ trạm. Bạn đến bộ ngắt A (tường bên phải), nhấn E, rồi giữ R. Cổng A sẽ mở ở đúng thời điểm đó trong các vòng sau.", 515);
                TextBlock("VÒNG 3  /  ECHO 03 CẮT B   —   VÒNG 4  /  BẠN CẮT C", "Vòng 3: qua cổng A khi Echo 02 đã cắt, cắt B. Vòng 4: chờ hai cổng mở, đến bộ ngắt C, nhấn E khi trạm còn được giữ rồi vào lõi.", 675);
            }
            else
            {
                ImageAt(overlay, "Prep room", 280, 790, 260, 80, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Hub", 270, 640, 280, 120, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Branch 2", 270, 500, 280, 110, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Branch 3", 270, 360, 280, 110, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "Gate A", 380, 615, 80, 14, Amber);
                ImageAt(overlay, "Gate B", 380, 475, 80, 14, Amber);
                ImageAt(overlay, "Old route", 240, 700, 14, 150, new Color(0.5f, 0.3f, 0.1f));
                Label(overlay, "NHÁNH 3  /  BỘ NGẮT C", 275, 400, 270, 40, 17, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHÁNH 2  /  BỘ NGẮT B", 275, 540, 270, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHÁNH 1  /  TRẠM + A", 275, 680, 270, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG CHUẨN BỊ", 290, 815, 230, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Cần người hoặc Echo giữ trạm lúc cắt: ba Echo là giữ trạm, cắt A, cắt B; bạn cắt C.\n\n02  Thứ tự cố định A → B → C; cắt sai thứ tự bị khóa và ghi vào nhật ký.\n\n03  Mỗi cú cắt làm một nhánh tối đi; đường tây cũ đóng sau B nhưng lối chính luôn thông.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void DrawCoreBriefing()
        {
            Label(overlay, "LEVEL 10  /  KHOẢNH KHẮC CUỐI CÙNG", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Ba Echo mua cho bạn\nmột khoảng thời gian.", 130, 225, 1600, 180, 62, White, FontStyle.Bold);
            Label(overlay, "Giữ nguồn, dẫn sinh vật đi, bịt kín lõi sau lưng bạn rồi xác thực và ngắt lõi E–09 trước khi cửa sổ đồng bộ đóng.", 130, 446, 1600, 50, 28, White);
            GuideStep(130, 570, "01", "ECHO 1  /  NGUỒN", "Đứng yên trên bệ NGUỒN đến hết vòng.\nKhông có nguồn thì báo động và máy tính khóa.");
            GuideStep(710, 570, "02", "ECHO 2  /  BÁO ĐỘNG", "Bật α rồi β trong 25 giây. Sinh vật rời tuyến,\ncửa chắn mở 30 giây.");
            GuideStep(1290, 570, "03", "ECHO 3  /  CÁCH LY", "Giữ bệ CÁCH LY rồi nhả khi bạn đã ở trong\nlõi: cửa sau đóng lại.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO KHU LÕI    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: tương tác  /  giữ R: lưu Echo  /  H: sổ tay (mã xác thực ở trang 4)  /  M: sơ đồ. Đọc sổ tay không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawCoreGuide()
        {
            string[] titles = { "Ba hệ thống của lõi", "Vai trò ba Echo", "Kế hoạch bốn vòng", "Sổ tay: mã xác thực và sơ đồ" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 10   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("NGUỒN LÕI", "Bệ NGUỒN ở sảnh đầu tiên. Phải có người hoặc Echo đứng trên đó khi bật báo động và khi ngắt lõi. Mất nguồn thì mọi thứ khóa lại.", 355);
                TextBlock("BÁO ĐỘNG VÀ CỬA CHẮN", "α rồi β trong 25 giây dẫn sinh vật rời tuyến. Cửa chắn mở 30 giây sau β rồi đóng lại khi sinh vật quay về.", 515);
                TextBlock("CÁCH LY VÀ ĐỒNG BỘ", "Bệ CÁCH LY giữ cửa sau mở. Khi bệ được nhả lúc bạn ở trong lõi, cửa đóng và cửa sổ đồng bộ 25 giây bắt đầu. Máy tính chỉ ngắt lõi khi nguồn, cách ly và xác thực đều hợp lệ.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("ECHO 1  /  GIỮ NGUỒN", "Đến bệ NGUỒN sớm, đứng yên đến hết vòng rồi giữ R. Điểm cuối bản ghi phải nằm trên bệ.", 355);
                TextBlock("ECHO 2  /  BÁO ĐỘNG α → β", "Khi Echo 1 đã giữ nguồn, bật α rồi β cách nhau không quá 25 giây. Bảng kế hoạch (E ở phòng đầu) hiển thị thời điểm bạn đã ghi.", 515);
                TextBlock("ECHO 3  /  GIỮ RỒI NHẢ CÁCH LY", "Qua cửa chắn khi nó mở, đứng trên bệ CÁCH LY, chờ đến khoảng giây 35 rồi bước ra và giữ R. Bản ghi phải kết thúc sau bước nhả.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1 VÀ 2  /  NGUỒN VÀ BÁO ĐỘNG", "Vòng 1: ghi Echo 1 giữ nguồn. Vòng 2: Echo 1 giữ nguồn, bạn bật α rồi β và ghi Echo 2.", 355);
                TextBlock("VÒNG 3  /  CÁCH LY", "Hai Echo đầu thực hiện bước của chúng. Bạn qua cửa chắn lúc nó mở, đứng trên bệ CÁCH LY đến khoảng giây 35 rồi bước ra, ghi Echo 3.", 515);
                TextBlock("VÒNG 4  /  BẠN NGẮT LÕI", "Qua cửa chắn và cửa sau khi bệ CÁCH LY có Echo, đứng trong lõi chờ cửa đóng, xác thực bằng mã trong sổ tay rồi ngắt lõi trong 25 giây.", 675);
            }
            else
            {
                string code = game.Core != null ? game.Core.AuthCode : "----";
                Label(overlay, "MÃ XÁC THỰC LÕI  (phiên này)", 130, 340, 900, 40, 26, Cyan, FontStyle.Bold);
                Label(overlay, code, 130, 385, 900, 130, 100, White, FontStyle.Bold);
                Label(overlay, "Trong lõi có ba bảng AUTH 1–3, mỗi bảng ghi một mã. Chỉ bảng có mã trùng với mã này mới chấp nhận xác thực. Mã đổi mỗi lần chơi lại.", 130, 540, 900, 130, 24, White);
                ImageAt(overlay, "Prep", 1260, 790, 260, 80, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Power hall", 1250, 690, 280, 70, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Alarm hall", 1250, 590, 280, 70, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Anteroom", 1250, 490, 280, 70, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Core", 1250, 380, 280, 80, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "Shutter", 1350, 570, 80, 12, Amber);
                ImageAt(overlay, "Rear door", 1350, 470, 80, 12, Amber);
                Label(overlay, "LÕI  /  AUTH + MÁY TÍNH", 1255, 410, 270, 40, 16, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "TIỀN SẢNH  /  BỆ CÁCH LY", 1255, 510, 270, 40, 16, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "SẢNH BÁO ĐỘNG  /  α β", 1255, 610, 270, 40, 16, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "SẢNH NGUỒN  /  BỆ NGUỒN", 1255, 710, 270, 40, 16, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG CHUẨN BỊ", 1270, 810, 230, 40, 16, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU:  nguồn phải được giữ  /  bạn phải ở trong lõi lúc cửa đóng  /  ngắt lõi trong 25 giây.", 130, 720, 1000, 120, 24, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void DrawVerifyBriefing()
        {
            Label(overlay, "LEVEL 08  /  NGƯỜI QUAN SÁT GIẢ", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Chúng trông giống bạn.\nChỉ một số là thật.", 130, 225, 1600, 180, 62, White, FontStyle.Bold);
            Label(overlay, "Dùng Echo thật, có mã xác thực khớp, để mở hai điểm kiểm soát và vào phòng giám sát.", 130, 446, 1600, 50, 28, White);
            GuideStep(130, 570, "01", "QUÉT THỬ HAI HÌNH CHIẾU", "Phòng đầu có một Echo thật và một hình\nchiếu giả. Quét để học dấu hiệu.");
            GuideStep(710, 570, "02", "SO MÃ VỚI HUD", "Mỗi Echo có mã REC-xxx trên HUD và trên\nđầu. Bệ thật có bảng khớp mã đó.");
            GuideStep(1290, 570, "03", "ĐỪNG TIN MÀU SẮC", "Hình chiếu giả sao chép màu Echo. Dấu hiệu\nlà mã, đèn bệ ổn định và cảm biến.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO PHÒNG KIỂM CHỨNG    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: quét, nhật ký, máy tính  /  giữ R: lưu Echo  /  H: sổ tay  /  M: sơ đồ. Đọc sổ tay không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawVerifyGuide()
        {
            string[] titles = { "Điều khiển & máy quét", "Dấu hiệu nhận diện", "Kế hoạch ba vòng", "Sơ đồ khu mô phỏng" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 08   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("HAI HÌNH CHIẾU Ở PHÒNG ĐẦU", "Trái là Echo thật mẫu, phải là hình chiếu giả. Nhấn E ở máy quét trước mỗi hình để xem kết quả. Máy quét không ghi vào Echo của bạn.", 355);
                TextBlock("NHẬT KÝ XÁC THỰC", "Bảng nhật ký ở phòng đầu ghi mã sẽ cấp cho ECHO 01, 02, 03, các sự kiện xác thực của vòng này và lý do khi một cổng không mở. Mở bất cứ lúc nào, đồng hồ dừng khi đọc.", 515);
                TextBlock("THỬ LẠI KHÔNG MẤT GÌ", "Giữ R để lưu Echo hoặc làm lại vòng. ESC → Bỏ Echo cuối nếu ghi lên bệ sai. Bỏ rồi ghi lại sẽ nhận lại đúng mã đó.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("ECHO THẬT: CÓ MÃ VÀ CẢM BIẾN", "Mỗi Echo của bạn có số hiệu REC-xxx hiện trên HUD và trên thẻ lơ lửng trên đầu. Khi đứng trên bệ thật, cảm biến nhận ra mã và so với bảng yêu cầu.", 355);
                TextBlock("HÌNH CHIẾU GIẢ: LUÔN CÓ SAI LỆCH ỔN ĐỊNH", "Hình giả không có thẻ mã, viền chập chờn, và bệ nó đứng không có cảm biến: đèn bệ chớp tắt, bảng yêu cầu ghi mã không khớp bản ghi nào.", 515);
                TextBlock("MÀU SẮC KHÔNG PHẢI DẤU HIỆU", "Hình giả có thể cùng màu lam, tím hay cam với Echo của bạn. Chỉ mã, đèn bệ ổn định và phản ứng của cổng mới đáng tin.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO 01 LÊN BỆ THẬT CỦA ĐIỂM 1", "Ở khu kiểm soát 1, tìm bệ có bảng ghi đúng mã ECHO 01 trên HUD và đèn ổn định. Đứng yên, giữ R. Cổng 1 mở khi Echo đứng đó.", 355);
                TextBlock("VÒNG 2  /  QUA CỔNG 1, ECHO 02 LÊN BỆ THẬT CỦA ĐIỂM 2", "Echo 01 giữ cổng 1. Bạn đi qua, tìm bệ thật ở khu 2 (khác bên với khu 1), đứng yên, giữ R.", 515);
                TextBlock("VÒNG 3  /  BẠN ĐI QUA HAI CỔNG", "Chờ hai Echo vào bệ, đi qua hai cổng đến phòng giám sát và truy cập máy tính. Dữ liệu khu cấp nguồn được lưu vào sổ tay.", 675);
            }
            else
            {
                ImageAt(overlay, "Training", 280, 760, 260, 90, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Hall 1", 270, 600, 280, 130, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Hall 2", 270, 440, 280, 130, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Monitor room", 300, 330, 220, 80, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "Gate 1", 380, 570, 80, 14, Amber);
                ImageAt(overlay, "Gate 2", 380, 415, 80, 14, Amber);
                Label(overlay, "PHÒNG GIÁM SÁT  /  MÁY TÍNH", 285, 350, 250, 40, 17, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "KHU 2  /  HAI BỆ XÁC THỰC", 275, 480, 270, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "KHU 1  /  HAI BỆ XÁC THỰC", 275, 640, 270, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG KIỂM CHỨNG", 290, 785, 230, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Mã Echo trên HUD phải khớp bảng của bệ thật; thứ tự ghi quyết định mã.\n\n02  Hình chiếu giả không có mã, không có cảm biến và không mở được cổng.\n\n03  Echo thật ở sai bệ chỉ làm cổng đóng và ghi một dòng lỗi trong nhật ký.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void DrawPumpBriefing()
        {
            Label(overlay, "LEVEL 07  /  DƯỚI MỰC NƯỚC", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Nước đang dâng.\nMáy bơm cần hai van và một bàn tay thật.", 130, 225, 1600, 180, 62, White, FontStyle.Bold);
            Label(overlay, "Giữ hai van bằng Echo, mang rotor đến máy bơm, lắp rồi khởi động trước khi nước quá vạch 3.", 130, 446, 1600, 50, 28, White);
            GuideStep(130, 570, "01", "LÀM QUEN VAN & ÁP SUẤT", "Phòng đầu có hai van thử và đồng hồ.\nÁp suất an toàn khi cả hai van mở.");
            GuideStep(710, 570, "02", "ECHO GIỮ HAI VAN", "Hai bệ van ở hai phòng xa nhau.\nMỗi Echo giữ một van.");
            GuideStep(1290, 570, "03", "MANG ROTOR & LÊN BỆ", "Chỉ bạn nhặt và lắp được rotor.\nNước dâng theo vạch; bệ vàng là nơi khô.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO PHÒNG LÀM QUEN    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: van, rotor, máy bơm  /  giữ R: lưu Echo  /  H: sổ tay  /  M: sơ đồ. Đọc sổ tay không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawPumpGuide()
        {
            string[] titles = { "Điều khiển & van thử", "Áp suất, nước và đường rút", "Kế hoạch ba vòng", "Sơ đồ khu máy bơm" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 07   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("VAN THỬ Ở PHÒNG ĐẦU", "Hai van thử và một đồng hồ ở phòng đầu cho bạn làm quen. Nhấn E để mở hoặc đóng từng van và xem áp suất đổi: cả hai van mở thì áp suất ở vùng an toàn.", 355);
                TextBlock("ĐỒNG HỒ ÁP SUẤT RẤT LỚN", "Trong kho máy bơm, đồng hồ trên tường bắc có thanh màu: xanh là an toàn (30–60), cam hoặc đỏ là sai. HUD bên phải cũng hiện van, áp suất, mực nước và rotor.", 515);
                TextBlock("THỬ LẠI KHÔNG MẤT GÌ", "Giữ R để lưu Echo hoặc làm lại vòng. ESC → Bỏ Echo cuối nếu ghi sai. Đồng hồ dừng khi mở sổ tay.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("MỖI VAN GIỮ BỞI MỘT ECHO", "Áp suất gốc 85. Mỗi van được giữ giảm 22. Chỉ khi cả hai van được giữ thì áp suất còn 41 (an toàn). Lắp rotor và khởi động máy đều cần áp suất an toàn tại thời điểm bấm.", 355);
                TextBlock("NƯỚC DÂNG THEO VẠCH CÓ THỂ QUAN SÁT", "Vạch 1 ở giây 40, vạch 2 ở giây 60 (một nửa số đèn tắt), vạch 3 ở giây 75. Ở vạch 3 sàn kho ngập sâu: đứng trong nước quá 2,5 giây thì bị cuốn đi.", 515);
                TextBlock("BỆ AN TOÀN VÀ MÁY BƠM", "Bệ có vạch vàng cao hơn mặt nước, lên bằng bậc thang, nên bạn đứng lại lập kế hoạch được. Khi máy bơm chạy, nước rút và cửa đến khu mô phỏng mở.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO 1 GIỮ VAN 1", "Đi hành lang tây đến bệ van 1, đứng yên rồi giữ R.", 355);
                TextBlock("VÒNG 2  /  ECHO 2 GIỮ VAN 2", "Echo 1 giữ van 1. Đi hành lang đông phía nam đến bệ van 2, đứng yên rồi giữ R.", 515);
                TextBlock("VÒNG 3  /  BẠN SỬA MÁY BƠM", "Đi hành lang đông phía bắc đến kho linh kiện, nhặt rotor. Mang về máy bơm, lắp khi áp suất an toàn, rồi khởi động. Cả hai Echo phải còn giữ van.", 675);
            }
            else
            {
                ImageAt(overlay, "Hall", 280, 450, 280, 300, new Color(0.03f, 0.1f, 0.16f));
                ImageAt(overlay, "West room", 140, 560, 80, 80, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "East room S", 620, 560, 80, 80, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "East room N", 620, 480, 80, 70, new Color(0.18f, 0.12f, 0.04f));
                ImageAt(overlay, "Pad 1", 295, 540, 40, 40, new Color(0.6f, 0.5f, 0.1f));
                ImageAt(overlay, "Pad 2", 505, 540, 40, 40, new Color(0.6f, 0.5f, 0.1f));
                ImageAt(overlay, "Pad 3", 295, 480, 40, 40, new Color(0.6f, 0.5f, 0.1f));
                Label(overlay, "MÁY BƠM", 380, 455, 100, 30, 16, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "VAN 1", 135, 585, 90, 30, 16, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "VAN 2", 615, 585, 90, 30, 16, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "ROTOR", 615, 500, 90, 30, 16, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG LÀM QUEN", 300, 790, 220, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "Ô VÀNG = BỆ AN TOÀN", 330, 700, 200, 30, 16, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Cả hai Echo phải giữ van đến lúc bạn lắp và khởi động.\n\n02  Chỉ bạn nhặt, mang và lắp được rotor; Echo không làm thay.\n\n03  Hoàn thành trước giây 75, hoặc lên bệ vàng khi nước lên vạch 3.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void DrawOpticsBriefing()
        {
            Label(overlay, "LEVEL 06  /  HÀNH LANG ÁNH SÁNG", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Ánh sáng đi thẳng.\nBạn quyết định nó rẽ đâu.", 130, 225, 1530, 180, 66, White, FontStyle.Bold);
            Label(overlay, "Dẫn tia laser qua ba gương đến bộ thu để mở cửa, mà không chạm các cảm biến báo động.", 130, 446, 1600, 50, 29, White);
            GuideStep(130, 570, "01", "THỬ GƯƠNG AN TOÀN", "Phòng đầu có một gương và tia công suất\nthấp. Xoay gương (E) để tia chạm đích.");
            GuideStep(710, 570, "02", "ECHO GIỮ GƯƠNG 1 VÀ 2", "Mỗi trạm giữ một gương đúng góc.\nNhả trạm là gương trượt về góc lệch.");
            GuideStep(1290, 570, "03", "BẠN CHỈNH GƯƠNG CUỐI", "Xoay từng nấc 22,5°, hướng tia lên bộ thu\nvà giữ 3 giây. Tránh cảm biến đỏ.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO PHÒNG THỬ TIA    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: xoay gương  /  giữ R: lưu Echo  /  H: sổ tay  /  M: sơ đồ. Đọc sổ tay không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawOpticsGuide()
        {
            string[] titles = { "Điều khiển & gương thử", "Cách tia phản xạ", "Kế hoạch ba vòng", "Sơ đồ phòng quang học" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 06   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("GƯƠNG THỬ Ở PHÒNG ĐẦU", "Phòng thử tia có một máy phát công suất thấp, một gương xoay và một đích. Nhấn E để xoay gương từng nấc 22,5°, quan sát tia đổi hướng. Tia thử không bao giờ báo động.", 355);
                TextBlock("TIA THẬT CÓ ĐOẠN SÁNG HIỆN RÕ", "Trong phòng quang học, tia hiện thành đường sáng, đổi hướng ở từng gương. HUD hiện trạng thái hai trạm, góc gương cuối và phần trăm bộ thu.", 515);
                TextBlock("THỬ LẠI KHÔNG MẤT GÌ", "Giữ R để lưu Echo hoặc làm lại vòng. ESC → Bỏ Echo cuối nếu ghi sai. Đồng hồ dừng khi mở sổ tay.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("TIA TỚI VÀ TIA PHẢN XẠ ĐỐI XỨNG QUA GƯƠNG", "Tia chạm mặt gương thì bật ra theo góc đối xứng. Gương đặt chéo 45° bẻ tia vuông góc: tia đang đi về phía đông sẽ rẽ sang phía bắc, tia đi về phía bắc sẽ rẽ sang phía đông.", 355);
                TextBlock("GƯƠNG 1 VÀ 2 ĐƯỢC TRẠM GIỮ ĐÚNG GÓC", "Chỉ khi có Echo đứng trên bệ của trạm, gương tương ứng mới ở góc đúng. Nhả bệ thì gương trượt về góc lệch và tia đi sai đường. Khung gương sáng khi trạm đang giữ.", 515);
                TextBlock("CẢM BIẾN BÁO ĐỘNG", "Tia dừng trên cảm biến hơn nửa giây là báo động: gương cuối bị khóa 6 giây và sinh vật tỉnh dậy. Xoay nhanh qua một góc sai thì không sao.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO 1 GIỮ TRẠM 1 → GƯƠNG 1", "Đi hành lang bên trái đến bệ trạm 1 (khung gương màu lam), đứng yên rồi giữ R.", 355);
                TextBlock("VÒNG 2  /  ECHO 2 GIỮ TRẠM 2 → GƯƠNG 2", "Echo 1 giữ trạm 1. Bạn đi hành lang bên phải đến bệ trạm 2 (khung gương hổ phách), đứng yên rồi giữ R.", 515);
                TextBlock("VÒNG 3  /  BẠN CHỈNH GƯƠNG CUỐI", "Vào phòng quang học, chờ tia đến gương cuối ở bên phải. Nhấn E để xoay đến khi tia lên bộ thu, giữ yên 3 giây. Cửa được giữ mở đến hết vòng.", 675);
            }
            else
            {
                ImageAt(overlay, "Hall", 270, 450, 300, 300, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "West room", 120, 640, 90, 80, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "East room", 630, 640, 90, 80, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "Beam 1", 300, 600, 70, 4, Cyan);
                ImageAt(overlay, "Beam 2", 370, 500, 4, 104, Cyan);
                ImageAt(overlay, "Beam 3", 370, 500, 130, 4, Cyan);
                ImageAt(overlay, "Beam 4", 500, 470, 4, 34, Cyan);
                Label(overlay, "BỘ THU", 440, 440, 120, 30, 16, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "GƯƠNG 2", 330, 470, 110, 30, 16, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "GƯƠNG CUỐI", 450, 515, 130, 30, 16, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "GƯƠNG 1", 280, 615, 100, 30, 16, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "TRẠM 1", 115, 600, 100, 30, 16, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "TRẠM 2", 625, 600, 100, 30, 16, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG THỬ TIA", 310, 790, 200, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Tia đi: máy phát → gương 1 → gương 2 → gương cuối → bộ thu.\n\n02  Nhả trạm là gương tương ứng lệch ngay. Echo phải đứng yên trên bệ.\n\n03  Cảm biến chỉ báo động nếu tia dừng trên nó; xoay từng nấc, đừng chần chừ ở góc sai.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void DrawCipherBriefing()
        {
            Label(overlay, "LEVEL 05  /  NHỮNG CON SỐ BỊ CHE GIẤU", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Ba màn hình.\nHai trạm. Một mã.", 130, 225, 1530, 180, 66, White, FontStyle.Bold);
            Label(overlay, "Giữ hai trạm giải mã bằng Echo để dữ liệu hiện ra, rồi nhập mã tại máy tính trung tâm.", 130, 446, 1600, 50, 29, White);
            GuideStep(130, 570, "01", "ĐỌC VÍ DỤ", "Phòng tư liệu có bảng ví dụ giải mã\nvà một nhật ký giải thích quy tắc.");
            GuideStep(710, 570, "02", "ECHO GIỮ HAI TRẠM", "Mỗi Echo đứng yên trên một bệ.\nKhi cả hai bệ có người, màn hình sáng.");
            GuideStep(1290, 570, "03", "ĐỐI CHIẾU & NHẬP MÃ", "Chữ số + thứ tự đọc − mục lỗi = mã.\nNhập 4 số tại máy tính (E).");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO PHÒNG TƯ LIỆU    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: nhật ký, máy tính  /  giữ R: lưu Echo  /  H: sổ tay  /  M: sơ đồ. Đọc sổ tay không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawCipherGuide()
        {
            string[] titles = { "Điều khiển & hai trạm", "Cách đọc ba màn hình", "Kế hoạch ba vòng", "Sơ đồ trung tâm điều khiển" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 05   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("HAI TRẠM GIẢI MÃ Ở HAI PHÒNG XA NHAU", "Trạm 1 ở phòng phía tây, trạm 2 ở phòng phía đông. Mỗi trạm là một bệ: khi có người hoặc Echo đứng trên đó, trạm đang xác thực.", 355);
                TextBlock("MÁY TÍNH KIỂM TRA CẢ MÃ LẪN HAI TRẠM", "Mã đúng nhưng một trạm trống vẫn bị từ chối. Khi bạn mở máy tính, đồng hồ dừng và các Echo vẫn đứng nguyên trên bệ. H mở sổ tay ngay trong lúc nhập mã.", 515);
                TextBlock("DỮ LIỆU GIỮ NGUYÊN QUA CÁC VÒNG", "Chữ số, thứ tự và mục lỗi chỉ đổi khi bạn vào lại màn từ menu. Camera quay theo bạn nhưng không gây hại.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("MÀN 1 CHO CHỮ SỐ, MÀN 2 CHO THỨ TỰ ĐỌC, MÀN 3 CHO MỤC LỖI", "Màn 1 cần trạm 1, màn 2 cần trạm 2, màn 3 cần cả hai trạm. Thiếu trạm thì màn hình báo mất tín hiệu.", 355);
                TextBlock("VÍ DỤ: A:3 B:8 C:1 D:6 E:5 F:2  /  ĐỌC D > C > A > F > B > E  /  LỖI C, E", "Đọc theo thứ tự D, C, A, F, B, E và bỏ C, E. Còn D=6, A=3, F=2, B=8.", 515);
                TextBlock("MÃ CỦA VÍ DỤ LÀ 6328", "Mã thật gồm 4 chữ số lấy theo cách tương tự từ ba màn hình trong trung tâm điều khiển.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO 1 GIỮ TRẠM 1", "Đi hành lang bên trái đến bệ trạm 1, đứng yên rồi giữ R. Bạn không cần đọc dữ liệu ở vòng này.", 355);
                TextBlock("VÒNG 2  /  ECHO 2 GIỮ TRẠM 2", "Echo 1 đã giữ trạm 1. Bạn đi hành lang bên phải đến bệ trạm 2, đứng yên rồi giữ R.", 515);
                TextBlock("VÒNG 3  /  BẠN ĐỌC VÀ NHẬP MÃ", "Đi thẳng vào trung tâm điều khiển, chờ HUD báo hai trạm xác thực, đọc ba màn hình rồi nhập mã. Sổ tay H vẫn mở được.", 675);
            }
            else
            {
                ImageAt(overlay, "Hub", 280, 520, 260, 150, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "West room", 130, 580, 90, 90, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "East room", 600, 580, 90, 90, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "West corridor", 220, 618, 60, 12, Muted);
                ImageAt(overlay, "East corridor", 540, 618, 60, 12, Muted);
                ImageAt(overlay, "South corridor", 400, 670, 12, 90, Muted);
                Label(overlay, "MÀN 1 · MÀN 2 · MÀN 3", 285, 535, 250, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "MÁY TÍNH", 285, 610, 250, 40, 17, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "TRẠM 1", 125, 610, 100, 40, 17, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "TRẠM 2", 595, 610, 100, 40, 17, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG TƯ LIỆU", 300, 775, 220, 40, 17, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Echo phải đứng trên bệ; bạn đứng trên bệ thì không đọc được màn hình.\n\n02  Màn hình chỉ hiện khi trạm tương ứng đang được giữ. Thiếu trạm: mất tín hiệu.\n\n03  Sai mã chỉ xóa số vừa nhập; không bị phạt thêm.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void HandleCodeKeys()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || game.Cipher == null) return;
            var digitKeys = new[] { keyboard.digit0Key, keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key,
                keyboard.digit5Key, keyboard.digit6Key, keyboard.digit7Key, keyboard.digit8Key, keyboard.digit9Key };
            var padKeys = new[] { keyboard.numpad0Key, keyboard.numpad1Key, keyboard.numpad2Key, keyboard.numpad3Key, keyboard.numpad4Key,
                keyboard.numpad5Key, keyboard.numpad6Key, keyboard.numpad7Key, keyboard.numpad8Key, keyboard.numpad9Key };
            for (int d = 0; d < 10; d++)
                if (digitKeys[d].wasPressedThisFrame || padKeys[d].wasPressedThisFrame) game.Cipher.PressDigit(d);
            if (keyboard.backspaceKey.wasPressedThisFrame) game.Cipher.Backspace();
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) game.Cipher.Submit();
        }

        private void DrawCodePanel()
        {
            var cipher = game.Cipher;
            Label(overlay, "MÁY TÍNH TRUNG TÂM  /  NHẬP MÃ TRUY CẬP", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Nhập mã 4 chữ số.", 130, 215, 1600, 90, 62, White, FontStyle.Bold);
            for (int i = 0; i < LevelFivePuzzle.CodeLength; i++)
            {
                Panel(overlay, "Digit slot " + i, 130 + i * 150, 345, 128, 150, new Color(0.04f, 0.11f, 0.14f));
                string digit = i < cipher.Entered.Length ? cipher.Entered[i].ToString() : "_";
                Label(overlay, digit, 130 + i * 150, 360, 128, 120, 92, i < cipher.Entered.Length ? Cyan : Muted, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            Label(overlay, "TRẠM 1  " + (cipher.Station1 ? "●  XÁC THỰC" : "○  TRỐNG") + "        TRẠM 2  " + (cipher.Station2 ? "●  XÁC THỰC" : "○  TRỐNG"), 130, 530, 900, 40, 26,
                cipher.BothStations ? Cyan : Amber, FontStyle.Bold);
            Label(overlay, "Máy tính kiểm tra cả mã lẫn hai trạm. Echo vẫn đang đứng yên trên bệ trong lúc bạn nhập.\n\nMàn 1: chữ số  ·  Màn 2: thứ tự đọc  ·  Màn 3: mục lỗi cần bỏ.\nPhím số để nhập, Backspace để xóa, Enter để xác nhận.", 130, 595, 880, 220, 24, Muted);
            string[] pad = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "XÓA", "0", "NHẬP" };
            for (int i = 0; i < 12; i++)
            {
                string key = pad[i];
                int x = 1100 + (i % 3) * 215, y = 300 + (i / 3) * 130;
                Button(overlay, key, x, y, 195, 110, () =>
                {
                    if (key == "XÓA") cipher.ClearEntry();
                    else if (key == "NHẬP") cipher.Submit();
                    else cipher.PressDigit(int.Parse(key));
                }, key == "NHẬP");
            }
            Button(overlay, "SỔ TAY  (H)", 130, 928, 430, 58, () => { helpPage = 1; game.OpenHelp(); });
            Button(overlay, "ĐÓNG  (ESC)", 1300, 928, 480, 58, game.CloseCode, true);
        }

        private void DrawChamberBriefing()
        {
            Label(overlay, "LEVEL 04  /  BUỒNG CÁCH LY", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Chỉ một cánh cửa\nmở tại một thời điểm.", 130, 225, 1530, 180, 66, White, FontStyle.Bold);
            Label(overlay, "Đi qua buồng cách ly bằng hai Echo, rồi dùng bảng điều khiển cuối khi buồng đã đóng kín.", 130, 446, 1600, 50, 29, White);
            GuideStep(130, 570, "01", "XEM MÔ HÌNH CỬA", "Mô hình nhỏ ở phòng chuẩn bị cho thấy\nA, B và hai cửa. Nhấn E để chạy.");
            GuideStep(710, 570, "02", "GHI CẢ BƯỚC RA", "Echo A giữ A từ giây 18 đến 28.\nBước ra rồi mới giữ R để lưu.");
            GuideStep(1290, 570, "03", "QUA HAI CỬA", "Echo B giữ B từ giây 32 đến 44.\nBạn qua cửa trong, chờ buồng đóng.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO PHÒNG CHUẨN BỊ    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: mô hình, bảng điều khiển  /  giữ R: lưu Echo, thử lại  /  H: hướng dẫn  /  M: sơ đồ.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawChamberGuide()
        {
            string[] titles = { "Điều khiển & mô hình cửa", "Quy tắc A và B", "Kế hoạch ba vòng", "Sơ đồ buồng cách ly" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 04   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("MÔ HÌNH CỬA NHỎ", "Ở phòng chuẩn bị có mô hình hai cửa, hai bàn đạp. Nhấn E để xem 12 giây: đèn xanh là cửa mở, đèn vàng là bàn đạp đang được giữ. Mô hình không ghi vào Echo.", 355);
                TextBlock("BÀN ĐẠP LÀ VỊ TRÍ ĐỨNG", "Bàn đạp được giữ khi có người hoặc Echo đứng trên đó. HUD bên phải hiện A, B và hai cửa; dòng đỏ giữa màn hình giải thích bạn đang chờ gì.", 515);
                TextBlock("THỬ LẠI KHÔNG MẤT GÌ", "Giữ R để lưu Echo hoặc làm lại vòng. ESC → Bỏ Echo cuối nếu ghi sai. Đồng hồ dừng khi mở sổ tay.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("A MỞ CỬA NGOÀI, KHÓA CỬA TRONG", "Khi ai đó giữ A, cửa ngoài mở và cửa trong bị khóa. Khi A được nhả, cửa ngoài đóng lại.", 355);
                TextBlock("B CHỈ MỞ CỬA TRONG KHI A ĐÃ NHẢ", "Giữ B lúc A còn bị giữ không mở được gì. Sau khi A nhả, B đang được giữ sẽ mở cửa trong.", 515);
                TextBlock("NHẢ B ĐỂ ĐÓNG KÍN BUỒNG", "Sau khi bạn qua cửa trong, B phải được nhả để cửa đóng lại. Chỉ khi cả hai cửa đóng, bảng điều khiển ở phòng cuối mới mở. Echo phải ghi cả bước rời bàn đạp.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO A: GIÂY 18 ĐẾN 28", "Đứng trên bàn đạp A ở giây 18, đứng yên đến 28, bước ra ở 29 rồi giữ R. Cửa ngoài sẽ mở đúng khoảng đó.", 355);
                TextBlock("VÒNG 2  /  ECHO B: GIÂY 32 ĐẾN 44", "Theo Echo A qua cửa ngoài, vào buồng, đứng trên B từ 32 đến 44, bước ra ở 45 rồi giữ R.", 515);
                TextBlock("VÒNG 3  /  BẠN QUA CẢ HAI CỬA", "Qua cửa ngoài khi Echo A giữ A, chờ cửa trong khi Echo B giữ B, qua rồi chờ B nhả. Dùng bảng điều khiển để hoàn tất cách ly.", 675);
            }
            else
            {
                ImageAt(overlay, "Prep", 260, 760, 380, 110, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Chamber", 300, 560, 300, 180, new Color(0.06f, 0.16f, 0.12f));
                ImageAt(overlay, "Final", 260, 360, 380, 180, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Creature corridor", 220, 560, 55, 180, new Color(0.35f, 0.07f, 0.05f));
                Label(overlay, "PHÒNG CHUẨN BỊ  /  MÔ HÌNH + BÀN ĐẠP A", 270, 800, 360, 60, 18, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "BUỒNG CÁCH LY  /  BÀN ĐẠP B", 310, 625, 280, 60, 18, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "PHÒNG CUỐI  /  BẢNG ĐIỀU KHIỂN", 270, 435, 360, 60, 18, White, FontStyle.Bold, TextAnchor.MiddleCenter);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Cửa ngoài và cửa trong không bao giờ mở cùng lúc.\n\n02  18–28s và 32–44s là gợi ý. Mốc khác vẫn đúng nếu A nhả trước khi B mở cửa trong.\n\n03  Sinh vật ngoài lớp kính chỉ gây áp lực. Nó không thể vào buồng.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void DrawCallsBriefing()
        {
            Label(overlay, "LEVEL 03  /  TIẾNG GỌI TRONG BÓNG TỐI", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Nó nghe được\nmọi thứ. Trừ lời nói dối.", 130, 225, 1530, 180, 66, White, FontStyle.Bold);
            Label(overlay, "Lấy thẻ truy cập trong kho mẫu vật rồi mang nó qua cửa an ninh phía bắc.", 130, 446, 1600, 50, 29, White);
            GuideStep(130, 570, "01", "THỬ LOA & QUAN SÁT", "Nút loa nằm trong hành lang kỹ thuật an toàn.\nBật loa A và xem sinh vật qua cửa sổ.");
            GuideStep(710, 570, "02", "LÊN LỊCH CHO ECHO", "Echo 1 bật loa A ở giây 10.\nEcho 2 bật loa B ở giây 34.");
            GuideStep(1290, 570, "03", "LẤY THẺ & NẤP", "Vào kho khi loa A vang, nhặt thẻ rồi nấp.\nLoa B giúp bạn ra cửa an ninh.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO KHO MẪU VẬT    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: loa, thẻ  /  giữ R: lưu Echo  /  H: hướng dẫn  /  M: sơ đồ. Đọc hướng dẫn không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawCallsGuide()
        {
            string[] titles = { "Điều khiển & hai loa", "Sinh vật nghe, nhưng vẫn nhìn", "Kế hoạch ba vòng", "Sơ đồ kho mẫu vật" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 03   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("HAI NÚT LOA TRONG HÀNH LANG AN TOÀN", "Hành lang kỹ thuật bên trái phòng quan sát không bị sinh vật vào. Nhìn nút loa A hoặc B rồi nhấn E. Mỗi lần bật, loa phát đúng 12 giây.", 355);
                TextBlock("LOA A KÉO NÓ KHỎI LỐI VÀO, LOA B KÉO NÓ KHỎI CỬA THOÁT", "Loa A ở góc xa phía tây bắc kho. Loa B ở phía đông nam gần lối vào. Sinh vật đi đến loa đang phát và tìm kiếm quanh đó khi loa ngừng.", 515);
                TextBlock("QUAN SÁT TRƯỚC KHI VÀO", "Cửa sổ trong hành lang nhìn thẳng vào kho. Hãy bật thử loa và xem đường đi của sinh vật, rồi mới lên kế hoạch ghi Echo.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("TIẾNG LOA KHÔNG CHE MẮT", "Loa chỉ kéo sinh vật đến một điểm. Nếu bạn đứng trong tầm nhìn của nó, nó vẫn phát hiện bạn. Dùng dãy tủ để cắt tầm nhìn.", 355);
                TextBlock("CHẠY LÀM ỒN, ĐI BỘ LÀM NHỎ", "Tiếng loa lớn hơn tiếng chân. Khi loa phát, nó bỏ qua tiếng bước của bạn, nhưng khi loa ngừng nó quay lại tìm quanh chỗ nghe cuối cùng.", 515);
                TextBlock("THẺ CHỈ DÙNG ĐƯỢC BỞI BẠN", "Echo bật được loa nhưng không nhặt hay mang được thẻ. Chỉ bạn quét thẻ ở máy cạnh cửa an ninh phía bắc. Khi bạn nhặt thẻ, đèn phòng kính sáng lên.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  ECHO 1 BẬT LOA A Ở GIÂY 10", "Vào hành lang kỹ thuật, quan sát qua cửa sổ, đến nút loa A. Chờ ĐÃ QUA 10s rồi nhấn E. Giữ R để lưu Echo 1.", 355);
                TextBlock("VÒNG 2  /  ECHO 2 BẬT LOA B Ở GIÂY 34", "Echo 1 bật loa A. Bạn đến nút loa B trong hành lang, chờ giây 34 rồi nhấn E, và giữ R để lưu Echo 2.", 515);
                TextBlock("VÒNG 3  /  BẠN LẤY THẺ VÀ THOÁT", "Khi loa A vang, vào kho, đi men phía đông đến phòng kính, nhặt thẻ rồi nấp sau dãy tủ. Khi loa B vang, rời chỗ nấp, quét thẻ ở cửa phía bắc và đi qua.", 675);
            }
            else
            {
                ImageAt(overlay, "Hall", 330, 400, 380, 410, new Color(0.04f, 0.11f, 0.14f));
                ImageAt(overlay, "Corridor", 190, 400, 100, 410, new Color(0.06f, 0.16f, 0.12f));
                CallsMapNode(255, 330, "CỬA AN NINH", Cyan);
                CallsMapNode(355, 450, "LOA A  (TÂY BẮC)", Amber);
                CallsMapNode(430, 535, "PHÒNG KÍNH + THẺ", White);
                CallsMapNode(355, 640, "LOA B  (ĐÔNG NAM)", Amber);
                CallsMapNode(255, 825, "PHÒNG QUAN SÁT", Cyan);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Loa chỉ kéo sinh vật đi; nó vẫn nhìn thấy bạn.\n\n02  10s → 34s là gợi ý. Mốc khác vẫn đúng nếu hai đợt loa chia đủ thời gian vào và ra.\n\n03  Bị bắt thì giữ các Echo đã lưu và thử lại. ESC → Bỏ Echo cuối nếu ghi sai.", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void CallsMapNode(int x, int y, string text, Color color)
        {
            Panel(overlay, text, x, y, 270, 62, new Color(0.04f, 0.2f, 0.25f));
            Label(overlay, text, x + 8, y + 17, 254, 40, 18, color, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        private void DrawRelayBriefing()
        {
            Label(overlay, "LEVEL 02  /  DÒNG ĐIỆN CUỐI CÙNG", 130, 160, 1600, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Ba nhánh điện.\nMột khoảnh khắc chung.", 130, 225, 1530, 180, 66, White, FontStyle.Bold);
            Label(overlay, "Khóa nguồn bằng A → B → C. Mỗi relay chỉ giữ điện 8 giây.", 130, 446, 1600, 50, 29, White);
            GuideStep(130, 570, "01", "THỬ TRƯỚC KHI GHI", "Relay mẫu nằm trong khu an toàn.\nĐèn vàng đang chạy, đỏ đã tắt.");
            GuideStep(710, 570, "02", "LÊN LỊCH CHO ECHO", "Echo A: giây 25. Echo B: giây 27.\nBạn đứng ở C và bật ở giây 29.");
            GuideStep(1290, 570, "03", "KHÓA NGUỒN & CHẠY", "Cả ba sáng xanh: thang máy mở.\nGiữ SHIFT chạy theo đèn xanh!");
            Button(overlay, "TÔI ĐÃ HIỂU  /  VÀO TRẠM ĐIỆN    →", 130, 855, 1050, 76, game.BeginFirstLoop, true);
            Label(overlay, "WASD: đi  /  E: relay  /  giữ R: lưu Echo  /  H: hướng dẫn  /  M: sơ đồ. Đọc hướng dẫn không mất thời gian.", 130, 954, 1670, 40, 20, Muted);
        }

        private void DrawRelayGuide()
        {
            string[] titles = { "Điều khiển & relay mẫu", "Quy tắc tám giây", "Kế hoạch ba vòng", "Sơ đồ & đường rút" };
            helpPage = Mathf.Clamp(helpPage, 0, 3);
            Label(overlay, "SỔ TAY LEVEL 02   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                TextBlock("ĐI, NHÌN VÀ TƯƠNG TÁC", "WASD di chuyển, chuột nhìn, E vào relay trong tầm 3 mét. F bật đèn pin. Giữ SHIFT để chạy; hai relay ở xa hơn 8 giây ngay cả khi chạy.", 355);
                TextBlock("THỬ Ở KHU AN TOÀN", "Relay mẫu bên phải lối vào tự tắt sau 4 giây và không ảnh hưởng A/B/C. Các relay chính giữ 8 giây. Đèn đỏ: tắt; vàng: đang hoạt động; xanh: nguồn đã khóa.", 515);
                TextBlock("LƯU KẾ HOẠCH, KHÔNG CẦN LÀM NHANH", "Giữ R sau khi bật relay để lưu Echo. HUD bên phải hiện thời gian ĐÃ QUA và thời gian còn lại từng nhánh. H/ESC dừng đồng hồ khi đọc hướng dẫn.", 675);
            }
            else if (helpPage == 1)
            {
                TextBlock("THỨ TỰ BẮT BUỘC: A → B → C", "B sẽ từ chối khi A chưa bật; C sẽ từ chối khi B chưa bật. Thao tác bị từ chối không được ghi vào Echo. Một relay đang hoạt động không thể được bấm để gia hạn.", 355);
                TextBlock("CÙNG CÒN ĐIỆN TRƯỚC KHI A HẾT GIỜ", "Nếu bất kỳ relay nào hết 8 giây trước khi đủ ba nhánh, cả chuỗi trở về đỏ và cần bắt đầu từ A. Khi đồng bộ đủ, cả ba xanh và thang máy mở đến hết vòng.", 515);
                TextBlock("ECHO PHÁT LẠI ĐÚNG THỜI ĐIỂM", "Echo chỉ bật relay một lần ở thời điểm đã ghi, không giữ relay mãi. Nếu kế hoạch sai, ESC → Bỏ Echo cuối & ghi lại. Bị bắt giữ các Echo hoàn chỉnh để thử lại.", 675);
            }
            else if (helpPage == 2)
            {
                TextBlock("VÒNG 1  /  A Ở GIÂY 25", "Đi nhánh trái đến relay A. Chờ HUD ĐÃ QUA đạt 25s, nhấn E rồi giữ R. Echo 01 sẽ phát lại hành động này ở vòng sau.", 355);
                TextBlock("VÒNG 2  /  B Ở GIÂY 27", "Đi nhánh phải đến B từ sớm. Đợi Echo bật A ở 25s, nhấn E tại B ở khoảng 27s, rồi giữ R để lưu Echo 02.", 515);
                TextBlock("VÒNG 3  /  BẠN Ở C, KHOẢNG GIÂY 29", "Đi thẳng đến cuối nhánh C. Đợi A và B đang vàng, bấm C ngay sau B. Nguồn chuyển xanh. Giữ SHIFT chạy theo đèn xanh đến thang máy, không chờ quái vật phá cửa.", 675);
            }
            else
            {
                ImageAt(overlay, "C stem", 480, 410, 4, 395, Muted);
                ImageAt(overlay, "A/B connection", 260, 718, 445, 4, Muted);
                RelayMapNode(365, 340, "THANG MÁY", Cyan);
                RelayMapNode(365, 505, "C  /  ĐỒNG BỘ CUỐI", Amber);
                RelayMapNode(145, 675, "A  /  NHÁNH TRÁI", Cyan);
                RelayMapNode(585, 675, "B  /  NHÁNH PHẢI", Cyan);
                RelayMapNode(365, 805, "BẠN  /  RELAY MẪU", White);
                Label(overlay, "NHỚ BA ĐIỀU", 1030, 355, 700, 50, 33, Cyan, FontStyle.Bold);
                Label(overlay, "01  Mỗi nhánh ở quá xa để một người chạy qua trong 8 giây.\n\n02  25 → 27 → 29 là gợi ý. Mốc khác vẫn đúng nếu A, B, C cùng còn điện.\n\n03  Sau C, lối ra phía trước đã mở. Cửa chống cháy bên trái sẽ vỡ sau vài giây: chạy ngay!", 1030, 440, 710, 425, 27, White);
            }
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void RelayMapNode(int x, int y, string text, Color color)
        {
            Panel(overlay, text, x, y, 250, 70, new Color(0.04f, 0.11f, 0.14f));
            Label(overlay, text, x + 10, y + 22, 230, 40, 19, color, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        private void DrawDossier()
        {
            ImageAt(overlay, "Divider", 1080, 165, 1, 735, new Color(1, 1, 1, 0.15f));
            Label(overlay, "HỒ SƠ  /  E–09", 1160, 175, 600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, "Bạn đã ở đây.\nNhiều hơn một lần.", 1160, 236, 620, 125, 43, White, FontStyle.Bold);
            Label(overlay, "Một thí nghiệm thất bại đã giam cả phòng thí nghiệm trong 90 giây cuối cùng.\n\nMỗi lần thời gian quay lại, một bản sao của bạn ở lại. Dùng những hành động trong quá khứ để mở đường cho hiện tại.", 1160, 392, 610, 232, 24, Muted);
            Label(overlay, "01     GHI LẠI", 1160, 691, 600, 35, 23, Cyan, FontStyle.Bold);
            Label(overlay, "02     PHỐI HỢP", 1160, 753, 600, 35, 23, White, FontStyle.Bold);
            Label(overlay, "03     PHÁ VỠ VÒNG LẶP", 1160, 815, 600, 35, 23, White, FontStyle.Bold);
        }

        private void DrawBriefing()
        {
            if (game.Core != null) { DrawCoreBriefing(); return; }
            if (game.Breakers != null) { DrawBreakerBriefing(); return; }
            if (game.Verify != null) { DrawVerifyBriefing(); return; }
            if (game.Pump != null) { DrawPumpBriefing(); return; }
            if (game.Optics != null) { DrawOpticsBriefing(); return; }
            if (game.Cipher != null) { DrawCipherBriefing(); return; }
            if (game.Chamber != null) { DrawChamberBriefing(); return; }
            if (game.Calls != null) { DrawCallsBriefing(); return; }
            if (game.Relays != null) { DrawRelayBriefing(); return; }
            Label(overlay, "LEVEL 01  /  TỈNH THỨC", 130, 160, 1400, 35, 20, Cyan, FontStyle.Bold);
            Label(overlay, "Bạn không cần\nlàm mọi thứ một mình.", 130, 225, 1530, 180, 66, White, FontStyle.Bold);
            Label(overlay, "Mục tiêu: dùng các bản sao thời gian để thoát khỏi phòng thí nghiệm.", 130, 446, 1600, 50, 29, White);
            GuideStep(130, 570, "01", "TÌM NGUỒN & THẺ", "WASD để đi, chuột để nhìn.\nNhìn vào thiết bị rồi nhấn E.");
            GuideStep(710, 570, "02", "LƯU MỘT ECHO", "Đứng trên bàn đạp rồi giữ R.\nEcho giữ vị trí cuối bản ghi.");
            GuideStep(1290, 570, "03", "PHỐI HỢP ĐỂ THOÁT", "Một Echo giữ cửa, hai Echo giữ A/B.\nBạn kích hoạt máy tính ở giữa.");
            Button(overlay, "TÔI ĐÃ HIỂU  /  BẮT ĐẦU VÒNG 01    →", 130, 855, 950, 76, game.BeginFirstLoop, true);
            Label(overlay, "Không có đồng hồ đếm ngược khi đang đọc hướng dẫn. H mở sổ tay bất cứ lúc nào.", 130, 954, 1600, 30, 20, Muted);
        }

        private void GuideStep(int x, int y, string number, string title, string body)
        {
            Label(overlay, number, x, y, 120, 60, 45, Cyan, FontStyle.Bold);
            Label(overlay, title, x, y + 80, 520, 35, 23, White, FontStyle.Bold);
            Label(overlay, body, x, y + 132, 520, 90, 22, Muted);
        }

        private void DrawGuide()
        {
            if (game.Core != null) { DrawCoreGuide(); return; }
            if (game.Breakers != null) { DrawBreakerGuide(); return; }
            if (game.Verify != null) { DrawVerifyGuide(); return; }
            if (game.Pump != null) { DrawPumpGuide(); return; }
            if (game.Optics != null) { DrawOpticsGuide(); return; }
            if (game.Cipher != null) { DrawCipherGuide(); return; }
            if (game.Chamber != null) { DrawChamberGuide(); return; }
            if (game.Calls != null) { DrawCallsGuide(); return; }
            if (game.Relays != null) { DrawRelayGuide(); return; }
            string[] titles = { "Điều khiển & tương tác", "Cách hoạt động của Time Echo", "Tránh sinh vật trong khu cách ly", "Sơ đồ cơ sở & lời giải gợi ý" };
            helpPage = Mathf.Clamp(helpPage, 0, titles.Length - 1);
            Label(overlay, "SỔ TAY NGƯỜI MỚI   /   " + (helpPage + 1) + "–04", 130, 155, 1600, 28, 19, Cyan, FontStyle.Bold);
            Label(overlay, titles[helpPage], 130, 215, 1650, 100, 57, White, FontStyle.Bold);
            if (helpPage == 0)
            {
                string[] keys = { "W A S D", "CHUỘT", "SHIFT", "E", "F", "GIỮ R", "ESC / H / M" };
                string[] descriptions = { "Đi bộ. Di chuyển chéo được giới hạn tốc độ.", "Nhìn xung quanh. Nhấp vào Game để nhận điều khiển.", "Chạy nhanh, nhưng tiếng chân sẽ thu hút sinh vật.", "Tương tác với thiết bị trong tầm 3 mét. Đặt dấu + lên vật thể.", "Bật / tắt đèn pin. Đèn không hết pin.", "Giữ 1 giây để lưu Echo và bắt đầu vòng mới sớm.", "Tạm dừng / sổ tay này / sơ đồ. Đồng hồ dừng khi mở menu." };
                for (int i = 0; i < keys.Length; i++)
                {
                    Label(overlay, keys[i], 145, 357 + i * 72, 260, 40, 25, Cyan, FontStyle.Bold);
                    Label(overlay, descriptions[i], 450, 357 + i * 72, 1320, 47, 24, White);
                }
            }
            else if (helpPage == 1)
            {
                TextBlock("MỖI VÒNG CÓ 90 GIÂY", "Vị trí, hướng nhìn và tương tác thành công được ghi theo thời gian. Khi hết giờ hoặc giữ R, thế giới reset và bản ghi trở thành một Echo.", 355);
                TextBlock("VỊ TRÍ CUỐI LÀ ĐIỀU QUAN TRỌNG", "Đứng yên trên bàn đạp rồi giữ R. Echo đi lại đúng tuyến đường và đứng tại vị trí cuối đến hết vòng, giúp bạn mở cửa hoặc giữ bàn đạp.", 510);
                TextBlock("TỐI ĐA BA ECHO", "Bản ghi mới không xóa bản cũ. Khi đủ ba Echo, reset giữ nguyên cả ba. Nếu ghi sai, ESC → Bỏ Echo cuối & ghi lại. Bị bắt sẽ bỏ bản ghi đang dở, giữ các Echo đã lưu.", 665);
                Label(overlay, "Nguồn điện, cửa, vật phẩm, báo động và quái vật đều reset. Mỗi vòng bạn cần nhặt lại thẻ từ.", 145, 840, 1630, 75, 23, Amber);
            }
            else if (helpPage == 2)
            {
                TextBlock("LẮNG NGHE VÀ QUAN SÁT", "Khi phát hiện bạn, sinh vật xuất hiện áp sát màn hình trong một thoáng rồi truy đuổi. Bạn vẫn có thể chạy thoát. Nếu bị bắt, một cảnh hù kết thúc sẽ xuất hiện trước Game Over.", 355);
                TextBlock("BÁO ĐỘNG MỞ MỘT LỐI ĐI", "Bật thiết bị báo động màu đỏ bên trái trước khu cách ly. Nó phát tiếng động lặp lại, giữ sinh vật ở phía trái. Đi bộ theo lối bên phải và nấp sau các khối máy.", 515);
                TextBlock("ECHO CŨNG TẠO TIẾNG ĐỘNG", "Nếu bạn từng bật báo động, Echo sẽ bật lại đúng thời điểm. Đi đúng nhịp với nó. Tiếng chạy ở gần hoặc để lộ người vẫn có thể khiến sinh vật đuổi theo bạn.", 675);
                Label(overlay, "Chế độ Hỗ trợ bật mặc định: sinh vật phát hiện chậm hơn và chạy chậm hơn người chơi.", 145, 845, 1630, 65, 23, Amber);
            }
            else DrawMap();
            Button(overlay, "←  TRANG TRƯỚC", 130, 928, 430, 58, () => { helpPage = (helpPage + 3) % 4; RefreshPhase(); });
            Button(overlay, "TRANG SAU  →", 590, 928, 430, 58, () => { helpPage = (helpPage + 1) % 4; RefreshPhase(); });
            Button(overlay, "ĐÓNG SỔ TAY", 1300, 928, 480, 58, game.CloseOverlay, true);
        }

        private void TextBlock(string title, string body, int y)
        {
            Label(overlay, title, 145, y, 1600, 35, 22, Cyan, FontStyle.Bold);
            Label(overlay, body, 145, y + 48, 1600, 90, 26, White);
        }

        private void DrawMap()
        {
            string[] rooms = { "07  LỐI THOÁT", "06  LÕI  /  A + B", "05  NGHIÊN CỨU", "04  CÁCH LY", "03  ĐIỀU KHIỂN", "02  CỘNG HƯỞNG", "01  PHÒNG TỈNH" };
            for (int i = 0; i < 7; i++)
            {
                Panel(overlay, rooms[i], 155, 345 + i * 72, 440, 59, new Color(0.04f, 0.11f, 0.14f, 1));
                Label(overlay, rooms[i], 177, 357 + i * 72, 400, 38, 21, i == 3 ? Amber : Cyan, FontStyle.Bold);
                if (i < 6) ImageAt(overlay, "Connection", 370, 404 + i * 72, 2, 13, Muted);
            }
            Label(overlay, "KẾ HOẠCH BỐN VÒNG", 720, 348, 1000, 45, 30, Cyan, FontStyle.Bold);
            Label(overlay, "Vòng 1  /  Khởi động nguồn, nhặt thẻ, quét cửa 01. Đứng trên bàn đạp 01 ở phòng 02 rồi giữ R.\n\nVòng 2  /  Nhặt lại thẻ. Chờ Echo mở cửa 02, bật báo động, đi qua lối phải. Đứng trên A rồi giữ R.\n\nVòng 3  /  Theo hai Echo, đi qua khu cách ly. Đứng trên B rồi giữ R.\n\nVòng 4  /  Nhặt thẻ. Chờ cả A và B sáng xanh. Nhấn E ở máy tính giữa phòng 06 rồi đi đến lối thoát.", 720, 421, 1020, 430, 26, White);
            Label(overlay, "Không cần tốc độ hoàn hảo. Có thể làm nhiều vòng hơn để quan sát và thử lại.", 720, 855, 1000, 50, 21, Muted);
        }

        private void DrawSettings()
        {
            Label(overlay, "CÀI ĐẶT THÍ NGHIỆM", 130, 180, 1600, 90, 58, White, FontStyle.Bold);
            SettingSlider("Âm lượng tổng", "EchoLab.Volume", 0, 1, 0.7f, 340, false);
            SettingSlider("Độ nhạy chuột", "EchoLab.Sensitivity", 0.02f, 0.25f, 0.08f, 455, false);
            SettingSlider("Góc nhìn", "EchoLab.FOV", 60, 95, 72, 570, true);
            Button(overlay, game.Guided ? "HỖ TRỢ NGƯỜI MỚI: BẬT" : "HỖ TRỢ NGƯỜI MỚI: TẮT", 130, 720, 1110, 67, () =>
            {
                PlayerPrefs.SetInt("EchoLab.Guided", game.Guided ? 0 : 1); PlayerPrefs.Save(); game.ApplySettings(); RefreshPhase();
            }, true);
            Label(overlay, "Bật: hướng dẫn chi tiết trên HUD, sinh vật phát hiện chậm và truy đuổi nhẹ hơn.\nCài đặt được lưu trên máy; tiến trình vòng chơi chỉ tồn tại trong phiên hiện tại.", 130, 810, 1580, 80, 23, Muted);
            Button(overlay, "←  QUAY LẠI", 130, 928, 610, 58, () => { menuPage = "main"; RefreshPhase(); });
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

        private void DrawJournal()
        {
            Label(overlay, "TƯ LIỆU THU THẬP  /  ECHO DIVISION", 160, 175, 1600, 30, 19, Cyan, FontStyle.Bold);
            Label(overlay, game.JournalTitle, 160, 245, 1600, 100, 55, White, FontStyle.Bold);
            Label(overlay, game.JournalBody, 160, 400, 1550, 420, 30, White);
            Button(overlay, "ĐÓNG TƯ LIỆU  /  TIẾP TỤC", 160, 910, 870, 70, game.CloseOverlay, true);
        }

        private void DrawEnding(bool victory)
        {
            if (victory)
            {
                Label(overlay, "HOÀN THÀNH  /  LEVEL " + game.LevelNumber.ToString("00"), 130, 175, 1620, 35, 20, Cyan, FontStyle.Bold);
                Label(overlay, game.Core != null ? "VÒNG LẶP\nĐÃ ĐƯỢC PHÁ." : game.Breakers != null ? "CÁC NHỊP THỞ\nĐÃ TẮT." : game.Verify != null ? "THẬT HAY GIẢ,\nBẠN ĐÃ PHÂN BIỆT." : game.Pump != null ? "NƯỚC\nĐANG RÚT." : game.Optics != null ? "TIA SÁNG\nĐÃ TÌM RA LỐI." : game.Cipher != null ? "MÃ ĐÃ\nĐƯỢC GIẢI." : game.Chamber != null ? "BUỒNG ĐÃ\nCÁCH LY." : game.Calls != null ? "CÁNH CỬA\nĐÃ MỞ." : game.Relays != null ? "DÒNG ĐIỆN\nVẪN CÒN." : "THANG MÁY\nĐANG CHỜ.", 120, 250, 1620, 228, 90, White, FontStyle.Bold);
                Label(overlay, game.Core != null
                    ? "Lõi E–09 đã ngừng hoạt động. Hình ảnh và âm thanh của mọi vòng trước chồng lên nhau, rồi các Echo mất ổn định và biến mất, từng bóng một.\n\nTrong tiếng ồn cuối cùng, hệ thống đọc ra một dòng nhật ký: ‘Người quan sát đã được sao chép qua nhiều lần phục dựng cơ sở.’ Cơ sở này chưa bao giờ giam bạn bên trong. Nó đã tái tạo bạn, hết lần này đến lần khác, để có ai đó quan sát nó thất bại. Lần này bạn là người ngắt nguồn."
                    : game.Breakers != null
                    ? "Ba nhánh nguồn đã bị cô lập đúng trình tự: một Echo giữ trạm, hai Echo cắt A và B, còn bạn cắt C. Cánh cửa lõi E–09 đã mở và mọi đèn trong khu cấp nguồn chìm vào màu đỏ khẩn cấp.\n\nTrong lồng kính, sinh vật không còn nhìn bạn. Nó nhìn về phía lõi, như thể nó cũng biết ai đang chờ ở đó."
                    : game.Verify != null
                    ? "Hai Echo thật mang đúng mã đã mở hai điểm kiểm soát, còn những hình chiếu giả vẫn đứng yên trên các bệ không có cảm biến. Dữ liệu về khu cấp nguồn E–09 đã vào sổ tay.\n\nỞ cuối phòng giám sát, hình chiếu cuối cùng quay đầu nhìn bạn rời đi. Nó vẫn chưa nói điều nó định nói."
                    : game.Pump != null
                    ? "Rotor đã quay, hai van giữ áp suất ổn định và nước bắt đầu rút khỏi kho máy bơm. Cửa đến khu mô phỏng đã mở.\n\nTrên đường ống phía trên, tiếng bước chân nặng nề dừng lại ngay trên đầu bạn rồi chầm chậm quay đi."
                    : game.Optics != null
                    ? "Bộ thu đã đủ năng lượng và cánh cửa khu làm mát được giữ mở. Tia laser vẫn kẻ một đường sáng thẳng qua phòng quang học.\n\nTrên những tấm kính từng trống rỗng, dấu tay và hình người vẫn còn đó. Bạn đi qua chúng, và có thứ gì đó trong kính giơ tay chào lại."
                    : game.Cipher != null
                    ? "Mã " + game.Cipher.Code + " đã được lưu vào sổ tay chiến dịch. Máy tính cấp quyền vào khu quang học.\n\nCamera phát lại cảnh bạn bước vào phòng. Phía sau bạn, trong khung hình, có một người nữa đang đứng. Khi bạn nhìn lại phía sau thật, căn phòng trống."
                    : game.Chamber != null
                    ? "Hai cánh cửa chưa bao giờ mở cùng lúc. Hơi khử nhiễm tan dần sau lớp kính, và sinh vật ngoài đó đứng yên nhìn bạn.\n\nBảng điều khiển cấp quyền xuống trung tâm điều khiển. Trong loa, giọng của chính bạn từ một vòng trước nhắc: ‘Đừng tin ba màn hình.’"
                    : game.Calls != null
                    ? "Thẻ truy cập đã được chấp nhận. Sinh vật vẫn đang tìm một âm thanh không còn ở đó.\n\nPhía sau cửa an ninh là khu cách ly. Trong buồng kính, bóng người đó đã biến mất, nhưng một giọng nói trong loa vẫn gọi tên bạn."
                    : game.Relays != null
                    ? "Ba nhánh nguồn đã được khóa ổn định. Cửa chống cháy khép lại trước khi sinh vật kịp vào cabin.\n\nThang máy đưa bạn đến kho lưu trữ mẫu vật. Loa nội bộ báo: ‘Mẫu quan sát thứ tư đang di chuyển.’ Nhưng trong cabin chỉ có một người."
                    : "Lõi cục bộ đã ổn định. Những bản sao ở lại giữ cửa cho bạn.\n\nThang máy nội bộ yêu cầu khôi phục trạm phân phối điện trước khi tiếp tục sơ tán. Màn hình trong cabin báo có bốn người quan sát. Bạn chỉ nhìn thấy một.",
                    130, 535, 1570, 230, 28, Muted);
                Label(overlay, "VÒNG ĐÃ CHƠI  " + game.LoopNumber + "      /      ECHO  " + game.Recordings.Count + "      /      THỜI GIAN  " + game.SessionTime, 130, 800, 1600, 45, 22, Cyan);
                if (game.Core != null)
                {
                    Button(overlay, "CHƠI LẠI LEVEL 10", 130, 910, 880, 70, game.StartNewGame, true);
                    Button(overlay, "MENU CHÍNH", 1110, 910, 650, 70, game.ReturnToMenu);
                }
                else if (game.Breakers != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 10    →", 130, 910, 650, 70, () => game.StartLevel(10), true);
                    Button(overlay, "CHƠI LẠI LEVEL 09", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Verify != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 09    →", 130, 910, 650, 70, () => game.StartLevel(9), true);
                    Button(overlay, "CHƠI LẠI LEVEL 08", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Pump != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 08    →", 130, 910, 650, 70, () => game.StartLevel(8), true);
                    Button(overlay, "CHƠI LẠI LEVEL 07", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Optics != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 07    →", 130, 910, 650, 70, () => game.StartLevel(7), true);
                    Button(overlay, "CHƠI LẠI LEVEL 06", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Cipher != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 06    →", 130, 910, 650, 70, () => game.StartLevel(6), true);
                    Button(overlay, "CHƠI LẠI LEVEL 05", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Chamber != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 05    →", 130, 910, 650, 70, () => game.StartLevel(5), true);
                    Button(overlay, "CHƠI LẠI LEVEL 04", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Calls != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 04    →", 130, 910, 650, 70, () => game.StartLevel(4), true);
                    Button(overlay, "CHƠI LẠI LEVEL 03", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else if (game.Relays != null)
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 03    →", 130, 910, 650, 70, () => game.StartLevel(3), true);
                    Button(overlay, "CHƠI LẠI LEVEL 02", 810, 910, 440, 70, game.StartNewGame);
                    Button(overlay, "MENU CHÍNH", 1280, 910, 480, 70, game.ReturnToMenu);
                }
                else
                {
                    Button(overlay, "TIẾP TỤC  /  LEVEL 02    →", 130, 910, 880, 70, () => game.StartLevel(2), true);
                    Button(overlay, "MENU CHÍNH", 1110, 910, 650, 70, game.ReturnToMenu);
                }
                return;
            }
            Label(overlay, victory ? "TRẠNG THÁI  /  THOÁT KHỎI VÒNG LẶP" : "TRẠNG THÁI  /  TÍN HIỆU BỊ GIÁN ĐOẠN", 130, 175, 1620, 35, 20, victory ? Cyan : Amber, FontStyle.Bold);
            Label(overlay, victory ? "LẦN NÀY,\nBẠN ĐÃ THOÁT." : "BẠN ĐÃ BỊ\nPHÁT HIỆN.", 120, 250, 1620, 228, 90, White, FontStyle.Bold);
            Label(overlay, victory ? "Thí nghiệm E–09 cố lưu giữ một khoảnh khắc bằng cách sao chép ý thức. Nhưng nó đã lưu cả người quan sát. Những bóng ma bạn gặp không phải người mất tích. Chúng là bạn.\n\nBạn đã dùng chính sai lầm trong quá khứ để mở lối thoát. Đồng hồ dừng ở 00:00. Lần đầu tiên, ngày mai tồn tại."
                : game.JournalBody + "\n\nCác Echo đã lưu vẫn an toàn. Chọn Thử lại để bắt đầu một vòng mới mà không mất các bản ghi trước đó.", 130, 535, 1570, 230, 28, Muted);
            Label(overlay, "VÒNG ĐÃ CHƠI  " + game.LoopNumber + "      /      ECHO  " + game.Recordings.Count + "      /      THỜI GIAN  " + game.SessionTime, 130, 800, 1600, 45, 22, Cyan);
            Button(overlay, victory ? "CHƠI LẠI TỪ ĐẦU" : "THỬ LẠI  /  GIỮ CÁC ECHO", 130, 910, 880, 70, victory ? (Action)game.StartNewGame : game.Retry, true);
            Button(overlay, "MENU CHÍNH", 1110, 910, 650, 70, game.ReturnToMenu);
        }

        private void DrawCredits()
        {
            Label(overlay, "ECHO LAB  /  ĐỒ ÁN LẬP TRÌNH GAME", 130, 190, 1630, 95, 53, White, FontStyle.Bold);
            Label(overlay, "Game giải đố kinh dị góc nhìn thứ nhất với ghi/phát lại hành động và AI NavMesh.\n\nÝ tưởng & kịch bản: tài liệu thiết kế ECHO LAB của nhóm.\nNền tảng: Unity 6.3 LTS, URP, Input System, AI Navigation.\nÂm thanh nền: tổng hợp riêng. Tiếng quái vật: NaturesTemper / High Quality Monster Screech (CC0), phối lại cho game.\n\nTài nguyên: Axel Kulomaa, Madduck, bitkiln, Quaternius, City Building Game Art, codeinfernogames, nisu. Giữ nguyên giấy phép đi kèm.\n\nChín màn: Tỉnh thức / Dòng điện cuối cùng / Tiếng gọi trong bóng tối / Buồng cách ly / Những con số bị che giấu / Hành lang ánh sáng / Dưới mực nước / Người quan sát giả / Tắt từng nhịp thở / Khoảnh khắc cuối cùng. Tối đa 3 Echo mỗi màn, vòng lặp 90 giây và hướng dẫn tiếng Việt. Bản ghi không được giữ khi đổi màn hoặc thoát game.", 130, 355, 1610, 470, 27, Muted);
            Button(overlay, "←  QUAY LẠI", 130, 928, 610, 58, () => { menuPage = "main"; RefreshPhase(); });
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
