# Neverness to Everness · [Arietta](https://github.com/PaperKito/Arietta) Game Pack

English | [简体中文](./README.zh.md)

The **Neverness to Everness** (异环, CN server) game pack for the [Arietta](https://github.com/PaperKito/Arietta) launcher.

## Features

- **Launch**: finds `NTEGame.exe` and starts it with `/autoplay` (hides the launcher window, minimizes it to the tray and enters the game directly)
- **Launcher theme**: bundled Neverness to Everness background and logo, accent color `#47B2B2`
- **Localized names**: Simplified Chinese / Traditional Chinese / English / Japanese / Korean

Not yet implemented (declared as `false`, so the host hides the corresponding entries): gacha logs, game settings, game updates, account switching, community check-in, data store. Issues and PRs are welcome.

## Install

- Install directly from **Settings → Game packs** in [Arietta](https://github.com/PaperKito/Arietta) (served by the default index);
- Or grab `neverness-to-everness-1.0.6.zip` from [Releases](https://github.com/haidiyue-1/NevernessToEverness/releases) and use **Import game pack**.

On first use, pick the game executable manually in the switcher (e.g. `E:\Neverness To Everness\NTELauncher\NTEGame.exe`).

## Pack layout

```
pack/
  game.json                       pack manifest
  icon.png                        pack icon (256×256)
  signature.json                  author signature (ECDSA P-256 / SHA-256)
  assets/launcher/background.png  launcher background
  assets/launcher/logo/zh-hans.png
  icons/.keep                     empty-directory placeholder (part of the signed payload)
tools/
  build_pack.py                   sign & package script
```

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

- The pack ships no executable plugin and reads/writes no account or game data;
- All remote requests are made by the Arietta host itself (reading the index, checking for updates and downloading the pack).

## License

MIT, see [LICENSE](./LICENSE).

This is a community, non-commercial project and is not affiliated with Hotta Studio, Perfect World or Bilibili. The game and its assets are the property of their respective rights holders.
