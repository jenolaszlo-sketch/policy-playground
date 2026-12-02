using CedarSharp;
using DogwoodSharp;
using DogwoodSharp.Experimental.CedarSharp;
using AdapterDecision = DogwoodSharp.Experimental.CedarSharp.CedarDecision;
using AdapterResult = DogwoodSharp.Experimental.CedarSharp.CedarAuthorizationResult;
using DirectResult = CedarSharp.CedarAuthorizationResult;
using DirectDecision = CedarSharp.CedarDecision;

namespace PolicySharp.Playground.Core;

/// <summary>
/// One direct comparison between the experimental DogwoodSharp.CedarSharp adapter and the
/// same lowered Cedar policy set evaluated directly by CedarSharp. Agreement is reported
/// per request; it is not a claim of general Dogwood/Cedar language equivalence.
/// </summary>
public sealed record ComparisonOutcome(
    bool Agreement,
    string AdapterVerdict,
    string CedarVerdict,
    string AdapterDetail,
    string CedarDetail,
    string LoweredCedarPolicyText,
    string LoweredCedarSchemaText,
    IReadOnlyList<string> AdapterDeterminingPolicyIds,
    IReadOnlyList<string> CedarDeterminingPolicyIds);

/// <summary>
/// Shared comparison implementation used by the browser page and the native test runner.
/// Only self-contained lowerings are compared: temporal/provider rules require a trusted
/// runtime and are intentionally evaluated on the Dogwood page instead.
/// </summary>
public static class Comparison
{
    public static ComparisonOutcome Compare(PlaygroundExample example) =>
        Compare(example.Policies, example.Schema, example.Macros, example.Distincter,
            example.Context, example.Entities, example.Principal, example.Action, example.Resource);

    public static ComparisonOutcome Compare(
        string dogwoodSource, string dogwoodSchemaText, string? macros, string? distincter,
        string context, string entities, string principal, string action, string resource)
    {
        if (!CedarEntityUid.TryParse(principal, out var p) || p is null)
            throw new FormatException($"Principal is not a Cedar UID literal: '{principal}'");
        if (!CedarEntityUid.TryParse(action, out var a) || a is null)
            throw new FormatException($"Action is not a Cedar UID literal: '{action}'");
        if (!CedarEntityUid.TryParse(resource, out var r) || r is null)
            throw new FormatException($"Resource is not a Cedar UID literal: '{resource}'");

        var schema = new DogwoodSchema(dogwoodSchemaText,
            Macros: string.IsNullOrWhiteSpace(macros) ? null : macros,
            Distincter: string.IsNullOrWhiteSpace(distincter) ? null : distincter);

        var lowered = Dogwood.Lower(dogwoodSource, schema);
        if (!lowered.ArtifactsExported || string.IsNullOrWhiteSpace(lowered.CedarPolicyText))
        {
            var stage = lowered.StageError is null
                ? "lowering did not export Cedar artifacts"
                : $"{lowered.StageError.Stage}: {lowered.StageError.Message}";
            throw new InvalidOperationException(stage);
        }

        AdapterResult adapter;
        using (var authorizer = DogwoodCedarAuthorizer.ForLoweredBundle(dogwoodSource, schema))
        {
            if (!authorizer.SelfContained)
                throw new InvalidOperationException(
                    "comparison supports self-contained lowerings only; evaluate temporal/provider rules on the Dogwood page with a trusted runtime");
            adapter = authorizer.Authorize(new CedarAuthorizationInput(
                new CedarEntityRef(p.Type, p.Id), new CedarEntityRef(a.Type, a.Id),
                new CedarEntityRef(r.Type, r.Id), context, entities));
        }

        var direct = new CedarEngine().Authorize(new CedarAuthorizationRequest(
            p, a, r, CedarPolicySet.FromText(lowered.CedarPolicyText), context, entities));

        var agreement = !adapter.OperationFailed && direct.IsSuccess &&
                        adapter.Decision is not null && direct.Decision is not null &&
                        (adapter.Decision == AdapterDecision.Allow) == (direct.Decision == DirectDecision.Allow);

        return new ComparisonOutcome(
            agreement,
            AdapterVerdict(adapter),
            CedarVerdict(direct),
            AdapterDetail(adapter),
            CedarDetail(direct),
            lowered.CedarPolicyText,
            lowered.CedarSchemaText,
            adapter.DeterminingPolicyIds.ToArray(),
            direct.DeterminingPolicies.ToArray());
    }

    private static string AdapterVerdict(AdapterResult result)
    {
        if (result.OperationFailed || result.Decision is null)
            return $"fail-closed — no decision (stage {result.Stage})";
        return result.Decision switch
        {
            AdapterDecision.Allow => result.IsCleanAllow ? "Allow — clean" : "Allow — with policy errors",
            _ => "Deny"
        };
    }

    private static string CedarVerdict(DirectResult result)
    {
        if (!result.IsSuccess || result.Decision is null)
            return "no decision — operation failed";
        return result.Decision switch
        {
            DirectDecision.Allow => result.IsCleanAllow ? "Allow — clean" : "Allow — with policy errors",
            _ => "Deny"
        };
    }

    private static string AdapterDetail(AdapterResult result)
    {
        if (result.OperationFailed)
            return $"operation failed at {result.Stage}: {string.Join("; ", result.Errors.Select(e => $"{e.Category}: {e.Message}"))}";
        return $"authorized={result.Authorized}; decision={result.Decision}; cleanAllow={result.IsCleanAllow}; " +
               $"determining=[{string.Join(",", result.DeterminingPolicyIds)}]; policyErrors={result.PolicyErrors.Count}";
    }

    private static string CedarDetail(DirectResult result)
    {
        if (!result.IsSuccess)
            return $"operation failed: {string.Join("; ", result.Errors.Select(e => e.ToString()))}";
        return $"decision={result.Decision}; cleanAllow={result.IsCleanAllow}; " +
               $"determining=[{string.Join(",", result.DeterminingPolicies)}]; policyErrors={result.PolicyErrors.Count}";
    }
}
