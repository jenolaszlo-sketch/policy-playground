using System.Diagnostics;
using System.Text.Json;
using CedarSharp;
using DogwoodSharp;
using DogwoodSharp.Experimental.CedarSharp;
using PolicySharp.Playground.Core;

namespace PolicySharp.Playground.Services;

/// <summary>Integrity mode display info, set in Program.cs before the first bridge call.</summary>
public sealed class IntegrityInfo
{
    public string Mode { get; set; } = "identity";
    public string? ManifestJson { get; set; }
}

/// <summary>One playground operation outcome: either a guard rejection (no native call was
/// made), a library result, or a contained exception. <see cref="RawJson"/> feeds the
/// optional expandable raw-response view.</summary>
public sealed record OpView(
    string Op, bool Ran, double Ms, string? Guard, object? Payload, string? RawJson, string? Error)
{
    public static OpView Rejected(string op, PlaygroundInputGuard.Rejection g) =>
        new(op, false, 0, $"{g.What}: {g.Reason}", null, null, null);

    public static OpView Failed(string op, Exception ex) =>
        new(op, false, 0, null, null, null, $"{ex.GetType().Name}: {ex.Message}");
}

/// <summary>Wraps the two managed engines plus the mandatory FEAS-02 input guard. Every
/// user-controlled input passes <see cref="PlaygroundInputGuard"/> BEFORE any native call;
/// all library exceptions are contained into <see cref="OpView"/> errors, never thrown to
/// the UI. There is intentionally no guard-bypass switch in the application.</summary>
public sealed class EngineServices
{
    private CedarEngine? _cedar;
    public CedarEngine Cedar => _cedar ??= new CedarEngine();

    public CedarVersion? CedarVersion { get; private set; }
    public DogwoodNativeVersion? DogwoodVersion { get; private set; }

    public void EnsureVersions()
    {
        CedarVersion ??= Cedar.GetVersion();
        DogwoodVersion ??= Dogwood.GetNativeVersion();
    }

    // ---- guard boundary (mandatory) ----
    public static PlaygroundInputGuard.Rejection? GuardText(string? text, string what) =>
        PlaygroundInputGuard.CheckText(text, what);
    public static PlaygroundInputGuard.Rejection? GuardJson(string? json, string what) =>
        PlaygroundInputGuard.CheckJson(json, what);

    private static OpView Run(string op, string? guard, Func<(object payload, string raw)> body)
    {
        if (guard is not null) return OpView.Rejected(op, new PlaygroundInputGuard.Rejection(op, guard, -1, -1));
        var sw = Stopwatch.StartNew();
        try
        {
            var (payload, raw) = body();
            return new OpView(op, true, Math.Round(sw.Elapsed.TotalMilliseconds, 2), null, payload, raw, null);
        }
        catch (Exception ex)
        {
            return OpView.Failed(op, ex);
        }
    }

    private static string? GuardOrNull(PlaygroundInputGuard.Rejection? g) => g?.Reason;

    // ---- Cedar operations ----
    public OpView CheckPolicies(string policies)
    {
        var g = GuardText(policies, "policies");
        return Run("Parse policies", GuardOrNull(g), () =>
        {
            var r = Cedar.CheckPolicies(CedarPolicySet.FromText(policies));
            return (r, r.Raw.GetRawText());
        });
    }

    public OpView CheckSchema(string schemaText)
    {
        var g = GuardText(schemaText, "schema");
        return Run("Parse schema", GuardOrNull(g), () =>
        {
            var r = Cedar.CheckSchema(CedarSchema.FromText(schemaText));
            return (r, r.Raw.GetRawText());
        });
    }

    public OpView Validate(string policies, string schemaText)
    {
        var g = GuardText(policies, "policies") ?? GuardText(schemaText, "schema");
        return Run("Validate policies", GuardOrNull(g), () =>
        {
            var r = Cedar.ValidatePolicies(CedarPolicySet.FromText(policies), CedarSchema.FromText(schemaText));
            return (r, r.Raw.GetRawText());
        });
    }

