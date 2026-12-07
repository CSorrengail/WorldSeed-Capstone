using System.Text.Json.Nodes;
using WorldSeed.GameData;
using WorldSeed.LlmIntegration;

namespace WorldSeed.GameData.Tests;

public class ContentTypeSuggestionTests
{
    [Fact]
    public async Task Named_ancestry_variants_can_join_existing_family_without_renaming_it()
    {
        var schema = new JsonObject { ["entityTypes"] = new JsonArray(new[] { ("race", "Race"), ("lightfoot", "Lightfoot Halfling"),
            ("dragonborn", "Dragonborn Ancestry"), ("travel", "Travel Pace") }.Select(type => (JsonNode?)new JsonObject
            { ["metadata"] = new JsonObject { ["id"] = type.Item1, ["name"] = type.Item2 }, ["properties"] = new JsonArray() }).ToArray()) };
        var model = new Scripted((request, index) => index == 0
            ? """{"families":[{"target":"t001","targetIsExample":false,"familyName":"Races","examples":["t002"],"reason":"Playable ancestry options."}]}"""
            : """{"assignments":{"t003":"f001","t004":"separate"}}""");
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(schema);
        var suggestion = Assert.Single(result.Suggestions);
        Assert.Equal("Race", suggestion.Group.TargetName);
        Assert.Equal(new[] { "lightfoot", "dragonborn" }, suggestion.Group.SourceTypeIds);
        Assert.DoesNotContain("travel", suggestion.Group.SourceTypeIds);
        Assert.Contains("Different subtype fields", model.Requests[1].Messages[0].Content);
        Assert.True(result.Session.IsComplete);
    }

