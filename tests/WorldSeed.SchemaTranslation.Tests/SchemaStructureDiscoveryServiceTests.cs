using System.Text.Json.Nodes;
using WorldSeed.LlmIntegration;
using WorldSeed.SchemaTranslation;
using WorldSeed.WorkingRules;

namespace WorldSeed.SchemaTranslation.Tests;

public sealed class SchemaStructureDiscoveryServiceTests
{
    [Fact]
    public void Dependencies_resolve_retired_aliases_but_do_not_guess_ambiguous_names()
    {
        var schema = JsonNode.Parse("""{"entityTypes":[{"metadata":{"id":"place","name":"Place","mergedContentTypeIds":["oldRegion"]}},{"metadata":{"id":"first","name":"Shared Name"}},{"metadata":{"id":"second","name":"Shared Name"}}]}""")!.AsObject();
        Assert.Equal("place", SchemaStructureDependencies.Resolve(schema, "oldRegion"));
        Assert.Equal("place", SchemaStructureDependencies.Resolve(schema, "Place"));
        Assert.Equal("first", SchemaStructureDependencies.Resolve(schema, "first"));
        Assert.Null(SchemaStructureDependencies.Resolve(schema, "Shared Name"));
        Assert.Null(SchemaStructureDependencies.Resolve(schema, "missing"));
    }

    [Fact]
    public async Task Discovers_bounded_content_and_relationship_jobs_without_manual_groups()
    {
        var model = new FakeModel("""{"plans":[{"id":"weapon","name":"Weapon","kind":"contentType","workingRuleIds":["weapon-stats","weapon-use"],"rationale":"Both rules describe individual weapons."},{"id":"weapon-uses-property","name":"Weapon Uses Property","kind":"relationship","workingRuleIds":["weapon-use"],"rationale":"The rule directly links the two concepts.","fromContentTypeId":"weapon","toContentTypeId":"weaponProperty"}]}""");
        var rules = new[]
        {
            Rule("weapon-stats", "Weapon Stats", "Weapons have attack value and scaling."),
            Rule("weapon-use", "Weapon Properties", "Weapons use weapon properties.")
        };
        var set = RuleSet(rules);

        var plans = await new SchemaStructureDiscoveryService(model).DiscoverAsync(set, JsonNode.Parse("""{"entityTypes":[],"valueTypes":[]}""")!.AsObject());

        Assert.Equal(2, plans.Count);
        var content = Assert.Single(plans, plan => plan.Kind == SchemaStructurePlanKind.ContentType);
        Assert.Equal(new[] { "weapon-stats", "weapon-use" }, content.WorkingRuleIds);
        var relationship = Assert.Single(plans, plan => plan.Kind == SchemaStructurePlanKind.Relationship);
        Assert.Equal("weapon", relationship.FromContentTypeId);
        Assert.Equal("weaponProperty", relationship.ToContentTypeId);
        Assert.Contains("existingSchema", model.Request!.Messages[1].Content);
    }

    [Fact]
    public async Task Retains_local_support_and_discards_outside_batch_rule_ids()
    {
        var model = new FakeModel("""{"plans":[{"id":"weapon","name":"Weapon","kind":"contentType","workingRuleIds":["weapon","other-rule"],"rationale":"Partially supported."}]}""");

        var plans = await new SchemaStructureDiscoveryService(model).DiscoverAsync(RuleSet([Rule("weapon", "Weapon", "A weapon.")]), null);

        var plan = Assert.Single(plans);
        Assert.Equal(new[] { "weapon" }, plan.WorkingRuleIds);
    }

    private static WorkingRuleSet RuleSet(IReadOnlyList<WorkingRule> rules) => new("working-rules", "project", "0.1", "Test", null, 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, rules, [], [], [], []);

    [Fact]
    public async Task Invalid_later_discovery_batch_keeps_earlier_plans_and_reports_failed_rules()
    {
        var failures = new List<string>();
        var plans = await new SchemaStructureDiscoveryService(new PartialModel()).DiscoverAsync(
            RuleSet(Enumerable.Range(1, 13).Select(index => Rule("r" + index, "Rule", "A game rule.")).ToArray()), null, failures: failures);
        Assert.Single(plans);
        Assert.Contains("r13", Assert.Single(failures));
    }

