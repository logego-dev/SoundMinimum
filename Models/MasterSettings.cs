namespace SoundMinimum.Models;

public class MasterSettings
{
    public int Version { get; set; } = 3;
    public string Language { get; set; } = "ru";
    public bool ShowTooltips { get; set; } = true;
    public string TooltipLanguage { get; set; } = "auto"; // "auto", "ru", "en"
    public List<string> OutputDevices { get; set; } = new();
    public WindowSettings Window { get; set; } = new();
    public string LastProject { get; set; } = "";
    public List<RecentProjectEntry> RecentProjects { get; set; } = new();
    public List<FavoriteItem> Favorites { get; set; } = new();
    public List<StageMediaItem> StageFavorites { get; set; } = new();
    public BackgroundMusicData BackgroundMusic { get; set; } = new();
    public DefaultSettings Defaults { get; set; } = new();
    public AutoSaveSettings AutoSave { get; set; } = new();
    public StageSettings Stage { get; set; } = new();
    public double UiScale { get; set; } = 1.0;
    public int ActiveProfileId { get; set; } = 1;
    public List<ProfileEntry> Profiles { get; set; } = new();
    public bool ConfirmExitOnAir { get; set; } = true;
    public bool SoftStopFadeEnabled { get; set; } = true;
    public int SoftStopFadeMs { get; set; } = 400;
}

public class ProfileEntry
{
    public int Id { get; set; } = 1;
    public string Name { get; set; } = "Профиль 1";
    public List<PlaylistItem> Tracks { get; set; } = new();
    public List<StageMediaItem> StageMedia { get; set; } = new();
    public string DefaultSlidePath { get; set; } = "";
    public BackgroundMusicData BackgroundMusic { get; set; } = new();
    public bool AutoPlay { get; set; } = true;
}

public class WindowSettings
{
    public int X { get; set; } = 100;
    public int Y { get; set; } = 100;
    public int Width { get; set; } = 1140;
    public int Height { get; set; } = 740;
}

public class RecentProjectEntry
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime LastOpened { get; set; }
}

public class FavoriteItem
{
    public string FilePath { get; set; } = "";
    public string OriginalFilePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

public class DefaultSettings
{
    public double Volume { get; set; } = 1.0; // Default 100%
    public double FadeDuration { get; set; } = 2.5;
}

public class AutoSaveSettings
{
    public bool Enabled { get; set; } = true;
    public int BackupCount { get; set; } = 20;
    public bool SaveOnAction { get; set; } = true;
}
