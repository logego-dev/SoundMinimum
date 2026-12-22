using System.IO;

namespace SoundMinimum.Models;

public class PlaylistItem
{
    private bool? _isVideo;

    public string FilePath { get; set; } = "";
    public string OriginalFilePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public double Volume { get; set; } = 1.0; // Default 100%, range 0.25..2.0
    public bool Loop { get; set; }
    public bool Crossfade { get; set; } = true;
    public double FadeDuration { get; set; } = 2.0;
    public double TrimStartSeconds { get; set; } = 0.0;
    public double? TrimEndSeconds { get; set; } = null;
    public bool AudioOnly { get; set; } = false;

    public bool HasTrim => TrimStartSeconds > 0.01 || TrimEndSeconds.HasValue;

    [Newtonsoft.Json.JsonIgnore]
    public bool PlayAsVideo => IsVideo && !AudioOnly;

    public bool IsVideo
    {
        get => _isVideo ?? IsVideoFile(FilePath);
        set => _isVideo = value;
    }

    public static bool IsVideoFile(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".mp4" or ".wmv" or ".avi" or ".mkv" or ".mov" or ".m4v" or ".webm";
    }
}
