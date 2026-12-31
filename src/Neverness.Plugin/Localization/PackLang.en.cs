using System.Collections.Generic;

namespace Neverness.Plugin;

public static partial class PackLang
{
    private static readonly LangEntry En = new(
        "en",
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["pack.name"] = "Neverness to Everness",
            ["pack.intro"] = "A supernatural urban open-world RPG developed by Hotta Studio.",
            ["pack.developer"] = "Hotta Studio",
            ["sign.title"] = "Daily Check-in",
            ["sign.now"] = "Check in now",
            ["sign.auto"] = "Auto check-in daily",
            ["sign.already"] = "Checked in today",
            ["sign.notSigned"] = "Not checked in today",

            ["gacha.title"] = "Gacha Records",
            ["gacha.needsSync"] = "No gacha records imported yet. Export JSON with nte-gacha-exporter, then click Import.",
            ["gacha.pasteLabel"] = "Import",
            ["gacha.pasteHelp"] = "Import JSON exported by nte-gacha-exporter",
            ["gacha.pastePlaceholder"] = "Choose a gacha record file to import",
            ["gacha.importOk"] = "Imported {0} gacha records",
            ["gacha.importBad"] = "Unrecognized import file format",
            ["gacha.importEmpty"] = "No gacha records in the imported file",
            ["gacha.exportEmpty"] = "No gacha records to export",
            ["gacha.chrome.pity"] = "Current pity",
            ["gacha.chrome.rAvg"] = "5★ avg",
            ["gacha.chrome.count"] = "x{0}",

            ["account.error.accountNotFound"] = "Account not found or removed.",
            ["account.error.gameRunning"] = "The game is running. Exit it before switching accounts.",
            ["account.error.noActiveAccount"] = "No active game login found. Log in first.",
            ["account.error.badSnapshot"] = "Account snapshot is corrupted or incomplete. Re-save the current account.",
            ["account.error.cacheChanging"] = "Game files changed while saving the account. Exit the game and retry.",
            ["account.error.noInstall"] = "Neverness to Everness install folder not found. Set the game path in the launcher first.",
        },
        new Dictionary<string, string>(System.StringComparer.Ordinal));
}
