using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Neverness.Plugin;

internal static class CSharpProvider
{
    private const string PackId = "neverness-to-everness";
    private const string PackVersion = "1.1.0";

    private static readonly HashSet<string> OwnedMethods = new(StringComparer.Ordinal)
    {
        "ping",
        "community-model",
        "community-action",
        "gacha-model",
        "gacha-stats",
        "gacha-import",
        "gacha-export",
        "accounts",
        "account-switch",
    };

    internal static IReadOnlySet<string> HandledMethods => OwnedMethods;

    internal static async Task<string> InvokeAsync(string method, string paramsJson, CancellationToken ct)
    {
        try
        {
            JsonObject p;
            try
            {
                p = JsonNode.Parse(paramsJson) as JsonObject ?? new JsonObject();
            }
            catch
            {
                p = new JsonObject();
            }
            ProviderData.SetLanguage(p["ui_lang"]?.GetValue<string>());
            p["pack_id"] = PackId;

            object? result = method switch
            {
                "ping" => Ping(p),
                "community-model" => await CommunityMethods.CommunityModel(p, ct).ConfigureAwait(false),
                "community-action" => await CommunityMethods.CommunityAction(p, ct).ConfigureAwait(false),
                "gacha-model" => GachaMethods.GachaModel(p),
                "gacha-stats" => GachaMethods.GachaStats(p),
                "gacha-import" => GachaMethods.GachaImport(p),
                "gacha-export" => GachaMethods.GachaExport(p),
                "accounts" => Accounts(p),
                "account-switch" => SwitchAccount(p),
                _ => null,
            };
            if (result is null)
            {
                return Error("not_implemented", ProviderData.T("provider.error.notImplemented", method));
            }
            return Success(result);
        }
        catch (ProviderFailure ex)
        {
            return Error(ex.Category, ex.UserMessage, toast: ex.Category == ProviderFailure.Credential);
        }
        catch (Exception ex)
        {
            return Error("internal_error", $"{ex.GetType().Name}: {ex.Message}", toast: false);
        }
    }

    private static object Ping(JsonObject p)
    {
        string[] capabilities =
        [
            "community-model", "community-action", "gacha-model", "gacha-stats",
            "gacha-import", "gacha-export", "accounts", "account-switch",
        ];
        return new { pack = PackId, protocol = 1, version = PackVersion, capabilities };
    }

    private static object Accounts(JsonObject p)
    {
        string packId = ProviderUtil.Param(p, "pack_id");
        string server = ProviderUtil.Param(p, "server");
        string mapPath = NteAccountStore.MapPath(packId, server);
        return NteAccountStore.List(packId, server, mapPath);
    }

    private static object SwitchAccount(JsonObject p)
    {
        string packId = ProviderUtil.Param(p, "pack_id");
        string server = ProviderUtil.Param(p, "server");
        string id = ProviderUtil.Param(p, "account", "id");
        if (id.Length == 0)
        {
            throw new InvalidOperationException(ProviderData.T("account.error.accountNotFound"));
        }
        string mapPath = NteAccountStore.MapPath(packId, server);
        if (id == "current")
        {
            return NteAccountStore.List(packId, server, mapPath);
        }
        return NteAccountStore.Switch(packId, server, id, mapPath);
    }

    private static string Success(object result)
    {
        var node = JsonSerializer.SerializeToNode(result) ?? new JsonObject();
        var envelope = new JsonObject { ["ok"] = true, ["result"] = node };
        if (node is JsonObject obj && obj["toast"] is JsonObject toast)
        {
            envelope["toast"] = toast.DeepClone();
            obj.Remove("toast");
        }
        return envelope.ToJsonString();
    }

    internal static string Error(string code, string message, bool toast = false)
    {
        var envelope = new JsonObject
        {
            ["ok"] = false,
            ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
        };
        if (toast)
        {
            envelope["toast"] = new JsonObject { ["message"] = message, ["severity"] = "error" };
        }
        return envelope.ToJsonString();
    }
}
