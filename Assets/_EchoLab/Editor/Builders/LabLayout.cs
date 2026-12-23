using EchoLab.Gameplay;
using UnityEngine;

namespace EchoLab.Editor
{
    // Cột giữa và bốn cánh. Các số 5–8 là bốn phòng góc có thể nối thêm.
    // 5  1  6
    // 4  0  2
    // 8  3  7
    internal sealed class LabLayout
    {
        public int first, second, vault, release, exit, nest;
        public int[] pads;
        public int speaker = -1, inlet = -1, outlet = -1;
        private LabPuzzle lab;
        private static Vector2Int Link(int a, int b) => new Vector2Int(a, b);

        public LabLayout(LabPuzzle puzzle, int number)
        {
            lab = puzzle;
            lab.level = number;
            lab.supplies = number switch
            {
                2 => new[]{"Tay gạt"},
                3 => new[]{"Cuộn băng trắng"},
                4 => new[]{"Màng lọc", "Ống áp lực"},
                5 => new[]{"Thẻ 17","Thẻ 42","Thẻ 09"},
                _ => new string[0]
            };
            lab.rooms = new[] {
                new Vector2Int(0,0), new Vector2Int(0,16), new Vector2Int(16,0),
                new Vector2Int(0,-16), new Vector2Int(-16,0), new Vector2Int(-16,16),
                new Vector2Int(16,16), new Vector2Int(16,-16), new Vector2Int(-16,-16)
            };
            switch (number)
            {
                case 1:
                    Story("Tỉnh thức", "02:17. Vỡ buồng thử. Tôi tỉnh dậy một mình trong khu y tế. Mỗi lần đồng hồ quay lại, tôi vẫn thấy bóng mình đi trong phòng bên cạnh.\n\nCửa thoát cần hai người. Có lẽ tôi vẫn còn cơ hội.", "Thẻ ECHO");
                    Clues("Ca trực bắt đầu bằng việc đo nhiệt độ. Nhịp tim luôn được đo sau cùng.",
                        "Hồ sơ bệnh nhân 07 • Đo đủ ba chỉ số theo thứ tự của ca trực.", "NHỊP|NHIỆT|OXY", "BCA");
                    Rooms("Tiếp nhận|Phòng khám|Khử khuẩn|Phòng trực|Kho thuốc|Lấy mẫu|||Hồi sức",
                        Link(0,1),Link(0,2),Link(0,3),Link(0,4),Link(1,5),Link(5,4),Link(4,8),Link(8,3));
                    first=1; second=3; vault=4; pads=new[]{5}; release=8; exit=2; nest=1;
                    break;
                case 2:
                    Story("Dòng điện cuối cùng", "Hai tiếp điểm của lưới điện đã tách rời. Đằng sau vách máy, có thứ gì đang cào vào kim loại.", "Cầu chì");
                    Clues("Thang hàng • Dòng định mức 11 A. Vượt hoặc thiếu đều làm ngắt mạch.",
                        "Biên bản bảo trì • Tay gạt được cất trong tủ đồ tại Kho phụ. Hai khe còn dùng được.", "5 A|3 A|8 A", "BC");
                    Rooms("Trạm điện|Thang hàng|Biến áp|Kho phụ|Điều độ||Máy phát|Tủ điện|Cầu dao",
                        Link(0,1),Link(0,3),Link(0,4),Link(1,6),Link(6,2),Link(2,7),Link(7,3),Link(3,8),Link(8,4));
                    first=2; second=4; vault=7; pads=new[]{6,8}; release=3; exit=1; nest=4;
                    break;
                case 3:
                    Story("Tiếng gọi trong bóng tối", "Loa nội bộ vẫn phát giọng người trực đêm đã mất. Bộ nhận tín hiệu bên kia khu lưu trữ chỉ hoạt động trong chốc lát.", "Băng từ");
                    Clues("Sóng gốc ở kênh 40. Bản tin phát cao hơn bảy kênh. Cuộn băng trắng cuối cùng nằm ở Cách âm.",
                        "Máy quét đổi kênh liên tục. Giữ sóng ổn định trước khi ghi. Bộ nhận bắt được xung do Echo phát lại trong 7 giây.");
                    Rooms("Tổng đài|Phòng thu|Cảm biến|Bảo vệ|Kho băng|Cách âm|Lọc sóng|Bản ghi|",
                        Link(0,2),Link(0,4),Link(0,1),Link(4,5),Link(5,1),Link(1,6),Link(6,2),Link(2,7),Link(7,3));
                    first=5; second=7; vault=1; pads=new int[0]; speaker=4; release=2; exit=3; nest=6;
                    break;
                case 4:
                    Story("Buồng cách ly", "Áp suất bên trong buồng đã tụt. Mùi thuốc sát khuẩn vẫn rỉ qua lớp kính nứt.", "Bộ lọc");
                    Clues("Máy ghép lọc ở Kiểm định cần tổng 7 bar. Nhánh trái cao hơn phải 3 bar. Vật tư đã chuyển về hai cánh Bắc và Đông.",
                        "Áp kế • Giữ kín buồng suốt lúc nạp. Áp đầu vào mất sau 14 giây nếu van lọc chưa tiếp nhận.");
                    Rooms("Cách ly|Van nạp|Khí sạch|Xử lý|Cửa áp|Buồng kín||Phòng lọc|Kiểm định",
                        Link(0,1),Link(0,2),Link(0,3),Link(1,5),Link(5,4),Link(4,8),Link(8,3),Link(3,7),Link(7,2));
                    first=2; second=3; vault=8; pads=new[]{5}; inlet=1; outlet=7; release=2; exit=4; nest=8;
                    break;
                default:
                    Story("Những con số bị che giấu", "Tôi tìm thấy tên mình trong danh sách thử nghiệm. Không có ai trực đêm cả. Tất cả những người tôi nghe thấy đều là tôi.", "Khóa lõi");
                    Clues("Ba thẻ của ca trực nằm ở Kho lạnh, Đối chiếu và Máy chủ. Trạm 17 đứng giữa. Trạm 42 phải chạy trước 09.",
                        "Trạm đọc thẻ nằm ở Lưu trữ, Xác thực và Dữ liệu. Lõi cần hai tiếp điểm A, B cùng xung Echo kéo dài 18 giây.", "17|42|09", "BAC");
                    Rooms("Lõi ECHO|Lối thoát|Dữ liệu|Xác thực|Lưu trữ|Kho lạnh|Đối chiếu|Điều khiển|Máy chủ",
                        Link(0,2),Link(0,4),Link(0,3),Link(1,5),Link(5,4),Link(4,8),Link(8,3),Link(3,7),Link(7,2),Link(2,6),Link(6,1));
                    first=5; second=6; vault=3; pads=new[]{8,6}; speaker=4; release=7; exit=1; nest=8;
                    break;
            }
        }

        private void Story(string title, string story, string item)
        {
            lab.title = title;
            lab.story = story;
            lab.item = item;
        }

        private void Clues(string a, string b, string labels = "", string answer = "")
        {
            lab.notes = new[]{a,b};
            lab.buttons = labels.Length == 0 ? System.Array.Empty<string>() : labels.Split('|');
            lab.answer = answer;
        }

        private void Rooms(string names, params Vector2Int[] links)
        {
            lab.roomNames = names.Split('|');
            lab.links = links;
        }
    }
}
