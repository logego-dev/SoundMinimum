using Newtonsoft.Json;

namespace SoundMinimum;

public static class Loc
{
    private static Dictionary<string, string> _strings = new();
    private static Dictionary<string, string> _tooltipStrings = new();
    private static Dictionary<string, string> _fallback = new();

    public static string CurrentLanguage { get; private set; } = "ru";
    public static string EffectiveTooltipLanguage { get; private set; } = "ru";

    public static void Load(string filePath)
    {
        _fallback = LoadFile(filePath);
        _strings = _fallback;
        _tooltipStrings = _fallback;
    }

    public static void LoadLanguage(string basePath, string langCode, string tooltipLangCode = "auto")
    {
        CurrentLanguage = string.Equals(langCode, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
        var enPath = Path.Combine(basePath, "lang.json");
        var ruPath = Path.Combine(basePath, "lang.ru.json");

        _fallback = LoadFile(enPath);
        var ru = LoadFile(ruPath);

        _strings = CurrentLanguage == "ru" && ru.Count > 0 ? ru : _fallback;

        if (string.Equals(tooltipLangCode, "ru", StringComparison.OrdinalIgnoreCase))
            EffectiveTooltipLanguage = "ru";
        else if (string.Equals(tooltipLangCode, "en", StringComparison.OrdinalIgnoreCase))
            EffectiveTooltipLanguage = "en";
        else
            EffectiveTooltipLanguage = CurrentLanguage;

        _tooltipStrings = EffectiveTooltipLanguage == "ru" && ru.Count > 0 ? ru : _fallback;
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
        return Lookup(_strings, key, args);
    }

    public static string GetTooltip(string key, params object[] args)
    {
        return Lookup(_tooltipStrings, key, args);
    }

    private static string Lookup(Dictionary<string, string> dict, string key, object[] args)
    {
        if (!dict.TryGetValue(key, out var val))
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
