namespace PolicySharp.Playground.Core;

/// <summary>
/// One editable playground example. Cedar examples fill Policies/Schema/Entities/
/// Principal/Action/Resource/Context; Dogwood examples additionally use Macros and
/// TrustedRuntimeJson. All examples are derived from the canonical test fixtures
/// (CedarSharp tests, DogwoodSharp conformance/adapter/trusted-runtime tests) and are
/// asserted by the automated test runner — they are not invented syntax.
/// </summary>
public sealed record PlaygroundExample(
    string Id,
    string Engine,          // "cedar" | "dogwood"
    string Title,
    string Description,
    string Policies,
    string Schema,
    string Entities,
    string Principal,
    string Action,
    string Resource,
    string Context,
    string Expected,
    string CsharpUsage,
    string Macros = "",
    string TrustedRuntimeJson = "",
    string Distincter = "");

/// <summary>The built-in example scenarios (reset restores these originals).</summary>
public static class Examples
{
    public const string CedarSchemaBasic =
        "entity User; entity Document; action read appliesTo { principal: User, resource: Document, context: {} };";

    public const string AppSchema =
        "namespace App { entity User; entity Doc { secret: Bool }; " +
        "action \"read\" appliesTo { principal: [User], resource: [Doc], context: { count: Long } }; " +
        "action \"write\" appliesTo { principal: [User], resource: [Doc], context: { count: Long } }; }";

