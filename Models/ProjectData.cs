namespace SoundMinimum.Models;

public class ProjectData
{
    public int Version { get; set; } = 3;
    public string Name { get; set; } = "Новый проект";
    public double GlobalVolume { get; set; } = 1.0;
    public bool AutoPlay { get; set; } = true;
    public List<PlaylistItem> Tracks { get; set; } = new();
}
