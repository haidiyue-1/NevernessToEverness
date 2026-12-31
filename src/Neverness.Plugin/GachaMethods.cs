using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Neverness.Plugin;

/// <summary>
/// 异环抽卡模块：gacha-model / gacha-stats / gacha-import / gacha-export。
/// 数据源为 nte-gacha-exporter 导出的 public JSON（nte-gacha-export 格式），
/// 通过宿主的 gacha-import 写入本地缓存（data_dir），gacha-model 据此构建 WinUI 模型。
/// 异环无 6 星：5 星（橙）为顶，4 星（紫）、3 星（蓝）。
/// </summary>
public static class GachaMethods
{
    private const int CacheVersion = 2;
    private const string CachePrefix = "gacha-";

    // ---- 文本工具 ----

    private static string GText(JsonNode? node)
        => node is null ? "" : node.GetValueKind() switch
        {
            JsonValueKind.String => node.GetValue<string>() ?? "",
            JsonValueKind.Number => node.ToJsonString(),
            _ => "",
        };

    private static int? GInt(JsonNode? node)
    {
        if (node is null) return null;
        if (node.GetValueKind() == JsonValueKind.Number && node.AsValue().TryGetValue<int>(out int n)) return n;
        if (node.GetValueKind() == JsonValueKind.String && int.TryParse(node.GetValue<string>()?.Trim(), out n)) return n;
        return null;
    }

    private static bool GBool(JsonNode? node)
        => node is not null && node.GetValueKind() == JsonValueKind.True;

    private static JsonArray GArray(IEnumerable<JsonObject> items)
    {
        var array = new JsonArray();
        foreach (var item in items) array.Add(item);
        return array;
    }

    private static string Param(JsonObject p, params string[] keys)
        => ProviderUtil.Param(p, keys);

    // ---- 缓存 ----

