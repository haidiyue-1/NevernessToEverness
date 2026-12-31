using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Arietta;

namespace Neverness.Plugin;

/// <summary>
/// 异环账号快照存储。异环登录态不在 LocalLow，而在安装目录的
/// NTELauncher\UserData\（Config.ini 账号段 + user_t92 token + cache\ + beiguo\ + wmcommunity\）。
/// 通过宿主 AppConfig 读取已解析的安装路径（PackExePath_&lt;packId&gt;），
/// 快照到 data\gamepacks\neverness-to-everness\account-snapshots\cn\。
/// </summary>
internal static class NteAccountStore
{
    private const string SnapshotDir = "account-snapshots";
    private const string MetaFile = "snapshot.json";
    private const string DataDir = "data";

    // 登录相关目录（相对 UserData），切换时整体替换；其余（Log/cef_cache_0/Patcher）保持不动。
    private static readonly string[] LoginDirs = ["Config", "cache", "beiguo", "wmcommunity"];

    private static readonly string[] GameProcesses = ["NTEGame", "NTELauncher", "HTGame"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private sealed class Snapshot
    {
        [JsonPropertyName("version")] public int Version { get; set; } = 1;
        [JsonPropertyName("id")] public string Id { get; set; } = "";

        [JsonPropertyName("server")] public string Server { get; set; } = "";
        [JsonPropertyName("uid")] public string Uid { get; set; } = "";
        [JsonPropertyName("fingerprint")] public string Fingerprint { get; set; } = "";
        [JsonPropertyName("files")] public Dictionary<string, string> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static string MapPath(string packId, string server)
        => Path.Combine(StoreRoot(packId, server), "active.json");

    public static JsonObject List(string packId, string server, string mapPath = "")
    {
        EnsureAutoSave(packId, server, mapPath);
        return BuildList(packId, server, mapPath);
    }

    private static JsonObject BuildList(string packId, string server, string mapPath)
    {
        string root = StoreRoot(packId, server);
        string activeFingerprint = TryFingerprint(out _) ?? "";
        var accounts = new JsonArray();
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                if (TryLoadSnapshot(Path.Combine(dir, MetaFile), out Snapshot? snapshot)
                    && snapshot is not null
                    && string.Equals(snapshot.Server, server, StringComparison.OrdinalIgnoreCase))
                {
                    accounts.Add(new JsonObject
                    {
                        ["id"] = snapshot.Id,
                        ["uid"] = snapshot.Uid,
                        ["current"] = activeFingerprint.Length > 0 && activeFingerprint == snapshot.Fingerprint,
                    });
                }
            }
        }

        if (accounts.Count == 0 && activeFingerprint.Length > 0)
        {
            string uid = ReadUid();
            if (uid.Length > 0)
            {
                accounts.Add(new JsonObject
                {
                    ["id"] = "current",
                    ["uid"] = uid,
                    ["current"] = true,
                });
            }
        }
        return new JsonObject { ["accounts"] = accounts };
    }

