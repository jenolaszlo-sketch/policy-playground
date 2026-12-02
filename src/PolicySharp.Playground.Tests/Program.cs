using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using CedarSharp;
using DogwoodSharp;
using DogwoodSharp.Experimental.CedarSharp;
using PolicySharp.Playground.Core;
using EngineDecision = CedarSharp.CedarDecision;
using AdapterDecision = DogwoodSharp.Experimental.CedarSharp.CedarDecision;
using EngineAuthorizationResult = CedarSharp.CedarAuthorizationResult;

namespace PolicySharp.Playground.Tests;

/// <summary>
/// Dependency-free native test runner. It executes the same Core scenario and examples as the
/// browser app. Exit code 0 means every executed check passed; skipped optional deployment checks
/// are reported explicitly and are covered by the browser smoke suite after publish.
/// </summary>
internal static class Program
{
    private static int passed;
    private static int failed;
    private static int skipped;

    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var outputDir = Environment.GetEnvironmentVariable("PLAYGROUND_TEST_OUT")
            ?? Path.Combine(Directory.GetCurrentDirectory(), "test-results");
        Directory.CreateDirectory(outputDir);
        Console.WriteLine("PolicySharp.Playground native verification");
        Console.WriteLine($"results: {outputDir}");

        RunSection("FEAS-02 77-key native baseline parity", () => CheckParity(outputDir));
        RunSection("11 verified editable examples", CheckExamples);
        RunSection("direct Cedar vs Dogwood adapter comparison", CheckComparison);
        RunSection("mandatory guard and stack-exhaustion regressions", CheckGuard);
        RunSection("structured error handling and fail-closed adapter", CheckErrors);
        RunSection("400 repeated evaluations", CheckRepeatedEvaluations);
        RunSection("static subpath deployment", () => CheckDeployment(args.Length > 0 ? args[0] : null));

