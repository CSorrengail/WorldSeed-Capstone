using System.Text.Json.Nodes;
using WorldSeed.GameData;
using WorldSeed.SchemaTranslation;
using WorldSeed.SchemaValidation;
using WorldSeed.WorkingRules;

namespace WorldSeed.GameData.Tests;

public class ContentTypeConsolidationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-06T12:00:00Z");
    private static readonly ContentTypeMergeGroup[] Groups = [new("location", ["remoteLocation", "locationWeather"])];

    [Fact]
    public void Consolidation_migrates_entries_references_and_accounting_without_losing_values_or_history()
    {
        var f = Fixture();
        var beforeSchema = f.Active.SchemaJson;
        var beforeData = f.Data.DataJson;
        var result = ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules, Groups, Now);
        Assert.Equal(4, result.Preview.PreviousTypeCount);
        Assert.Equal(2, result.Preview.ResultTypeCount);
        Assert.Equal(3, result.Preview.MigratedEntryCount);
        Assert.True(GameDataService.Validate(result.ActiveSchema, result.GameData).IsValid);
        var schema = JsonNode.Parse(result.ActiveSchema.SchemaJson)!;
        Assert.Equal("location", schema["relationships"]![0]!["from"]!["entityTypeId"]!.GetValue<string>());
        var person = schema["entityTypes"]!.AsArray().OfType<JsonObject>().Single(type => type["metadata"]!["id"]!.GetValue<string>() == "person");
        Assert.Equal("location", person["properties"]![0]!["valueType"]!["allowedEntityTypeIds"]![0]!.GetValue<string>());
        var root = JsonNode.Parse(result.GameData.DataJson)!;
        var place = root["entityInstances"]![1]!;
        Assert.Equal("location", place["entityTypeId"]!.GetValue<string>());
        Assert.Equal(5, place["values"]!["distance"]!.GetValue<int>());
        Assert.Equal("remoteLocation", place["values"]!["location-original-type"]!.GetValue<string>());
        Assert.Equal("remote", root["entityInstances"]![3]!["values"]!["home"]!.GetValue<string>());
        Assert.Equal(beforeSchema, f.Active.SchemaJson);
        Assert.Equal(beforeData, f.Data.DataJson);
        Assert.Equal(beforeData, result.Transition.PreviousGameDataJson);
        Assert.NotNull(result.Transition.Consolidation);
        Assert.Equal(result.Preview.Fingerprint, result.Transition.Consolidation.PreviewFingerprint);
        Assert.Contains(result.Transition.Consolidation.PreviousDefinitionSources!, source => source.DefinitionId == "remoteLocation");
        Assert.Contains(result.Transition.Consolidation.FieldMappings!, mapping => mapping.SourceTypeId == "remoteLocation" && mapping.SourcePropertyId == "distance" && mapping.TargetTypeId == "location");
        Assert.Contains("location", result.Proposal.DefinitionSources.Select(source => source.DefinitionId));
        Assert.DoesNotContain("remoteLocation", result.Proposal.DefinitionSources.Select(source => source.DefinitionId));
        Assert.Equal(2, result.Proposal.RuleAssessments!.Count);
        Assert.Single(SchemaRuleAccounting.CurrentAssessments(result.Proposal, f.Rules));
        Assert.Equal("The world has places, routes and people.", Assert.Single(f.Rules.Rules).AuthoritativeText);
    }

    [Fact]
    public void Variant_specific_requirements_become_optional_but_common_required_fields_remain_required()
    {
        var f = Fixture();
        var result = ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules, Groups, Now);
        var properties = JsonNode.Parse(result.Proposal.SchemaJson)!["entityTypes"]![0]!["properties"]!.AsArray().OfType<JsonObject>()
            .ToDictionary(field => field["metadata"]!["id"]!.GetValue<string>());
        Assert.True(properties["label"]["required"]!.GetValue<bool>());
        Assert.False(properties["cost"]["required"]!.GetValue<bool>());
        Assert.False(properties["distance"]["required"]!.GetValue<bool>());
        Assert.Contains(result.Preview.Changes, message => message.Contains("Become Optional"));
    }

    [Fact]
    public void Suggestions_are_generic_nonmutating_and_never_claim_to_infer_semantics()
    {
        var schema = JsonNode.Parse(Fixture().Active.SchemaJson)!.AsObject();
        var before = schema.ToJsonString();
        var suggestion = Assert.Single(ContentTypeConsolidationService.Suggest(schema));
        Assert.Equal("location", suggestion.TargetTypeId);
        Assert.Equal(2, suggestion.SourceTypeIds.Count);
        Assert.Equal(before, schema.ToJsonString());
    }

    [Fact]
    public void Overlaps_pending_schema_changes_and_stale_rules_are_refused()
    {
        var f = Fixture();
        Assert.Throws<GameDataFormatException>(() => ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules,
            [Groups[0], new("person", ["remoteLocation"])], Now));
        Assert.Throws<GameDataFormatException>(() => ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules with { Revision = 2 }, Groups, Now));
        Assert.Throws<GameDataFormatException>(() => ContentTypeConsolidationService.Prepare(f.Proposal with { SchemaJson = f.Proposal.SchemaJson.Replace("World", "Changed World") }, f.Active, f.Data, f.Rules, Groups, Now));
    }

    [Fact]
    public void Conflicting_fields_keep_their_contract_values_and_scoped_rule_targets_under_distinct_names()
    {
        var f = Fixture();
        var schema = JsonNode.Parse(f.Active.SchemaJson)!.AsObject();
        schema["entityTypes"]![1]!["properties"]![0]!["valueType"]!["name"] = "integer";
        schema["rules"] = JsonNode.Parse("""[{"metadata":{"id":"label-check","name":"Label Check"},"targets":[{"definitionIds":["remoteLocation"],"propertyIds":["label"]}]}]""");
        var active = f.Active with { SchemaJson = schema.ToJsonString() };
        var root = JsonNode.Parse(f.Data.DataJson)!.AsObject();
        root["entityInstances"]![1]!["values"]!["label"] = 7;
        var result = ContentTypeConsolidationService.Prepare(f.Proposal with { SchemaJson = active.SchemaJson }, active,
            f.Data with { DataJson = root.ToJsonString() }, f.Rules, Groups, Now);
        Assert.True(GameDataService.Validate(result.ActiveSchema, result.GameData).IsValid);
        var migrated = JsonNode.Parse(result.GameData.DataJson)!;
        Assert.Equal("Town", migrated["entityInstances"]![0]!["values"]!["label"]!.GetValue<string>());
        Assert.Equal(7, migrated["entityInstances"]![1]!["values"]!["remoteLocation.label"]!.GetValue<int>());
        Assert.Null(migrated["entityInstances"]![1]!["values"]!["label"]);
        var updated = JsonNode.Parse(result.ActiveSchema.SchemaJson)!;
        Assert.Equal("location", updated["rules"]![0]!["targets"]![0]!["definitionIds"]![0]!.GetValue<string>());
        Assert.Equal("remoteLocation.label", updated["rules"]![0]!["targets"]![0]!["propertyIds"]![0]!.GetValue<string>());
        Assert.Contains(result.Preview.Changes, change => change.Contains("Separate Field"));
        Assert.Contains(result.Transition.Consolidation!.FieldMappings!, mapping => mapping.SourceTypeId == "remoteLocation" && mapping.SourcePropertyId == "label" && mapping.TargetPropertyId == "remoteLocation.label");
    }

    [Fact]
    public void Designer_can_name_a_shared_family_without_changing_its_stable_id_or_original_variant_labels()
    {
        var f = Fixture();
        var result = ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules,
            [Groups[0] with { TargetName = "Places" }], Now);
        var schema = JsonNode.Parse(result.ActiveSchema.SchemaJson)!;
        Assert.Equal("location", schema["entityTypes"]![0]!["metadata"]!["id"]!.GetValue<string>());
        Assert.Equal("Places", schema["entityTypes"]![0]!["metadata"]!["name"]!.GetValue<string>());
        Assert.Equal("Location", schema["valueTypes"]![0]!["entries"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public void Retired_type_cannot_be_recreated_and_inputs_need_unique_entry_ids()
    {
        var f = Fixture();
        var result = ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules, Groups, Now);
        var schema = JsonNode.Parse(result.Proposal.SchemaJson)!.AsObject();
        schema["entityTypes"]!.AsArray().Add(JsonNode.Parse(f.Active.SchemaJson)!["entityTypes"]![1]!.DeepClone());
        Assert.Contains(new GameSchemaValidator().Validate(schema).Issues, issue => issue.Message.Contains("was consolidated"));
        var data = JsonNode.Parse(f.Data.DataJson)!.AsObject();
        data["entityInstances"]!.AsArray().Add(data["entityInstances"]![0]!.DeepClone());
        Assert.Throws<GameDataFormatException>(() => ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data with { DataJson = data.ToJsonString() }, f.Rules, Groups, Now));
    }

    [Fact]
    public async Task Apply_requires_the_same_preview_and_recovers_failed_writes()
    {
        var f = Fixture();
        var preview = ContentTypeConsolidationService.Prepare(f.Proposal, f.Active, f.Data, f.Rules, Groups, Now).Preview;
        var store = new Stores(f.Proposal, f.Active, f.Data);
        await Assert.ThrowsAsync<GameDataFormatException>(() => ContentTypeConsolidationService.ApplyAsync(f.Proposal, f.Active, f.Data with { UpdatedAt = Now.AddMinutes(1) }, f.Rules,
            new(Groups, preview.Fingerprint), store, store, store, store, Now));
        Assert.Equal(0, store.WriteCount);
        store.FailNextDataWrite = true;
        await Assert.ThrowsAsync<IOException>(() => ContentTypeConsolidationService.ApplyAsync(f.Proposal, f.Active, f.Data, f.Rules,
            new(Groups, preview.Fingerprint), store, store, store, store, Now));
        Assert.Equal(f.Proposal, store.Proposal);
        Assert.Equal(f.Active, store.Active);
        Assert.Equal(f.Data, store.Data);
        Assert.Empty(store.Transitions);
        var applied = await ContentTypeConsolidationService.ApplyAsync(f.Proposal, f.Active, f.Data, f.Rules,
            new(Groups, preview.Fingerprint), store, store, store, store, Now);
        Assert.Equal(2, store.Active.Revision);
        Assert.Equal(applied.Proposal, store.Proposal);
        Assert.Single(store.Transitions);
    }

    private static (ProjectSchemaProposal Proposal, ActiveGameSchema Active, ProjectGameData Data, WorkingRuleSet Rules) Fixture()
    {
        const string schema = """
        {"id":"world","name":"World","version":"1","entityTypes":[
        {"metadata":{"id":"location","name":"Location"},"properties":[{"metadata":{"id":"label","name":"Label"},"valueType":{"kind":"primitive","name":"string"},"required":true},{"metadata":{"id":"cost","name":"Cost"},"valueType":{"kind":"primitive","name":"integer"},"required":true}]},
        {"metadata":{"id":"remoteLocation","name":"Remote Location"},"properties":[{"metadata":{"id":"label","name":"Label"},"valueType":{"kind":"primitive","name":"string"},"required":true},{"metadata":{"id":"distance","name":"Distance"},"valueType":{"kind":"primitive","name":"integer"},"required":true}]},
        {"metadata":{"id":"locationWeather","name":"Location Weather"},"properties":[{"metadata":{"id":"label","name":"Label"},"valueType":{"kind":"primitive","name":"string"},"required":true}]},
        {"metadata":{"id":"person","name":"Person"},"properties":[{"metadata":{"id":"home","name":"Home"},"valueType":{"kind":"reference","allowedEntityTypeIds":["remoteLocation"]},"required":true}]}],
        "relationships":[{"metadata":{"id":"road","name":"Road"},"from":{"roleName":"origin","entityTypeId":"remoteLocation","minimumPerOppositeInstance":0,"maximumPerOppositeInstance":"unbounded"},"to":{"roleName":"destination","entityTypeId":"location","minimumPerOppositeInstance":0,"maximumPerOppositeInstance":"unbounded"},"directed":true,"attributes":[]}]}
        """;
        var rule = new WorkingRule("r1", "Places", WorkingRuleKind.Definition, "The world has places, routes and people.", [], [], [], [], null, [], []);
        var rules = new WorkingRuleSet("rules", "project", "0.1", "Rules", null, 1, Now, Now, [rule], [], [], [], []);
        var outcome = new SchemaRuleOutcome("r1", "create", "Defines places.", ["location", "remoteLocation", "locationWeather", "person"]);
        var proposal = new ProjectSchemaProposal("proposal", "project", "0.1", "Places", schema,
            outcome.DefinitionIds.Select(id => new DefinitionSource(id, ["r1"])).ToArray(), "rules", 1, ["r1"], Now, Now,
            RuleAssessments: [SchemaRuleAccounting.Bind(outcome, rules, JsonNode.Parse(schema)!.AsObject(), Now)]);
        var active = GameDataService.Activate(proposal, null, false, Now);
        var data = GameDataService.CreateEmpty(active, Now);
        var root = JsonNode.Parse(data.DataJson)!.AsObject();
        root["entityInstances"] = JsonNode.Parse("""[{"id":"base","entityTypeId":"location","values":{"label":"Town","cost":2}},{"id":"remote","entityTypeId":"remoteLocation","values":{"label":"Hill","distance":5}},{"id":"weather","entityTypeId":"locationWeather","values":{"label":"Storm"}},{"id":"person","entityTypeId":"person","values":{"home":"remote"}}]""");
        root["relationshipInstances"] = JsonNode.Parse("""[{"id":"road1","relationshipDefinitionId":"road","fromEntityInstanceId":"remote","toEntityInstanceId":"base","attributeValues":{}}]""");
        return (proposal, active, data with { DataJson = root.ToJsonString() }, rules);
    }

    private sealed class Stores(ProjectSchemaProposal proposal, ActiveGameSchema active, ProjectGameData data) : IProjectSchemaProposalStore, IActiveGameSchemaStore, IProjectGameDataStore, ISchemaTransitionStore
    {
        public ProjectSchemaProposal Proposal = proposal;
        public ActiveGameSchema Active = active;
        public ProjectGameData Data = data;
        public List<SchemaTransitionRecord> Transitions { get; } = [];
        public bool FailNextDataWrite;
        public int WriteCount;
        public Task SaveAsync(ProjectSchemaProposal item, CancellationToken token = default) { WriteCount++; Proposal = item; return Task.CompletedTask; }
        public Task SaveAsync(ActiveGameSchema item, CancellationToken token = default) { WriteCount++; Active = item; return Task.CompletedTask; }
        public Task SaveAsync(ProjectGameData item, CancellationToken token = default) { WriteCount++; if (FailNextDataWrite) { FailNextDataWrite = false; throw new IOException("Injected data write failure."); } Data = item; return Task.CompletedTask; }
        public Task SaveAsync(SchemaTransitionRecord item, CancellationToken token = default) { WriteCount++; Transitions.Add(item); return Task.CompletedTask; }
        Task<ProjectSchemaProposal?> IProjectSchemaProposalStore.LoadAsync(string id, CancellationToken token) => Task.FromResult<ProjectSchemaProposal?>(Proposal);
        Task<ActiveGameSchema?> IActiveGameSchemaStore.LoadAsync(string id, CancellationToken token) => Task.FromResult<ActiveGameSchema?>(Active);
        Task<ProjectGameData?> IProjectGameDataStore.LoadAsync(string id, CancellationToken token) => Task.FromResult<ProjectGameData?>(Data);
        public Task<IReadOnlyList<SchemaTransitionRecord>> ListAsync(string id, CancellationToken token = default) => Task.FromResult<IReadOnlyList<SchemaTransitionRecord>>(Transitions);
        public Task DeleteAsync(string id, CancellationToken token = default) => Task.CompletedTask;
    }
}
