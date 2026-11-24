ECHO LAB — ĐỒ ÁN LẬP TRÌNH GAME UNITY
Unity 6000.3.25f1 | URP 17.3.0 | Input System | AI Navigation

CHẠY TRONG UNITY
1. Mở project bằng Unity 6000.3.25f1, chờ import và biên dịch xong.
2. Mở Assets/_EchoLab/Scenes/MainMenu.unity rồi bấm Play.
3. Bắt đầu thí nghiệm để vào Level 1; Chọn màn → 02 để vào Level 2. Đọc giới thiệu rồi chọn Tôi đã hiểu.
4. WASD di chuyển, chuột nhìn, E tương tác, F đèn pin, Shift chạy.
5. Giữ R để lưu Echo/reset vòng. H mở hướng dẫn; M mở sơ đồ; Esc tạm dừng.
6. Hướng dẫn chi tiết và ví dụ bốn vòng nằm trong HUONG_DAN_CHOI.txt.

CHẠY BẢN WINDOWS
Bản Windows hiện có vẫn là bản Level 1 trước đó. Level 2 chạy trong Unity; chưa build lại theo yêu cầu của người dùng.
Mở Builds/Windows/EchoLab.exe. Giữ EchoLab_Data, UnityPlayer.dll và những file đi kèm cạnh file exe.
Chép cả thư mục Windows khi chuyển sang máy khác. Xem BUILD-INFO.txt để xác nhận kết quả build.

NỘI DUNG ĐƯỢC TRIỂN KHAI
- Main Menu, giới thiệu, hướng dẫn bốn trang, cài đặt, credits, pause, tư liệu, Game Over, kết thúc.
- Màn chơi Level01_TinhThuc gồm bảy khu liên thông với môi trường công nghiệp, đạo cụ, biển chỉ dẫn và ánh sáng.
- Level02_DongDienCuoiCung: trạm điện ba nhánh, relay mẫu, A → B → C trong cửa sổ 8 giây và đoạn chạy tới thang máy.
- Menu chọn hai màn; hoàn thành Level 1 có thể tiếp tục sang Level 2. Mỗi màn dùng bộ Echo riêng.
- Vòng lặp 90 giây; ghi vị trí/hướng nhìn/tương tác theo thời gian, lấy mẫu 20 Hz.
- Tối đa ba Echo phát lại đồng thời. Echo giữ vị trí cuối bản ghi khi người chơi kết thúc vòng sớm.
- Tương tác, nguồn điện, nhặt thẻ, đầu đọc, cửa trượt, ba bàn đạp, báo động và máy tính cuối.
- AI NavMesh: Patrol, Investigate, Chase, Search. Mắt có kiểm tra tường che, tai nghe cả người và Echo.
- Âm thanh kinh dị riêng cho Level 1: nền trầm, hợp âm bất hòa, tiếng động xa, hơi thở và nhịp truy đuổi tăng theo nguy hiểm.
- Sinh vật lao sát camera khi bị phát hiện; khi bị bắt có màn hù riêng trước Game Over.
- Đèn pin, HUD timer, mục tiêu theo ngữ cảnh và thông báo nguy hiểm.
- Chế độ hỗ trợ mặc định có hướng dẫn chi tiết và sinh vật dễ tránh hơn.
- Âm lượng, độ nhạy và FOV được lưu bằng PlayerPrefs. Không lưu tiến trình phiên chơi sau khi thoát.

CẤU TRÚC
Assets/_EchoLab/Scripts/Player       Điều khiển FPS, đèn pin
Assets/_EchoLab/Scripts/Gameplay     Game director, ghi/phát Echo, tương tác, AI, UI, âm thanh
Assets/_EchoLab/Editor               Dựng scene, xác minh chức năng, build Windows
Assets/_EchoLab/Scenes/MainMenu      Điểm vào game
Assets/_EchoLab/Scenes/Levels/Level01_TinhThuc  Level 1 hoàn chỉnh
Assets/_EchoLab/Scenes/Levels/Level02_DongDienCuoiCung  Level 2 / trạm điện
Assets/_EchoLab/Scenes/Levels        Level01_Blockout gốc được giữ lại để tham khảo/chỉnh sửa riêng
Assets/_EchoLab/Scenes/Tests         FpsTest gốc
Assets/_EchoLab/Art/Generated        Vật liệu, volume hậu kỳ và dữ liệu NavMesh của bản hoàn chỉnh
Assets/_EchoLab/Art/Shaders          Shader Echo và biển chỉ dẫn có kiểm tra độ sâu
Assets/_EchoLab/Audio/Level01        Âm thanh Level 1, bản phối tiếng hù đã duyệt và thông tin nguồn
Assets/_EchoLab/Audio/Profiles       Hồ sơ âm thanh riêng Level01_TinhThuc và Level02_DongDienCuoiCung
Assets/_EchoLab/Audio/Level02        Âm trạm điện, biến áp, truy đuổi và tiếng sinh vật; xem SOUND_CREDITS.txt
Assets/ThirdParty                   Model/texture và giấy phép ban đầu

