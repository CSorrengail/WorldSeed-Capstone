using System.Text.Json.Nodes;
using WorldSeed.GameData;
using WorldSeed.LlmIntegration;

namespace WorldSeed.GameData.Tests;

public class ContentTypeSuggestionTests
{
    private static JsonObject Catalog() => JsonNode.Parse("""{"entityTypes":[{"metadata":{"id":"weapon","name":"Weapon"},"properties":[{"metadata":{"id":"damage","name":"Damage"},"valueType":{"kind":"primitive","name":"string"}}]},{"metadata":{"id":"greatsword","name":"Greatsword"}},{"metadata":{"id":"ancestry","name":"Ancestry"}},{"metadata":{"id":"lightfoot","name":"Lightfoot Halfling"}}]}""")!.AsObject();
    private const string Valid = """{"groups":[{"target":"t001","sources":["t002"],"familyName":"Weapons","reason":"Greatsword is a specific weapon."},{"target":"t003","sources":["t004"],"familyName":"Ancestries","reason":"Lightfoot Halfling is an ancestry variant."}]}""";

    [Fact]
    public async Task Semantic_review_maps_short_ids_to_real_types_and_never_changes_schema()
    {
        var schema = Catalog();
        var before = schema.ToJsonString();
        var model = new SequenceModel(Valid);
        var suggestions = await new ContentTypeConsolidationSuggestionService(model).SuggestAsync(schema);
        Assert.Equal("weapon", suggestions[0].Group.TargetTypeId);
        Assert.Equal(["greatsword"], suggestions[0].Group.SourceTypeIds);
        Assert.Equal(["lightfoot"], suggestions[1].Group.SourceTypeIds);
        Assert.Equal(before, schema.ToJsonString());
        Assert.Single(model.Requests);
        Assert.Contains("by MEANING", model.Requests[0].Messages[0].Content);
        Assert.Contains("Damage", model.Requests[0].Messages[1].Content);
        Assert.NotNull(model.Requests[0].ResponseSchema);
    }

    [Fact]
    public async Task Selected_designer_groups_are_excluded_from_review_and_not_reassigned()
    {
        var model = new SequenceModel("""{"groups":[{"target":"t001","sources":["t002"],"familyName":"Ancestries","reason":"A variant belongs with ancestries."}]}""");
        var groups = await new ContentTypeConsolidationSuggestionService(model).SuggestAsync(Catalog(), [new("weapon", ["greatsword"])]);
        Assert.Equal("ancestry", Assert.Single(groups).Group.TargetTypeId);
        Assert.DoesNotContain("Greatsword", model.Requests[0].Messages[1].Content);
        var unused = new SequenceModel();
        Assert.Empty(await new ContentTypeConsolidationSuggestionService(unused).SuggestAsync(Catalog(), [new("weapon", ["greatsword", "ancestry", "lightfoot"])]));
        Assert.Empty(unused.Requests);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"groups":[{"target":"invented","sources":["t002"],"familyName":"Weapons","reason":"Related."}]}""")]
    [InlineData("""{"groups":[{"target":"t001","sources":["t001"],"familyName":"Weapons","reason":"Related."}]}""")]
    public async Task Invalid_output_gets_one_bounded_correction(string invalid)
    {
        var model = new SequenceModel(invalid, Valid);
        var groups = await new ContentTypeConsolidationSuggestionService(model).SuggestAsync(Catalog());
        Assert.Equal(2, groups.Count);
        Assert.Equal(2, model.Requests.Count);
        Assert.Contains("Complete Corrected JSON", model.Requests[1].Messages.Last().Content);
    }

    [Theory]
    [InlineData("""{"groups":[{"target":"t001","sources":["t002"],"familyName":"Weapons","reason":"Related."},{"target":"t003","sources":["t002"],"familyName":"Other","reason":"Related."}]}""")]
    [InlineData("""{"groups":[{"target":"t001","sources":["t002"],"familyName":"Weapons","reason":"Related."},{"target":"t003","sources":["t004"],"familyName":"weapons","reason":"Related."}]}""")]
    public async Task Repeated_overlap_or_duplicate_family_fails_with_copyable_raw_diagnostics(string invalid)
    {
        var model = new SequenceModel(invalid, invalid);
        var error = await Assert.ThrowsAsync<ContentTypeSuggestionException>(() => new ContentTypeConsolidationSuggestionService(model).SuggestAsync(Catalog()));
        Assert.Equal(invalid, error.RawOutput);
        Assert.Equal(2, model.Requests.Count);
    }

    [Fact]
    public async Task Large_catalog_keeps_all_names_within_budget_by_reducing_summaries()
    {
        var types = new JsonArray(Enumerable.Range(1, 197).Select(index => (JsonNode?)new JsonObject
        {
            ["metadata"] = new JsonObject { ["id"] = "type-" + index, ["name"] = "Example Content " + index, ["description"] = new string('x', 500) },
            ["properties"] = new JsonArray(new JsonObject { ["metadata"] = new JsonObject { ["id"] = "field", ["name"] = new string('y', 80) }, ["valueType"] = new JsonObject { ["kind"] = "primitive", ["name"] = "string" } })
        }).ToArray());
        var model = new SequenceModel("""{"groups":[]}""");
        await new ContentTypeConsolidationSuggestionService(model).SuggestAsync(new JsonObject { ["entityTypes"] = types });
        var input = model.Requests[0].Messages[1].Content;
        Assert.True(input.Length <= ContentTypeConsolidationSuggestionService.MaximumInputCharacters);
        Assert.Equal(197, JsonNode.Parse(input)!["types"]!.AsArray().Count);
    }

    private sealed class SequenceModel(params string[] responses) : ILanguageModelClient
    {
        public List<LlmChatRequest> Requests { get; } = [];
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(new LlmChatResponse(responses[Requests.Count - 1], "test", null));
        }
    }
}
