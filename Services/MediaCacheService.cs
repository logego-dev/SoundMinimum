using System.Security.Cryptography;
using Newtonsoft.Json;

namespace SoundMinimum.Services;

public class CacheEntry
{
    public string Hash { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string OriginalPath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsFavorite { get; set; }
    public DateTime AddedUtc { get; set; }
    public DateTime LastUsedUtc { get; set; }
    public long FileSizeBytes { get; set; }
}

public readonly record struct CacheStats(int FavoriteCount, long FavoriteBytes, int MediaCount, long MediaBytes);

public class MediaCacheService
{
    private readonly string _baseDir;
    private readonly string _cacheRoot;
    private readonly string _favoritesDir;
    private readonly string _mediaDir;
    private readonly string _slidesDir;
    private readonly string _indexPath;
    private readonly object _lock = new();
    private List<CacheEntry> _entries = new();

    public string CacheRoot => _cacheRoot;
    public string SlidesRoot => _slidesDir;

    public MediaCacheService(string? baseDir = null)
    {
        _baseDir = baseDir ?? AppDomain.CurrentDomain.BaseDirectory;
        _cacheRoot = Path.Combine(_baseDir, "cache");
        _favoritesDir = Path.Combine(_cacheRoot, "favorites");
        _mediaDir = Path.Combine(_cacheRoot, "media");
        _slidesDir = Path.Combine(_cacheRoot, "slides");
        _indexPath = Path.Combine(_cacheRoot, "cache_index.json");

        Directory.CreateDirectory(_favoritesDir);
        Directory.CreateDirectory(_mediaDir);
        Directory.CreateDirectory(_slidesDir);
        LoadIndex();
    }

    public bool IsInsideCache(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            var full = Path.GetFullPath(path);
            var root = Path.GetFullPath(_cacheRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public string CacheFile(string sourcePath, bool isFavorite = false)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) return sourcePath;

        var resolved = ResolvePath(sourcePath);
        if (!File.Exists(resolved)) return sourcePath;

        lock (_lock)
        {
            var hash = ComputeSha256(resolved);
            var ext = Path.GetExtension(resolved).ToLowerInvariant();
            var fileName = $"{hash}{ext}";
            var targetFolder = isFavorite ? _favoritesDir : _mediaDir;
            var targetFull = Path.Combine(targetFolder, fileName);
            var targetRel = Path.GetRelativePath(_baseDir, targetFull);

            var existing = _entries.FirstOrDefault(e => e.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.LastUsedUtc = DateTime.UtcNow;
                if (isFavorite && !existing.IsFavorite)
                {
                    existing.IsFavorite = true;
                    MoveCachedFileIfNeeded(existing, targetFull, targetRel);
                }
                else
                {
                    var currentFull = ToAbsolute(existing.RelativePath);
                    if (!File.Exists(currentFull) && File.Exists(resolved))
                    {
                        CopyWithShare(resolved, currentFull);
                    }
                }
                SaveIndex();
                return ToAbsolute(existing.RelativePath);
            }

            if (!File.Exists(targetFull))
            {
                CopyWithShare(resolved, targetFull);
            }

            var info = new FileInfo(targetFull);
            var entry = new CacheEntry
            {
                Hash = hash,
                RelativePath = targetRel,
                OriginalPath = sourcePath,
                DisplayName = Path.GetFileName(sourcePath),
                IsFavorite = isFavorite,
                AddedUtc = DateTime.UtcNow,
                LastUsedUtc = DateTime.UtcNow,
                FileSizeBytes = info.Exists ? info.Length : 0
            };
            _entries.Add(entry);
            SaveIndex();
            return targetFull;
        }
    }

