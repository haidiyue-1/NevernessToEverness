# 异环 · [Arietta](https://github.com/PaperKito/Arietta) 游戏包

简体中文 | [English](./README.md)

为 [Arietta](https://github.com/PaperKito/Arietta) 启动器提供的 **异环（Neverness to Everness）** 游戏包（国服）。

## 功能

- **启动游戏**：自动定位 `NTEGame.exe`，以 `/autoplay` 参数启动（隐藏启动器主窗口、最小化到托盘并直接进入游戏）
- **启动器主题**：使用包内置的异环背景图与 Logo，主题强调色 `#47B2B2`
- **抽卡记录**：解析 `nte-gacha-exporter` 导出的 JSON，支持限定池（90 保底）与武器池（80 保底），计算当前保底、5★ 平均出货数、5★/4★ 历史记录
- **账号切换**：快照并切换异环登录态（位于安装目录 `NTELauncher\UserData`，含 Config / cache / beiguo / wmcommunity），切换前会校验游戏未运行
- **社区签到**：每日自动 / 手动签到（社区 + 游戏双签到）
- **截图管理**：读取 `图片\NevernessToEverness` 下的截图
- **多语言名称**：简体中文 / 繁體中文 / English / 日本語 / 한국어

## 安装

- 直接在 [Arietta](https://github.com/PaperKito/Arietta) 的「设置 → 游戏包」中安装（从默认索引获取）；
- 或在 [Releases](https://github.com/haidiyue-1/NevernessToEverness/releases) 下载 `neverness-to-everness-1.1.0.zip`，在「导入游戏包」中导入。

安装后首次使用需在切换器里手动选择游戏可执行文件（例如 `E:\Neverness To Everness\NTELauncher\NTEGame.exe`）。

## 抽卡记录导出

本包不注入游戏进程，抽卡数据需先用第三方导出工具导出：

1. 使用 [nte-gacha-exporter](https://github.com/haoyue6/nte-gacha-exporter)（或同类工具）导出异环抽卡记录 JSON；
2. 在 Arietta 的异环「抽卡记录」页点击「导入」，选择该 JSON 文件。

## 包内容

```
pack/
  game.json                       包清单
  icon.png                        包图标（256×256）
  signature.json                  作者签名（ECDSA P-256 / SHA-256）
  assets/launcher/background.png  启动器背景
  assets/launcher/logo/zh-hans.png
  bin/Neverness.Plugin.dll        插件（provider 协议实现）
  icons/.keep                     空目录占位（签名载荷的一部分）
src/
  Neverness.Plugin/               插件源码
tools/
  build_pack.py                   签名并打包脚本
```

## 开发

编译插件需要引用宿主程序集。二选一：

- 将 [Arietta](https://github.com/PaperKito/Arietta) 源码克隆到本地，`dotnet build -p:AriettaRepo=<Arietta 源码目录>`；
- 或把 `Arietta.dll`、`Arietta.PluginApi.dll` 复制到 `lib/`，直接 `dotnet build src/Neverness.Plugin/Neverness.Plugin.csproj -c Release`。

构建产物 `src/Neverness.Plugin/bin/Release/net10.0/Neverness.Plugin.dll` 复制到 `pack/bin/` 后再打包。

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

- 账号快照只保存在本机 `Arietta\data\gamepacks\neverness-to-everness\account-snapshots\`，不上传；
- 抽卡缓存只保存在本机；社区签到请求只发往异环官方接口。

## 许可

MIT，见 [LICENSE](./LICENSE)。

本项目是非商业社区项目，与 Hotta Studio、完美世界及哔哩哔哩没有隶属关系；异环及其素材版权归各自权利人所有。