    [Fact]
    public async Task Explicit_named_example_target_can_still_propose_a_new_generic_family_label()
    {
        var model = new Scripted((_, _) => """{"families":[{"target":"t001","targetIsExample":true,"familyName":"Shared Stories","examples":["t002"],"reason":"Two named examples of the same narrative content."}]}""");
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(2));
        Assert.Equal("Shared Stories", Assert.Single(result.Suggestions).Group.TargetName);
    }

    private const string Plan = """{"families":[{"target":"t001","examples":["t002"],"familyName":"Examples","reason":"Reusable example entries with a shared purpose."}]}""";
    private static JsonObject Catalog(int count) => new() { ["entityTypes"] = new JsonArray(Enumerable.Range(1, count).Select(index => (JsonNode?)new JsonObject
    { ["metadata"] = new JsonObject { ["id"] = "type-" + index, ["name"] = "Example Content " + index, ["description"] = new string('x', 500) },
      ["properties"] = new JsonArray(new JsonObject { ["metadata"] = new JsonObject { ["id"] = "field", ["name"] = "Field" }, ["valueType"] = new JsonObject { ["kind"] = "primitive", ["name"] = "string" } }) }).ToArray()) };
    private static string[] Requested(LlmChatRequest request) => JsonNode.Parse(request.Messages[1].Content)!["types"]!.AsArray().Select(row => row![0]!.GetValue<string>()).ToArray();
    private static string Assign(LlmChatRequest request, string family = "f001") => new JsonObject { ["assignments"] = new JsonObject(Requested(request).Select(id => KeyValuePair.Create<string, JsonNode?>(id, JsonValue.Create(family)))) }.ToJsonString();

    [Fact]
    public async Task Large_catalog_is_classified_in_small_disjoint_batches_and_never_mutated()
    {
        var catalog = Catalog(126);
        var before = catalog.ToJsonString();
        var model = new Scripted((request, index) => index == 0 ? Plan : Assign(request));
        var progress = new List<int>();
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(catalog, progress: update => progress.Add(update.Session.ReviewedTypeCount));
        Assert.True(result.Session.IsComplete);
        Assert.Equal(126, result.Session.ReviewedTypeCount);
        Assert.Equal(125, Assert.Single(result.Suggestions).Group.SourceTypeIds.Count);
        var batches = model.Requests.Skip(1).Select(Requested).ToArray();
        Assert.All(batches, batch => Assert.InRange(batch.Length, 1, ContentTypeConsolidationSuggestionService.ClassificationBatchSize));
        Assert.Equal(124, batches.SelectMany(batch => batch).Distinct().Count());
        Assert.Equal(124, batches.Sum(batch => batch.Length));
        Assert.All(model.Requests, request => Assert.True(request.Messages[1].Content.Length <= ContentTypeConsolidationSuggestionService.MaximumInputCharacters));
        Assert.Equal(progress.OrderBy(value => value), progress);
        Assert.Equal(before, catalog.ToJsonString());
    }

    [Fact]
    public async Task Duplicate_unknown_and_missing_assignments_do_not_erase_good_rows_or_other_batches()
    {
        var model = new Scripted((request, index) => index switch
        {
            0 => Plan,
            1 => """{"assignments":{"t003":"f001","t004":"f001","t004":"separate","t005":"invented"}}""",
            2 => """{"assignments":{}}""",
            _ => Assign(request)
        });
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(30));
        Assert.Equal(19, result.Session.ReviewedTypeCount);
        Assert.False(result.Session.IsComplete);
        Assert.Contains("type-3", result.Suggestions[0].Group.SourceTypeIds);
        Assert.DoesNotContain("type-4", result.Suggestions[0].Group.SourceTypeIds);
        Assert.Contains("type-30", result.Suggestions[0].Group.SourceTypeIds);
        Assert.DoesNotContain("t003", Requested(model.Requests[2]));
        Assert.Equal(11, Requested(model.Requests[2]).Length);
        Assert.NotEmpty(result.Warnings);
        var resumeModel = new Scripted((request, _) => Assign(request));
        var resumed = await new ContentTypeConsolidationSuggestionService(resumeModel).ReviewAsync(Catalog(30), session: result.Session);
        Assert.True(resumed.Session.IsComplete);
        Assert.Single(resumeModel.Requests);
        Assert.Equal(11, Requested(resumeModel.Requests[0]).Length);
        Assert.Empty(resumed.Warnings);
        Assert.Empty(resumed.LastErrorOutput);
    }

    [Fact]
    public async Task Stop_keeps_completed_results_and_resume_does_not_repeat_the_plan_or_completed_types()
    {
        using var stop = new CancellationTokenSource();
        var model = new Scripted((request, index) => index == 0 ? Plan : Assign(request));
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(30), progress: update =>
        { if (update.Stage == "Batch Complete") stop.Cancel(); }, cancellationToken: stop.Token);
        Assert.True(result.WasStopped);
        Assert.Equal(14, result.Session.ReviewedTypeCount);
        Assert.Equal(13, result.Suggestions[0].Group.SourceTypeIds.Count);
        var resumedModel = new Scripted((request, _) => Assign(request));
        var resumed = await new ContentTypeConsolidationSuggestionService(resumedModel).ReviewAsync(Catalog(30), session: result.Session);
        Assert.True(resumed.Session.IsComplete);
        Assert.Equal(2, resumedModel.Requests.Count);
        Assert.DoesNotContain("t003", resumedModel.Requests.SelectMany(Requested));
    }

    [Fact]
    public async Task Resume_restarts_if_the_schema_or_reservations_changed()
    {
        using var stop = new CancellationTokenSource();
        var first = await new ContentTypeConsolidationSuggestionService(new Scripted((request, index) => index == 0 ? Plan : Assign(request))).ReviewAsync(Catalog(30), progress: update =>
        { if (update.Stage == "Batch Complete") stop.Cancel(); }, cancellationToken: stop.Token);
        var changed = Catalog(30);
        changed["entityTypes"]![0]!["metadata"]!["name"] = "Changed";
        var model = new Scripted((request, index) => index == 0 ? Plan : Assign(request));
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(changed, session: first.Session);
        Assert.NotSame(first.Session, result.Session);
        Assert.NotNull(model.Requests[0].ResponseSchema!["properties"]!["families"]);
        var reserved = new ContentTypeMergeGroup[] { new("type-1", ["type-2"]) };
        var nextModel = new Scripted((request, index) => index == 0 ? Plan : Assign(request));
        var next = await new ContentTypeConsolidationSuggestionService(nextModel).ReviewAsync(Catalog(30), reserved, first.Session);
        Assert.Equal(28, next.Session.TotalTypeCount);
        Assert.Equal("type-3", next.Suggestions[0].Group.TargetTypeId);
    }

    [Fact]
    public async Task Good_families_survive_ambiguous_anchors_and_new_universal_buckets_are_not_invented()
    {
        const string plan = """{"families":[{"target":"t001","examples":["t002"],"familyName":"A","reason":"Specific A entries."},{"target":"t003","examples":["t002"],"familyName":"B","reason":"Specific B entries."},{"target":"t005","examples":["t006"],"familyName":"Specific Entries","reason":"One precise entry kind."},{"target":"t007","examples":["t008"],"familyName":"Game Object","reason":"Everything in the game."}]}""";
        var model = new Scripted((request, index) => index == 0 ? plan : Assign(request, "separate"));
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(8));
        var group = Assert.Single(result.Suggestions);
        Assert.Equal("type-5", group.Group.TargetTypeId);
        Assert.Equal(["type-6"], group.Group.SourceTypeIds);
        Assert.True(result.Session.IsComplete);
        Assert.Contains(result.Warnings, warning => warning.Contains("Ambiguous"));
        Assert.Contains(result.Warnings, warning => warning.Contains("Catch-All"));
    }

    [Fact]
    public async Task Explicit_separate_choices_are_reviewed_without_creating_an_unrelated_family()
    {
        var model = new Scripted((request, index) => index == 0 ? Plan : Assign(request, "separate"));
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(10));
        Assert.True(result.Session.IsComplete);
        Assert.Equal(["type-2"], Assert.Single(result.Suggestions).Group.SourceTypeIds);
        Assert.Equal(10, result.Session.ReviewedTypeCount);
    }

    [Fact]
    public async Task Bad_family_plan_has_one_retry_and_preserves_copyable_diagnostics_without_running_batches()
    {
        const string invalid = """{"groups":[{"target":"t001","sources":["t002"],"familyName":"Game Object","reason":"Everything."}]}""";
        var model = new Scripted((_, _) => invalid);
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(126));
        Assert.Equal(2, model.Requests.Count);
        Assert.Equal(0, result.Session.ReviewedTypeCount);
        Assert.Empty(result.Suggestions);
        Assert.Equal(invalid, result.LastErrorOutput);
        Assert.NotEmpty(result.Warnings);
        Assert.False(result.Session.IsComplete);
    }

    [Fact]
    public async Task Repeatedly_bad_batches_stop_without_burning_through_the_whole_catalog()
    {
        var model = new Scripted((_, index) => index == 0 ? Plan : "not-json");
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(Catalog(126));
        Assert.Equal(7, model.Requests.Count); // One plan + three batches, each with one correction.
        Assert.False(result.Session.IsComplete);
        Assert.Equal(2, result.Session.ReviewedTypeCount);
        Assert.Single(result.Suggestions);
    }

    private sealed class Scripted(Func<LlmChatRequest, int, string> response) : ILanguageModelClient
    {
        public List<LlmChatRequest> Requests { get; } = [];
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            var index = Requests.Count;
            Requests.Add(request);
            return Task.FromResult(new LlmChatResponse(response(request, index), "test", null));
        }
    }
}