    public OpView Authorize(string policies, string schemaText, string entities, string context,
        string principal, string action, string resource, bool validateWithSchema)
    {
        var g = GuardText(policies, "policies") ?? GuardText(schemaText, "schema")
            ?? GuardJson(entities, "entities") ?? GuardJson(context, "context")
            ?? GuardText(principal, "principal") ?? GuardText(action, "action") ?? GuardText(resource, "resource");
        if (g is not null) return OpView.Rejected("Authorize", g);
        if (!CedarEntityUid.TryParse(principal, out var p) || p is null)
            return OpView.Failed("Authorize", new FormatException($"Principal is not a Cedar UID literal: '{principal}' (expected Type::\"id\")"));
        if (!CedarEntityUid.TryParse(action, out var a) || a is null)
            return OpView.Failed("Authorize", new FormatException($"Action is not a Cedar UID literal: '{action}'"));
        if (!CedarEntityUid.TryParse(resource, out var r) || r is null)
            return OpView.Failed("Authorize", new FormatException($"Resource is not a Cedar UID literal: '{resource}'"));
        CedarSchema? schema = string.IsNullOrWhiteSpace(schemaText) ? null : CedarSchema.FromText(schemaText);
        return Run("Authorize", null, () =>
        {
            var req = new CedarAuthorizationRequest(p, a, r, CedarPolicySet.FromText(policies),
                context, entities, schema, validateWithSchema && schema is not null);
            var res = Cedar.Authorize(req);
            return (res, res.Raw.GetRawText());
        });
    }

    // ---- Dogwood operations ----
    public OpView DogwoodParse(string source)
    {
        var g = GuardText(source, "dogwood policies");
        return Run("Parse (Dogwood)", GuardOrNull(g), () =>
        {
            var r = Dogwood.Parse(source);
            return (r, JsonSerializer.Serialize(new
            {
                success = r.Success,
                policyCount = r.PolicyCount,
                diagnostics = r.Diagnostics.Select(d => new { category = d.Category.ToString(), message = d.Message, location = d.Location })
            }, new JsonSerializerOptions { WriteIndented = true }));
        });
    }

    public OpView DogwoodLower(string source, string schemaText, string macros, string distincter)
    {
        var g = GuardText(source, "dogwood policies") ?? GuardText(schemaText, "schema")
            ?? (string.IsNullOrWhiteSpace(macros) ? null : GuardText(macros, "macros"))
            ?? (string.IsNullOrWhiteSpace(distincter) ? null : GuardText(distincter, "distincter"));
        return Run("Validate + lower (Dogwood)", GuardOrNull(g), () =>
        {
            var schema = MakeSchema(schemaText, macros, distincter);
            var r = Dogwood.Lower(source, schema);
            var raw = JsonSerializer.Serialize(new
            {
                artifactsExported = r.ArtifactsExported,
                selfContainedCedar = r.SelfContainedCedar,
                ruleCount = r.RuleCount,
                validationPassed = r.Validation.ValidationPassed,
                stageError = r.StageError is null ? null : new { stage = r.StageError.Stage.ToString(), category = r.StageError.Category.ToString(), message = r.StageError.Message },
                validationErrors = r.Validation.ValidationErrors.Select(f => new { category = f.Category.ToString(), message = f.Message, location = f.Location }),
                validationWarnings = r.Validation.ValidationWarnings.Select(f => new { category = f.Category.ToString(), message = f.Message, location = f.Location }),
                rules = r.Rules.Select(x => new { ruleIndex = x.RuleIndex, cedarPolicyId = x.CedarPolicyId, sourceText = x.SourceText }),
                cedarPolicyText = r.CedarPolicyText,
                cedarSchemaText = r.CedarSchemaText,
                cedarSchemaJson = r.CedarSchemaJson
            }, new JsonSerializerOptions { WriteIndented = true });
            return (r, raw);
        });
    }

