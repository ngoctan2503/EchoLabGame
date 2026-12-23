namespace EchoLab.Gameplay
{
    /// <summary>Scene names and paths shared by runtime navigation and editor build tools.</summary>
    public static class EchoSceneCatalog
    {
        public const string Level01 = "Level01_TinhThuc";
        public const string Level01Path = "Assets/_EchoLab/Scenes/Levels/Level01_TinhThuc.unity";
        public const string Level02 = "Level02_DongDienCuoiCung";
        public const string Level02Path = "Assets/_EchoLab/Scenes/Levels/Level02_DongDienCuoiCung.unity";
        public const string Level03 = "Level03_TiengGoiTrongBongToi";
        public const string Level03Path = "Assets/_EchoLab/Scenes/Levels/Level03_TiengGoiTrongBongToi.unity";
        public const string Level04 = "Level04_BuongCachLy";
        public const string Level04Path = "Assets/_EchoLab/Scenes/Levels/Level04_BuongCachLy.unity";
        public const string Level05 = "Level05_NhungConSoBiCheGiau";
        public const string Level05Path = "Assets/_EchoLab/Scenes/Levels/Level05_NhungConSoBiCheGiau.unity";
        public static readonly string[] LevelPaths =
        {
            Level01Path, Level02Path, Level03Path, Level04Path, Level05Path
        };

        public static string SceneName(int level)
        {
            if (level < 1 || level > LevelPaths.Length) throw new System.ArgumentOutOfRangeException(nameof(level));
            return System.IO.Path.GetFileNameWithoutExtension(LevelPaths[level - 1]);
        }
    }
}
