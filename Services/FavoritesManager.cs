using SoundMinimum.Models;

namespace SoundMinimum.Services;

public class FavoritesManager
{
    private readonly MasterSettingsService _master;
    private readonly MediaCacheService? _cache;

    public FavoritesManager(MasterSettingsService master, MediaCacheService? cache = null)
    {
        _master = master;
        _cache = cache;
    }

    public IReadOnlyList<FavoriteItem> Favorites => _master.Settings.Favorites;

    public string Add(string filePath)
    {
        var name = Path.GetFileNameWithoutExtension(filePath);
        var cachedPath = _cache != null ? _cache.CacheFile(filePath, isFavorite: true) : filePath;
        _master.AddFavorite(new FavoriteItem
        {
            FilePath = cachedPath,
            OriginalFilePath = filePath,
            DisplayName = name
        });
        return cachedPath;
    }

    public void Remove(string filePath)
    {
        var resolved = _cache != null ? _cache.ResolvePath(filePath) : filePath;
        _cache?.SetFavorite(resolved, false);
        _master.Settings.Favorites.RemoveAll(f =>
            f.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase) ||
            f.FilePath.Equals(resolved, StringComparison.OrdinalIgnoreCase) ||
            f.OriginalFilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase));
        _master.Save();
    }

    public bool IsFavorite(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return false;
        var resolved = _cache != null ? _cache.ResolvePath(filePath) : filePath;
        var fileName = Path.GetFileName(resolved);
        return _master.Settings.Favorites.Any(f =>
            f.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase) ||
            f.FilePath.Equals(resolved, StringComparison.OrdinalIgnoreCase) ||
            f.OriginalFilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(fileName) && Path.GetFileName(f.FilePath).Equals(fileName, StringComparison.OrdinalIgnoreCase)));
    }

    public string Toggle(string filePath)
    {
        if (IsFavorite(filePath))
        {
            Remove(filePath);
            return filePath;
        }
        return Add(filePath);
    }
}