    public string ResolvePath(string storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return "";

        lock (_lock)
        {
            // 1. Direct relative path inside app directory
            if (!Path.IsPathRooted(storedPath))
            {
                var abs = Path.GetFullPath(Path.Combine(_baseDir, storedPath));
                if (File.Exists(abs))
                {
                    TouchLocked(abs);
                    return abs;
                }
            }

            // 2. Direct full path if it exists
            if (File.Exists(storedPath))
            {
                TouchLocked(storedPath);
                return storedPath;
            }

            // 3. Lookup by filename (hash+ext) or OriginalPath in cache index (portable folder move support)
            var fileName = Path.GetFileName(storedPath);
            var match = _entries.FirstOrDefault(e =>
                Path.GetFileName(e.RelativePath).Equals(fileName, StringComparison.OrdinalIgnoreCase) ||
                e.OriginalPath.Equals(storedPath, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                var abs = ToAbsolute(match.RelativePath);
                if (File.Exists(abs))
                {
                    match.LastUsedUtc = DateTime.UtcNow;
                    SaveIndex();
                    return abs;
                }
            }
        }

        return storedPath;
    }

    public string SetFavorite(string path, bool isFavorite)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;

        lock (_lock)
        {
            var abs = ResolvePath(path);
            if (!File.Exists(abs)) return path;

            var entry = FindEntryLocked(abs, path);
            if (entry == null)
            {
                return CacheFile(abs, isFavorite);
            }

            entry.IsFavorite = isFavorite;
            entry.LastUsedUtc = DateTime.UtcNow;

            var fileName = Path.GetFileName(entry.RelativePath);
            var targetDir = isFavorite ? _favoritesDir : _mediaDir;
            var targetFull = Path.Combine(targetDir, fileName);
            var targetRel = Path.GetRelativePath(_baseDir, targetFull);

            MoveCachedFileIfNeeded(entry, targetFull, targetRel);
            SaveIndex();
            return ToAbsolute(entry.RelativePath);
        }
    }

    public bool IsCachedFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        lock (_lock)
        {
            var abs = ResolvePath(path);
            return IsInsideCache(abs) && File.Exists(abs);
        }
    }

    public void Touch(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        lock (_lock)
        {
            TouchLocked(path);
        }
    }

    public int PurgeExpired(int retentionDays = 45)
    {
        int removed = 0;
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        lock (_lock)
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                if (entry.IsFavorite) continue;

                var abs = ToAbsolute(entry.RelativePath);
                if (!File.Exists(abs) || entry.LastUsedUtc < cutoff)
                {
                    try { if (File.Exists(abs)) File.Delete(abs); } catch { }
                    _entries.RemoveAt(i);
                    removed++;
                }
            }

            // Clean orphaned files in cache\media\ older than retentionDays
            var indexedFiles = new HashSet<string>(
                _entries.Select(e => Path.GetFullPath(ToAbsolute(e.RelativePath))),
                StringComparer.OrdinalIgnoreCase);

            if (Directory.Exists(_mediaDir))
            {
                foreach (var file in Directory.GetFiles(_mediaDir))
                {
                    var full = Path.GetFullPath(file);
                    if (!indexedFiles.Contains(full))
                    {
                        var lastWrite = File.GetLastWriteTimeUtc(full);
                        if (lastWrite < cutoff)
                        {
                            try { File.Delete(full); removed++; } catch { }
                        }
                    }
                }
            }