    private sealed class PartialModel : ILanguageModelClient
    {
        private int _calls;
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new LlmChatResponse(++_calls == 1 ? """{"plans":[{"id":"habitat","name":"Habitat","kind":"contentType","workingRuleIds":["r1"],"rationale":"A habitat."}]}""" : "{", "fake", null));
    }

    [Theory]
    [InlineData("{\"plans\":[{\"id\":\"bad\",\"name\":\"First\",\"name\":\"Second\",\"kind\":\"contentType\",\"workingRuleIds\":[\"r1\"]}]}")]
    [InlineData("{\"plans\":[],\"plans\":[]}")]
    [InlineData(null)]
    public async Task Duplicate_json_or_empty_reply_is_reported_and_later_batch_still_runs(string? invalid)
    {
        var failures = new List<string>();
        var client = new Replies(invalid, invalid, invalid, """{"plans":[{"id":"habitat","name":"Habitat","kind":"contentType","workingRuleIds":["r13"],"rationale":"A habitat."}]}""");
        var result = await new SchemaStructureDiscoveryService(client).DiscoverAsync(
            RuleSet(Enumerable.Range(1, 13).Select(index => Rule("r" + index, "Rule", "A game rule.")).ToArray()), null, failures: failures);
        Assert.Single(result);
        Assert.Equal(2, failures.Count);
        Assert.Equal(4, client.Calls);
    }

    [Fact]
    public async Task Complete_supported_overflow_is_kept_without_another_request()
    {
        var nodes = new JsonArray(Enumerable.Range(1, 8).Select(i => (JsonNode?)new JsonObject
        {
            ["id"] = "type" + i, ["name"] = "Type " + i, ["kind"] = "contentType",
            ["workingRuleIds"] = new JsonArray("r" + i), ["rationale"] = "Supported."
        }).ToArray());
        var client = new Replies(new JsonObject { ["plans"] = nodes }.ToJsonString());
        var result = await new SchemaStructureDiscoveryService(client).DiscoverAsync(
            RuleSet(Enumerable.Range(1, 8).Select(i => Rule("r" + i, "Type " + i, "A content type.")).ToArray()), null);
        Assert.Equal(8, result.Count);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task Broken_batch_retries_two_halves_and_keeps_successful_half()
    {
        var failures = new List<string>();
        var client = new Replies("{", """{"plans":[{"id":"habitat","name":"Habitat","kind":"contentType","workingRuleIds":["r1"],"rationale":"Supported."}]}""", "{");
        var result = await new SchemaStructureDiscoveryService(client).DiscoverAsync(
            RuleSet(Enumerable.Range(1, 12).Select(i => Rule("r" + i, "Rule", "A game rule.")).ToArray()), null, failures: failures);
        Assert.Single(result);
        Assert.Equal(3, client.Calls);
        var error = Assert.Single(failures);
        Assert.Contains("r7", error);
        Assert.DoesNotContain("r1,", error);
    }

    [Fact]
    public async Task Discovery_supplies_bounded_schema_and_constrained_local_rule_ids()
    {
        var schema = new JsonObject { ["entityTypes"] = new JsonArray(Enumerable.Range(1, 500).Select(i => (JsonNode?)new JsonObject
        { ["metadata"] = new JsonObject { ["id"] = "unrelatedLongDefinition" + i, ["name"] = "Other " + i }, ["properties"] = new JsonArray() }).ToArray()) };
        var client = new FakeModel("{\"plans\":[]}");
        await new SchemaStructureDiscoveryService(client).DiscoverAsync(RuleSet([Rule("r1", "Travel", "Movement speed.")]), schema);
        Assert.NotNull(client.Request!.ResponseSchema);
        Assert.Contains("r1", client.Request.ResponseSchema.ToJsonString());
        Assert.Contains("isPartial", client.Request.Messages[1].Content);
        Assert.Contains("absence is NOT evidence", client.Request.Messages[0].Content);
        Assert.True(client.Request.Messages[1].Content.Length < 7000);
    }

    [Fact]
    public async Task Same_named_relationships_with_different_endpoints_are_not_merged()
    {
        var client = new FakeModel("""{"plans":[{"id":"link1","name":"Belongs To","kind":"relationship","workingRuleIds":["r1"],"fromContentTypeId":"place","toContentTypeId":"region"},{"id":"link2","name":"Belongs To","kind":"relationship","workingRuleIds":["r2"],"fromContentTypeId":"person","toContentTypeId":"faction"},{"id":"link3","name":"Belongs To","kind":"relationship","workingRuleIds":["r3"],"fromContentTypeId":"place","toContentTypeId":"region"}]}""");
        var result = await new SchemaStructureDiscoveryService(client).DiscoverAsync(
            RuleSet(Enumerable.Range(1, 3).Select(i => Rule("r" + i, "Membership", "A directly supported membership.")).ToArray()), null);
        Assert.Equal(2, result.Count);
        Assert.Equal(new[] { "r1", "r3" }, Assert.Single(result, plan => plan.FromContentTypeId == "place").WorkingRuleIds);
        Assert.Equal(new[] { "r2" }, Assert.Single(result, plan => plan.FromContentTypeId == "person").WorkingRuleIds);
    }

    private sealed class Replies(params string?[] replies) : ILanguageModelClient
    {
        public int Calls { get; private set; }
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
        {
            var content = replies[Calls++];
            if (content is null) throw new LlmClientException("Ollama returned an empty assistant response.");
            return Task.FromResult(new LlmChatResponse(content, "fake", null));
        }
    }
    private static WorkingRule Rule(string id, string name, string text) => new(id, name, WorkingRuleKind.Definition, text, [], [], [], [], null, [], []);

    private sealed class FakeModel(string content) : ILanguageModelClient
    {
        public LlmChatRequest? Request { get; private set; }
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new LlmChatResponse(content, "test-model", null));
        }
    }
}