    private static void EnsureAutoSave(string packId, string server, string mapPath)
    {
        if (IsGameRunning()) return;
        string? active = TryFingerprint(out _);
        if (active is null) return;
        string root = StoreRoot(packId, server);
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                if (TryLoadSnapshot(Path.Combine(dir, MetaFile), out Snapshot? existing)
                    && existing is not null && existing.Fingerprint == active)
                {
                    return;
                }
            }
        }
        try
        {
            CreateSnapshot(packId, server, mapPath, active);
        }
        catch { }
    }

    public static JsonObject Save(string packId, string server, string mapPath = "")
    {
        EnsureGameClosed();
        string? active = TryFingerprint(out _);
        if (active is null)
        {
            throw new InvalidOperationException(ProviderData.T("account.error.noActiveAccount"));
        }
        CreateSnapshot(packId, server, mapPath, active);
        return BuildList(packId, server, mapPath);
    }

    private static void CreateSnapshot(string packId, string server, string mapPath, string fingerprint)
    {
        string root = StoreRoot(packId, server);
        string uid = ReadUid();

        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                if (TryLoadSnapshot(Path.Combine(dir, MetaFile), out Snapshot? existing)
                    && existing is not null && existing.Fingerprint == fingerprint)
                {
                    existing.Uid = uid;
                    File.WriteAllText(Path.Combine(dir, MetaFile), JsonSerializer.Serialize(existing, JsonOptions));
                    WriteActiveMap(mapPath, existing.Id);
                    return;
                }
            }
        }

        string id = Guid.NewGuid().ToString("N");
        string destination = Path.Combine(root, id);
        string staging = destination + ".staging-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(staging);
            string data = Path.Combine(staging, DataDir);
            Dictionary<string, string> before = CaptureLoginFiles();
            CopyLoginFiles(data, before.Keys);
            Dictionary<string, string> copied = CaptureFiles(data);
            if (!Same(before, copied) || !Same(before, CaptureLoginFiles()))
            {
                throw new InvalidOperationException(ProviderData.T("account.error.cacheChanging"));
            }
            var snapshot = new Snapshot
            {
                Id = id,
                Server = server,
                Uid = uid,
                Fingerprint = fingerprint,
                Files = copied,
            };
            File.WriteAllText(Path.Combine(staging, MetaFile), JsonSerializer.Serialize(snapshot, JsonOptions));
            ReplaceDirectory(staging, destination);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        WriteActiveMap(mapPath, id);
    }

    public static JsonObject Switch(string packId, string server, string id, string mapPath = "")
    {
        EnsureGameClosed();
        if (string.IsNullOrWhiteSpace(id) || id is "." or ".."
            || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidOperationException(ProviderData.T("account.error.accountNotFound"));
        }
        string snapshotPath = Path.Combine(StoreRoot(packId, server), id, MetaFile);
        if (!TryLoadSnapshot(snapshotPath, out Snapshot? snapshot) || snapshot is null
            || !string.Equals(snapshot.Server, server, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(ProviderData.T("account.error.accountNotFound"));
        }
        string dataPath = Path.Combine(Path.GetDirectoryName(snapshotPath)!, DataDir);
        if (!Same(snapshot.Files, CaptureFiles(dataPath)))
        {
            throw new InvalidOperationException(ProviderData.T("account.error.badSnapshot"));
        }

        string userData = ResolveUserData();
        if (userData.Length == 0)
        {
            throw new InvalidOperationException(ProviderData.T("account.error.noInstall"));
        }

        // 把当前登录目录整体挪开，再把快照写回；失败则回滚。
        var backups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (string dir in LoginDirs)
            {
                string live = Path.Combine(userData, dir);
                if (!Directory.Exists(live)) continue;
                string backup = live + ".previous-" + Guid.NewGuid().ToString("N");
                Directory.Move(live, backup);
                backups[dir] = backup;
            }
            CopyLoginFilesFrom(dataPath, userData);
            if (!Same(snapshot.Files, CaptureLoginFiles()))
            {
                throw new InvalidOperationException(ProviderData.T("account.error.badSnapshot"));
            }
        }
        catch
        {
            foreach (var (dir, backup) in backups)
            {
                string live = Path.Combine(userData, dir);
                try
                {
                    if (Directory.Exists(live)) Directory.Delete(live, true);
                    if (Directory.Exists(backup)) Directory.Move(backup, live);
                }
                catch { }
            }
            throw;
        }
        foreach (string backup in backups.Values)
        {
            try { Directory.Delete(backup, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        WriteActiveMap(mapPath, id);
        return BuildList(packId, server, mapPath);
    }

    // ---- 定位 ----

    private static string StoreRoot(string packId, string server)
        => Path.Combine(AppConfig.LocalFolder, "gamepacks", Sanitize(packId), SnapshotDir, Sanitize(server));

    /// <summary>安装目录下 NTELauncher\UserData。</summary>
    private static string ResolveUserData()
    {
        string exeKey = "PackExePath_" + PackManifest.Build().Id;
        string? exe = AppConfig.GetConfig(exeKey);
        if (!string.IsNullOrWhiteSpace(exe))
        {
            try
            {
                string? dir = Path.GetDirectoryName(exe);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    string candidate = Path.Combine(dir, "UserData");
                    if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "Config", "Config.ini")))
                    {
                        return candidate;
                    }
                }
            }
            catch { }
        }

        // 兜底：扫描固定盘符下的标准安装布局。
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                string candidate = Path.Combine(drive.RootDirectory.FullName,
                    "Neverness To Everness", "NTELauncher", "UserData");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "Config", "Config.ini")))
                {
                    return candidate;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return "";
    }

    private static string Sanitize(string value)
    {
        string s = Regex.Replace((value ?? "").ToLowerInvariant(), "[^a-z0-9-]", "-");
        return s.Trim('-') is { Length: > 0 } t ? t : "default";
    }

    // ---- 身份指纹（基于 Config.ini 账号段，稳定） ----

    private static string? TryFingerprint(out string uid)
    {
        uid = "";
        string userData = ResolveUserData();
        if (userData.Length == 0) return null;
        string config = Path.Combine(userData, "Config", "Config.ini");
        if (!File.Exists(config)) return null;

        // 账号段 = Config.ini 里 section 名为纯数字的那一段（真实 UID），
        // 例如 [167443321]（下面跟 Account= / NickName= / IDInfo= 等）。
        // 不能用"第一个非空节"：第一个节是 [GENERAL]，会把它误当 UID。
        string section = "";
        string accountSection = "";
        var accountPairs = new List<string>();
        try
        {
            foreach (string line in File.ReadAllLines(config))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                {
                    section = trimmed[1..^1].Trim();
                    continue;
                }
                if (section.Length == 0 || !IsUidSection(section)) continue;
                int eq = trimmed.IndexOf('=');
                if (eq < 0) continue;
                string key = trimmed[..eq].Trim();
                string value = trimmed[(eq + 1)..].Trim();
                if (key.Length == 0) continue;
                accountSection = section;
                accountPairs.Add(key + "=" + value);
            }
        }
        catch { return null; }

        if (accountSection.Length == 0) return null;
        uid = accountSection;
        string canonical = string.Join("\n", accountPairs.OrderBy(s => s, StringComparer.Ordinal));
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(accountSection + "\n" + canonical));
        return Convert.ToHexString(digest)[..16];
    }

    /// <summary>账号节判定：section 名是纯数字（真实 UID），如 "167443321"。</summary>
    private static bool IsUidSection(string section)
    {
        if (section.Length == 0) return false;
        foreach (char c in section)
        {
            if (c < '0' || c > '9') return false;
        }
        return true;
    }

    private static string ReadUid()
    {
        _ = TryFingerprint(out string uid);
        return uid;
    }

    // ---- 文件捕获 / 复制 ----

    private static Dictionary<string, string> CaptureLoginFiles()
    {
        string userData = ResolveUserData();
        if (userData.Length == 0) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string dir in LoginDirs)
        {
            string path = Path.Combine(userData, dir);
            CaptureInto(path, dir, result);
        }
        return result;
    }

    private static void CaptureInto(string directory, string relativeRoot, Dictionary<string, string> result)
    {
        if (!Directory.Exists(directory)) return;
        foreach (string path in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(Path.GetDirectoryName(directory)!, path);
            result[rel] = Sha256(path);
        }
    }

    private static Dictionary<string, string> CaptureFiles(string directory)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(directory)) return result;
        foreach (string path in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
        {
            result[Path.GetRelativePath(directory, path)] = Sha256(path);
        }
        return result;
    }

    private static void CopyLoginFiles(string destination, IEnumerable<string> files)
    {
        string userData = ResolveUserData();
        foreach (string file in files)
        {
            string source = Path.Combine(userData, file);
            string target = Path.Combine(destination, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, overwrite: true);
        }
    }

    private static void CopyLoginFilesFrom(string source, string userData)
    {
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(source, file);
            string target = Path.Combine(userData, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static bool Same(Dictionary<string, string> left, Dictionary<string, string> right)
        => left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out string? value) && value == pair.Value);

    private static string Sha256(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void ReplaceDirectory(string staging, string destination)
    {
        string rollback = destination + ".previous-" + Guid.NewGuid().ToString("N");
        bool existed = Directory.Exists(destination);
        if (existed) Directory.Move(destination, rollback);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Directory.Move(staging, destination);
        }
        catch
        {
            if (existed) Directory.Move(rollback, destination);
            throw;
        }
        if (existed)
        {
            try { Directory.Delete(rollback, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool TryLoadSnapshot(string path, out Snapshot? snapshot)
    {
        snapshot = null;
        try
        {
            if (!File.Exists(path)) return false;
            snapshot = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path), JsonOptions);
            return snapshot?.Version == 1 && snapshot.Files is not null;
        }
        catch { return false; }
    }

    private static void WriteActiveMap(string mapPath, string id)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(mapPath)!);
        File.WriteAllText(mapPath, JsonSerializer.Serialize(new { sdkDir = id }));
    }

    private static bool IsGameRunning()
    {
        bool running = false;
        foreach (string name in GameProcesses)
        {
            Process[] processes = Process.GetProcessesByName(name);
            try { running |= processes.Length > 0; }
            finally { foreach (Process process in processes) process.Dispose(); }
        }
        return running;
    }

    private static void EnsureGameClosed()
    {
        if (IsGameRunning())
        {
            throw new InvalidOperationException(ProviderData.T("account.error.gameRunning"));
        }
    }
}
