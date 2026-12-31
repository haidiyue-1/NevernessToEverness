using System.Collections.Generic;

namespace Neverness.Plugin;

public static partial class PackLang
{
    private static readonly LangEntry Ko = new(
        "ko",
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["pack.name"] = "Neverness to Everness",
            ["sign.title"] = "매일 출석체크",
            ["sign.now"] = "지금 출석체크",
        },
        new Dictionary<string, string>(System.StringComparer.Ordinal));
}
