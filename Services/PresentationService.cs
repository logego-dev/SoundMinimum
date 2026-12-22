using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using PDFtoImage;

namespace SoundMinimum.Services;

public class PresentationService : IDisposable
{
    private readonly MediaCacheService? _cache;
    private readonly List<string> _slidePaths = new();
    private readonly Dictionary<int, Image> _thumbnailCache = new();
    private readonly object _thumbLock = new();
    private int _currentSlideIndex = 0;
    private string _currentFilePath = "";
    private bool _isLoading;

    public string CurrentFilePath => _currentFilePath;
    public int SlideCount => _slidePaths.Count;
    public IReadOnlyList<string> SlidePaths => _slidePaths;
    public bool IsLoading => _isLoading;
    public string? LastError { get; private set; }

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

    public PresentationService(MediaCacheService? cache = null)
    {
        _cache = cache;
    }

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

    public Image? GetThumbnail(int index, int w = 160, int h = 90)
    {
        if (index < 0 || index >= _slidePaths.Count) return null;

        lock (_thumbLock)
        {
            if (_thumbnailCache.TryGetValue(index, out var cached))
                return cached;
        }

        var path = _slidePaths[index];
        if (!File.Exists(path)) return null;

        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var orig = Image.FromStream(fs);
            var thumb = new Bitmap(w, h);
            using (var g = Graphics.FromImage(thumb))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Black);
                float scale = Math.Min((float)w / orig.Width, (float)h / orig.Height);
                int dw = Math.Max(1, (int)(orig.Width * scale));
                int dh = Math.Max(1, (int)(orig.Height * scale));
                int dx = (w - dw) / 2;
                int dy = (h - dh) / 2;
                g.DrawImage(orig, dx, dy, dw, dh);
            }
            lock (_thumbLock)
            {
                if (_thumbnailCache.TryGetValue(index, out var existing))
                {
                    thumb.Dispose();
                    return existing;
                }
                _thumbnailCache[index] = thumb;
            }
            return thumb;
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> LoadPresentationAsync(string filePath, CancellationToken ct = default)
    {
        var resolved = _cache != null ? _cache.ResolvePath(filePath) : filePath;
        if (!File.Exists(resolved))
        {
            LastError = "File not found";
            return false;
        }

        _isLoading = true;
        LastError = null;
        _currentFilePath = resolved;
        ClearCache();
        _slidePaths.Clear();
        _currentSlideIndex = 0;

        try
        {
            var ext = Path.GetExtension(resolved).ToLowerInvariant();
            if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp")
            {
                _slidePaths.Add(resolved);
                OnPresentationLoaded?.Invoke();
                return true;
            }

            var slideDir = _cache != null
                ? _cache.GetSlideCacheDir(resolved)
                : Path.Combine(Path.GetTempPath(), "SoundMinimum_Slides_" + Path.GetFileNameWithoutExtension(resolved));

            Directory.CreateDirectory(slideDir);

            // Check persistent slide cache first (require v2 aspect-ratio marker so old squashed caches auto-rebuild)
            var cacheMarker = Path.Combine(slideDir, ".render_v2");
            var existingSlides = CollectSlideImages(slideDir);
            if (existingSlides.Count > 0 && File.Exists(cacheMarker))
            {
                _slidePaths.AddRange(existingSlides);
                OnPresentationLoaded?.Invoke();
                return true;
            }
            if (existingSlides.Count > 0 && !File.Exists(cacheMarker))
            {
                foreach (var old in existingSlides)
                    try { File.Delete(old); } catch { }
            }

            bool rendered = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();

                if (ext == ".pdf")
                {
                    return RenderPdfToPngs(resolved, slideDir, ct);
                }

                // For PPTX / PPT / ODP:
                // 1. Prefer LibreOffice --convert-to pdf -> then native PDFtoImage render
                var soffice = FindLibreOffice();
                if (!string.IsNullOrEmpty(soffice))
                {
                    var tmpPdfDir = Path.Combine(Path.GetTempPath(), "SM_LO_" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(tmpPdfDir);
                    try
                    {
                        var psi = new ProcessStartInfo(soffice, $"--headless --convert-to pdf \"{resolved}\" --outdir \"{tmpPdfDir}\"")
                        {
                            CreateNoWindow = true,
                            UseShellExecute = false
                        };
                        using var proc = Process.Start(psi);
                        proc?.WaitForExit(60000);
                        var pdfFile = Directory.GetFiles(tmpPdfDir, "*.pdf").FirstOrDefault();
                        if (!string.IsNullOrEmpty(pdfFile) && File.Exists(pdfFile))
                        {
                            if (RenderPdfToPngs(pdfFile, slideDir, ct))
                                return true;
                        }
                    }
                    catch { }
                    finally
                    {
                        try { Directory.Delete(tmpPdfDir, true); } catch { }
                    }
                }

                // 2. Try Microsoft PowerPoint COM safely (NEVER kill user's already-running PowerPoint)
                if (ExportViaPowerPointCom(resolved, slideDir))
                {
                    return CollectSlideImages(slideDir).Count > 0;
                }

                return false;
            }, ct);

            var slides = CollectSlideImages(slideDir);
            _slidePaths.AddRange(slides);

            if (rendered && _slidePaths.Count > 0)
            {
                try { File.WriteAllText(cacheMarker, "v2"); } catch { }
            }
            else if (!rendered || _slidePaths.Count == 0)
            {
                LastError = Loc.Get("Stage_SlidesFailed");
            }

            OnPresentationLoaded?.Invoke();
            return _slidePaths.Count > 0;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            OnPresentationLoaded?.Invoke();
            return false;
        }
        finally
        {
            _isLoading = false;
        }
    }

    public bool LoadPresentation(string filePath)
    {
        return LoadPresentationAsync(filePath).GetAwaiter().GetResult();
    }

    private static bool RenderPdfToPngs(string pdfPath, string outputDir, CancellationToken ct)
    {
        try
        {
            var pdfBytes = File.ReadAllBytes(pdfPath);
            int pageCount = Conversion.GetPageCount(pdfBytes);
            if (pageCount <= 0) return false;

            var options = new RenderOptions(Dpi: 150, Width: 1920, Height: null, WithAnnotations: true, WithFormFill: true, WithAspectRatio: true);

            for (int page = 0; page < pageCount; page++)
            {
                ct.ThrowIfCancellationRequested();
                var outPath = Path.Combine(outputDir, $"slide_{page + 1:D4}.png");
                using var ms = new MemoryStream(pdfBytes);
                Conversion.SavePng(outPath, ms, page: (Index)page, leaveOpen: false, options: options);
            }

            return CollectSlideImages(outputDir).Count > 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool ExportViaPowerPointCom(string filePath, string outputDir)
    {
        bool hadExistingPpt = Process.GetProcessesByName("POWERPNT").Length > 0;
        dynamic? ppt = null;
        dynamic? pres = null;
        try
        {
            var pptType = Type.GetTypeFromProgID("PowerPoint.Application");
            if (pptType == null) return false;

            ppt = Activator.CreateInstance(pptType);
            if (ppt == null) return false;

            pres = ppt.Presentations.Open(filePath, 1, 0, 0);
            int exportW = 1920;
            int exportH = 1080;
            try
            {
                double sw = Convert.ToDouble(pres.PageSetup.SlideWidth);
                double sh = Convert.ToDouble(pres.PageSetup.SlideHeight);
                if (sw > 0 && sh > 0)
                    exportH = Math.Clamp((int)Math.Round(exportW * (sh / sw)), 200, 4000);
            }
            catch { }
            pres.Export(outputDir, "PNG", exportW, exportH);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            try { pres?.Close(); } catch { }
            if (!hadExistingPpt)
            {
                try { ppt?.Quit(); } catch { }
            }
        }
    }

    private static List<string> CollectSlideImages(string dir)
    {
        if (!Directory.Exists(dir)) return new();
        return Directory.GetFiles(dir, "*.*")
            .Where(f =>
            {
                var e = Path.GetExtension(f).ToLowerInvariant();
                return e is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp";
            })
            .OrderBy(f => NaturalSortKey(Path.GetFileName(f)))
            .ToList();
    }

    private static string? FindLibreOffice()
    {
        var candidates = new[]
        {
            @"C:\Program Files\LibreOffice\program\soffice.exe",
            @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private static string NaturalSortKey(string s)
    {
        return Regex.Replace(s, @"\d+", m => m.Value.PadLeft(10, '0'));
    }

    private void ClearCache()
    {
        lock (_thumbLock)
        {
            foreach (var img in _thumbnailCache.Values)
            {
                try { img.Dispose(); } catch { }
            }
            _thumbnailCache.Clear();
        }
    }

    public void Dispose()
    {
        ClearCache();
    }
}