    public OpView DogwoodEvaluate(string source, string schemaText, string macros, string distincter,
        string entities, string context, string principal, string action, string resource, string? trustedJson)
    {
        var g = GuardText(source, "dogwood policies") ?? GuardText(schemaText, "schema")
            ?? (string.IsNullOrWhiteSpace(macros) ? null : GuardText(macros, "macros"))
            ?? (string.IsNullOrWhiteSpace(distincter) ? null : GuardText(distincter, "distincter"))
            ?? GuardJson(entities, "entities") ?? GuardJson(context, "context")
            ?? GuardText(principal, "principal") ?? GuardText(action, "action") ?? GuardText(resource, "resource")
            ?? (string.IsNullOrWhiteSpace(trustedJson) ? null : GuardJson(trustedJson, "trusted runtime"));
        if (g is not null) return OpView.Rejected("Evaluate via adapter", g);

        DogwoodTrustedRuntime? runtime = null;
        bool usedTrusted = false;
        if (!string.IsNullOrWhiteSpace(trustedJson))
        {
            try { runtime = ParseTrustedRuntime(trustedJson!); usedTrusted = true; }
            catch (Exception ex) { return OpView.Failed("Evaluate via adapter", new FormatException($"Trusted runtime JSON: {ex.Message}", ex)); }
        }

        return Run("Evaluate via adapter (experimental)", null, () =>
        {
            var schema = MakeSchema(schemaText, macros, distincter);
            using var auth = DogwoodCedarAuthorizer.ForLoweredBundle(source, schema);
            if (!CedarEntityUid.TryParse(principal, out var p) || p is null)
                throw new FormatException($"Principal is not a Cedar UID literal: '{principal}'");
            if (!CedarEntityUid.TryParse(action, out var a) || a is null)
                throw new FormatException($"Action is not a Cedar UID literal: '{action}'");
            if (!CedarEntityUid.TryParse(resource, out var r) || r is null)
                throw new FormatException($"Resource is not a Cedar UID literal: '{resource}'");
            var input = new CedarAuthorizationInput(
                new CedarEntityRef(p.Type, p.Id), new CedarEntityRef(a.Type, a.Id), new CedarEntityRef(r.Type, r.Id),
                context, entities);
            var result = (!auth.SelfContained && runtime is not null)
                ? auth.AuthorizeWithTrustedRuntime(input, runtime)
                : auth.Authorize(input);
            var raw = JsonSerializer.Serialize(new
            {
                authorizerPolicyIds = auth.PolicyIds,
                selfContained = auth.SelfContained,
                usedTrustedRuntime = usedTrusted && !auth.SelfContained,
                operationFailed = result.OperationFailed,
                stage = result.Stage.ToString(),
                decision = result.Decision?.ToString(),
                authorized = result.Authorized,
                isCleanAllow = result.IsCleanAllow,
                determiningPolicyIds = result.DeterminingPolicyIds,
                policyErrors = result.PolicyErrors.Select(e => new { policyId = e.PolicyId, category = e.Category.ToString(), message = e.Message }),
                errors = result.Errors.Select(e => new { category = e.Category.ToString(), message = e.Message })
            }, new JsonSerializerOptions { WriteIndented = true });
            return ((object)new AdapterEval(auth.PolicyIds.ToArray(), auth.SelfContained, usedTrusted && !auth.SelfContained, result), raw);
        });
    }

