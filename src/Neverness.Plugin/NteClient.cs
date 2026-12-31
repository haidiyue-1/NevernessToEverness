using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Neverness.Plugin;

/// <summary>
/// 异环（Neverness to Everness）官方助手「塔吉多」签到 / 登录协议客户端。
/// 协议对照参考 nte.py（laohu SDK + bbs-api.tajiduo.com 用户中心）。
/// </summary>
public sealed class NteClient
{
    public const string AppId = "10550";
    public const string UserCenterAppId = "10551";
    public const string Secret = "89155cc4e8634ec5b1b6364013b23e3e";
    public const string DeviceType = "LGE-AN10";
    public const string Type = "16";
    public const string DeviceName = "LGE-AN10";
    public const string VersionCode = "1";
    public const string AreaCodeId = "1";
    public const string DeviceSys = "12";
    public const string DeviceModel = "LGE-AN10";
    public const string SdkVersion = "4.129.0";
    public const string Bid = "com.pwrd.htassistant";
    public const string ChannelId = "1";
    public const string UserCenterAppVersion = "1.2.5";
    public const string UserCenterDsSecret = "pUds3dfMkl";
    public const string DefaultGameId = "1289";
    public const string CommunityId = "1";

    private const string OkHttpUa = "okhttp/4.12.0";

    private const string SendCaptchaUrl = "https://user.laohu.com/m/newApi/sendPhoneCaptchaWithOutLogin";
    private const string CheckCaptchaUrl = "https://user.laohu.com/m/newApi/checkPhoneCaptchaWithOutLogin";
    private const string LoginUrl = "https://user.laohu.com/openApi/sms/new/login";
    private const string SecurePasswordLoginUrl = "https://user.laohu.com/openApi/secureLogin";
    private const string UserCenterLoginUrl = "https://bbs-api.tajiduo.com/usercenter/api/login";
    private const string RefreshTokenUrl = "https://bbs-api.tajiduo.com/usercenter/api/refreshToken";
    private const string GetGameRolesUrl = "https://bbs-api.tajiduo.com/usercenter/api/v2/getGameRoles";
    private const string AppSigninUrl = "https://bbs-api.tajiduo.com/apihub/api/signin";
    private const string GameSigninUrl = "https://bbs-api.tajiduo.com/apihub/awapi/sign";
    private const string GameSigninStateUrl = "https://bbs-api.tajiduo.com/apihub/awapi/signin/state";
    private const string GameSignRewardsUrl = "https://bbs-api.tajiduo.com/apihub/awapi/sign/rewards";

    private static readonly Dictionary<string, string> BaseHeaders = new()
    {
        ["platform"] = "android",
        ["Content-Type"] = "application/x-www-form-urlencoded",
    };

    private string _deviceId;

    public NteClient(string? deviceId = null)
    {
        _deviceId = string.IsNullOrWhiteSpace(deviceId) ? RandomDeviceId() : deviceId.Trim();
    }

    // ---- 工具 ----

    public static string RandomDeviceId() => Guid.NewGuid().ToString("N");

    private static string Md5(string text)
        => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static string Md5Bytes(byte[] data)
        => Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant();

    public static string SignWithSecret(IDictionary<string, string> parameters, string secret)
    {
        var sorted = parameters.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var sb = new StringBuilder();
        foreach (string key in sorted) sb.Append(parameters[key]);
        return Md5(sb + secret);
    }

    public static string Sign(IDictionary<string, string> parameters) => SignWithSecret(parameters, Secret);

    private static string UserCenterDs()
    {
        string timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        string alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var nonce = new char[8];
        for (int i = 0; i < 8; i++) nonce[i] = alphabet[Random.Shared.Next(alphabet.Length)];
        string nonceStr = new string(nonce);
        string digest = Md5(timestamp + nonceStr + UserCenterAppVersion + UserCenterDsSecret);
        return $"{timestamp},{nonceStr},{digest}";
    }

