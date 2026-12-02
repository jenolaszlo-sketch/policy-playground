using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CedarSharp;
using DogwoodSharp;
using DogwoodSharp.Experimental.CedarSharp;

namespace PolicySharp.Playground.Core;

/// <summary>
/// Playground parity scenario (FEAS-02 baseline, 77 result keys). Runs identical code in the browser (Blazor WASM, both
/// staticlibs linked into dotnet.native.wasm) and on win-x64 (pinned staging DLLs) through the
/// experimental managed copies of CedarSharp, DogwoodSharp and the DogwoodSharp.CedarSharp
/// adapter. Keys prefixed "env." are platform/timing-specific and excluded from the diff.
/// </summary>
public sealed class ScenarioReport
{
    public Dictionary<string, object?> Results = new(StringComparer.Ordinal);
    public List<string> Lines = new();
    public void Add(string key, object? value) => Results[key] = value;
    public void Line(string s) => Lines.Add(s);
    public string Text =>
        string.Join('\n', Lines) + "\n=== RESULTS JSON ===\n" +
        JsonSerializer.Serialize(Results, new JsonSerializerOptions { WriteIndented = true });
}

public static class ParityScenario
{
    public const string PolicySchema =
        "namespace App { entity User; entity Doc { secret: Bool }; " +
        "action \"read\" appliesTo { principal: [User], resource: [Doc], context: { count: Long } }; " +
        "action \"write\" appliesTo { principal: [User], resource: [Doc], context: { count: Long } }; }";

    public const string Source =
        "permit(principal, action == App::Action::\"read\", resource) when { context.count > 3 };\n" +
        "permit(principal, action == App::Action::\"read\", resource);";