    // ---- comparison operation (direct Cedar vs Dogwood adapter) ----
    public OpView Compare(string source, string schemaText, string macros, string distincter,
        string entities, string context, string principal, string action, string resource)
    {
        var g = GuardText(source, "dogwood policies") ?? GuardText(schemaText, "schema")
            ?? (string.IsNullOrWhiteSpace(macros) ? null : GuardText(macros, "macros"))
            ?? (string.IsNullOrWhiteSpace(distincter) ? null : GuardText(distincter, "distincter"))
            ?? GuardJson(entities, "entities") ?? GuardJson(context, "context")
            ?? GuardText(principal, "principal") ?? GuardText(action, "action") ?? GuardText(resource, "resource");
        if (g is not null) return OpView.Rejected("Compare", g);
        return Run("Compare (adapter vs direct Cedar)", null, () =>
        {
            var outcome = Comparison.Compare(source, schemaText, macros, distincter, context, entities,
                principal, action, resource);
            var raw = JsonSerializer.Serialize(new
            {
                agreement = outcome.Agreement,
                adapterVerdict = outcome.AdapterVerdict,
                cedarVerdict = outcome.CedarVerdict,
                adapterDetail = outcome.AdapterDetail,
                cedarDetail = outcome.CedarDetail,
                adapterDeterminingPolicyIds = outcome.AdapterDeterminingPolicyIds,
                cedarDeterminingPolicyIds = outcome.CedarDeterminingPolicyIds,
                loweredCedarPolicyText = outcome.LoweredCedarPolicyText,
                loweredCedarSchemaText = outcome.LoweredCedarSchemaText
            }, new JsonSerializerOptions { WriteIndented = true });
            return ((object)outcome, raw);
        });
    }

    /// <summary>The evaluated adapter outcome, kept alongside the authorizer metadata.</summary>
    public sealed record AdapterEval(
        IReadOnlyList<string> PolicyIds, bool SelfContained, bool UsedTrustedRuntime,
        DogwoodSharp.Experimental.CedarSharp.CedarAuthorizationResult Result);

    private static DogwoodSchema MakeSchema(string schemaText, string macros, string distincter) =>
        new(schemaText,
            Macros: string.IsNullOrWhiteSpace(macros) ? null : macros,
            Distincter: string.IsNullOrWhiteSpace(distincter) ? null : distincter);

    private static DogwoodTrustedRuntime ParseTrustedRuntime(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        long timestamp = root.GetProperty("timestamp").GetInt64();
        string currentLogged = root.TryGetProperty("currentLoggedJson", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() ?? "" : "";
        var history = new List<DogwoodTrustedEvent>();
        if (root.TryGetProperty("history", out var h) && h.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in h.EnumerateArray())
            {
                history.Add(new DogwoodTrustedEvent(
                    e.GetProperty("identity").GetString() ?? "",
                    e.GetProperty("timestamp").GetInt64(),
                    e.GetProperty("actionType").GetString() ?? "",
                    e.GetProperty("actionId").GetString() ?? "",
                    e.GetProperty("kind").GetString() ?? "",
                    ParseRef(e, "principal"), ParseRef(e, "resource"),
                    e.GetProperty("contextJson").GetString() ?? "{}",
                    e.GetProperty("loggedJson").GetString() ?? "{}",
                    e.GetProperty("entitiesJson").GetString() ?? "[]"));
            }
        }
        var providers = new List<DogwoodTrustedProviderOutcome>();
        if (root.TryGetProperty("providers", out var ps) && ps.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in ps.EnumerateArray())
            {
                var name = p.GetProperty("name").GetString() ?? "";
                var outcome = p.GetProperty("outcome").GetString() ?? "";
                providers.Add(outcome switch
                {
                    "value" => DogwoodTrustedProviderOutcome.Succeeded(name, p.GetProperty("valueJson").GetString() ?? "null"),
                    "omitted" => DogwoodTrustedProviderOutcome.Omitted(name, p.TryGetProperty("message", out var m1) ? m1.GetString() : null),
                    "failure" => DogwoodTrustedProviderOutcome.Failed(name, p.TryGetProperty("message", out var m2) ? m2.GetString() ?? "" : ""),
                    _ => throw new FormatException($"unknown provider outcome '{outcome}'")
                });
            }
        }
        return new DogwoodTrustedRuntime(timestamp, currentLogged, history, providers);
    }

    private static CedarEntityRef? ParseRef(JsonElement e, string name) =>
        e.TryGetProperty(name, out var r) && r.ValueKind == JsonValueKind.Object
            ? new CedarEntityRef(r.GetProperty("type").GetString() ?? "", r.GetProperty("id").GetString() ?? "")
            : null;
}
