using System.IO;

namespace SoundMinimum.Models;

public enum StageMediaType
{
    Image,
    Video,
    Pdf,
    Presentation
}

public class StageMediaItem
{
    public string FilePath { get; set; } = "";
    public string OriginalFilePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public StageMediaType Type { get; set; } = StageMediaType.Image;
    public bool Loop { get; set; } = true; // Auto-loop toggle for video
    public int CurrentSlide { get; set; } = 0;
    public int SlideCount { get; set; } = 1;
    public double TrimStartSeconds { get; set; } = 0.0;
    public double? TrimEndSeconds { get; set; } = null;

    public bool HasTrim => TrimStartSeconds > 0.01 || TrimEndSeconds.HasValue;

    public string TypeBadge => Type switch
    {
        StageMediaType.Video => "VID",
        StageMediaType.Image => "IMG",
        StageMediaType.Pdf => "PDF",
        StageMediaType.Presentation => "PPT",
        _ => "MED"
    };

    public static StageMediaType DetectType(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".mp4" or ".wmv" or ".avi" or ".mkv" or ".mov" or ".webm" or ".m4v")
            return StageMediaType.Video;
        if (ext is ".pptx" or ".ppt" or ".odp")
            return StageMediaType.Presentation;
        if (ext is ".pdf")
            return StageMediaType.Pdf;
        return StageMediaType.Image;
    }
}
