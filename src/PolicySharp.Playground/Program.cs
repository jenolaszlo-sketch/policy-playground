using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PolicySharp.Playground.Services;
using PolicySharp.Playground;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<EngineServices>();
builder.Services.AddScoped<IntegrityInfo>();
builder.Services.AddScoped<HashRouting>();

var host = builder.Build();

// Integrity model (see docs/ARCHITECTURE.md): the shipped playground-integrity.json is
// always fetched and its per-bridge identity fields are always verified against the pinned
// expectations inside the lib/ bridges. Re-hashing the served dotnet.native wasm in the
// browser is OPTIONAL (default off) because it costs ~1s+ and a second 21 MB fetch; enable
// with ?integrity=full (or by ticking the checkbox on the About page before first use).
var nav = host.Services.GetRequiredService<NavigationManager>();
var http = host.Services.GetRequiredService<HttpClient>();
var integrity = host.Services.GetRequiredService<IntegrityInfo>();

bool fullHash = nav.Uri.Contains("integrity=full", StringComparison.OrdinalIgnoreCase);
var manifestBytes = await http.GetByteArrayAsync(CedarSharp.BrowserAssetIntegrity.ManifestName);
var cache = new Dictionary<string, byte[]>(StringComparer.Ordinal)
{
    [CedarSharp.BrowserAssetIntegrity.ManifestName] = manifestBytes,
};
if (fullHash)
{
    var wasmPath = CedarSharp.BrowserAssetIntegrity.FindNativeWasmAsset(manifestBytes);
    cache[wasmPath] = await http.GetByteArrayAsync(wasmPath);
    CedarSharp.BrowserAssetIntegrity.VerifyEmbeddedAssetHash = true;
    DogwoodSharp.BrowserAssetIntegrity.VerifyEmbeddedAssetHash = true;
    integrity.Mode = "full (identity + served WASM SHA-256 re-hashed in browser)";
}
else
{
    CedarSharp.BrowserAssetIntegrity.VerifyEmbeddedAssetHash = false;
    DogwoodSharp.BrowserAssetIntegrity.VerifyEmbeddedAssetHash = false;
    integrity.Mode = "identity (manifest identity fields verified; WASM re-hash off — toggle with ?integrity=full)";
}

// Blazor WASM is single-threaded and cannot block on async waits, so the host prefetches
// the assets and hands the bytes to the lib/ bridges through their internal sync seam.
Func<string, byte[]> fetcher = path => cache[path];
CedarSharp.BrowserAssetIntegrity.SyncAssetFetcher = fetcher;
DogwoodSharp.BrowserAssetIntegrity.SyncAssetFetcher = fetcher;
CedarSharp.BrowserAssetIntegrity.BaseUriProvider = () => new Uri(nav.BaseUri);
DogwoodSharp.BrowserAssetIntegrity.BaseUriProvider = () => new Uri(nav.BaseUri);

integrity.ManifestJson = System.Text.Json.JsonDocument.Parse(manifestBytes).RootElement.GetRawText();

await host.RunAsync();