    private static string AesEncryptWithSecret(string text, string secret)
    {
        byte[] key = Encoding.UTF8.GetBytes(secret.Substring(secret.Length - 16));
        byte[] data = Encoding.UTF8.GetBytes(text);
        // PKCS#7 padding to 128-bit blocks
        int pad = 16 - data.Length % 16;
        var padded = new byte[data.Length + pad];
        Array.Copy(data, padded, data.Length);
        for (int i = 0; i < pad; i++) padded[data.Length + i] = (byte)pad;
        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        using var enc = aes.CreateEncryptor();
        byte[] encrypted = enc.TransformFinalBlock(padded, 0, padded.Length);
        return Convert.ToBase64String(encrypted);
    }

    private static string AesEncrypt(string text) => AesEncryptWithSecret(text, Secret);

    private static bool IsOk(JsonElement resp)
        => resp.ValueKind == JsonValueKind.Object && ProviderUtil.GetInt(resp, "code") == 0;

    private static string Message(JsonElement resp)
        => ProviderUtil.GetString(resp, "message").Length > 0
            ? ProviderUtil.GetString(resp, "message")
            : ProviderUtil.GetString(resp, "msg");

    private static bool IsAlreadySigned(string message)
        => message.Contains("已签到") || message.Contains("签到过") || message.Contains("重复签到");

