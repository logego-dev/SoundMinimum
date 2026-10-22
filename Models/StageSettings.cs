namespace SoundMinimum.Models;

public class StageSettings
{
    public bool ScreenEnabled { get; set; } = true;
    public bool TopMost { get; set; } = true;
    public int ScreenIndex { get; set; } = 1; // 1 = Second screen if available
    public int SplitterPosition { get; set; } = 0; // 0 = default ratio

    // Default slide/background setting (displayed instead of black screen)
    public string DefaultSlidePath { get; set; } = "";

    // Active media state
    public int ActiveMediaIndex { get; set; } = -1;
    public string ActiveFilePath { get; set; } = "";
    public int ActiveSlideIndex { get; set; } = 0;
    public bool IsBlackout { get; set; } = false;
    public int TransitionDurationMs { get; set; } = 150;

    // Unified media items queue (VID, IMG, PDF, PPT)
    public List<StageMediaItem> MediaItems { get; set; } = new();

    // Legacy fields for backwards-compatibility migration
    public string ActiveTab { get; set; } = "";
    public string ActiveImagePath { get; set; } = "";
    public string ActivePptxPath { get; set; } = "";
    public string ActiveBgVideoPath { get; set; } = "";
    public List<string> SavedImages { get; set; } = new();
    public List<string> SavedPresentations { get; set; } = new();
    public List<string> SavedBgVideos { get; set; } = new();
}
