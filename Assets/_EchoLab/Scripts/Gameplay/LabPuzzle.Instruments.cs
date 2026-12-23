using UnityEngine;

namespace EchoLab.Gameplay
{
    public sealed partial class LabPuzzle
    {
        public string[] supplies;
        public TextMesh[] readouts;
        private readonly bool[] collected = new bool[3];
        private readonly int[] settings = new int[2];
        private int sequence;
        private bool scanning;
        private int channel = 40;
        private float nextChannel;

        private void ScanRadio()
        {
            if (!scanning || Time.time < nextChannel) return;
            channel = channel == 49 ? 40 : channel + 1;
            nextChannel = Time.time + .7f;
            readouts[1].text = channel.ToString();
        }

        private void UseRadio(int button)
        {
            if (button == 0)
            {
                scanning = true;
                nextChannel = Time.time + .7f;
                readouts[0].text = "ĐANG DÒ";
                readouts[2].text = "GHI";
            }
            else if (button == 1)
            {
                scanning = false;
                readouts[0].text = "ĐÃ GIỮ";
            }
            else if (scanning)
                game.HUD.Notify("SÓNG CHƯA ỔN ĐỊNH", "Giữ kênh trước khi ghi băng.");
            else if (channel == 47) CompleteInstrument();
            else
            {
                readouts[2].text = "NHIỄU";
                game.HUD.Notify("NHIỄU", "Kênh " + channel + " không có bản tin. Có thể dò tiếp.");
            }
        }

        public string SupplySummary
        {
            get
            {
                string list = "";
                for (int i = 0; i < supplies.Length; i++)
                    if (collected[i]) list += (list.Length > 0 ? "  /  " : "") + supplies[i];
                return list == "" ? "Chưa mang theo vật phẩm." : list;
            }
        }

        private void Collect(LabDevice device)
        {
            collected[device.index] = true;
            device.gameObject.SetActive(false);
            game.HUD.Notify("ĐÃ NHẶT", supplies[device.index]);
            if (level == 2) lockStatus.text = "CÓ NGUỒN";
            if (level == 5) readouts[device.index].text = "SẴN SÀNG";
        }

        private string InstrumentPrompt(int i)
        {
            if (HasItem) return "Đã hoàn tất";
            if (level == 3) return i == 0 ? "E   /   Dò sóng" : i == 1 ? "E   /   Giữ kênh" : "E   /   Ghi băng";
            if (level == 4) return i == 2 ? "E   /   Kiểm tra áp suất" : "E   /   Điều chỉnh van";
            return "E   /   Xác thực " + supplies[i];
        }

        private void Adjust(int i)
        {
            if (HasItem) return;
            if (level == 5) { Authenticate(i); return; }

            for (int j = 0; j < supplies.Length; j++)
                if (!collected[j]) { game.HUD.Notify("THIẾU VẬT TƯ", supplies[j]); return; }

            if (level == 3) { UseRadio(i); return; }
            if (i != 2)
            {
                const int limit = 6;
                settings[i] = (settings[i] + 1) % limit;
                readouts[i].text = settings[i] + " bar";
                readouts[2].text = "TỔNG " + (settings[0] + settings[1]);
                return;
            }
            // Màn 4 phải đạt cả tổng và chênh áp.
            bool correct = settings[0] + settings[1] == 7 && settings[0] - settings[1] == 3;
            if (correct) CompleteInstrument();
            else
            {
                readouts[2].text = "LỆCH ÁP";
                game.HUD.Notify(readouts[2].text, "Các núm chỉnh vẫn giữ nguyên vị trí.");
            }
        }

        private void Authenticate(int i)
        {
            if (!collected[i]) { game.HUD.Notify("THIẾU THẺ", supplies[i]); return; }
            if (answer[sequence] != 'A' + i)
            {
                sequence = 0;
                for (int j = 0; j < 3; j++) readouts[j].text = collected[j] ? "SẴN SÀNG" : "THIẾU THẺ";
                game.HUD.Notify("SAI TRÌNH TỰ", "Ba trạm đã đặt lại. Bạn vẫn giữ các thẻ.");
                return;
            }
            readouts[i].text = "ĐÃ XÁC THỰC";
            sequence++;
            if (sequence == 3) CompleteInstrument();
            else game.HUD.Notify("XÁC THỰC", sequence + " / 3 trạm");
        }

        private void CompleteInstrument()
        {
            HasItem = Unlocked = true;
            foreach (var screen in readouts) screen.text = "HOÀN TẤT";
            consoleStatus.text = "SẴN SÀNG";
            game.HUD.Notify("ĐÃ NHẬN", item);
            EchoAudio.Instance.PlayUI(SoundCue.Success);
        }
    }
}