    private static string CacheKey(JsonObject p)
    {
        string credential = Param(p, "credential", "token");
        string dataDir = Param(p, "data_dir");
        if (dataDir.Length == 0)
        {
            // 宿主 gacha-import 会传 data_dir；缺省时用 pack 相对目录兜底
            dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "gamepacks", "neverness-to-everness");
        }
        string seed = credential.Length > 0 ? credential : "default";
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(seed)))[..16].ToLowerInvariant();
        return Path.Combine(dataDir, CachePrefix + hash + ".json");
    }

    private static JsonObject? LoadCache(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8)) as JsonObject;
        }
        catch
        {
            return null;
        }
    }

    private static void SaveCache(string path, JsonObject cache)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, cache.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
    }

    // ---- UGF 解析（nte-gacha-export 格式） ----

    private static List<NtePull> ParseRecords(JsonObject ugf)
    {
        var rows = new List<NtePull>();
        JsonArray? list = null;
        if (ugf["nte"] is JsonObject nte && nte["list"] is JsonArray l) list = l;
        else if (ugf["list"] is JsonArray l2) list = l2;
        else if (ugf["accounts"] is JsonArray accounts && accounts.Count > 0
                 && accounts[0] is JsonObject account && account["records"] is JsonArray l3) list = l3;

        if (list is null) return rows;

        foreach (var node in list)
        {
            if (node is not JsonObject rec) continue;
            string recordType = GText(rec["record_type"]).Trim().ToLowerInvariant();
            string poolId = GText(rec["pool_id"]).Trim();
            string lotteryId = GText(rec["lottery_id"]).Trim();
            string poolName = GText(rec["pool_name"]).Trim();
            if (poolName.Length == 0) poolName = GText(rec["pool_label"]).Trim();

            int? rarity = GInt(rec["rarity"]);
            string itemId = GText(rec["item_id"]).Trim();
            string itemName = GText(rec["item_name"]).Trim();

            // 只保留角色 / 抽卡条目；跳过 roll_points（兑换点数行）
            string itemIdLower = itemId.ToLowerInvariant();
            bool isMonopoly = recordType == "monopoly" || lotteryId.Length > 0;
            bool isFork = recordType == "fork" || poolId.StartsWith("ForkLottery_", StringComparison.Ordinal);
            string kind = isFork ? "fork" : isMonopoly ? "monopoly" : "standard";

            rows.Add(new NtePull
            {
                Pool = poolId,
                LotteryId = lotteryId,
                PoolName = poolName.Length > 0 ? poolName : (lotteryId.Length > 0 ? lotteryId : poolId),
                Kind = kind,
                ItemId = itemId,
                Name = itemName,
                Rarity = rarity,
                Count = GInt(rec["count"]) ?? 1,
                Time = GText(rec["time"]),
                Seq = GText(rec["source_order"]),
                RecordId = GText(rec["record_id"]),
            });
        }

        // 按时间排序；时间格式 "2026-04-30 17:02:15"
        return rows
            .OrderBy(r => r.Time, StringComparer.Ordinal)
            .ThenBy(r => TrySeq(r.Seq))
            .ToList();
    }

    private static long TrySeq(string seq)
        => long.TryParse(seq, out long n) ? n : long.MaxValue;

    private sealed class NtePull
    {
        internal string Pool = "";
        internal string LotteryId = "";
        internal string PoolName = "";
        internal string Kind = "";
        internal string ItemId = "";
        internal string Name = "";
        internal int? Rarity;
        internal int Count;
        internal string Time = "";
        internal string Seq = "";
        internal string RecordId = "";
    }

    // ---- 计算 ----

    private static Dictionary<int, int> CountRarity(List<NtePull> pulls)
    {
        var counts = new Dictionary<int, int> { [5] = 0, [4] = 0, [3] = 0 };
        foreach (var pull in pulls)
        {
            if (pull.Rarity is int r && counts.ContainsKey(r)) counts[r]++;
        }
        return counts;
    }

    // 5 星（顶）从尾部计保底；NTE monopoly 90、fork 80
    private static int PityFromEnd(List<NtePull> pulls, int cap, bool perLottery = true)
    {
        int count = 0;
        var latest = pulls.Count > 0 ? pulls[^1] : null;
        for (int i = pulls.Count - 1; i >= 0; i--)
        {
            var pull = pulls[i];
            if (perLottery && latest is not null && !string.Equals(pull.LotteryId, latest.LotteryId, StringComparison.Ordinal)
                && pull.Kind == "monopoly") break;
            if (pull.Rarity == 5) break;
            count++;
            if (count >= cap) return cap;
        }
        return count;
    }

    private static string SliceTime(string time)
    {
        string text = (time ?? "").Replace('T', ' ').Trim();
        if (text.Length > 19) text = text[..19];
        return text;
    }

    private static List<JsonObject> FiveHistory(List<NtePull> pulls)
    {
        var history = new List<JsonObject>();
        int pity = 0;
        var prevLottery = "";
        foreach (var pull in pulls)
        {
            if (pull.Kind == "monopoly" && prevLottery.Length > 0
                && !string.Equals(pull.LotteryId, prevLottery, StringComparison.Ordinal)) pity = 0;
            prevLottery = pull.LotteryId;
            pity++;
            if (pull.Rarity == 5)
            {
                history.Add(new JsonObject
                {
                    ["time"] = SliceTime(pull.Time),
                    ["name"] = pull.Name.Length > 0 ? pull.Name : pull.ItemId,
                    ["pity"] = pity,
                    ["tag"] = "",
                    ["tagKey"] = "five",
                    ["pool"] = pull.PoolName,
                });
                pity = 0;
            }
        }
        history.Reverse();
        return history;
    }

    private static List<JsonObject> FourHistory(List<NtePull> pulls)
    {
        var history = new List<JsonObject>();
        int pity = 0;
        foreach (var pull in pulls)
        {
            pity++;
            if (pull.Rarity == 4)
            {
                history.Add(new JsonObject
                {
                    ["time"] = SliceTime(pull.Time),
                    ["name"] = pull.Name.Length > 0 ? pull.Name : pull.ItemId,
                    ["pity"] = pity,
                    ["current"] = false,
                    ["tag"] = "",
                });
                pity = 0;
            }
            else if (pull.Rarity == 5)
            {
                pity = 0;
            }
        }
        history.Reverse();
        return history;
    }

    private static string AvgFive(List<NtePull> pulls, int tail)
    {
        int five = pulls.Count(p => p.Rarity == 5);
        if (five == 0) return "—";
        return ((pulls.Count - tail) / (double)five).ToString("F1", CultureInfo.InvariantCulture);
    }

    // ---- 模型 ----

    public static JsonObject GachaModel(JsonObject p)
    {
        string dataDir = Param(p, "data_dir");
        string lang = Param(p, "lang").Trim();
        if (lang.Length == 0) lang = "zh-Hans";

        // 注意：不提供 sync.paste —— 宿主会据此显示 Menu_Paste，点击调用未实现的 gacha-url。
        // NTE 走 Menu_Import 文件导入，恒可见。log=false 隐藏 Menu_Log。
        var sync = new JsonObject
        {
            ["log"] = false,
        };

        string cachePath = CacheKey(p);
        var cache = LoadCache(cachePath);
        var ugf = cache?["ugf"] as JsonObject;

        if (ugf is null)
        {
            return new JsonObject
            {
                ["needsSync"] = true,
                ["syncHint"] = ProviderData.T("gacha.needsSync"),
                ["sync"] = sync,
                ["account"] = new JsonObject { ["uid"] = "", ["display"] = "", ["subtitle"] = "" },
                ["pools"] = new JsonArray(),
                ["items"] = new JsonArray(),
            };
        }

        var rows = ParseRecords(ugf);
        if (rows.Count == 0)
        {
            return new JsonObject
            {
                ["needsSync"] = true,
                ["syncHint"] = ProviderData.T("gacha.needsSync"),
                ["sync"] = sync,
                ["account"] = new JsonObject { ["uid"] = "", ["display"] = "", ["subtitle"] = "" },
                ["pools"] = new JsonArray(),
                ["items"] = new JsonArray(),
            };
        }

        string uid = GText(cache?["uid"]);
        var pools = BuildPools(rows);
        var items = BuildItems(rows);

        return new JsonObject
        {
            ["demo"] = false,
            ["language"] = lang,
            ["account"] = new JsonObject
            {
                ["uid"] = uid.Length > 0 ? uid : "—",
                ["display"] = uid.Length > 0 ? uid : "—",
                ["subtitle"] = "",
            },
            ["pools"] = GArray(pools),
            ["items"] = GArray(items),
            ["languages"] = GachaLanguages(),
            ["sync"] = sync,
        };
    }

    private static JsonArray GachaLanguages()
        => new JsonArray
        {
            new JsonObject { ["code"] = "zh-Hans", ["label"] = "简体中文" },
            new JsonObject { ["code"] = "zh-Hant", ["label"] = "繁體中文" },
            new JsonObject { ["code"] = "en", ["label"] = "English" },
            new JsonObject { ["code"] = "ja", ["label"] = "日本語" },
            new JsonObject { ["code"] = "ko", ["label"] = "한국어" },
        };

    private static List<JsonObject> BuildPools(List<NtePull> rows)
    {
        var groups = new Dictionary<string, (string Label, List<NtePull> Rows)>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var pull in rows)
        {
            string key = pull.Kind == "monopoly" ? "lottery:" + pull.LotteryId : "pool:" + pull.Pool;
            if (!groups.TryGetValue(key, out var group))
            {
                string label = pull.PoolName.Length > 0 ? pull.PoolName
                    : (pull.LotteryId.Length > 0 ? pull.LotteryId : pull.Pool);
                group = (label, new List<NtePull>());
                groups[key] = group;
                order.Add(key);
            }
            group.Rows.Add(pull);
        }

        var pools = new List<JsonObject>();
        foreach (string key in order)
        {
            var (label, pulls) = groups[key];
            if (pulls.Count == 0) continue;
            int total = pulls.Count;
            var counts = CountRarity(pulls);
            bool isFork = key.StartsWith("pool:", StringComparison.Ordinal) && pulls[0].Kind == "fork";
            int guarantee = isFork ? 80 : 90;
            int pityPoint = isFork ? 60 : 66;
            int pity = Math.Min(PityFromEnd(pulls, guarantee), guarantee);

            var items6 = new List<JsonObject>
            {
                new JsonObject
                {
                    ["name"] = ProviderData.T("gacha.chrome.pity"),
                    ["pity"] = pity,
                    ["up"] = false,
                    ["time"] = "",
                    ["current"] = true,
                    ["tag"] = "",
                },
            };
            foreach (var row in FiveHistory(pulls))
            {
                items6.Add(new JsonObject
                {
                    ["name"] = GText(row["name"]),
                    ["pity"] = row["pity"]?.DeepClone(),
                    ["mark"] = "",
                    ["markColor"] = "",
                    ["time"] = GText(row["time"]),
                    ["current"] = false,
                    ["tag"] = "",
                });
            }

            string Pct(int value) => total > 0
                ? $"{value} [{(value / (double)total * 100).ToString("F2", CultureInfo.InvariantCulture)}%]"
                : "0 [0.00%]";

            var statRows = new List<JsonObject>
            {
                new JsonObject
                {
                    ["label"] = ProviderData.T("gacha.chrome.rAvg"),
                    ["value"] = AvgFive(pulls, pity),
                    ["color"] = "avg",
                },
                new JsonObject { ["label"] = "5★", ["value"] = Pct(counts[5]), ["color"] = "s5" },
                new JsonObject { ["label"] = "4★", ["value"] = Pct(counts[4]), ["color"] = "s4" },
                new JsonObject { ["label"] = "3★", ["value"] = Pct(counts[3]), ["color"] = "s3" },
            };

            string start = SliceTime(pulls[0].Time);
            string end = SliceTime(pulls[^1].Time);

            pools.Add(new JsonObject
            {
                ["id"] = key,
                ["name"] = label,
                ["range"] = $"{start} - {end}",
                ["total"] = total.ToString(CultureInfo.InvariantCulture),
                ["rows"] = GArray(statRows),
                ["tabs"] = new JsonArray
                {
                    new JsonObject { ["label"] = "5★", ["items"] = GArray(items6) },
                    new JsonObject { ["label"] = "4★", ["items"] = GArray(FourHistory(pulls)) },
                },
                ["pityPoint"] = pityPoint,
                ["pityGuarantee"] = guarantee,
                ["showUpColumn"] = false,
            });
        }
        return pools;
    }

    private static List<JsonObject> BuildItems(List<NtePull> rows)
    {
        var items = new List<(string Name, int Count, int Quality)>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var pull in rows)
        {
            if (pull.Rarity is not (3 or 4 or 5) || pull.Name.Length == 0) continue;
            if (index.TryGetValue(pull.Name, out int at))
            {
                var entry = items[at];
                items[at] = (entry.Name, entry.Count + pull.Count, Math.Max(entry.Quality, pull.Rarity.Value));
            }
            else
            {
                index[pull.Name] = items.Count;
                items.Add((pull.Name, pull.Count, pull.Rarity.Value));
            }
        }
        return items
            .OrderByDescending(item => item.Quality)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => new JsonObject
            {
                ["name"] = item.Name,
                ["count"] = ProviderData.T("gacha.chrome.count", item.Count),
                ["quality"] = item.Quality,
            })
            .ToList();
    }

    // ---- stats ----

    public static JsonObject GachaStats(JsonObject p)
    {
        string dataDir = Param(p, "data_dir");
        var cache = LoadCache(CacheKey(p));
        var ugf = cache?["ugf"] as JsonObject;
        var rows = ugf is null ? new List<NtePull>() : ParseRecords(ugf);

        var byKind = rows.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.ToList());
        int total = rows.Count;
        int five = rows.Count(r => r.Rarity == 5);
        int four = rows.Count(r => r.Rarity == 4);

        var pools = new JsonArray();
        foreach (var (label, pulls) in byKind)
        {
            pools.Add(new JsonObject
            {
                ["name"] = label,
                ["count"] = pulls.Count,
                ["five"] = pulls.Count(r => r.Rarity == 5),
            });
        }

        return new JsonObject
        {
            ["model"] = new JsonObject
            {
                ["total"] = total,
                ["five"] = five,
                ["four"] = four,
                ["avgFive"] = five > 0 ? (total / (double)five).ToString("F1", CultureInfo.InvariantCulture) : "—",
                ["pools"] = pools,
            },
        };
    }

    // ---- import / export ----

    public static JsonObject GachaImport(JsonObject p)
    {
        JsonNode? raw = p["ugf"];
        if (raw is JsonValue value && value.GetValueKind() == JsonValueKind.String)
        {
            try { raw = JsonNode.Parse(value.GetValue<string>()); }
            catch { throw new ProviderFailure(ProviderFailure.Data, ProviderData.T("gacha.importBad")); }
        }
        var doc = raw as JsonObject
            ?? throw new ProviderFailure(ProviderFailure.Data, ProviderData.T("gacha.importBad"));

        var rows = ParseRecords(doc);
        if (rows.Count == 0)
        {
            throw new ProviderFailure(ProviderFailure.Data, ProviderData.T("gacha.importEmpty"));
        }

        string uid = GText(doc["user"]?["uid"]);
        if (uid.Length == 0 && doc["nte"] is JsonObject nte && nte["user"] is JsonObject user)
        {
            uid = GText(user["uid"]);
        }

        string cachePath = CacheKey(p);
        var cache = LoadCache(cachePath) ?? new JsonObject();
        int oldTotal = RecordCount(cache);
        cache["version"] = CacheVersion;
        cache["uid"] = uid.Length > 0 ? uid : GText(cache["uid"]);
        cache["updated"] = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
        cache["ugf"] = doc.DeepClone();
        cache["records"] = rows.Count;
        SaveCache(cachePath, cache);

        int added = rows.Count - oldTotal;
        return new JsonObject
        {
            ["added"] = added > 0 ? added : 0,
            ["records"] = rows.Count,
            ["message"] = ProviderData.T("gacha.importOk", rows.Count),
        };
    }

    private static int RecordCount(JsonObject cache)
        => cache["records"] is JsonNode n && n.GetValueKind() == JsonValueKind.Number && n.AsValue().TryGetValue<int>(out int v) ? v : 0;

    public static JsonObject GachaExport(JsonObject p)
    {
        var cache = LoadCache(CacheKey(p));
        var ugf = cache?["ugf"] as JsonObject;
        if (ugf is null)
        {
            throw new ProviderFailure(ProviderFailure.Data, ProviderData.T("gacha.exportEmpty"));
        }
        int records = RecordCount(cache);
        string uid = GText(cache["uid"]);
        return new JsonObject
        {
            ["records"] = records,
            ["uid"] = uid,
            ["ugf"] = ugf,
        };
    }
}
