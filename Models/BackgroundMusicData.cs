namespace SoundMinimum.Models;

public class BackgroundMusicData
{
    public string Behavior { get; set; } = "soundsPauseMusic";
    public double Volume { get; set; } = 0.5;
    public List<BgTrackItem> Tracks { get; set; } = new();
}

public class BgTrackItem
{
    public string FilePath { get; set; } = "";
    public string OriginalFilePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public double Volume { get; set; } = 1.0; // 25%..200%
    public double TrimStartSeconds { get; set; } = 0.0;
    public double? TrimEndSeconds { get; set; } = null;

    public bool HasTrim => TrimStartSeconds > 0.01 || TrimEndSeconds.HasValue;
}