        Console.WriteLine($"=== TEST SUMMARY: {passed} passed, {failed} failed, {skipped} skipped ===");
        return failed == 0 ? 0 : 1;
    }

    private static void RunSection(string name, Action body)
    {
        Console.WriteLine($"\n--- {name} ---");
        try { body(); }
        catch (Exception ex)
        {
            Fail($"{name}: unhandled {ex.GetType().FullName}: {ex.Message}");
        }
    }

    private static void Check(bool condition, string name, string? detail = null)
    {
        if (condition)
        {
            passed++;
            Console.WriteLine($"PASS {name}");
        }
        else Fail(name, detail);
    }

    private static void Fail(string name, string? detail = null)
    {
        failed++;
        Console.WriteLine($"FAIL {name}{(detail is null ? "" : $" — {detail}")}");
    }

    private static void Skip(string name)
    {
        skipped++;
        Console.WriteLine($"SKIP {name}");
    }

    private static T Throws<T>(Action action, string name) where T : Exception
    {
        try
        {
            action();
            Fail(name, $"expected {typeof(T).Name}, no exception was thrown");
            return null!;
        }
        catch (T ex)
        {
            Pass($"{name} ({ex.GetType().Name})");
            return ex;
        }
        catch (Exception ex)
        {
            Fail(name, $"expected {typeof(T).Name}, got {ex.GetType().FullName}: {ex.Message}");
            return null!;
        }
    }

    private static void Pass(string name) => Check(true, name);

    // ---- FEAS-02 parity ----
    private static void CheckParity(string outputDir)
    {
        var report = ParityScenario.Run(useGuard: true);
        var resultPath = Path.Combine(outputDir, "native-results.json");
        File.WriteAllText(resultPath, JsonSerializer.Serialize(report.Results, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(outputDir, "native-report.txt"), report.Text);

        var baselinePath = Path.Combine(AppContext.BaseDirectory, "testdata", "feas02-native-baseline.json");
        var baseline = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(baselinePath))
            ?? throw new InvalidDataException("empty baseline");
        var baselineCount = baseline.Keys.Count(k => !k.StartsWith("env.", StringComparison.Ordinal));
        Check(baselineCount == 77, "FEAS-02 baseline has 77 compared keys", $"actual {baselineCount}");

        var actual = report.Results.ToDictionary(
            pair => pair.Key,
            pair => pair.Value is JsonElement element ? element : JsonSerializer.SerializeToElement(pair.Value));
        var keys = baseline.Keys.Union(actual.Keys, StringComparer.Ordinal)
            .Where(k => !k.StartsWith("env.", StringComparison.Ordinal)).ToArray();
        var mismatches = new List<string>();
        foreach (var key in keys)
        {
            var hasBaseline = baseline.TryGetValue(key, out var expected);
            var hasActual = actual.TryGetValue(key, out var observed);
            if (!hasBaseline || !hasActual ||
                Normalize(key, expected) != Normalize(key, observed))
            {
                mismatches.Add($"{key}: baseline={(hasBaseline ? expected.GetRawText() : "<missing>")}, " +
                               $"native={(hasActual ? observed.GetRawText() : "<missing>")}");
            }
        }

        Check(mismatches.Count == 0, $"native execution matches all {keys.Length} FEAS-02 keys (env.* excluded)",
            string.Join("\n", mismatches.Take(12)));
        Check(report.Results.TryGetValue("repeat.calls", out var repeat) && repeat?.ToString() == "400" &&
              report.Results.TryGetValue("repeat.allOk", out var repeatOk) && repeatOk?.ToString() == "True",
            "FEAS-02 combined scenario completed its 400-call repeat");
        Check(report.Results.TryGetValue("interleave.allOk", out var interleave) && interleave?.ToString() == "True",
            "Cedar, Dogwood and adapter execute in one process");
    }

    private static string Normalize(string key, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString() ?? "";
            if (key.EndsWith(".determining", StringComparison.Ordinal))
                text = string.Join(',', text.Split(',').Order(StringComparer.Ordinal));
            if (key == "guard.deepJsonEntities")
                text = Regex.Replace(text, @": .*", ": <JsonReaderException depth-64 message text varies by runtime>",
                    RegexOptions.Singleline);
            return JsonSerializer.Serialize(text);
        }
        return value.GetRawText();
    }

    // ---- Examples ----
    private static void CheckExamples()
    {
        Check(Examples.All.Count == 11, "exactly 11 built-in examples", $"actual {Examples.All.Count}");
        Check(Examples.All.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count() == 11,
            "example IDs are unique");
        var engine = new CedarEngine();

        foreach (var example in Examples.All.Where(e => e.Engine == "cedar" && e.Id != "cedar-ai-agent-tools"))
        {
            var result = Authorize(engine, example);
            switch (example.Id)
            {
                case "cedar-basic-allow":
                case "cedar-rbac":
                case "cedar-ownership":
                case "cedar-abac":
                    Check(result.IsSuccess && result.Decision == EngineDecision.Allow && result.IsCleanAllow,
                        $"{example.Id}: clean Allow", Describe(result));
                    break;
                case "cedar-default-deny":
                    Check(result.IsSuccess && result.Decision == EngineDecision.Deny && result.IsCleanDeny &&
                          result.DeterminingPolicies.Count == 0 && result.PolicyErrors.Count == 0,
                        $"{example.Id}: default Deny with no errors", Describe(result));
                    break;
                case "cedar-forbid-precedence":
                    Check(result.IsSuccess && result.Decision == EngineDecision.Deny &&
                          result.DeterminingPolicies.Contains("policy1"),
                        $"{example.Id}: forbid policy1 determines Deny", Describe(result));
                    break;
                case "cedar-allow-with-errors":
                    Check(result.IsSuccess && result.Decision == EngineDecision.Allow && !result.IsCleanAllow &&
                          result.PolicyErrors.Count == 1,
                        $"{example.Id}: Allow remains distinguishable from clean Allow", Describe(result));
                    break;
                default:
                    Fail($"{example.Id}: no assertion mapped");
                    break;
            }
        }

        var ai = Examples.Find("cedar-ai-agent-tools")!;
        var aiResult = Authorize(engine, ai);
        Check(aiResult.IsSuccess && aiResult.IsCleanAllow, "cedar-ai-agent-tools: low-risk web_search allowed",
            Describe(aiResult));
        Check(Authorize(engine, ai, resource: "Tool::\"shell\"").Decision == EngineDecision.Deny,
            "cedar-ai-agent-tools: shell denied by forbid");
        Check(Authorize(engine, ai, context: "{\"risk\":9}").Decision == EngineDecision.Deny,
            "cedar-ai-agent-tools: high-risk web_search denied");

        var macros = Examples.Find("dogwood-macros")!;
        var parsed = Dogwood.Parse(macros.Policies);
        Check(parsed.Success && parsed.PolicyCount == 1, "dogwood-macros: parses one rule");
        var loweredMacros = Lower(macros);
        Check(loweredMacros.ArtifactsExported && loweredMacros.RuleCount == 1 &&
              loweredMacros.Rules[0].SourceText?.Contains("< 100", StringComparison.Ordinal) == true,
            "dogwood-macros: lowering exposes macro-expanded source");
        var macroEval = AdapterEvaluate(macros);
        Check(!macroEval.OperationFailed && macroEval.IsCleanAllow,
            "dogwood-macros: adapter evaluates count=5 to clean Allow", Describe(macroEval));
        Check(AdapterEvaluate(macros, context: "{\"count\":500}").Decision == AdapterDecision.Deny,
            "dogwood-macros: count=500 denies");

        var lowering = Examples.Find("dogwood-lower-evaluate")!;
        var lowered = Lower(lowering);
        Check(lowered.ArtifactsExported && lowered.RuleCount == 2 && lowered.SelfContainedCedar &&
              lowered.CedarPolicyText.Length > 0 && lowered.CedarSchemaJson.Length > 0,
            "dogwood-lower-evaluate: exports two rules and augmented schema");
        var adapterEval = AdapterEvaluate(lowering);
        Check(!adapterEval.OperationFailed && adapterEval.IsCleanAllow &&
              adapterEval.DeterminingPolicyIds.Count == 2,
            "dogwood-lower-evaluate: adapter clean Allow with both determining rules", Describe(adapterEval));
        Check(AdapterEvaluate(lowering, action: "App::Action::\"write\"").Decision == AdapterDecision.Deny,
            "dogwood-lower-evaluate: write denied");

        var temporal = Examples.Find("dogwood-temporal")!;
        var temporalLower = Lower(temporal);
        Check(temporalLower.ArtifactsExported && !temporalLower.SelfContainedCedar,
            "dogwood-temporal: lowering reserves trusted-runtime fields");
        using (var authorizer = Authorizer(temporal))
        {
            var withoutRuntime = authorizer.Authorize(Input(temporal));
            Check(withoutRuntime.OperationFailed && withoutRuntime.Decision is null && !withoutRuntime.Authorized,
                "dogwood-temporal: plain adapter call fails closed without trusted runtime", Describe(withoutRuntime));
            var allowed = authorizer.AuthorizeWithTrustedRuntime(Input(temporal), TrustedRuntime(temporal));
            Check(!allowed.OperationFailed && allowed.IsCleanAllow && allowed.Authorized,
                "dogwood-temporal: trusted Approve history allows", Describe(allowed));
            var denied = authorizer.AuthorizeWithTrustedRuntime(Input(temporal), TrustedRuntime(temporal, emptyHistory: true));
            Check(!denied.OperationFailed && denied.Decision == AdapterDecision.Deny && !denied.Authorized,
                "dogwood-temporal: empty trusted history denies", Describe(denied));
        }
    }

    private static void CheckComparison()
    {
        var lowering = Examples.Find("dogwood-lower-evaluate")!;
        var allow = Comparison.Compare(lowering);
        Check(allow.Agreement && allow.AdapterVerdict.StartsWith("Allow", StringComparison.Ordinal) &&
              allow.CedarVerdict.StartsWith("Allow", StringComparison.Ordinal),
            "comparison: adapter and direct lowered Cedar agree on clean Allow",
            $"{allow.AdapterVerdict} / {allow.CedarVerdict}");
        Check(allow.AdapterDeterminingPolicyIds.Count == 2 && allow.CedarDeterminingPolicyIds.Count == 2,
            "comparison: both paths report both determining policies",
            $"adapter={string.Join(",", allow.AdapterDeterminingPolicyIds)}; cedar={string.Join(",", allow.CedarDeterminingPolicyIds)}");
        Check(allow.LoweredCedarPolicyText.Length > 0 && allow.LoweredCedarSchemaText.Length > 0,
            "comparison: lowered Cedar text and augmented schema are exposed",
            $"policyText={allow.LoweredCedarPolicyText.Length} bytes; schema={allow.LoweredCedarSchemaText.Length} bytes");

        var deny = Comparison.Compare(lowering.Policies, lowering.Schema, lowering.Macros, lowering.Distincter,
            lowering.Context, lowering.Entities, lowering.Principal, "App::Action::\"write\"", lowering.Resource);
        Check(deny.Agreement && deny.AdapterVerdict == "Deny" && deny.CedarVerdict == "Deny",
            "comparison: adapter and direct Cedar agree on Deny",
            $"{deny.AdapterVerdict} / {deny.CedarVerdict}");

        var macros = Comparison.Compare(Examples.Find("dogwood-macros")!);
        Check(macros.Agreement && macros.AdapterVerdict.StartsWith("Allow", StringComparison.Ordinal),
            "comparison: macro-expanded lowering agrees",
            $"{macros.AdapterVerdict} / {macros.CedarVerdict}");

        var temporal = Examples.Find("dogwood-temporal")!;
        var rejected = Throws<InvalidOperationException>(() => Comparison.Compare(temporal),
            "comparison: non-self-contained temporal lowering is rejected");
        Check(rejected?.Message.Contains("self-contained", StringComparison.OrdinalIgnoreCase) == true,
            "comparison: rejection explains the self-contained limitation", rejected?.Message);
    }

    private static EngineAuthorizationResult Authorize(CedarEngine engine, PlaygroundExample example,
        string? resource = null, string? context = null)
    {
        var schema = string.IsNullOrWhiteSpace(example.Schema) ? null : CedarSchema.FromText(example.Schema);
        return engine.Authorize(new CedarAuthorizationRequest(
            CedarEntityUid.Parse(example.Principal), CedarEntityUid.Parse(example.Action),
            CedarEntityUid.Parse(resource ?? example.Resource), CedarPolicySet.FromText(example.Policies),
            context ?? example.Context, example.Entities, schema, schema is not null));
    }

    private static DogwoodLoweredPolicySet Lower(PlaygroundExample example) =>
        Dogwood.Lower(example.Policies, Schema(example));

    private static DogwoodCedarAuthorizer Authorizer(PlaygroundExample example) =>
        DogwoodCedarAuthorizer.ForLoweredBundle(example.Policies, Schema(example));

    private static DogwoodSchema Schema(PlaygroundExample example) =>
        new(example.Schema,
            Macros: string.IsNullOrWhiteSpace(example.Macros) ? null : example.Macros,
            Distincter: string.IsNullOrWhiteSpace(example.Distincter) ? null : example.Distincter);

    private static CedarAuthorizationInput Input(PlaygroundExample example, string? action = null, string? context = null)
    {
        var p = CedarEntityUid.Parse(example.Principal);
        var a = CedarEntityUid.Parse(action ?? example.Action);
        var r = CedarEntityUid.Parse(example.Resource);
        return new CedarAuthorizationInput(new CedarEntityRef(p.Type, p.Id), new CedarEntityRef(a.Type, a.Id),
            new CedarEntityRef(r.Type, r.Id), context ?? example.Context, example.Entities);
    }

    private static DogwoodSharp.Experimental.CedarSharp.CedarAuthorizationResult AdapterEvaluate(
        PlaygroundExample example, string? action = null, string? context = null)
    {
        using var authorizer = Authorizer(example);
        return authorizer.Authorize(Input(example, action, context));
    }

    private static DogwoodTrustedRuntime TrustedRuntime(PlaygroundExample example, bool emptyHistory = false)
    {
        using var document = JsonDocument.Parse(example.TrustedRuntimeJson);
        var root = document.RootElement;
        var history = new List<DogwoodTrustedEvent>();
        if (!emptyHistory)
        {
            foreach (var item in root.GetProperty("history").EnumerateArray())
            {
                var principal = item.GetProperty("principal");
                var resource = item.GetProperty("resource");
                history.Add(new DogwoodTrustedEvent(
                    item.GetProperty("identity").GetString()!, item.GetProperty("timestamp").GetInt64(),
                    item.GetProperty("actionType").GetString()!, item.GetProperty("actionId").GetString()!,
                    item.GetProperty("kind").GetString()!,
                    new CedarEntityRef(principal.GetProperty("type").GetString()!, principal.GetProperty("id").GetString()!),
                    new CedarEntityRef(resource.GetProperty("type").GetString()!, resource.GetProperty("id").GetString()!),
                    item.GetProperty("contextJson").GetString()!, item.GetProperty("loggedJson").GetString()!,
                    item.GetProperty("entitiesJson").GetString()!));
            }
        }
        return new DogwoodTrustedRuntime(root.GetProperty("timestamp").GetInt64(),
            root.GetProperty("currentLoggedJson").GetString() ?? "", history, []);
    }

    // ---- Guard ----
    private static void CheckGuard()
    {
        var oversized = new string('x', PlaygroundInputGuard.DefaultMaxTextBytes + 1);
        Check(PlaygroundInputGuard.CheckText(oversized, "policies") is not null,
            "guard rejects text over 256 KiB before native call");
        Check(PlaygroundInputGuard.CheckText(new string('(', 64) + new string(')', 64), "policies") is null,
            "guard accepts bracket depth exactly 64");
        Check(PlaygroundInputGuard.CheckText(new string('(', 65) + new string(')', 65), "policies")?.Depth == 65,
            "guard rejects bracket depth 65");
        Check(PlaygroundInputGuard.CheckText(new string('(', 500), "policies") is not null,
            "stack-exhaustion regression: 500 nested Cedar parens rejected before native call");
        Check(PlaygroundInputGuard.CheckText("permit(principal, action, resource) when { \"(((\" == \"(((\" };", "policies") is null,
            "brackets inside strings do not trigger guard");
        Check(PlaygroundInputGuard.CheckText("permit(principal, action, resource", "policies") is not null,
            "unclosed brackets rejected");
        Check(PlaygroundInputGuard.CheckText("]", "policies") is not null,
            "unbalanced closing bracket rejected");

        var deepJson = string.Concat(Enumerable.Repeat("[", 65)) + string.Concat(Enumerable.Repeat("]", 65));
        Check(PlaygroundInputGuard.CheckJson(deepJson, "entities") is not null,
            "guard rejects JSON depth 65");
        var depth64Json = string.Concat(Enumerable.Repeat("[", 64)) + string.Concat(Enumerable.Repeat("]", 64));
        Check(PlaygroundInputGuard.CheckJson(depth64Json, "entities") is null,
            "guard accepts JSON depth exactly 64");
        var deep200 = string.Concat(Enumerable.Repeat("[", 200)) + string.Concat(Enumerable.Repeat("]", 200));
        Check(PlaygroundInputGuard.CheckJson(deep200, "entities") is not null,
            "stack-exhaustion regression: deeply nested entities rejected before native call");
        Check(PlaygroundInputGuard.CheckJson("{not json}", "context") is not null,
            "malformed JSON rejected by managed guard");
        Check(PlaygroundInputGuard.CheckText("\uD800", "policies") is not null,
            "unpaired surrogate rejected");

        // Guarded application-path checks: no native call is needed to establish these rejections.
        var guard = PlaygroundInputGuard.CheckText(new string('(', 500), "policies");
        Check(guard is not null && guard.Bytes >= 0 && guard.Depth > 64,
            "guard rejection retains input size/depth diagnostics");
    }

    // ---- Errors ----
    private static void CheckErrors()
    {
        var engine = new CedarEngine();
        var invalid = engine.CheckPolicies(CedarPolicySet.FromText("not a policy"));
        Check(!invalid.IsSuccess && invalid.Errors.Count > 0,
            "invalid Cedar policies return structured diagnostics, not an exception");
        var invalidSchema = engine.CheckSchema(CedarSchema.FromText("entity ; ;"));
        Check(!invalidSchema.IsSuccess && invalidSchema.Errors.Count > 0,
            "invalid Cedar schema returns structured diagnostics");
        Throws<JsonException>(() => CedarPolicySet.FromJson("not json"),
            "malformed policy JSON is a managed input failure");
        Throws<FormatException>(() => CedarEntityUid.Parse("alice"),
            "malformed UID literal is a managed FormatException");
        var dogwoodInvalid = Dogwood.Parse("not a policy");
        Check(!dogwoodInvalid.Success && dogwoodInvalid.Diagnostics.Length > 0,
            "invalid Dogwood source returns parse diagnostics");

        var example = Examples.Find("dogwood-lower-evaluate")!;
        var malformed = AdapterEvaluate(example, context: "not json");
        Check(malformed.OperationFailed && malformed.Decision is null && !malformed.Authorized &&
              malformed.Stage == CedarAuthorizationStage.RequestConstruction && malformed.Errors.Count > 0,
            "adapter malformed context is fail-closed with diagnostics", Describe(malformed));
    }

    // ---- Repeats ----
    private static void CheckRepeatedEvaluations()
    {
        var engine = new CedarEngine();
        var example = Examples.Find("cedar-basic-allow")!;
        var timer = Stopwatch.StartNew();
        var allOk = true;
        for (var i = 0; i < 400; i++)
        {
            var result = Authorize(engine, example);
            allOk &= result.IsSuccess && result.IsCleanAllow;
        }
        timer.Stop();
        Check(allOk, "400 consecutive native Cedar evaluations remain clean Allow",
            $"total {timer.Elapsed.TotalMilliseconds:F1} ms");
    }

    // ---- Static deployment ----
    private static void CheckDeployment(string? publishDir)
    {
        if (string.IsNullOrWhiteSpace(publishDir))
        {
            Skip("static publish checks (pass the publish output directory as the first argument)");
            return;
        }
        var wwwroot = Directory.Exists(Path.Combine(publishDir, "wwwroot"))
            ? Path.Combine(publishDir, "wwwroot") : publishDir;
        var indexPath = Path.Combine(wwwroot, "index.html");
        Check(File.Exists(indexPath), "published index.html exists");
        if (!File.Exists(indexPath)) return;
        var index = File.ReadAllText(indexPath);
           // Fragment routing (Services/HashRouting.cs) requires an absolute base href so the address bar
           // normalizes to the static-host-servable site root; deep links live in the URL fragment.
            Check(index.Contains("<base href=\"/policy-playground/\" />", StringComparison.Ordinal),
                "absolute <base href=\"/policy-playground/\"/> resolves assets under the project subpath");
            Check(!index.Contains("src=\"/_framework/", StringComparison.Ordinal) &&
              !index.Contains("href=\"/_framework/", StringComparison.Ordinal),
            "published HTML has no root-absolute framework asset URLs");
        Check(index.Contains("<script type=\"importmap\">", StringComparison.Ordinal),
            "published HTML includes the framework fingerprint import map");
        var bootMatch = Regex.Match(index, "src=\"(?<path>_framework/blazor\\.webassembly\\.[^\\\"]+\\.js)\"");
        Check(bootMatch.Success && File.Exists(Path.Combine(wwwroot, bootMatch.Groups["path"].Value.Replace('/', Path.DirectorySeparatorChar))),
            "published boot script is fingerprinted and exists");
        Check(File.Exists(Path.Combine(wwwroot, ".nojekyll")),
            "GitHub Pages .nojekyll permits the _framework directory");
        Check(File.Exists(Path.Combine(wwwroot, "404.html")),
            "GitHub Pages 404.html supplies the SPA fallback");
        Check(File.Exists(Path.Combine(wwwroot, "playground-integrity.json")),
            "published playground-integrity.json exists");
        var framework = Path.Combine(wwwroot, "_framework");
        var wasm = Directory.Exists(framework)
            ? Directory.GetFiles(framework, "dotnet.native.*.wasm").FirstOrDefault() : null;
        Check(wasm is not null, "fingerprinted combined dotnet.native wasm asset exists");
        if (wasm is not null)
            Check(File.Exists(wasm + ".br"), "combined wasm has a Brotli sibling for GitHub Pages");
    }

    private static string Describe(EngineAuthorizationResult result) =>
        $"success={result.IsSuccess}, decision={result.Decision}, cleanAllow={result.IsCleanAllow}, " +
        $"policyErrors={result.PolicyErrors.Count}, errors={result.Errors.Count}";

    private static string Describe(DogwoodSharp.Experimental.CedarSharp.CedarAuthorizationResult result) =>
        $"failed={result.OperationFailed}, stage={result.Stage}, decision={result.Decision}, " +
        $"authorized={result.Authorized}, errors={result.Errors.Count}";
}
