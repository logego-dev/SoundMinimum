using System.IO;

namespace SoundMinimum.Models;

public class PlaylistItem
{
    private bool? _isVideo;

    public string FilePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public double Volume { get; set; } = 0.8;
    public bool Loop { get; set; }
    public bool Crossfade { get; set; } = true;
    public double FadeDuration { get; set; } = 2.0;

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
