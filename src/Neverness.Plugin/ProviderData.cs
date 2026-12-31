using System;

namespace Neverness.Plugin;

public static class ProviderData
{
    private static string _language = "";

    public static string Language => _language;

    public static void SetLanguage(string? lang)
    {
        if (!string.IsNullOrWhiteSpace(lang)) _language = lang.Trim();
    }

    public static string T(string sid, params object?[] args)
        => PackLang.Text(_language, sid, args);
}
