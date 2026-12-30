# 异环 · [Arietta](https://github.com/PaperKito/Arietta) 游戏包

简体中文 | [English](./README.md)

为 [Arietta](https://github.com/PaperKito/Arietta) 启动器提供的 **异环（Neverness to Everness）** 游戏包（国服）。

## 功能

- **启动游戏**：自动定位 `NTEGame.exe`，以 `/autoplay` 参数启动（隐藏启动器主窗口、最小化到托盘并直接进入游戏）
- **启动器主题**：使用包内置的异环背景图与 Logo，主题强调色 `#47B2B2`
- **多语言名称**：简体中文 / 繁體中文 / English / 日本語 / 한국어

尚未实现（能力声明均为 `false`，宿主不会显示对应入口）：抽卡记录、游戏设置、游戏更新、账号切换、社区签到、数据仓库。欢迎通过 Issue / PR 补充。

## 安装

- 直接在 [Arietta](https://github.com/PaperKito/Arietta) 的「设置 → 游戏包」中安装（从默认索引获取）；
- 或在 [Releases](https://github.com/haidiyue-1/NevernessToEverness/releases) 下载 `neverness-to-everness-1.0.6.zip`，在「导入游戏包」中导入。

安装后首次使用需在切换器里手动选择游戏可执行文件（例如 `E:\Neverness To Everness\NTELauncher\NTEGame.exe`）。

## 包内容

```
pack/
  game.json                       包清单
  icon.png                        包图标（256×256）
  signature.json                  作者签名（ECDSA P-256 / SHA-256）
  assets/launcher/background.png  启动器背景
  assets/launcher/logo/zh-hans.png
  icons/.keep                     空目录占位（签名载荷的一部分）
tools/
  build_pack.py                   签名并打包脚本
```

## 打包

```bash
pip install cryptography
python tools/build_pack.py --key /path/to/ecdsa-p256.pem
```

脚本会按 Arietta 的规则计算签名载荷（除 `signature.json` 外所有文件的 `小写相对路径\nSHA256\n` 按路径排序），生成 `pack/signature.json`，并平铺打包到 `dist/neverness-to-everness-<version>.zip`，最后打印 zip 的 SHA-256。**私钥不要提交到仓库。**

签名算法：`ecdsa-p256-sha256`，公钥（SPKI base64）：

```
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEGRicQgldxb9FX3OhCUtIxZtITSVm/A1/fEwKAg1bRr9LtJ936pu1othjBTuEHpHu/jsa+Fi2B5hlNhK0FbGkSw==
```

## 数据与隐私

- 本包不包含可执行插件，不读写任何账号数据或游戏数据；
- 远程请求只由 Arietta 宿主本身发出（用于读取索引、检查更新与下载包）。

## 许可

MIT，见 [LICENSE](./LICENSE)。

本项目是非商业社区项目，与 Hotta Studio、完美世界及哔哩哔哩没有隶属关系；异环及其素材版权归各自权利人所有。
