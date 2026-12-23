ECHO LAB  /  BẢN DEMO 5 MÀN
Unity 6000.3.25f1 • URP • Input System • AI Navigation • Windows x64

CHẠY GAME
Mở Assets/_EchoLab/Scenes/Levels/Level01_TinhThuc.unity và bấm Play.
Bản Windows trong Builds/Windows/EchoLab.exe cho chọn độ khó trước khi vào màn 1. Chép cả thư mục Windows nếu chuyển máy.
Cài Git để Unity Package Manager tải gói Unity MCP khai báo trong Packages/manifest.json.
Nếu clone mới, dùng ECHO LAB > 04 • Build Windows game để tạo bản Windows.

Esc cho phép đổi độ khó mà vẫn giữ tiến trình. Sổ tay mở một lần lúc bắt đầu phiên. H mở lại sổ, M xem sơ đồ, Esc tạm dừng hoặc chọn màn để demo.
Chọn màn sẽ bắt đầu lại màn đã chọn. Tiến trình chỉ tồn tại trong phiên chơi.
Xem HUONG_DAN_CHOI.txt để biết các phím. Xem TAI_LIEU_KY_THUAT.txt để tìm script và cách chạy kiểm thử.

CẤU TRÚC
Mỗi màn có một cảnh duy nhất gồm sảnh, các phòng và hành lang vòng. Ở màn 2 đến 5, phiếu chỉ cung cấp manh mối. Hãy tìm đồ trong tủ viền vàng và nấp trong tủ viền xanh.
01  Tỉnh thức                         Khu y tế
02  Dòng điện cuối cùng               Trạm điện
03  Tiếng gọi trong bóng tối          Khu thu âm
04  Buồng cách ly                     Hệ thống lọc khí
05  Những con số bị che giấu          Lõi ECHO và lối thoát

Từ màn 3, sinh vật tuần tra ngay khi vào màn. Đồng hồ 90 giây chỉ bắt đầu khi lắp linh kiện vào máy ECHO.
Bản Windows dùng đúng 5 scene trong EchoSceneCatalog.LevelPaths. Để kiểm thử, chọn ECHO LAB > Tests > Play five routes và xem Logs/FiveRoutes.txt.

GIT VÀ TÀI NGUYÊN
Commit cả source asset và .meta. Library, Temp, Logs, UserSettings và Builds đã được .gitignore bỏ qua.
Giữ nguyên giấy phép trong Assets/ThirdParty/HorrorCollection/THIRD_PARTY_NOTICES.txt.
Không phân phối lại các asset bên thứ ba dưới dạng bộ tài nguyên độc lập.

LICENSE
Mã nguồn, scene, thiết kế màn chơi, script sinh âm thanh và tài liệu do dự án ECHO LAB tạo ra được phát hành theo giấy phép MIT (xem file LICENSE).
Giấy phép này KHÔNG áp dụng cho tài nguyên bên thứ ba; mỗi tài nguyên giữ giấy phép riêng ghi bên dưới.

CREDITS
Tác giả dự án: ngoctan2503 (thiết kế, lập trình, dựng màn chơi và âm thanh).
Khởi đầu: bộ khung dự án Unity và bộ điều khiển FPS ban đầu do QuanLV2k5 thực hiện; bạn đã đồng ý cho tác giả tách ra phát triển repository riêng. Cảm ơn bạn.
Phát triển với sự hỗ trợ của Claude (Anthropic) trong lập trình, dựng scene và kiểm thử.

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