    private static string GetString(JsonElement obj, string name)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v)
           && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static string GetString(JsonObject obj, string name)
        => obj[name] is JsonNode node && node.GetValueKind() == JsonValueKind.String
            ? node.GetValue<string>() ?? "" : "";

    private static JsonElement GetResult(JsonElement resp)
        => resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("result", out var r)
            ? r : default;

    private static string OkHttpHeaders(JsonElement _) => OkHttpUa;

    private Dictionary<string, string> UserCenterHeaders(string? authorization, string uid, string deviceId)
    {
        var headers = new Dictionary<string, string>
        {
            ["Accept"] = "application/json, text/plain, */*",
            ["deviceId"] = deviceId,
            ["appVersion"] = UserCenterAppVersion,
            ["uid"] = string.IsNullOrEmpty(uid) ? "0" : uid,
            ["debug-uid"] = "3",
            ["ds"] = UserCenterDs(),
            ["User-Agent"] = OkHttpUa,
        };
        headers["Authorization"] = authorization ?? "";
        return headers;
    }

    // ---- 登录 ----

    public async Task SendCaptchaAsync(string phone, CancellationToken ct)
    {
        var data = new Dictionary<string, string>
        {
            ["deviceType"] = DeviceType,
            ["type"] = Type,
            ["deviceId"] = _deviceId,
            ["deviceName"] = DeviceName,
            ["versionCode"] = VersionCode,
            ["t"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
            ["areaCodeId"] = AreaCodeId,
            ["appId"] = AppId,
            ["deviceSys"] = DeviceSys,
            ["cellphone"] = phone,
            ["deviceModel"] = DeviceModel,
            ["sdkVersion"] = SdkVersion,
            ["bid"] = Bid,
            ["channelId"] = ChannelId,
        };
        data["sign"] = Sign(data);
        JsonElement resp = await HttpJsonClient.Form(SendCaptchaUrl, data, BaseHeaders, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.sendCodeFailed", Message(resp)));
        }
    }

    public async Task CheckCaptchaAsync(string phone, string code, CancellationToken ct)
    {
        var data = new Dictionary<string, string>
        {
            ["deviceType"] = DeviceType,
            ["deviceId"] = _deviceId,
            ["deviceName"] = DeviceName,
            ["versionCode"] = VersionCode,
            ["t"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
            ["captcha"] = code,
            ["appId"] = AppId,
            ["deviceSys"] = DeviceSys,
            ["cellphone"] = phone,
            ["deviceModel"] = DeviceModel,
            ["sdkVersion"] = SdkVersion,
            ["bid"] = Bid,
            ["channelId"] = ChannelId,
        };
        data["sign"] = Sign(data);
        JsonElement resp = await HttpJsonClient.Form(CheckCaptchaUrl, data, BaseHeaders, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.wrongCode", Message(resp)));
        }
    }

    public async Task<(string Token, string UserId)> LoginAsync(string phone, string code, CancellationToken ct)
    {
        var data = new Dictionary<string, string>
        {
            ["deviceType"] = DeviceType,
            ["idfa"] = "",
            ["sign"] = "",
            ["adm"] = "",
            ["type"] = Type,
            ["deviceId"] = _deviceId,
            ["version"] = VersionCode,
            ["deviceName"] = DeviceName,
            ["mac"] = "",
            ["t"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(),
            ["areaCodeId"] = AreaCodeId,
            ["captcha"] = AesEncrypt(code),
            ["appId"] = AppId,
            ["deviceSys"] = DeviceSys,
            ["cellphone"] = AesEncrypt(phone),
            ["deviceModel"] = DeviceModel,
            ["sdkVersion"] = SdkVersion,
            ["bid"] = Bid,
            ["channelId"] = ChannelId,
        };
        data["sign"] = Sign(data);
        JsonElement resp = await HttpJsonClient.Form(LoginUrl, data, BaseHeaders, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.failed") + "：" + Message(resp));
        }
        JsonElement result = GetResult(resp);
        string token = GetString(result, "token");
        string userId = GetString(result, "userId");
        if (token.Length == 0 || userId.Length == 0)
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.noToken"));
        }
        return (token, userId);
    }

    public async Task<(string Token, string UserId)> LoginWithPasswordAsync(string phone, string password, CancellationToken ct)
    {
        var data = new Dictionary<string, string>
        {
            ["deviceType"] = "Pixel 6",
            ["idfa"] = "",
            ["adm"] = "",
            ["deviceId"] = _deviceId,
            ["version"] = "17",
            ["deviceName"] = "Pixel 6",
            ["mac"] = "",
            ["t"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(),
            ["appId"] = AppId,
            ["deviceSys"] = "14",
            ["username"] = AesEncrypt(phone),
            ["password"] = AesEncrypt(password),
            ["deviceModel"] = "Pixel 6",
            ["sdkVersion"] = "4.327.0",
            ["bid"] = Bid,
            ["channelId"] = ChannelId,
        };
        data["sign"] = Sign(data);
        var headers = new Dictionary<string, string>
        {
            ["Content-Type"] = "application/x-www-form-urlencoded;charset=UTF-8",
            ["User-Agent"] = "LaohuSDK/4.327.0 (android os 14;mobile manufacturer Google; model Pixel 6) ",
            ["robot-auth-type"] = "2",
        };
        JsonElement resp = await HttpJsonClient.Form(SecurePasswordLoginUrl, data, headers, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.wrongPassword", Message(resp)));
        }
        JsonElement result = GetResult(resp);
        string token = GetString(result, "token");
        string userId = GetString(result, "userId");
        if (token.Length == 0 || userId.Length == 0)
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.noToken"));
        }
        return (token, userId);
    }

    public async Task<NteAccount> BuildAccountFromLoginAsync(string token, string userId, CancellationToken ct)
    {
        JsonObject userCenter = await UserCenterLoginAsync(token, userId, ct).ConfigureAwait(false);
        string refreshToken = GetString(userCenter, "refreshToken");
        string uid = GetString(userCenter, "uid");
        if (refreshToken.Length == 0)
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.failed"));
        }
        var account = new NteAccount
        {
            RefreshToken = refreshToken,
            Uid = uid,
            DeviceId = _deviceId,
            GameId = DefaultGameId,
        };
        try
        {
            account.RoleIds = await GetGameRoleIdsAsync(GetString(userCenter, "accessToken"), uid, _deviceId, DefaultGameId, ct).ConfigureAwait(false);
        }
        catch
        {
            account.RoleIds = new List<string>();
        }
        return account;
    }

    // ---- 用户中心 ----

    private async Task<JsonObject> UserCenterLoginAsync(string token, string userId, CancellationToken ct)
    {
        var headers = UserCenterHeaders("", userId, _deviceId);
        var payload = new Dictionary<string, string>
        {
            ["token"] = token,
            ["userIdentity"] = userId,
            ["appId"] = UserCenterAppId,
        };
        JsonElement resp = await HttpJsonClient.Form(UserCenterLoginUrl, payload, headers, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.failed") + "：" + Message(resp));
        }
        JsonElement data = resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("data", out var d)
            ? d : default;
        var obj = data.ValueKind == JsonValueKind.Object ? JsonNode.Parse(data.GetRawText())!.AsObject() : new JsonObject();
        if (GetString(data, "accessToken").Length == 0 || GetString(data, "refreshToken").Length == 0)
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.noToken"));
        }
        return obj;
    }

    public async Task<string> RefreshAccessTokenAsync(NteAccount account, CancellationToken ct)
    {
        var headers = UserCenterHeaders(account.RefreshToken, account.Uid, account.DeviceId);
        JsonElement resp = await HttpJsonClient.Form(RefreshTokenUrl, new Dictionary<string, string>(), headers, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            string msg = Message(resp);
            if (msg.Contains("402") || msg.Contains("refreshToken")) msg = ProviderData.T("login.refreshExpired");
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.failed") + "：" + msg);
        }
        JsonElement data = resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("data", out var d)
            ? d : default;
        string accessToken = GetString(data, "accessToken");
        string refreshToken = GetString(data, "refreshToken");
        if (accessToken.Length == 0)
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("login.noToken"));
        }
        if (refreshToken.Length > 0) account.RefreshToken = refreshToken;
        if (GetString(data, "uid").Length > 0) account.Uid = GetString(data, "uid");
        return accessToken;
    }

    public async Task<List<string>> GetGameRoleIdsAsync(string accessToken, string uid, string deviceId, string gameId, CancellationToken ct)
    {
        var headers = new Dictionary<string, string>
        {
            ["Accept"] = "application/json",
            ["platform"] = "android",
            ["authorization"] = accessToken,
            ["uid"] = uid,
            ["deviceid"] = deviceId,
            ["appversion"] = UserCenterAppVersion,
            ["ds"] = UserCenterDs(),
            ["User-Agent"] = OkHttpUa,
        };
        string url = GetGameRolesUrl + "?gameId=" + Uri.EscapeDataString(gameId);
        JsonElement resp = await HttpJsonClient.Get(url, headers, ct).ConfigureAwait(false);
        if (!IsOk(resp)) return new List<string>();
        JsonElement data = resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("data", out var d)
            ? d : default;
        var roles = new List<string>();
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("roles", out var rolesEl)
            && rolesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var role in rolesEl.EnumerateArray())
            {
                string roleId = GetString(role, "roleId").Trim();
                if (roleId.Length > 0 && !roles.Contains(roleId)) roles.Add(roleId);
            }
        }
        return roles;
    }

    // ---- 签到 ----

    private Dictionary<string, string> SignHeaders(string accessToken, string uid, string deviceId)
    {
        var headers = new Dictionary<string, string>
        {
            ["Accept"] = "application/json",
            ["authorization"] = accessToken,
            ["uid"] = uid,
            ["deviceid"] = deviceId,
            ["appversion"] = UserCenterAppVersion,
            ["ds"] = UserCenterDs(),
            ["User-Agent"] = OkHttpUa,
        };
        return headers;
    }

    public async Task<string> AppSigninAsync(string accessToken, string uid, string deviceId, CancellationToken ct)
    {
        var headers = SignHeaders(accessToken, uid, deviceId);
        var payload = new Dictionary<string, string> { ["communityId"] = CommunityId };
        JsonElement resp = await HttpJsonClient.Form(AppSigninUrl, payload, headers, ct).ConfigureAwait(false);
        if (IsOk(resp))
        {
            JsonElement data = resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("data", out var d)
                ? d : default;
            string exp = GetString(data, "exp");
            string coin = GetString(data, "goldCoin");
            return ProviderData.T("sign.communityOk", exp, coin);
        }
        string msg = Message(resp);
        if (IsAlreadySigned(msg)) return ProviderData.T("sign.communityAlready");
        return ProviderData.T("sign.failed", msg);
    }

    public async Task<JsonObject> GameSignStateAsync(string accessToken, string gameId, CancellationToken ct)
    {
        string url = GameSigninStateUrl + "?gameId=" + Uri.EscapeDataString(gameId);
        JsonElement resp = await HttpJsonClient.Get(url, new Dictionary<string, string> { ["Authorization"] = accessToken }, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            throw new ProviderFailure(ProviderFailure.Internal, ProviderData.T("sign.failed", Message(resp)));
        }
        JsonElement data = resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("data", out var d)
            ? d : default;
        return data.ValueKind == JsonValueKind.Object ? JsonNode.Parse(data.GetRawText())!.AsObject() : new JsonObject();
    }

    private static List<JsonObject> RewardItems(JsonElement data)
    {
        var items = new List<JsonObject>();
        if (data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object) items.Add(JsonNode.Parse(item.GetRawText())!.AsObject());
            }
        }
        else if (data.ValueKind == JsonValueKind.Object)
        {
            foreach (string key in new[] { "items", "rewards", "list" })
            {
                if (data.TryGetProperty(key, out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in arr.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object) items.Add(JsonNode.Parse(item.GetRawText())!.AsObject());
                    }
                    break;
                }
            }
        }
        return items;
    }

    public async Task<List<JsonObject>> GameSignRewardsAsync(string accessToken, string roleId, string gameId, CancellationToken ct)
    {
        string url = GameSignRewardsUrl + "?gameId=" + Uri.EscapeDataString(gameId);
        if (!string.IsNullOrEmpty(roleId)) url += "&roleId=" + Uri.EscapeDataString(roleId);
        JsonElement resp = await HttpJsonClient.Get(url, new Dictionary<string, string> { ["Authorization"] = accessToken }, ct).ConfigureAwait(false);
        if (!IsOk(resp))
        {
            return new List<JsonObject>();
        }
        JsonElement data = resp.ValueKind == JsonValueKind.Object && resp.TryGetProperty("data", out var d)
            ? d : default;
        return RewardItems(data);
    }

    private static string FormatRewardItem(JsonObject item)
    {
        string name = ProviderUtil.GetString(JsonDocument.Parse(item.ToJsonString()).RootElement, "name");
        if (name.Length == 0) name = ProviderUtil.GetString(JsonDocument.Parse(item.ToJsonString()).RootElement, "itemName");
        if (name.Length == 0) name = ProviderUtil.GetString(JsonDocument.Parse(item.ToJsonString()).RootElement, "title");
        if (name.Length == 0) return "";
        string num = "";
        foreach (string key in new[] { "num", "count", "quantity" })
        {
            if (item[key] is JsonNode n && n.GetValueKind() == JsonValueKind.Number) { num = n.ToJsonString(); break; }
            if (item[key] is JsonNode s && s.GetValueKind() == JsonValueKind.String) { num = s.GetValue<string>()!; break; }
        }
        return num.Length == 0 ? name : $"{name}x{num}";
    }

    private async Task<string> TodayRewardAsync(string accessToken, string roleId, string gameId, JsonObject? state, CancellationToken ct)
    {
        JsonObject st = state ?? await GameSignStateAsync(accessToken, gameId, ct).ConfigureAwait(false);
        int days = 0;
        if (st["days"] is JsonNode daysNode && daysNode.GetValueKind() == JsonValueKind.Number)
        {
            days = daysNode.GetValue<int>();
        }
        if (days <= 0) return "";
        var rewards = await GameSignRewardsAsync(accessToken, roleId, gameId, ct).ConfigureAwait(false);
        if (rewards.Count < days) return "";
        return FormatRewardItem(rewards[days - 1]);
    }

    public async Task<string> GameSigninAsync(string accessToken, string roleId, string gameId, CancellationToken ct)
    {
        var headers = new Dictionary<string, string>(BaseHeaders)
        {
            ["authorization"] = accessToken,
            ["appversion"] = UserCenterAppVersion,
            ["User-Agent"] = OkHttpUa,
        };

        var candidates = new List<string>();
        if (!string.IsNullOrEmpty(gameId)) candidates.Add(gameId);
        candidates.Add(DefaultGameId);
        candidates.Add("1289");
        candidates.Add("1257");
        var tried = new List<string>();
        foreach (string gid in candidates.Distinct())
        {
            var payload = new Dictionary<string, string> { ["roleId"] = roleId, ["gameId"] = gid };
            JsonElement resp = await HttpJsonClient.Form(GameSigninUrl, payload, headers, ct).ConfigureAwait(false);
            if (IsOk(resp))
            {
                string reward = "";
                try { reward = await TodayRewardAsync(accessToken, roleId, gid, null, ct).ConfigureAwait(false); }
                catch { }
                return reward.Length > 0
                    ? ProviderData.T("sign.gameOk", gid) + "，" + reward
                    : ProviderData.T("sign.gameOk", gid);
            }
            string msg = Message(resp);
            if (IsAlreadySigned(msg))
            {
                string reward = "";
                try
                {
                    var state = await GameSignStateAsync(accessToken, gid, ct).ConfigureAwait(false);
                    bool todaySign = state["todaySign"] is JsonNode ts && ts.GetValueKind() == JsonValueKind.True;
                    if (todaySign)
                    {
                        reward = await TodayRewardAsync(accessToken, roleId, gid, state, ct).ConfigureAwait(false);
                        return reward.Length > 0
                            ? ProviderData.T("sign.gameAlready") + "，" + reward
                            : ProviderData.T("sign.gameAlready");
                    }
                }
                catch { }
                tried.Add("gameId=" + gid + " 返回“" + msg + "”");
                continue;
            }
            tried.Add("gameId=" + gid + ": " + msg);
        }
        return ProviderData.T("sign.failed", string.Join("；", tried));
    }
}

