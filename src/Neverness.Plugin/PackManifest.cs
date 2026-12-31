using System;
using System.Collections.Generic;
using Arietta.PluginApi;

namespace Neverness.Plugin;

internal static class PackManifest
{
    public static PackManifestDraft Build() => new()
    {
        Id = "neverness-to-everness",
        Names = PackLang.ByLang("pack.name"),
        Intro = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["zh-Hans"] = "由 Hotta Studio 开发的超自然都市开放世界角色扮演游戏。",
            ["zh-Hant"] = "由 Hotta Studio 開發的超自然都市開放世界角色扮演遊戲。",
            ["en"] = "A supernatural urban open-world RPG developed by Hotta Studio.",
        },
        Vendor = "haidiyue-1",
        Developer = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["zh-Hans"] = "Hotta Studio",
            ["en"] = "Hotta Studio",
        },
        Version = "1.1.0",
        Order = 100,
        ServerCode = "CN",
        Icon = "icon.png",
        ExeNames = ["NTEGame.exe", "NTELauncher.exe", "HTGame.exe"],
        MarkerDirs = ["Neverness To Everness"],
        Launch = new PackLaunchDraft
        {
            Exe = "NTEGame.exe",
            Args = "/autoplay",
        },
        Capabilities = new PackCapabilitiesDraft
        {
            Launch = true,
            Gacha = true,
            Settings = false,
            Update = false,
            Accounts = true,
            Community = true,
            CommunityAutoSign = true,
            DataStore = false,
            Screenshots = ["NevernessToEverness"],
        },
        Assets = new PackAssetsDraft
        {
            Background = "assets/launcher/background.png",
            PreferPackBackground = true,
            Logo = "assets/launcher/logo/zh-hans.png",
            AccentColor = "#47B2B2",
            Switcher = new PackSwitcherAssetsDraft
            {
                Panorama = "assets/launcher/background.png",
                ShowTopLeftLogo = true,
                ShowCardLogo = true,
                ShowCardsLogo = true,
            },
        },
        Strings = PackLang.PackStrings,
        Sync = ["gacha-*.json"],
    };
}
