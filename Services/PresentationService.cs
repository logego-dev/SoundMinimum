using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace SoundMinimum.Services;

public class PresentationService : IDisposable
{
    private readonly List<string> _slidePaths = new();
    private readonly Dictionary<int, Image> _thumbnailCache = new();
    private int _currentSlideIndex = 0;
    private string _currentFilePath = "";
    private string? _tempDir;

    public string CurrentFilePath => _currentFilePath;
    public int SlideCount => _slidePaths.Count;
    public IReadOnlyList<string> SlidePaths => _slidePaths;

    public int CurrentSlideIndex
    {
        get => _currentSlideIndex;
        set
        {
            if (_slidePaths.Count == 0) _currentSlideIndex = 0;
            else _currentSlideIndex = Math.Clamp(value, 0, _slidePaths.Count - 1);
            OnSlideChanged?.Invoke(_currentSlideIndex);
        }
    }

    public string? CurrentSlidePath =>
        _currentSlideIndex >= 0 && _currentSlideIndex < _slidePaths.Count
            ? _slidePaths[_currentSlideIndex]
            : null;

    public event Action<int>? OnSlideChanged;
    public event Action? OnPresentationLoaded;

    public bool NextSlide()
    {
        if (_currentSlideIndex < _slidePaths.Count - 1)
        {
            CurrentSlideIndex++;
            return true;
        }
        return false;
    }

    public bool PrevSlide()
    {
        if (_currentSlideIndex > 0)
        {
            CurrentSlideIndex--;
            return true;
        }
        return false;
    }

    public Image? GetThumbnail(int index, int w = 120, int h = 70)
    {
        if (index < 0 || index >= _slidePaths.Count) return null;
        if (_thumbnailCache.TryGetValue(index, out var cached)) return cached;

        var path = _slidePaths[index];
        if (!File.Exists(path)) return null;

        try
        {
            using var fs = File.OpenRead(path);
            using var orig = Image.FromStream(fs);
            var thumb = new Bitmap(w, h);
            using (var g = Graphics.FromImage(thumb))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Black);
                float scale = Math.Min((float)w / orig.Width, (float)h / orig.Height);
                int dw = (int)(orig.Width * scale);
                int dh = (int)(orig.Height * scale);
                int dx = (w - dw) / 2;
                int dy = (h - dh) / 2;
                g.DrawImage(orig, dx, dy, dw, dh);
            }
            _thumbnailCache[index] = thumb;
            return thumb;
        }
        catch
        {
            return null;
        }
    }

    public bool LoadPresentation(string filePath)
    {
        if (!File.Exists(filePath)) return false;

        _currentFilePath = filePath;
        ClearCache();
        _slidePaths.Clear();
        _currentSlideIndex = 0;

        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp")
        {
            _slidePaths.Add(filePath);
            OnPresentationLoaded?.Invoke();
            return true;
        }

        CleanupTemp();
        _tempDir = Path.Combine(Path.GetTempPath(), "SoundMinimum_PPT_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);

        bool success = false;

        // Try PowerPoint COM if installed
        try
        {
            var pptType = Type.GetTypeFromProgID("PowerPoint.Application");
            if (pptType != null)
            {
                dynamic ppt = Activator.CreateInstance(pptType)!;
                try
                {
                    dynamic pres = ppt.Presentations.Open(filePath, 1, 0, 0); // ReadOnly, Untitled, WithWindow=false
                    pres.Export(_tempDir, "PNG", 1920, 1080);
                    pres.Close();
                    success = true;
                }
                finally
                {
                    try { ppt.Quit(); } catch { }
                }
            }
        }
        catch { }

        // Try LibreOffice CLI if PowerPoint not available or failed
        if (!success)
        {
            var soffice = FindLibreOffice();
            if (!string.IsNullOrEmpty(soffice))
            {
                try
                {
                    var cmd = ext == ".pdf"
                        ? $"--headless --convert-to png \"{filePath}\" --outdir \"{_tempDir}\""
                        : $"--headless --convert-to html \"{filePath}\" --outdir \"{_tempDir}\"";

                    var psi = new ProcessStartInfo(soffice, cmd)
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using var proc = Process.Start(psi);
                    proc?.WaitForExit(30000);
                    success = Directory.GetFiles(_tempDir, "*.png").Length > 0
                           || Directory.GetFiles(_tempDir, "*.jpg").Length > 0;

                    if (!success && ext == ".pdf")
                    {
                        var psi2 = new ProcessStartInfo(soffice, $"--headless --convert-to html \"{filePath}\" --outdir \"{_tempDir}\"")
                        {
                            CreateNoWindow = true,
                            UseShellExecute = false
                        };
                        using var proc2 = Process.Start(psi2);
                        proc2?.WaitForExit(30000);
                        success = Directory.GetFiles(_tempDir, "*.png").Length > 0
                               || Directory.GetFiles(_tempDir, "*.jpg").Length > 0;
                    }
                }
                catch { }
            }
        }

        // Fallback: extract images from PPTX archive (ppt/media/)
        if (!success && ext is ".pptx")
        {
            try
            {
                using var zip = ZipFile.OpenRead(filePath);
                int count = 0;
                foreach (var entry in zip.Entries)
                {
                    if (entry.FullName.StartsWith("ppt/media/", StringComparison.OrdinalIgnoreCase) &&
                        (entry.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                         entry.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                         entry.Name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)))
                    {
                        var dest = Path.Combine(_tempDir, $"extracted_{count:D3}_{entry.Name}");
                        entry.ExtractToFile(dest, true);
                        count++;
                    }
                }
                if (count > 0) success = true;
            }
            catch { }
        }

        // Collect all images in temp directory
        if (Directory.Exists(_tempDir))
        {
            var images = Directory.GetFiles(_tempDir, "*.*")
                .Where(f =>
                {
                    var e = Path.GetExtension(f).ToLowerInvariant();
                    return e is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp";
                })
                .OrderBy(f => NaturalSortKey(Path.GetFileName(f)))
                .ToList();

            _slidePaths.AddRange(images);
        }

        OnPresentationLoaded?.Invoke();
        return _slidePaths.Count > 0;
    }

    public static void LaunchExternalSlideShow(string filePath)
    {
        if (!File.Exists(filePath)) return;
        var soffice = FindLibreOffice();
        if (!string.IsNullOrEmpty(soffice))
        {
            try
            {
                Process.Start(new ProcessStartInfo(soffice, $"--show \"{filePath}\"") { UseShellExecute = true });
                return;
            }
            catch { }
        }

        try
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
        catch { }
    }

    private static string? FindLibreOffice()
    {
        var candidates = new[]
        {
            @"C:\Program Files\LibreOffice\program\soffice.exe",
            @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c)) return c;
        }
        return null;
    }

    private static string NaturalSortKey(string s)
    {
        return Regex.Replace(s, @"\d+", m => m.Value.PadLeft(10, '0'));
    }

    private void ClearCache()
    {
        foreach (var img in _thumbnailCache.Values)
        {
            try { img.Dispose(); } catch { }
        }
        _thumbnailCache.Clear();
    }

    private void CleanupTemp()
    {
        ClearCache();
        if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, true); } catch { }
            _tempDir = null;
        }
    }

    public void Dispose()
    {
        CleanupTemp();
    }
}