    public static ScenarioReport Run(bool useGuard, int rawDeep = 0, Func<long?>? heapProbe = null)
    {
        var r = new ScenarioReport();
        var total = Stopwatch.StartNew();
        r.Add("guard.enabled", useGuard);
        r.Add("guard.maxTextBytes", PlaygroundInputGuard.DefaultMaxTextBytes);
        r.Add("guard.maxNestingDepth", PlaygroundInputGuard.DefaultMaxNestingDepth);
        r.Add("guard.jsonMaxDepth", PlaygroundInputGuard.JsonMaxDepth);

        PlaygroundInputGuard.Rejection? GuardText(string? text, string what) =>
            useGuard ? PlaygroundInputGuard.CheckText(text, what) : null;
        PlaygroundInputGuard.Rejection? GuardJson(string? json, string what) =>
            useGuard ? PlaygroundInputGuard.CheckJson(json, what) : null;
        string GuardVerdict(PlaygroundInputGuard.Rejection? g, string step)
        {
            if (g is null) return "accepted";
            r.Add($"guard.{step}", $"REJECTED before native call: {g.Reason}");
            r.Line($"GUARD REJECT {g.What}: {g.Reason}");
            return "rejected";
        }

        // ---- 1. Identities through the managed libraries (loads + verifies both native images) ----
        var engine = new CedarEngine();
        var cv = engine.GetVersion();
        r.Add("env.cedar.target", cv.Target);
        r.Add("cedar.abi", cv.AbiVersion);
        r.Add("cedar.sdk", cv.SdkVersion);
        r.Add("cedar.language", cv.LanguageVersion);
        r.Add("cedar.bridge", cv.BridgeVersion);
        r.Add("cedar.rust", cv.RustVersion);
        r.Add("cedar.features", string.Join(",", cv.Features.Order(StringComparer.Ordinal)));
        r.Add("env.cedar.nativePath", cv.NativePath);
        r.Add("env.cedar.sha256", cv.Sha256);
        r.Line($"cedar identity: {cv}");

        var dv = Dogwood.GetNativeVersion();
        r.Add("env.dogwood.target", dv.Target);
        r.Add("dogwood.abi", dv.AbiVersion);
        r.Add("dogwood.bridge", dv.BridgeVersion);
        r.Add("dogwood.revision", dv.DogwoodRevision);
        r.Add("dogwood.version", dv.DogwoodVersion);
        r.Add("dogwood.cedar", dv.CedarVersion);
        r.Add("dogwood.rust", dv.RustVersion);
        r.Line($"dogwood identity: abi={dv.AbiVersion} bridge={dv.BridgeVersion} dogwood={dv.DogwoodVersion}@{dv.DogwoodRevision[..8]} cedar={dv.CedarVersion} rust={dv.RustVersion} target={dv.Target}");

        var alice = new CedarEntityUid("User", "alice");
        var read = new CedarEntityUid("Action", "read");
        var report = new CedarEntityUid("Document", "report");

        // ---- 2. CedarSharp authorization through the managed API ----
        var allowPolicyText = "permit(principal, action, resource);";
        var forbidPolicyText = "forbid(principal, action, resource);";
        var mixedPolicy = new (string, string)[]
        {
            ("p1", "permit(principal, action, resource);"),
            ("p2", "permit(principal, action, resource) when { context.missing == 1 };"),
        };

        if (GuardVerdict(GuardText(allowPolicyText, "cedar.policies.allow"), "cedarAllow") == "accepted")
        {
            var res = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                CedarPolicySet.FromText(allowPolicyText), "{}", "[]"));
            r.Add("cedar.allow.isSuccess", res.IsSuccess);
            r.Add("cedar.allow.decision", res.Decision?.ToString());
            r.Add("cedar.allow.cleanAllow", res.IsCleanAllow);
            r.Add("cedar.allow.determining", string.Join(",", res.DeterminingPolicies));
            r.Line($"cedar authorize allow: decision={res.Decision} clean={res.IsCleanAllow} determining=[{string.Join(",", res.DeterminingPolicies)}]");
        }

        if (GuardVerdict(GuardText(forbidPolicyText, "cedar.policies.deny"), "cedarDeny") == "accepted")
        {
            var res = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                CedarPolicySet.FromText(forbidPolicyText), "{}", "[]"));
            r.Add("cedar.deny.isSuccess", res.IsSuccess);
            r.Add("cedar.deny.decision", res.Decision?.ToString());
            r.Add("cedar.deny.cleanDeny", res.IsCleanDeny);
        }

        // Allow-with-policy-errors must stay distinguishable from an error-free Allow and from a bridge failure.
        if (GuardVerdict(GuardText(mixedPolicy[1].Item2, "cedar.policies.mixed"), "cedarMixed") == "accepted")
        {
            var res = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                CedarPolicySet.FromPolicies(mixedPolicy), "{}", "[]"));
            r.Add("cedar.allowWithErrors.isSuccess", res.IsSuccess);
            r.Add("cedar.allowWithErrors.decision", res.Decision?.ToString());
            r.Add("cedar.allowWithErrors.policyErrorCount", res.PolicyErrors.Count);
            r.Add("cedar.allowWithErrors.cleanAllow", res.IsCleanAllow);
        }

        // ---- 3. CedarSharp validation / checks ----
        var cedarSchemaText = "entity User; entity Document; action read appliesTo { principal: User, resource: Document, context: {} };";
        if (GuardVerdict(GuardText(cedarSchemaText, "cedar.schema"), "cedarSchema") == "accepted")
        {
            var schema = CedarSchema.FromText(cedarSchemaText);
            var v = engine.ValidatePolicies(CedarPolicySet.FromText(allowPolicyText), schema);
            r.Add("cedar.validate.valid.isValid", v.IsValid);
            var vBad = engine.ValidatePolicies(CedarPolicySet.FromText("permit(principal, action);"), schema);
            r.Add("cedar.validate.invalid.isSuccess", vBad.IsSuccess);
            r.Add("cedar.validate.invalid.errorCount", vBad.ValidationErrors.Count);
            var c = engine.CheckPolicies(CedarPolicySet.FromText("not a policy"));
            r.Add("cedar.check.invalid.isSuccess", c.IsSuccess);
            r.Add("cedar.check.invalid.errorCount", c.Errors.Count);
            r.Add("cedar.check.invalid.firstError", c.Errors.Count > 0 ? c.Errors[0].Message : null);
        }

        // ---- 4. Managed error containment (no native call for malformed/oversized inputs) ----
        try
        {
            engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                CedarPolicySet.FromText(allowPolicyText), "{}", "["));
            r.Add("cedar.malformedEntities", "NO EXCEPTION (unexpected)");
        }
        catch (Exception ex) { r.Add("cedar.malformedEntities.exception", ex.GetType().FullName); }

        var bigValue = new string('x', 17 * 1024 * 1024);
        try
        {
            engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                CedarPolicySet.FromText(allowPolicyText), "{\"k\":\"" + bigValue + "\"}", "[]"));
            r.Add("cedar.oversizedContext", "NO EXCEPTION (unexpected)");
        }
        catch (Exception ex) { r.Add("cedar.oversizedContext.exception", ex.GetType().FullName); }

        try { Dogwood.Parse("bad \ud800 source"); r.Add("dogwood.unpairedSurrogate", "NO EXCEPTION (unexpected)"); }
        catch (Exception ex) { r.Add("dogwood.unpairedSurrogate.exception", ex.GetType().FullName); }

        // ---- 5. DogwoodSharp parse / validate / lower through the managed API ----
        var dogwoodSchema = new DogwoodSchema(PolicySchema);
        if (GuardVerdict(GuardText(Source, "dogwood.source"), "dogwoodSource") == "accepted")
        {
            var p = Dogwood.Parse(Source);
            r.Add("dogwood.parse.success", p.Success);
            r.Add("dogwood.parse.policyCount", p.PolicyCount);

            var pi = Dogwood.Parse("not a policy");
            r.Add("dogwood.parseInvalid.success", pi.Success);
            r.Add("dogwood.parseInvalid.diagnosticCount", pi.Diagnostics.Length);
            r.Add("dogwood.parseInvalid.firstDiagnostic", pi.Diagnostics.Length > 0 ? pi.Diagnostics[0].Message : null);

            var val = Dogwood.Validate(Source, dogwoodSchema);
            r.Add("dogwood.validate.passed", val.ValidationPassed);
            r.Add("dogwood.validate.ruleCount", val.RuleCount);

            var low = Dogwood.Lower(Source, dogwoodSchema);
            r.Add("dogwood.lower.exported", low.ArtifactsExported);
            r.Add("dogwood.lower.selfContained", low.SelfContainedCedar);
            r.Add("dogwood.lower.ruleIds", string.Join(",", low.Rules.Select(x => x.CedarPolicyId)));
            r.Add("dogwood.lower.policyTextSha256", Sha256(low.CedarPolicyText));
            r.Add("dogwood.lower.schemaJsonSha256", Sha256(low.CedarSchemaJson));
            r.Line($"dogwood lower: exported={low.ArtifactsExported} rules={low.RuleCount} policyTextSha256={r.Results["dogwood.lower.policyTextSha256"]}");
        }

        // Dogwood's own depth limit: sent raw (guard bypassed) because Dogwood rejects deep input
        // gracefully with a structured diagnostic on every platform — verified in RESEARCH-01.
        var deep2000 = "permit(principal, action, resource) when { " + new string('(', 2000) + "true" + new string(')', 2000) + " };";
        var deepParse = Dogwood.Parse(deep2000);
        r.Add("dogwood.deep2000.success", deepParse.Success);
        r.Add("dogwood.deep2000.firstDiagnostic",
            deepParse.Diagnostics.Length > 0 ? deepParse.Diagnostics[0].Message : null);
        if (useGuard)
        {
            var g = PlaygroundInputGuard.CheckText(deep2000, "dogwood.source.deep2000");
            r.Add("guard.dogwoodDeep2000", g is null ? "accepted" : $"REJECTED before native call: {g.Reason}");
        }

        // ---- 6. Evaluation through the experimental DogwoodSharp.CedarSharp adapter ----
        CedarAuthorizationInput AdapterReq(string actionId, string contextJson) => new(
            new CedarEntityRef("App::User", "alice"),
            new CedarEntityRef("App::Action", actionId),
            new CedarEntityRef("App::Doc", "d1"),
            contextJson, "[]");

        using (var auth = DogwoodCedarAuthorizer.ForLoweredBundle(Source, dogwoodSchema))
        {
            r.Add("adapter.policyIds", string.Join(",", auth.PolicyIds));
            r.Add("adapter.selfContained", auth.SelfContained);

            if (GuardVerdict(GuardJson("{\"count\":5}", "adapter.context"), "adapterContext") == "accepted")
            {
                var allow = auth.Authorize(AdapterReq("read", "{\"count\":5}"));
                r.Add("adapter.allow.operationFailed", allow.OperationFailed);
                r.Add("adapter.allow.stage", allow.Stage.ToString());
                r.Add("adapter.allow.decision", allow.Decision?.ToString());
                r.Add("adapter.allow.authorized", allow.Authorized);
                r.Add("adapter.allow.cleanAllow", allow.IsCleanAllow);
                r.Add("adapter.allow.determining", string.Join(",", allow.DeterminingPolicyIds));
                r.Line($"adapter authorize read count=5: decision={allow.Decision} authorized={allow.Authorized} clean={allow.IsCleanAllow}");
            }

            var deny = auth.Authorize(AdapterReq("write", "{\"count\":5}"));
            r.Add("adapter.deny.operationFailed", deny.OperationFailed);
            r.Add("adapter.deny.decision", deny.Decision?.ToString());
            r.Add("adapter.deny.authorized", deny.Authorized);

            // Fail-closed on malformed request JSON: a result, not an exception, never an Allow.
            var malformed = auth.Authorize(AdapterReq("read", "{"));
            r.Add("adapter.malformedContext.operationFailed", malformed.OperationFailed);
            r.Add("adapter.malformedContext.stage", malformed.Stage.ToString());
            r.Add("adapter.malformedContext.decision", malformed.Decision?.ToString());
            r.Add("adapter.malformedContext.authorized", malformed.Authorized);
        }

        // ---- 7. F4 deep-input protection: representative problematic inputs rejected before native ----
        var deep500Policy = "permit(principal, action, resource) when { " + new string('(', 500) + "true" + new string(')', 500) + " };";
        r.Add("guard.deepParens500", GuardVerdict(GuardText(deep500Policy, "cedar.policy.deep500"), "deepParens500"));
        var bigPolicy = "permit(principal, action, resource) when { " + new string('a', 300 * 1024) + " };";
        r.Add("guard.oversizedPolicy300KiB", GuardVerdict(GuardText(bigPolicy, "cedar.policy.oversized"), "oversizedPolicy"));
        var deepEntitiesJson = new string('[', 200) + new string(']', 200);
        r.Add("guard.deepJsonEntities200", GuardVerdict(GuardJson(deepEntitiesJson, "cedar.entities.deep200"), "deepJsonEntities"));
        var parenInString = "permit(principal, action, resource) when { context.note == \"" + new string('(', 500) + "\" };";
        r.Add("guard.parensInsideStringAccepted", GuardVerdict(GuardText(parenInString, "cedar.policy.stringParens"), "parensInString") );

        // After the rejections, both native modules must still answer normally.
        var alive = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
            CedarPolicySet.FromText(allowPolicyText), "{}", "[]"));
        var aliveDog = Dogwood.Parse(Source);
        r.Add("guard.afterRejections.modulesAlive", alive.IsCleanAllow && aliveDog.Success);

        // ---- 8. Interleaved execution of both libraries in one process, with per-library timing ----
        var allowReq = new CedarAuthorizationRequest(alice, read, report, CedarPolicySet.FromText(allowPolicyText), "{}", "[]");
        using (var auth2 = DogwoodCedarAuthorizer.ForLoweredBundle(Source, dogwoodSchema))
        {
            const int n = 51;
            double cedarMs = 0, dogwoodMs = 0, adapterMs = 0;
            bool interleaveOk = true;
            var sw = new Stopwatch();
            for (int i = 0; i < n; i++)
            {
                sw.Restart();
                switch (i % 3)
                {
                    case 0:
                        interleaveOk &= engine.Authorize(allowReq).IsCleanAllow;
                        cedarMs += sw.Elapsed.TotalMilliseconds;
                        break;
                    case 1:
                        interleaveOk &= Dogwood.Parse(Source).Success;
                        dogwoodMs += sw.Elapsed.TotalMilliseconds;
                        break;
                    default:
                        interleaveOk &= auth2.Authorize(AdapterReq("read", "{\"count\":5}")).IsCleanAllow;
                        adapterMs += sw.Elapsed.TotalMilliseconds;
                        break;
                }
            }
            r.Add("interleave.iterations", n);
            r.Add("interleave.allOk", interleaveOk);
            r.Add("env.interleave.cedarAvgMs", Math.Round(cedarMs / (n / 3 + 1), 3));
            r.Add("env.interleave.dogwoodAvgMs", Math.Round(dogwoodMs / (n / 3 + 1), 3));
            r.Add("env.interleave.adapterAvgMs", Math.Round(adapterMs / (n / 3 + 1), 3));
            r.Line($"interleaved {n} calls OK={interleaveOk} (cedar {cedarMs / (n / 3 + 1):F2} ms, dogwood {dogwoodMs / (n / 3 + 1):F2} ms, adapter {adapterMs / (n / 3 + 1):F2} ms avg)");

            // ---- 9. Repeated evaluation + memory cleanup ----
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long heap0 = heapProbe?.Invoke() ?? GC.GetTotalMemory(true);
            long mgc0 = GC.GetTotalMemory(false);
            const int repeats = 200;
            sw.Restart();
            bool repOk = true;
            for (int i = 0; i < repeats; i++)
            {
                repOk &= engine.Authorize(allowReq).IsCleanAllow;
                repOk &= auth2.Authorize(AdapterReq("read", "{\"count\":5}")).IsCleanAllow;
            }
            double repMs = sw.Elapsed.TotalMilliseconds;
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long heap1 = heapProbe?.Invoke() ?? GC.GetTotalMemory(true);
            long mgc1 = GC.GetTotalMemory(false);
            r.Add("repeat.calls", repeats * 2);
            r.Add("repeat.allOk", repOk);
            r.Add("env.repeat.totalMs", Math.Round(repMs, 1));
            r.Add("env.repeat.avgMsPerCall", Math.Round(repMs / (repeats * 2), 3));
            r.Add("env.repeat.jsHeapDeltaBytes", heap1 - heap0);
            r.Add("env.repeat.managedDeltaBytes", mgc1 - mgc0);
            r.Line($"repeat {repeats * 2} calls OK={repOk} in {repMs:F0} ms; jsHeapDelta={heap1 - heap0} B managedDelta={mgc1 - mgc0} B");
        }

        // ---- 10. Optional raw deep call, guard BYPASSED (expected to kill the wasm tab at depth >= ~500) ----
        if (rawDeep > 0)
        {
            r.Add("rawdeep.depth", rawDeep);
            r.Line($"RAW DEEP authorize depth={rawDeep} (guard bypassed; wasm tab expected to die at >= ~500)");
            var deepPolicy = "permit(principal, action, resource) when { " + new string('(', rawDeep) + "true" + new string(')', rawDeep) + " };";
            var x = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                CedarPolicySet.FromText(deepPolicy), "{}", "[]"));
            r.Add("rawdeep.decision", x.Decision?.ToString());
            r.Add("rawdeep.isSuccess", x.IsSuccess);
        }

        total.Stop();
        r.Add("env.totalMs", Math.Round(total.Elapsed.TotalMilliseconds, 1));
        r.Line($"scenario total {total.Elapsed.TotalMilliseconds:F0} ms");
        return r;
    }

    private static string Sha256(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
}

