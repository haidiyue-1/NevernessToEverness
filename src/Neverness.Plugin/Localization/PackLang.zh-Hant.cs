using System.Collections.Generic;

namespace Neverness.Plugin;

public static partial class PackLang
{
    private static readonly LangEntry ZhHant = new(
        "zh-Hant",
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["pack.name"] = "異環",
            ["pack.intro"] = "由 Hotta Studio 開發的超自然都市開放世界角色扮演遊戲。",
            ["pack.developer"] = "Hotta Studio",
            ["sign.title"] = "每日簽到",
            ["sign.now"] = "立即簽到",
            ["sign.auto"] = "每日自動簽到",
            ["sign.already"] = "今日已簽到",
            ["sign.notSigned"] = "今日未簽到",
        },
        new Dictionary<string, string>(System.StringComparer.Ordinal));
}
