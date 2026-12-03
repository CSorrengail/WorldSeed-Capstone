using System.Text.Json.Nodes;
using WorldSeed.Content;
using WorldSeed.LlmIntegration;
using WorldSeed.WorkingRules;

namespace WorldSeed.Content.Tests;

public class ContentGenerationContractTests
{
    private static JsonObject Schema() => JsonNode.Parse("""
        {"id":"game","version":"1","entityTypes":[{"metadata":{"id":"tool"},"fragmentIds":["base"],"properties":[
        {"metadata":{"id":"cost"},"valueType":{"kind":"primitive","name":"decimal"},"required":true},
        {"metadata":{"id":"category"},"valueType":{"kind":"definedValueType","valueTypeId":"category"}},
        {"metadata":{"id":"details"},"valueType":{"kind":"definedValueType","valueTypeId":"details"},"nullable":true}]}],
        "schemaFragments":[{"metadata":{"id":"base"},"properties":[{"metadata":{"id":"weight"},"valueType":{"kind":"primitive","name":"integer"},"required":true}]}],
        "valueTypes":[{"metadata":{"id":"category"},"kind":"enumeration","entries":[{"id":"ordinary"},{"id":"rare"}]},
        {"metadata":{"id":"details"},"kind":"record","properties":[{"metadata":{"id":"notes"},"valueType":{"kind":"collection","itemType":{"kind":"primitive","name":"string"}},"required":true}]}]}
        """)!.AsObject();

    private static ContentProposalGenerationRequest Request() => new("project", "tool", Schema(),
        [new WorkingRule("r1", "Tools", WorkingRuleKind.Rule, "Tools have cost and weight.", [], [], [], [], null, [], [])], "Create an ordinary tool.");

    [Fact]
    public void Output_grammar_declares_exact_fields_fragments_enums_and_nested_records()
    {
        var grammar = ContentGenerationResponseSchema.Create("tool", [], Schema());
        var values = grammar["properties"]!["candidate"]!["properties"]!["values"]!;
        Assert.False(values["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(["weight", "cost"], values["required"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal("number", values["properties"]!["cost"]!["type"]!.GetValue<string>());
        Assert.Null(values["properties"]!["weaponCost"]);
        Assert.Contains("ordinary", grammar["$defs"]!.ToJsonString());
        Assert.Contains("\"notes\"", grammar["$defs"]!.ToJsonString());
        Assert.NotNull(values["properties"]!["details"]!["anyOf"]);
    }

    [Fact]
    public async Task Corrects_schema_mismatches_once_using_actual_validation_findings()
    {
        var model = new SequenceModel(
            """{"candidate":{"id":"tool1","entityTypeId":"tool","values":{"weaponCost":50,"weight":8}},"schemaGaps":[]}""",
            """{"candidate":{"id":"tool1","entityTypeId":"tool","values":{"cost":50,"weight":8}},"schemaGaps":[]}""");
        var result = await new ContentProposalGenerationService(model).GenerateAsync(Request());
        Assert.Equal(2, model.Requests.Count);
        Assert.Equal(50, result.Candidate["values"]!["cost"]!.GetValue<int>());
        var repair = model.Requests[1].Messages.Last().Content;
        Assert.Contains("Missing required property 'cost'", repair);
        Assert.Contains("Unknown property 'weaponCost'", repair);
        Assert.Contains("schemaGaps", repair);
        Assert.NotNull(model.Requests[0].ResponseSchema!["properties"]!["candidate"]!["properties"]!["values"]!["properties"]!["weight"]);
    }

    [Fact]
    public async Task Does_not_retry_valid_content_or_mutate_the_active_schema()
    {
        var request = Request();
        var before = request.ActiveSchema.ToJsonString();
        var model = new SequenceModel("""{"candidate":{"id":"tool1","entityTypeId":"tool","values":{"cost":50,"weight":8}},"schemaGaps":[]}""");
        await new ContentProposalGenerationService(model).GenerateAsync(request);
        Assert.Single(model.Requests);
        Assert.Equal(before, request.ActiveSchema.ToJsonString());
    }

    [Fact]
    public async Task Bounds_failed_repairs_and_keeps_final_candidate_available_for_review()
    {
        const string invalid = """{"candidate":{"id":"tool1","entityTypeId":"tool","values":{"weaponCost":50}},"schemaGaps":[]}""";
        var model = new SequenceModel(invalid, invalid);
        var result = await new ContentProposalGenerationService(model).GenerateAsync(Request());
        Assert.Equal(2, model.Requests.Count);
        Assert.NotNull(result.Candidate["values"]!["weaponCost"]);
        Assert.Null(result.Candidate["values"]!["cost"]);
    }

    [Fact]
    public async Task Repairs_malformed_output_once()
    {
        var model = new SequenceModel("incomplete", """{"candidate":{"id":"tool1","entityTypeId":"tool","values":{"cost":50,"weight":8}},"schemaGaps":[]}""");
        await new ContentProposalGenerationService(model).GenerateAsync(Request());
        Assert.Equal(2, model.Requests.Count);
    }

    private sealed class SequenceModel(params string[] responses) : ILanguageModelClient
    {
        internal List<LlmChatRequest> Requests { get; } = [];
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new LlmChatResponse(responses[Requests.Count - 1], "test", null));
        }
    }
}
