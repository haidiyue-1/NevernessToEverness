using System.Collections.Generic;

namespace Neverness.Plugin;

public static partial class PackLang
{
    private static readonly LangEntry ZhHans = new(
        "zh-Hans",
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["pack.name"] = "异环",
            ["pack.intro"] = "由 Hotta Studio 开发的超自然都市开放世界角色扮演游戏。",
            ["pack.developer"] = "Hotta Studio",

            ["common.error.network"] = "网络请求失败：{0}",
            ["common.error.noCredential"] = "请先登录",
            ["common.error.credentialInvalid"] = "登录凭证已失效，请重新登录",

            ["provider.error.unknownAction"] = "未知操作：{0}",
            ["provider.error.notImplemented"] = "功能尚未实现",
            ["account.error.accountNotFound"] = "账号不存在或已被移除。",
            ["account.error.gameRunning"] = "游戏正在运行，请先退出游戏再切换账号。",
            ["account.error.noActiveAccount"] = "没有找到当前游戏登录态，请先登录游戏账号。",
            ["account.error.badSnapshot"] = "账号档案已损坏或不完整，请重新保存当前账号。",
            ["account.error.cacheChanging"] = "保存账号时游戏目录发生变化，请退出游戏后重试。",
            ["account.error.noInstall"] = "未找到异环安装目录，请先在启动器设置游戏路径。",

            ["credential.label"] = "登录凭证",
            ["credential.help"] = "在登录弹窗中通过手机号验证码或密码登录后自动获取",

            ["sign.title"] = "每日签到",
            ["sign.now"] = "立即签到",
            ["sign.auto"] = "每日自动签到",
            ["sign.already"] = "今日已签到",
            ["sign.notSigned"] = "今日未签到",
            ["sign.progress"] = "本月已签到 {0} 天",
            ["sign.extra"] = "补签机会",

            ["menu.sign"] = "签到",
            ["menu.roles"] = "游戏角色",
            ["menu.forum"] = "官方社区",

            ["login.failed"] = "登录失败",
            ["login.noToken"] = "登录返回缺少 token",
            ["login.sendCodeFailed"] = "发送验证码失败：{0}",
            ["login.wrongCode"] = "验证码错误：{0}",
            ["login.wrongPassword"] = "密码登录失败：{0}",
            ["login.refreshExpired"] = "refreshToken 已失效，请重新登录",

            ["sign.communityOk"] = "社区签到成功，获得{0}经验，{1}金币",
            ["sign.communityAlready"] = "社区今日已签到",
            ["sign.gameOk"] = "游戏签到成功（gameId={0}）",
            ["sign.gameAlready"] = "今日已签到",
            ["sign.failed"] = "签到失败：{0}",

            ["gacha.title"] = "抽卡记录",
            ["gacha.needsSync"] = "尚未导入抽卡记录。请先用异环抽卡导出工具（nte-gacha-exporter）导出 JSON，再点击「导入」按钮。",
            ["gacha.pasteLabel"] = "导入",
            ["gacha.pasteHelp"] = "导入 nte-gacha-exporter 导出的 JSON 文件",
            ["gacha.pastePlaceholder"] = "选择要导入的抽卡记录文件",
            ["gacha.importOk"] = "已导入 {0} 条抽卡记录",
            ["gacha.importBad"] = "导入文件格式无法识别",
            ["gacha.importEmpty"] = "导入文件中没有抽卡记录",
            ["gacha.exportEmpty"] = "暂无抽卡记录可导出",
            ["gacha.chrome.pity"] = "当前保底",
            ["gacha.chrome.rAvg"] = "5★ 平均",
            ["gacha.chrome.count"] = "x{0}",
        },
        new Dictionary<string, string>(System.StringComparer.Ordinal));
}
