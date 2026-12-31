# Neverness to Everness · [Arietta](https://github.com/PaperKito/Arietta) Game Pack

English | [简体中文](./README.zh.md)

The **Neverness to Everness** (异环, CN server) game pack for the [Arietta](https://github.com/PaperKito/Arietta) launcher.

## Features

- **Launch**: finds `NTEGame.exe` and starts it with `/autoplay` (hides the launcher window, minimizes it to the tray and enters the game directly)
- **Launcher theme**: bundled Neverness to Everness background and logo, accent color `#47B2B2`
- **Gacha records**: parses JSON exported by `nte-gacha-exporter`, supports the limited banner (90 pity) and weapon banner (80 pity), computing current pity, 5★ average, and 5★/4★ history
- **Account switching**: snapshots and switches the login state (in the install dir `NTELauncher\UserData`, covering Config / cache / beiguo / wmcommunity), refuses to switch while the game is running
- **Community check-in**: daily auto / manual check-in (community + game)
- **Screenshot management**: reads screenshots under `Pictures\NevernessToEverness`
- **Localized names**: Simplified Chinese / Traditional Chinese / English / Japanese / Korean

## Install

- Install directly from **Settings → Game packs** in [Arietta](https://github.com/PaperKito/Arietta) (served by the default index);
- Or grab `neverness-to-everness-1.1.0.zip` from [Releases](https://github.com/haidiyue-1/NevernessToEverness/releases) and use **Import game pack**.

On first use, pick the game executable manually in the switcher (e.g. `E:\Neverness To Everness\NTELauncher\NTEGame.exe`).

## Exporting gacha records

The pack does not inject into the game process. Export gacha data with a third-party tool first:

1. Use [nte-gacha-exporter](https://github.com/haoyue6/nte-gacha-exporter) (or an equivalent) to export the JSON;
2. On the Neverness to Everness **Gacha records** page in Arietta, click **Import** and select that JSON file.

## Pack layout

```
pack/
  game.json                       pack manifest
  icon.png                        pack icon (256×256)
  signature.json                  author signature (ECDSA P-256 / SHA-256)
  assets/launcher/background.png  launcher background
  assets/launcher/logo/zh-hans.png
  bin/Neverness.Plugin.dll        plugin (provider protocol)
  icons/.keep                     empty-directory placeholder (part of the signed payload)
src/
  Neverness.Plugin/               plugin source
tools/
  build_pack.py                   sign & package script
```

## Development

Building the plugin requires the host assemblies. Either:

- clone [Arietta](https://github.com/PaperKito/Arietta) and run `dotnet build -p:AriettaRepo=<Arietta source dir>`;
- or copy `Arietta.dll` and `Arietta.PluginApi.dll` into `lib/` and run `dotnet build src/Neverness.Plugin/Neverness.Plugin.csproj -c Release`.

Copy the build output `src/Neverness.Plugin/bin/Release/net10.0/Neverness.Plugin.dll` to `pack/bin/` before packaging.

## Build

```bash
pip install cryptography
python tools/build_pack.py --key /path/to/ecdsa-p256.pem
```

The script computes the signature payload the way Arietta does (every file except `signature.json`: `lowercase-relative-path\nSHA256\n`, sorted by path), writes `pack/signature.json`, zips the pack flat into `dist/neverness-to-everness-<version>.zip` and prints the zip's SHA-256. **Never commit the private key.**

Signature algorithm: `ecdsa-p256-sha256`, public key (SPKI base64):

```
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEGRicQgldxb9FX3OhCUtIxZtITSVm/A1/fEwKAg1bRr9LtJ936pu1othjBTuEHpHu/jsa+Fi2B5hlNhK0FbGkSw==
```

## Data & Privacy

- Account snapshots are stored only locally at `Arietta\data\gamepacks\neverness-to-everness\account-snapshots\` and are never uploaded;
- Gacha cache is local only; community check-in requests are sent only to the official Neverness to Everness endpoints.

## License

MIT, see [LICENSE](./LICENSE).

This is a community, non-commercial project and is not affiliated with Hotta Studio, Perfect World or Bilibili. The game and its assets are the property of their respective rights holders.