            if (removed > 0) SaveIndex();
        }

        return removed;
    }

    public int ClearTemporaryCache(IEnumerable<string>? keepReferencedPaths = null)
    {
        int removed = 0;
        var keepSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (keepReferencedPaths != null)
        {
            foreach (var p in keepReferencedPaths)
            {
                if (!string.IsNullOrWhiteSpace(p))
                    keepSet.Add(Path.GetFullPath(ResolvePath(p)));
            }
        }

        lock (_lock)
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                if (entry.IsFavorite) continue;
                var abs = Path.GetFullPath(ToAbsolute(entry.RelativePath));
                if (keepSet.Contains(abs)) continue;

                try { if (File.Exists(abs)) File.Delete(abs); } catch { }
                _entries.RemoveAt(i);
                removed++;
            }

            if (Directory.Exists(_mediaDir))
            {
                foreach (var file in Directory.GetFiles(_mediaDir))
                {
                    var full = Path.GetFullPath(file);
                    if (keepSet.Contains(full)) continue;
                    var stillIndexed = _entries.Any(e => Path.GetFullPath(ToAbsolute(e.RelativePath)).Equals(full, StringComparison.OrdinalIgnoreCase));
                    if (!stillIndexed)
                    {
                        try { File.Delete(full); removed++; } catch { }
                    }
                }
            }

            SaveIndex();
        }
        return removed;
    }

    public CacheStats GetStats()
    {
        lock (_lock)
        {
            int favCount = 0, mediaCount = 0;
            long favBytes = 0, mediaBytes = 0;

            foreach (var e in _entries)
            {
                var abs = ToAbsolute(e.RelativePath);
                if (!File.Exists(abs)) continue;
                var size = new FileInfo(abs).Length;
                if (e.IsFavorite) { favCount++; favBytes += size; }
                else { mediaCount++; mediaBytes += size; }
            }

            return new CacheStats(favCount, favBytes, mediaCount, mediaBytes);
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} Б";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} КБ";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):0.0} МБ";
        return $"{bytes / (1024.0 * 1024 * 1024):0.00} ГБ";
    }

    public string GetSlideCacheDir(string filePath)
    {
        var abs = ResolvePath(filePath);
        var hash = File.Exists(abs) ? ComputeSha256(abs) : ComputeSha256String(filePath);
        var dir = Path.Combine(_slidesDir, hash);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private void TouchLocked(string path)
    {
        var entry = FindEntryLocked(path, path);
        if (entry != null)
        {
            if ((DateTime.UtcNow - entry.LastUsedUtc).TotalMinutes > 5)
            {
                entry.LastUsedUtc = DateTime.UtcNow;
                SaveIndex();
            }
        }
    }

    private CacheEntry? FindEntryLocked(string absPath, string rawPath)
    {
        var full = Path.GetFullPath(absPath);
        return _entries.FirstOrDefault(e =>
            Path.GetFullPath(ToAbsolute(e.RelativePath)).Equals(full, StringComparison.OrdinalIgnoreCase) ||
            e.OriginalPath.Equals(rawPath, StringComparison.OrdinalIgnoreCase));
    }

    private void MoveCachedFileIfNeeded(CacheEntry entry, string targetFull, string targetRel)
    {
        var currentFull = ToAbsolute(entry.RelativePath);
        if (Path.GetFullPath(currentFull).Equals(Path.GetFullPath(targetFull), StringComparison.OrdinalIgnoreCase))
            return;

        if (File.Exists(currentFull))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(targetFull)!);
            if (File.Exists(targetFull))
                File.Delete(currentFull);
            else
                File.Move(currentFull, targetFull);
        }
        entry.RelativePath = targetRel;
    }

    private string ToAbsolute(string relativeOrFull)
    {
        return Path.IsPathRooted(relativeOrFull)
            ? relativeOrFull
            : Path.GetFullPath(Path.Combine(_baseDir, relativeOrFull));
    }

    private static void CopyWithShare(string src, string dst)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        var tmp = dst + ".tmp";
        using (var inStream = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var outStream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            inStream.CopyTo(outStream);
        }
        if (File.Exists(dst)) File.Delete(dst);
        File.Move(tmp, dst);
    }

    private static string ComputeSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var hash = sha.ComputeHash(stream);
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    private static string ComputeSha256String(string text)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    private void LoadIndex()
    {
        lock (_lock)
        {
            if (!File.Exists(_indexPath))
            {
                _entries = new();
                return;
            }
            try
            {
                var json = File.ReadAllText(_indexPath);
                _entries = JsonConvert.DeserializeObject<List<CacheEntry>>(json) ?? new();
            }
            catch
            {
                _entries = new();
            }
        }
    }

    private void SaveIndex()
    {
        try
        {
            Directory.CreateDirectory(_cacheRoot);
            var tmp = _indexPath + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(_entries, Formatting.Indented));
            if (File.Exists(_indexPath)) File.Delete(_indexPath);
            File.Move(tmp, _indexPath);
        }
        catch { }
    }
}
