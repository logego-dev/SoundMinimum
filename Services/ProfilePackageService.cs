using System.IO.Compression;
using Newtonsoft.Json;
using SoundMinimum.Models;

namespace SoundMinimum.Services;

public static class ProfilePackageService
{
    private const string ManifestName = "profile.json";

    public static void ExportProfile(ProfileEntry profile, MediaCacheService cache, string outputZipPath)
    {
        var copy = JsonConvert.DeserializeObject<ProfileEntry>(JsonConvert.SerializeObject(profile)) ?? new ProfileEntry();
        var filesToPack = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string RegisterMedia(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return rawPath;
            var resolved = cache.ResolvePath(rawPath);
            if (!File.Exists(resolved)) return rawPath;

            var entryName = "media/" + Path.GetFileName(resolved);
            int suffix = 1;
            while (filesToPack.ContainsKey(entryName) &&
                   !filesToPack[entryName].Equals(resolved, StringComparison.OrdinalIgnoreCase))
            {
                entryName = $"media/{Path.GetFileNameWithoutExtension(resolved)}_{suffix++}{Path.GetExtension(resolved)}";
            }
            filesToPack[entryName] = resolved;
            return entryName;
        }

        foreach (var t in copy.Tracks)
            t.FilePath = RegisterMedia(t.FilePath);

        foreach (var m in copy.StageMedia)
            m.FilePath = RegisterMedia(m.FilePath);

        foreach (var bg in copy.BackgroundMusic.Tracks)
            bg.FilePath = RegisterMedia(bg.FilePath);

        if (!string.IsNullOrWhiteSpace(copy.DefaultSlidePath))
            copy.DefaultSlidePath = RegisterMedia(copy.DefaultSlidePath);

        if (File.Exists(outputZipPath))
            File.Delete(outputZipPath);

        using var archive = ZipFile.Open(outputZipPath, ZipArchiveMode.Create);
        var manifestEntry = archive.CreateEntry(ManifestName);
        using (var writer = new StreamWriter(manifestEntry.Open()))
        {
            writer.Write(JsonConvert.SerializeObject(copy, Formatting.Indented));
        }

        foreach (var kv in filesToPack)
        {
            archive.CreateEntryFromFile(kv.Value, kv.Key, CompressionLevel.Optimal);
        }
    }

    public static ProfileEntry ImportProfile(string smpackPath, MediaCacheService cache)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "SM_Import_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            ZipFile.ExtractToDirectory(smpackPath, tempDir, overwriteFiles: true);
            var manifestPath = Path.Combine(tempDir, ManifestName);
            if (!File.Exists(manifestPath))
                throw new InvalidDataException("Invalid .smpack archive: profile.json not found.");

            var profile = JsonConvert.DeserializeObject<ProfileEntry>(File.ReadAllText(manifestPath)) ?? new ProfileEntry();

            string UnpackAndCache(string relOrPath)
            {
                if (string.IsNullOrWhiteSpace(relOrPath)) return "";
                var candidate = Path.Combine(tempDir, relOrPath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(candidate))
                    return cache.CacheFile(candidate, isFavorite: false);
                return relOrPath;
            }

            foreach (var t in profile.Tracks)
                t.FilePath = UnpackAndCache(t.FilePath);

            foreach (var m in profile.StageMedia)
                m.FilePath = UnpackAndCache(m.FilePath);

            foreach (var bg in profile.BackgroundMusic.Tracks)
                bg.FilePath = UnpackAndCache(bg.FilePath);

            if (!string.IsNullOrWhiteSpace(profile.DefaultSlidePath))
                profile.DefaultSlidePath = UnpackAndCache(profile.DefaultSlidePath);

            return profile;
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}