CÔNG CỤ TRONG UNITY
ECHO LAB > 01 Generate complete game: tái dựng MainMenu và Levels/Level01_TinhThuc từ code authoring.
Lưu ý: lệnh này thay thế hai scene được tạo và vật liệu trong Art/Generated. Không dùng nếu muốn giữ chỉnh sửa thủ công tại hai scene đó.
Scene đang chỉnh chưa lưu được sao lưu dưới Library/EchoLab/SceneBackups trước khi dựng.
ECHO LAB > 02 Validate scene: kiểm tra tham chiếu, vật liệu, ID và đường NavMesh.
ECHO LAB > 03 Run full gameplay verification: tự lái CharacterController qua bốn vòng và kiểm tra cơ chế.
ECHO LAB > 04 Build Windows game: xuất Builds/Windows/EchoLab.exe.
ECHO LAB > 07 Create Level 02: dựng lại riêng scene Level 2 và NavMesh của trạm điện. Không dùng nếu cần giữ chỉnh sửa tay của Level 2.
ECHO LAB > 08 Verify full Level 02: tự đi qua ba vòng, ghi Echo và giải relay, kiểm tra đường rút, hù, retry và chọn màn.
Kết quả xác minh nằm ở Library/EchoLab/edit-validation.txt và play-validation.txt.

CẬP NHẬT LEVEL 1 — ÂM THANH VÀ HÙ
Scene chơi chính: Assets/_EchoLab/Scenes/Levels/Level01_TinhThuc.unity.
Scene Level01_Blockout.unity là bản map gốc để tham khảo; không đưa vào Build Settings.
MainMenu nạp Level01_TinhThuc. Việc chuyển scene giữ nguyên GUID và các tham chiếu.
Khi phát hiện: hù khoảng 0,72 giây rồi trả điều khiển để chạy trốn. Hồi chiêu 14 giây tránh hù liên tục.
Khi bắt được: hù khoảng 1,35 giây rồi Game Over. Thử lại vẫn giữ các Echo hoàn chỉnh.
Trong màn hù, AI, đồng hồ và Echo cùng dừng; hoạt ảnh và tiếng hù chạy theo thời gian thực.
PlayerJumpscare dùng chung; HorrorAudioProfile tách nhạc/âm thanh và thời lượng cho từng level sau.
Level 1 và Level 2 đã được triển khai. Level 3–10 tiếp tục theo tài liệu thiết kế và kế hoạch của người dùng.
Âm thanh nền và các hiệu ứng ban đầu được tổng hợp bằng Tools/GenerateHorrorAudio.py.
Tiếng hù khi bị bắt dùng bản phối mẫu 4 đã duyệt: L01_CaptureMonsterScreech.wav (NaturesTemper, CC0).
Giữ nguyên bản nghe thử 3,15 giây; một cú hù, phần tiếng gào còn lại tiếp tục qua Game Over.
Nguồn/giấy phép và cách phối nằm trong Audio/Level01/CAPTURE_AUDIO_CREDITS.txt.
ECHO LAB > 06 Verify capture scare audio kiểm tra tín hiệu âm, hù một lần và dọn tiếng khi Retry.
Kết quả kiểm tra tiếng hù mới: Documentation/KIEM_TRA_AM_THANH_BI_BAT.txt.
Sau mỗi chỉnh sửa chỉ kiểm tra trong Unity; chỉ build Windows khi người dùng yêu cầu rõ ràng.

