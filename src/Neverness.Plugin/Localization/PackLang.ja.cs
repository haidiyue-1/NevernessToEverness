using System.Collections.Generic;

namespace Neverness.Plugin;

public static partial class PackLang
{
    private static readonly LangEntry Ja = new(
        "ja",
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["pack.name"] = "Neverness to Everness",
            ["sign.title"] = "デイリーサイン",
            ["sign.now"] = "今すぐサイン",
        },
        new Dictionary<string, string>(System.StringComparer.Ordinal));
}
