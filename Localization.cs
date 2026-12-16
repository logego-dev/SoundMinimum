using Newtonsoft.Json;

namespace SoundMinimum;

public static class Loc
{
    private static Dictionary<string, string> _strings = new();
    private static Dictionary<string, string> _fallback = new();

    public static string CurrentLanguage { get; private set; } = "ru";

    public static void Load(string filePath)
    {
        _fallback = LoadFile(filePath);
        _strings = _fallback;
    }

    public static void LoadLanguage(string basePath, string langCode)
    {
        CurrentLanguage = string.Equals(langCode, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
        var enPath = Path.Combine(basePath, "lang.json");
        var ruPath = Path.Combine(basePath, "lang.ru.json");

        _fallback = LoadFile(enPath);
        if (CurrentLanguage == "ru")
        {
            var ru = LoadFile(ruPath);
            _strings = ru.Count > 0 ? ru : _fallback;
        }
        else
        {
            _strings = _fallback;
        }
    }

    private static Dictionary<string, string> LoadFile(string filePath)
    {
        if (!File.Exists(filePath)) return new();
        try
        {
            var json = File.ReadAllText(filePath);
            return JsonConvert.DeserializeObject<Dictionary<string, string>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public static string Get(string key, params object[] args)
    {
        if (!_strings.TryGetValue(key, out var val))
        {
            if (!_fallback.TryGetValue(key, out val))
                return key;
        }
        if (args.Length > 0)
        {
            try { return string.Format(val, args); }
            catch { return val; }
        }
        return val;
    }
}