/// <summary>NTE 账号凭证（持久化为 JSON 字符串）。</summary>
public sealed class NteAccount
{
    public string RefreshToken { get; set; } = "";
    public string Uid { get; set; } = "";
    public string DeviceId { get; set; } = "";
    public string GameId { get; set; } = NteClient.DefaultGameId;
    public List<string> RoleIds { get; set; } = new();

    public static NteAccount Parse(string credential)
    {
        string text = (credential ?? "").Trim();
        if (text.Length == 0) throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("common.error.noCredential"));
        // 支持纯 refreshToken 字符串或 JSON 对象
        if (!text.StartsWith("{"))
        {
            return new NteAccount { RefreshToken = text, DeviceId = NteClient.RandomDeviceId(), GameId = NteClient.DefaultGameId };
        }
        try
        {
            var node = JsonNode.Parse(text)!.AsObject();
            string refreshToken = Text(node, "refreshToken", "token");
            if (refreshToken.Length == 0)
            {
                throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("common.error.noCredential"));
            }
            var account = new NteAccount
            {
                RefreshToken = refreshToken,
                Uid = Text(node, "uid"),
                DeviceId = Text(node, "deviceId", "deviceid").Length > 0 ? Text(node, "deviceId", "deviceid") : NteClient.RandomDeviceId(),
                GameId = Text(node, "gameId", "game_id").Length > 0 ? Text(node, "gameId", "game_id") : NteClient.DefaultGameId,
            };
            if (node["roleIds"] is JsonArray roleArr)
            {
                foreach (var r in roleArr)
                {
                    string id = r?.GetValue<string>()?.Trim() ?? "";
                    if (id.Length > 0 && !account.RoleIds.Contains(id)) account.RoleIds.Add(id);
                }
            }
            else if (Text(node, "roleId").Length > 0)
            {
                account.RoleIds.Add(Text(node, "roleId"));
            }
            return account;
        }
        catch (ProviderFailure) { throw; }
        catch
        {
            throw new ProviderFailure(ProviderFailure.Credential, ProviderData.T("common.error.credentialInvalid"));
        }
    }

    private static string Text(JsonObject node, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (node[key] is JsonNode n && n.GetValueKind() == JsonValueKind.String)
            {
                string value = n.GetValue<string>()?.Trim() ?? "";
                if (value.Length > 0) return value;
            }
        }
        return "";
    }
}
