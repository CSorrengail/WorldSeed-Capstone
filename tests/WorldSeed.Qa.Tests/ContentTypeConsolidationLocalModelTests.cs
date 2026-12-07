using System.Text.Json;
using System.Text.Json.Nodes;
using WorldSeed.GameData;
using WorldSeed.LlmIntegration;

namespace WorldSeed.Qa.Tests;

public class ContentTypeConsolidationLocalModelTests
{
    [Fact]
    [Trait("Category", "LocalModel")]
    public async Task Installed_local_model_groups_specific_examples_with_existing_families()
    {
        var modelName = Environment.GetEnvironmentVariable("WORLDSEED_CONSOLIDATION_LIVE_MODEL");
        if (string.IsNullOrWhiteSpace(modelName)) Assert.Skip("Opt In With WORLDSEED_CONSOLIDATION_LIVE_MODEL; Never Download Or Run A Model Implicitly.");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        var maximumRequests = int.TryParse(Environment.GetEnvironmentVariable("WORLDSEED_CONSOLIDATION_LIVE_REQUEST_CAP"), out var cap) ? Math.Clamp(cap, 1, 4) : 4;
        var model = new CountingModel(new OllamaChatClient(http,
            OllamaDefaults.CreateProfile("qa-local", "QA Local", modelName!) with { ContextWindowTokens = 16384 }), maximumRequests);
        var schema = new JsonObject { ["entityTypes"] = new JsonArray(new[]
        {
            ("weapon", "Weapon"), ("greatsword", "Greatsword"), ("longbow", "Longbow"), ("dagger", "Dagger"), ("staff", "Quarterstaff"),
            ("race", "Race"), ("lightfoot", "Lightfoot Halfling"), ("dragonborn", "Dragonborn Ancestry"), ("dwarf", "Dwarf"), ("human", "Human"),
            ("background", "Background"), ("acolyte", "Acolyte"), ("sage", "Sage"), ("soldier", "Soldier"),
            ("location", "Location"), ("tavern", "Tavern"), ("forest", "Forest"), ("market", "Marketplace")
        }.Select(type => (JsonNode?)new JsonObject { ["metadata"] = new JsonObject { ["id"] = type.Item1, ["name"] = type.Item2 }, ["properties"] = new JsonArray() }).ToArray()) };
        var result = await new ContentTypeConsolidationSuggestionService(model).ReviewAsync(schema, cancellationToken: TestContext.Current.CancellationToken);
        var suggestions = result.Suggestions;
        var directory = Environment.GetEnvironmentVariable("WORLDSEED_CONSOLIDATION_LIVE_EVIDENCE");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, "suggestions.json"), JsonSerializer.Serialize(new { modelName, calls = model.Calls, reviewed = result.Session.ReviewedTypeCount, total = result.Session.TotalTypeCount,
                warnings = result.Warnings, suggestions, requests = model.Stages, raw = model.Raw }, new JsonSerializerOptions { WriteIndented = true }), TestContext.Current.CancellationToken);
        }
        Assert.Contains(suggestions, suggestion => suggestion.Group.TargetTypeId == "weapon" && suggestion.Group.SourceTypeIds.Contains("greatsword"));
        Assert.Contains(suggestions, suggestion => suggestion.Group.TargetTypeId == "race" && suggestion.Group.SourceTypeIds.Contains("lightfoot"));
        Assert.Contains(suggestions, suggestion => suggestion.Group.TargetTypeId == "race" && suggestion.Group.SourceTypeIds.Contains("dragonborn"));
        Assert.Equal("Weapon", Assert.Single(suggestions, suggestion => suggestion.Group.TargetTypeId == "weapon").Group.TargetName);
        Assert.Equal("Race", Assert.Single(suggestions, suggestion => suggestion.Group.TargetTypeId == "race").Group.TargetName);
        Assert.True(result.Session.IsComplete);
        Assert.Equal(18, result.Session.ReviewedTypeCount);
        var assigned = suggestions.SelectMany(suggestion => suggestion.Group.SourceTypeIds.Append(suggestion.Group.TargetTypeId)).ToArray();
        Assert.Equal(assigned.Length, assigned.Distinct().Count());
        Assert.InRange(model.Calls, 1, maximumRequests);
    }

    private sealed class CountingModel(ILanguageModelClient inner, int maximumRequests) : ILanguageModelClient
    {
        public int Calls;
        public List<string> Raw { get; } = [];
        public List<string> Stages { get; } = [];
        public async Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken token = default)
        {
            if (Calls >= maximumRequests) throw new LlmClientException("The Local Smoke Check Request Cap Was Reached.");
            Calls++;
            Stages.Add(request.ResponseSchema?["properties"]?["families"] is null ? "Classification" : "Family Plan");
            var response = await inner.CompleteAsync(request, token);
            Raw.Add(response.Content);
            return response;
        }
    }
}
