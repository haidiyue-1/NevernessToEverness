using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Arietta.PluginApi;

namespace Neverness.Plugin;

public sealed class NevernessPackPlugin : IPackPlugin, IPackManifestProvider
{
    public string PackId => "neverness-to-everness";

    public int ApiVersion => PluginApiVersion.Current;

    public string Version => "1.1.0";

    public PackManifestDraft? BuildManifestDraft() => PackManifest.Build();

    public IReadOnlySet<string>? HandledMethods => CSharpProvider.HandledMethods;

    public Task<string> InvokeAsync(string method, string paramsJson, CancellationToken ct)
        => CSharpProvider.InvokeAsync(method, paramsJson, ct);

    public Task InvokeStreamAsync(string method, string paramsJson, CancellationToken ct, Action<string> onLine)
        => Task.CompletedTask;

    public IReadOnlyDictionary<string, string> PageTypeNames => new Dictionary<string, string>();

    public string? ResolveContentPage(string panelId) => null;

    public IReadOnlyDictionary<string, string>? GetSettingSections() => null;
}