THIẾT KẾ VÀ GIỚI HẠN
Hiện có hai level của chiến dịch ECHO LAB: Tỉnh thức và Dòng điện cuối cùng.
Level 1 có bảy khu liên thông; Level 2 có ba nhánh relay và tuyến thang máy.
Mỗi màn tối đa ba Echo và reset toàn thế giới mỗi vòng. Xem Documentation/LEVEL02_HUONG_DAN.txt cho màn mới.
Tài liệu ý tưởng chưa chốt chi tiết lời thoại, tọa độ, cách kết thúc sớm và độ khó; các phần này đã được cụ thể hóa trong game.
Các bản ghi chỉ tồn tại trong phiên chơi; cài đặt cá nhân tồn tại giữa các phiên.
Mục tiêu bàn phím/chuột, Windows x64. UI có co giãn theo kích thước màn hình.

GIT VÀ TÀI NGUYÊN
Commit cả source asset và .meta. Library, Temp, Logs, UserSettings và Builds đã được .gitignore bỏ qua.
Các thay đổi package MCP có sẵn trước lượt hoàn thiện này được giữ nguyên.
Giữ nguyên giấy phép trong Assets/ThirdParty/HorrorCollection/THIRD_PARTY_NOTICES.txt.
Không phân phối lại các asset bên thứ ba dưới dạng bộ tài nguyên độc lập.

LICENSE
Mã nguồn, scene, thiết kế màn chơi, script sinh âm thanh và tài liệu do dự án ECHO LAB tạo ra được phát hành theo giấy phép MIT (xem file LICENSE).
Giấy phép này KHÔNG áp dụng cho tài nguyên bên thứ ba; mỗi tài nguyên giữ giấy phép riêng ghi bên dưới.

CREDITS
Tác giả dự án: ngoctan2503 (thiết kế, lập trình, dựng màn chơi và âm thanh).
Khởi đầu: bộ khung dự án Unity và bộ điều khiển FPS ban đầu do QuanLV2k5 thực hiện; bạn đã đồng ý cho tác giả tách ra phát triển repository riêng. Cảm ơn bạn.
Phát triển với sự hỗ trợ của Claude (Anthropic) trong lập trình, dựng scene và kiểm thử.
Thiết kế hệ thống giải đố 10 level: tài liệu "ECHO LAB - Thiết kế hệ thống giải đố 10 level.docx" kèm trong repository.

Tài nguyên bên thứ ba (chi tiết trong Assets/ThirdParty/HorrorCollection/THIRD_PARTY_NOTICES.txt):
- Axel Kulomaa, Modular Concrete Interior 3D, CC0. https://axel-kulomaa.itch.io/modular-concrete-interior
- Madduck, Free Modular 3D hospital environment. https://madduck.itch.io/modular-3d-hospital-environment
  Được dùng và chỉnh sửa trong game; KHÔNG được phân phối riêng như tài nguyên.
- bitkiln, PSX Horror FPS Kit Free Sampler (đèn pin và tay). https://bitkiln.itch.io/psx-horror-fps-kit-free-sampler
  Xem FirstPerson/LICENSE.txt; không được phân phối riêng như tài nguyên.
- Quaternius, Animated Human, CC0. https://opengameart.org/content/animated-human-low-poly
- City Building Game Art / HorrorGameMaker.com, 3D Horror Game Monster, CC0. https://opengameart.org/content/3d-horror-game-monster
- codeinfernogames, 3d Keycard, CC0. https://opengameart.org/content/3d-keycard
- nisu, Scifi Generator, CC0. https://opengameart.org/content/scifi-generator
- a52 / rubberduck / Yughues, PBR Industrial Asset Pack. https://opengameart.org/content/pbr-industrial-asset-pack
- Adobe Mixamo (nhân vật Remy và chuyển động), theo điều khoản Mixamo. https://www.mixamo.com/ (xem Assets/_EchoLab/Art/CharacterUpgrade/ASSET_SOURCES.txt)
- NaturesTemper, High Quality Monster Screech, CC0 1.0. https://freesound.org/people/NaturesTemper/sounds/518297/
- Blender 4.5 LTS và mcp-for-blender (ahujasid), công cụ dựng mô hình. https://github.com/ahujasid/mcp-for-blender
Âm nền, căng thẳng, truy đuổi và hiệu ứng khác do dự án tự tổng hợp bằng Python/NumPy (thư mục Tools).

Lưu ý khi công khai repository: tài nguyên Madduck và bitkiln không được phân phối riêng, nên cân nhắc giữ repository ở chế độ private hoặc loại các tài nguyên đó trước khi public.
