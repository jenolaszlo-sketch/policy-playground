using System.Text.Json;

// FEAS02 (experimental copy only — not present in the canonical repository): browser asset
// integrity verification. In the browser there is no filesystem native asset to hash, so the
// shipped synthetic manifest (playground-integrity.json, written by the post-publish step)
// carries (a) the pinned identity fields per bridge and (b) the SHA-256 of the served
// _framework/dotnet.native.wasm asset, which is fetched and hashed here. Native-input
// provenance (staticlib SHA-256 recorded at cargo build time) lives in the manifest's
// "provenance" section and is never confused with the served-asset hash.

namespace DogwoodSharp;

internal static class BrowserAssetIntegrity
{
    internal const string ManifestName = "playground-integrity.json";

    /// <summary>Host-provided base URI (NavigationManager.BaseUri). Set by the playground host.</summary>
    internal static Func<Uri>? BaseUriProvider;

    /// <summary>When false, only manifest identity + runtime identity are checked (no wasm re-hash).</summary>
    internal static bool VerifyEmbeddedAssetHash = true;

    /// <summary>FEAS02 seam: synchronous asset fetcher supplied by the host. Blazor WASM is
    /// single-threaded and cannot block on async waits, so the host prefetches the manifest
    /// (and optionally the wasm asset) asynchronously and registers the bytes here before any
    /// bridge call. When unset, a blocking HttpClient fallback is used (non-browser runtimes).</summary>
    internal static Func<string, byte[]>? SyncAssetFetcher;

    private static JsonDocument? _manifest;

    internal static JsonElement Manifest
    {
        get
        {
            if (_manifest is null)
            {
                _manifest = JsonDocument.Parse(FetchBytes(ManifestName));
            }
            return _manifest.RootElement;
        }
    }

    internal static byte[] FetchBytes(string assetPath)
    {
        if (SyncAssetFetcher?.Invoke(assetPath) is { } bytes) return bytes;
        using var client = NewClient();
        return client.GetByteArrayAsync(assetPath).GetAwaiter().GetResult();
    }

    /// <summary>Finds the fingerprinted runtime module name in a raw manifest JSON document.</summary>
    internal static string FindNativeWasmAsset(byte[] manifestJson)
    {
        using var doc = JsonDocument.Parse(manifestJson);
        return FindNativeWasmAsset(doc.RootElement);
    }

    private static string FindNativeWasmAsset(JsonElement root)
    {
        string? match = null;
        foreach (var asset in root.GetProperty("assets").EnumerateObject())
        {
            if (asset.Name.StartsWith("_framework/dotnet.native.", StringComparison.Ordinal) &&
                asset.Name.EndsWith(".wasm", StringComparison.Ordinal))
            {
                if (match is not null)
                    throw new JsonException("Browser integrity manifest lists more than one dotnet.native wasm asset.");
                match = asset.Name;
            }
        }
        return match ?? throw new JsonException("Browser integrity manifest lists no dotnet.native wasm asset.");
    }

    internal static JsonElement Section(string name) =>
        Manifest.TryGetProperty(name, out var section) ? section
            : throw new JsonException($"Browser integrity manifest is missing section '{name}'.");

    /// <summary>The single served runtime module listed in the manifest (publish fingerprints
    /// the name: _framework/dotnet.native.&lt;hash&gt;.wasm).</summary>
    internal static string NativeWasmAssetPath() => FindNativeWasmAsset(Manifest);

    internal static string AssetSha256(string assetPath)
    {
        var assets = Manifest.GetProperty("assets");
        return assets.GetProperty(assetPath).GetProperty("sha256").GetString()
            ?? throw new JsonException($"Missing sha256 for asset '{assetPath}'.");
    }

    internal static string HashAsset(string assetPath) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(FetchBytes(assetPath))).ToLowerInvariant();

    internal static string? ProvenanceSha256(string section) =>
        Manifest.TryGetProperty("provenance", out var p) &&
        p.TryGetProperty(section, out var s) &&
        s.TryGetProperty("staticlibSha256", out var h)
            ? h.GetString() : null;

    private static System.Net.Http.HttpClient NewClient()
    {
        var client = new System.Net.Http.HttpClient();
        if (BaseUriProvider?.Invoke() is { } baseUri) client.BaseAddress = baseUri;
        return client;
    }
}

