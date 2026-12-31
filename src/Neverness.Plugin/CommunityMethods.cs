using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Neverness.Plugin;

/// <summary>
/// community-model / community-action 实现：登录、签到、账号展示。
/// </summary>
public static class CommunityMethods
{
    private static string GetString(JsonObject obj, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (obj[key] is JsonNode node && node.GetValueKind() == JsonValueKind.String)
            {
                string value = node.GetValue<string>()?.Trim() ?? "";
                if (value.Length > 0) return value;
            }
        }
        return "";
    }

    private static int Num(JsonObject obj, string key, int fallback = 0)
    {
        if (obj[key] is JsonNode node)
        {
            if (node.GetValueKind() == JsonValueKind.Number && node.AsValue().TryGetValue<int>(out int n)) return n;
            if (node.GetValueKind() == JsonValueKind.String && int.TryParse(node.GetValue<string>()?.Trim(), out n)) return n;
        }
        return fallback;
    }

    public static async Task<JsonObject> CommunityModel(JsonObject p, CancellationToken ct)
    {
        string credential = GetString(p, "credential", "token");

        var panels = new JsonObject();
        var model = new JsonObject
        {
            ["account"] = null,
            ["items"] = new JsonArray
            {
                new JsonObject { ["id"] = "sign", ["label"] = ProviderData.T("sign.title"), ["icon"] = "sign" },
                new JsonObject { ["id"] = "forum", ["label"] = ProviderData.T("menu.forum"), ["icon"] = "forum" },
            },
            ["credential"] = new JsonObject
            {
                ["label"] = ProviderData.T("credential.label"),
                ["help"] = ProviderData.T("credential.help"),
                ["required"] = true,
            },
            ["accountSwitcher"] = new JsonObject { ["enabled"] = false },
            ["panels"] = panels,
            ["error"] = null,
        };

        if (credential.Length == 0)
        {
            panels["sign"] = new JsonObject { ["placeholder"] = ProviderData.T("common.error.noCredential") };
            panels["forum"] = new JsonObject { ["placeholder"] = ProviderData.T("common.error.noCredential") };
            return model;
        }

        NteAccount account;
        try
        {
            account = NteAccount.Parse(credential);
        }
        catch (ProviderFailure ex)
        {
            model["error"] = ex.UserMessage;
            panels["sign"] = new JsonObject { ["placeholder"] = ex.UserMessage };
            panels["forum"] = new JsonObject { ["placeholder"] = ex.UserMessage };
            return model;
        }

        var client = new NteClient(account.DeviceId);
        string accessToken;
        try
        {
            accessToken = await client.RefreshAccessTokenAsync(account, ct).ConfigureAwait(false);
        }
        catch (ProviderFailure ex)
        {
            model["error"] = ex.UserMessage;
            panels["sign"] = new JsonObject { ["placeholder"] = ex.UserMessage };
            panels["forum"] = new JsonObject { ["placeholder"] = ex.UserMessage };
            return model;
        }

        // 账号信息
        model["account"] = new JsonObject
        {
            ["name"] = account.RoleIds.Count > 0 ? account.RoleIds[0] : account.Uid,
            ["uid"] = account.Uid,
            ["level"] = 0,
            ["avatar"] = "",
        };

        // 签到面板
        string roleId = account.RoleIds.Count > 0 ? account.RoleIds[0] : "";
        try
        {
            var state = await client.GameSignStateAsync(accessToken, account.GameId, ct).ConfigureAwait(false);
            var rewards = await client.GameSignRewardsAsync(accessToken, roleId, account.GameId, ct).ConfigureAwait(false);
            panels["sign"] = BuildSignPanel(state, rewards);
        }
        catch (ProviderFailure ex)
        {
            panels["sign"] = new JsonObject { ["placeholder"] = ex.UserMessage };
        }
        catch (Exception ex)
        {
            panels["sign"] = new JsonObject { ["placeholder"] = ex.Message };
        }

        // 论坛导航
        panels["forum"] = new JsonObject
        {
            ["title"] = ProviderData.T("menu.forum"),
            ["links"] = new JsonArray
            {
                new JsonObject { ["label"] = ProviderData.T("menu.forum"), ["url"] = "https://bbs.tajiduo.com/" },
            },
        };

        return model;
    }

    private static JsonObject BuildSignPanel(JsonObject state, List<JsonObject> rewards)
    {
        int days = Num(state, "days");
        bool todaySign = state["todaySign"] is JsonNode ts && ts.GetValueKind() == JsonValueKind.True;

        var calendar = new JsonArray();
        for (int i = 0; i < rewards.Count; i++)
        {
            string award = FormatReward(rewards[i]);
            int dayNo = i + 1;
            bool done = dayNo < days || (dayNo == days && todaySign);
            bool available = dayNo == days && !todaySign;
            if (dayNo < days) available = false;
            calendar.Add(new JsonObject
            {
                ["day"] = dayNo,
                ["award"] = award,
                ["icon"] = "",
                ["done"] = done,
                ["available"] = available,
            });
        }

        bool signedToday = todaySign;
        return new JsonObject
        {
            ["title"] = ProviderData.T("sign.title"),
            ["icon"] = "sign",
            ["calendar"] = calendar,
            ["header"] = new JsonObject
            {
                ["status"] = new JsonObject
                {
                    ["text"] = ProviderData.T(signedToday ? "sign.already" : "sign.notSigned"),
                    ["tone"] = signedToday ? "" : "good",
                },
                ["progress"] = ProviderData.T("sign.progress", days),
                ["toggles"] = new JsonArray
                {
                    new JsonObject { ["id"] = "auto", ["label"] = ProviderData.T("sign.auto") },
                },
                ["actions"] = new JsonArray
                {
                    new JsonObject { ["id"] = "signin", ["label"] = ProviderData.T("sign.now"), ["disabled"] = signedToday },
                },
            },
        };
    }

    private static string FormatReward(JsonObject item)
    {
        string name = GetString(item, "name", "itemName", "title");
        if (name.Length == 0) return "";
        string num = "";
        foreach (string key in new[] { "num", "count", "quantity" })
        {
            if (item[key] is JsonNode node)
            {
                if (node.GetValueKind() == JsonValueKind.Number) { num = node.ToJsonString(); break; }
                if (node.GetValueKind() == JsonValueKind.String) { num = node.GetValue<string>() ?? ""; break; }
            }
        }
        return num.Length == 0 ? name : $"{name}x{num}";
    }

    public static async Task<JsonObject> CommunityAction(JsonObject p, CancellationToken ct)
    {
        string action = GetString(p, "action");
        try
        {
            switch (action)
            {
                case "login-send-code":
                    return await LoginSendCodeAsync(p, ct).ConfigureAwait(false);
                case "login-phone":
                    return await LoginPhoneAsync(p, ct).ConfigureAwait(false);
                case "login-password":
                    return await LoginPasswordAsync(p, ct).ConfigureAwait(false);
                case "signin":
                    return await SignInAsync(p, ct).ConfigureAwait(false);
                default:
                    return new JsonObject { ["ok"] = false, ["message"] = ProviderData.T("provider.error.unknownAction", action) };
            }
        }
        catch (ProviderFailure ex)
        {
            return new JsonObject { ["ok"] = false, ["message"] = ex.UserMessage };
        }
        catch (Exception ex)
        {
            return new JsonObject { ["ok"] = false, ["message"] = ex.Message };
        }
    }

    private static async Task<JsonObject> LoginSendCodeAsync(JsonObject p, CancellationToken ct)
    {
        string phone = GetString(p, "phone");
        if (phone.Length == 0)
        {
            return new JsonObject { ["ok"] = false, ["message"] = "请填写手机号" };
        }
        var client = new NteClient();
        await client.SendCaptchaAsync(phone, ct).ConfigureAwait(false);
        return new JsonObject { ["ok"] = true };
    }

    private static async Task<JsonObject> LoginPhoneAsync(JsonObject p, CancellationToken ct)
    {
        string phone = GetString(p, "phone");
        string code = GetString(p, "code");
        if (phone.Length == 0 || code.Length == 0)
        {
            return new JsonObject { ["ok"] = false, ["message"] = "请填写手机号和验证码" };
        }
        var client = new NteClient();
        await client.CheckCaptchaAsync(phone, code, ct).ConfigureAwait(false);
        var (token, userId) = await client.LoginAsync(phone, code, ct).ConfigureAwait(false);
        var account = await client.BuildAccountFromLoginAsync(token, userId, ct).ConfigureAwait(false);
        return new JsonObject { ["ok"] = true, ["credential"] = JsonSerializer.Serialize(account) };
    }

    private static async Task<JsonObject> LoginPasswordAsync(JsonObject p, CancellationToken ct)
    {
        string phone = GetString(p, "phone");
        string password = GetString(p, "password");
        if (phone.Length == 0 || password.Length == 0)
        {
            return new JsonObject { ["ok"] = false, ["message"] = "请填写手机号和密码" };
        }
        var client = new NteClient();
        var (token, userId) = await client.LoginWithPasswordAsync(phone, password, ct).ConfigureAwait(false);
        var account = await client.BuildAccountFromLoginAsync(token, userId, ct).ConfigureAwait(false);
        return new JsonObject { ["ok"] = true, ["credential"] = JsonSerializer.Serialize(account) };
    }

    private static async Task<JsonObject> SignInAsync(JsonObject p, CancellationToken ct)
    {
        string credential = GetString(p, "credential", "token");
        if (credential.Length == 0)
        {
            return new JsonObject { ["ok"] = false, ["message"] = ProviderData.T("common.error.noCredential") };
        }
        NteAccount account = NteAccount.Parse(credential);
        var client = new NteClient(account.DeviceId);
        string accessToken = await client.RefreshAccessTokenAsync(account, ct).ConfigureAwait(false);

        string roleId = account.RoleIds.Count > 0 ? account.RoleIds[0] : "";
        // 社区签到 + 游戏签到
        var messages = new List<string>();
        string communityMsg = await client.AppSigninAsync(accessToken, account.Uid, account.DeviceId, ct).ConfigureAwait(false);
        messages.Add(communityMsg);
        string gameMsg = await client.GameSigninAsync(accessToken, roleId, account.GameId, ct).ConfigureAwait(false);
        messages.Add(gameMsg);

        return new JsonObject { ["ok"] = true, ["message"] = string.Join("；", messages) };
    }
}