    public static readonly IReadOnlyList<PlaygroundExample> All = new List<PlaygroundExample>
    {
        new(
            Id: "cedar-basic-allow",
            Engine: "cedar",
            Title: "1. Basic Cedar authorization",
            Description: "A single unconditional permit. The request is evaluated entirely in your browser by the official Cedar engine (via CedarSharp).",
            Policies: "permit(principal, action == Action::\"read\", resource);",
            Schema: CedarSchemaBasic,
            Entities: "[]",
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{}",
            Expected: "Allow (clean), determining policy policy0.",
            CsharpUsage: """
                var engine = new CedarEngine();
                var result = engine.Authorize(new CedarAuthorizationRequest(
                    CedarEntityUid.Parse("User::\"alice\""),
                    CedarEntityUid.Parse("Action::\"read\""),
                    CedarEntityUid.Parse("Document::\"report\""),
                    CedarPolicySet.FromText("permit(principal, action == Action::\"read\", resource);"),
                    "{}", "[]", CedarSchema.FromText(schemaText)));
                // result.Decision == CedarDecision.Allow, result.IsCleanAllow == true
                """),

        new(
            Id: "cedar-default-deny",
            Engine: "cedar",
            Title: "2. Default Deny",
            Description: "An empty policy set denies every request — Cedar's default-deny semantics. No policy errors, no determining policies.",
            Policies: "",
            Schema: CedarSchemaBasic,
            Entities: "[]",
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{}",
            Expected: "Deny, zero determining policies, zero policy errors.",
            CsharpUsage: """
                var result = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                    CedarPolicySet.Empty, "{}", "[]"));
                // result.Decision == CedarDecision.Deny && result.IsCleanDeny
                """),

        new(
            Id: "cedar-rbac",
            Engine: "cedar",
            Title: "3. Role-based access control (RBAC)",
            Description: "The policy reads a role attribute from the principal entity. alice has role \"admin\" in the entity store, so read is allowed.",
            Policies: "permit(principal, action == Action::\"read\", resource) when { principal.role == \"admin\" };",
            Schema: "entity User { role: String }; entity Document; action read appliesTo { principal: User, resource: Document, context: {} };",
            Entities: """
                [{"uid":{"type":"User","id":"alice"},"attrs":{"role":"admin"},"parents":[]}]
                """,
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{}",
            Expected: "Allow (clean). Change the role attribute to \"viewer\" and rerun for Deny.",
            CsharpUsage: """
                // entities carry attributes; policies read them with principal.role
                var entities = entitiesJson; // the Cedar entity JSON array from the Entities editor
                """),

        new(
            Id: "cedar-ownership",
            Engine: "cedar",
            Title: "4. Resource ownership",
            Description: "Allow reading a document only when its owner attribute equals the principal. The Document entity owns the check via resource.owner == principal.",
            Policies: "permit(principal, action == Action::\"read\", resource) when { resource.owner == principal };",
            Schema: "entity User; entity Document { owner: User }; action read appliesTo { principal: User, resource: Document, context: {} };",
            Entities: """
                [
                  {"uid":{"type":"User","id":"alice"},"attrs":{},"parents":[]},
                  {"uid":{"type":"Document","id":"report"},"attrs":{"owner":{"__entity":{"type":"User","id":"alice"}}},"parents":[]}
                ]
                """,
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{}",
            Expected: "Allow (clean). Point the resource at a document owned by someone else for Deny.",
            CsharpUsage: """
                // entity references inside attributes use {"__entity":{"type":..,"id":..}}
                // or CedarValue.Entity(new CedarEntityUid("User", "alice")) in C#
                """),

        new(
            Id: "cedar-abac",
            Engine: "cedar",
            Title: "5. Attribute-based access control (ABAC)",
            Description: "Attributes on both principal and resource plus request context: same department AND clearance >= 3 in the context.",
            Policies: "permit(principal, action == Action::\"read\", resource) when { principal.department == resource.department && context.clearance >= 3 };",
            Schema: "entity User { department: String }; entity Document { department: String }; action read appliesTo { principal: User, resource: Document, context: { clearance: Long } };",
            Entities: """
                [
                  {"uid":{"type":"User","id":"alice"},"attrs":{"department":"eng"},"parents":[]},
                  {"uid":{"type":"Document","id":"report"},"attrs":{"department":"eng"},"parents":[]}
                ]
                """,
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{\"clearance\": 5}",
            Expected: "Allow (clean). Set clearance to 1 in the context for Deny.",
            CsharpUsage: """
                var result = engine.Authorize(new CedarAuthorizationRequest(alice, read, report,
                    CedarPolicySet.FromText(policy), "{\"clearance\": 5}", entitiesJson, schema));
                """),

        new(
            Id: "cedar-forbid-precedence",
            Engine: "cedar",
            Title: "6. Forbid precedence",
            Description: "A forbid always wins over any permit for the same request. The decision is Deny and the determining policy is the forbid.",
            Policies: """
                permit(principal, action == Action::"read", resource);
                forbid(principal, action == Action::"read", resource);
                """,
            Schema: CedarSchemaBasic,
            Entities: "[]",
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{}",
            Expected: "Deny; the determining policy is the second (forbid) policy.",
            CsharpUsage: """
                // Cedar semantics: forbid > permit > default-deny
                """),

        new(
            Id: "cedar-allow-with-errors",
            Engine: "cedar",
            Title: "7. Allow with policy errors",
            Description: "One permit matches; a second permit errors during evaluation (principal.missing does not exist). The decision is still Allow, but it is NOT a clean Allow — the playground shows both distinctly. No schema is used here, so validation is off for this example.",
            Policies: """
                permit(principal, action, resource);
                permit(principal, action, resource) when { principal.missing == 1 };
                """,
            Schema: "",
            Entities: "[]",
            Principal: "User::\"alice\"",
            Action: "Action::\"read\"",
            Resource: "Document::\"report\"",
            Context: "{}",
            Expected: "Allow with 1 policy error (IsCleanAllow == false) — visibly different from a clean Allow.",
            CsharpUsage: """
                // Fail-closed enforcement uses IsCleanAllow, not Decision alone:
                // if (!result.IsCleanAllow) return Forbid();
                """),

        new(
            Id: "dogwood-macros",
            Engine: "dogwood",
            Title: "8. Dogwood parsing and macro expansion",
            Description: "A `def cedar` macro is expanded during lowering; the per-rule expanded source is shown next to the lowered Cedar policy. Parse reports 1 policy; evaluate with count=5 (is_small(5) is true).",
            Policies: """
                def cedar is_small(?amount) { ?amount < 100 };
                permit(principal, action == App::Action::"read", resource) when { is_small(context.count) };
                """,
            Schema: AppSchema,
            Entities: "[]",
            Principal: "App::User::\"alice\"",
            Action: "App::Action::\"read\"",
            Resource: "App::Doc::\"d1\"",
            Context: "{\"count\": 5}",
            Expected: "Parse: 1 policy. Lower: 1 rule, macro-expanded source `context.count < 100`. Evaluate read count=5: Allow (clean). count=500: Deny.",
            CsharpUsage: """
                var lowered = Dogwood.Lower(source, new DogwoodSchema(schemaText));
                foreach (var rule in lowered.Rules)
                    Console.WriteLine($"{rule.CedarPolicyId}: expanded={rule.SourceText}");
                """),

        new(
            Id: "dogwood-lower-evaluate",
            Engine: "dogwood",
            Title: "9. Dogwood lowering and evaluation",
            Description: "Two Dogwood rules lower to a self-contained Cedar policy set plus an augmented schema. Evaluation goes through the EXPERIMENTAL DogwoodSharp.CedarSharp adapter.",
            Policies: """
                permit(principal, action == App::Action::"read", resource) when { context.count > 3 };
                permit(principal, action == App::Action::"read", resource);
                """,
            Schema: AppSchema,
            Entities: "[]",
            Principal: "App::User::\"alice\"",
            Action: "App::Action::\"read\"",
            Resource: "App::Doc::\"d1\"",
            Context: "{\"count\": 5}",
            Expected: "Lower: 2 rules (policy_0, policy_1) with lowered Cedar text + augmented schema. Adapter evaluate read count=5: Allow (clean); write: Deny.",
            CsharpUsage: """
                using var auth = DogwoodCedarAuthorizer.ForLoweredBundle(source, new DogwoodSchema(schemaText));
                var result = auth.Authorize(new CedarAuthorizationInput(
                    new CedarEntityRef("App::User", "alice"), new CedarEntityRef("App::Action", "read"),
                    new CedarEntityRef("App::Doc", "d1"), "{\"count\": 5}", "[]"));
                // result.Decision == Allow, result.IsCleanAllow, result.DeterminingPolicyIds
                """),

        new(
            Id: "dogwood-temporal",
            Engine: "dogwood",
            Title: "10. Temporal authorization (trusted runtime)",
            Description: "A `when temporal { formerly within 1h ... }` rule is NOT self-contained: the reserved temporal field is computed only by the pinned upstream trusted runtime, never from caller context. Edit the trusted history below (an Approve event 100s ago for the same stock) and evaluate.",
            Policies: """
                permit (principal, action == Test::Action::"Sell", resource)
                when temporal { formerly within 1h Test::Action::"Approve"::request { input.stock: context.input.stock } };
                """,
            Schema: """
                namespace Test {
                  entity User;
                  entity Item;
                  action Approve appliesTo { principal: [User], resource: [Item], context: { input: { stock: String } } };
                  action Audit   appliesTo { principal: [User], resource: [Item], context: { input: { stock: String } } };
                  action Sell    appliesTo { principal: [User], resource: [Item], context: { input: { stock: String } } };
                }
                """,
            Entities: "[]",
            Principal: "Test::User::\"alice\"",
            Action: "Test::Action::\"Sell\"",
            Resource: "Test::Item::\"i1\"",
            Context: "{\"input\":{\"stock\":\"AMZN\"}}",
            TrustedRuntimeJson: """
                {
                  "timestamp": 100,
                  "currentLoggedJson": "",
                  "history": [
                    {
                      "identity": "history-1", "timestamp": 0,
                      "actionType": "Test::Action", "actionId": "Approve", "kind": "request",
                      "principal": { "type": "Test::User", "id": "alice" },
                      "resource": { "type": "Test::Item", "id": "i1" },
                      "contextJson": "{\"input\":{\"stock\":\"AMZN\"}}",
                      "loggedJson": "{\"input\":{\"stock\":\"AMZN\"}}",
                      "entitiesJson": "[]"
                    }
                  ],
                  "providers": []
                }
                """,
            Expected: "Lowering is not self-contained (reserved field). With the trusted Approve event above: Allow (clean). Empty history: Deny. A plain request without the trusted runtime fails closed (no decision).",
            CsharpUsage: """
                using var auth = DogwoodCedarAuthorizer.ForLoweredBundle(source, new DogwoodSchema(schemaText, Distincter: "r2t"));
                var runtime = new DogwoodTrustedRuntime(100, "", history, []);
                var result = auth.AuthorizeWithTrustedRuntime(input, runtime);
                """,
            Distincter: "r2t"),

        new(
            Id: "cedar-ai-agent-tools",
            Engine: "cedar",
            Title: "11. AI agent tool authorization",
            Description: "An agent principal may call whitelisted tools; web_search additionally requires low risk in the context; shell is forbidden outright. Request here: web_search with risk=1.",
            Policies: """
                permit(principal, action == Action::"call", resource == Tool::"calculator");
                permit(principal, action == Action::"call", resource == Tool::"web_search") when { context.risk < 3 };
                forbid(principal, action == Action::"call", resource == Tool::"shell");
                """,
            Schema: "entity Agent; entity Tool; action \"call\" appliesTo { principal: Agent, resource: Tool, context: { risk: Long } };",
            Entities: "[]",
            Principal: "Agent::\"assistant\"",
            Action: "Action::\"call\"",
            Resource: "Tool::\"web_search\"",
            Context: "{\"risk\": 1}",
            Expected: "Allow (clean) for web_search risk=1. Switch resource to Tool::\"shell\" for Deny (forbid), or risk=9 for Deny (condition).",
            CsharpUsage: """
                // model tools as Cedar resources; policy decides which calls an agent may make
                var result = engine.Authorize(new CedarAuthorizationRequest(agent, call, tool, policies, "{\"risk\": 1}", "[]", schema));
                """),
    };

    public static PlaygroundExample? Find(string id) => All.FirstOrDefault(e => e.Id == id);
}
