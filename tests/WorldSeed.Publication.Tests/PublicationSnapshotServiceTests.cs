using System.Text.Json;
using System.Text.Json.Nodes;
using WorldSeed.GameData;
using WorldSeed.Content;
using WorldSeed.Publication;
using WorldSeed.WorkingRules;
using WorldSeed.LlmIntegration;

namespace WorldSeed.Publication.Tests;

public sealed class PublicationSnapshotServiceTests
{
    [Fact]
    public void Consolidation_enum_is_technical_only_when_saved_schema_proves_its_origin()
    {
        var (rules, schema, data) = Fixture();
        var root = JsonNode.Parse(schema.SchemaJson)!.AsObject();
        var entity = root["entityTypes"]![0]!;
        entity["metadata"]!["mergedContentTypeIds"] = new JsonArray("oldCreature");
        entity["properties"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"origin","name":"Original Content Type"},"valueType":{"kind":"definedValueType","valueTypeId":"migration"},"required":false,"nullable":false}"""));
        root["valueTypes"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"migration","name":"Creature Variant"},"kind":"enumeration","entries":[{"id":"oldCreature","name":"Old Creature"}]}"""));
        var snapshot = PublicationSnapshotService.Create("Game", rules, schema with { SchemaJson = root.ToJsonString() }, data, Now);
        Assert.True(snapshot.Units!.Single(unit => unit.Id == "value-type:migration").IsTechnicalMetadata);
        Assert.DoesNotContain(PublicationSourcebookService.Sources(snapshot), unit => unit.Id == "value-type:migration");
        Assert.Contains(PublicationSourcebookService.Sources(snapshot), unit => unit.Id == "value-type:roleType");
    }

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-10T14:00:00Z");

    [Fact]
    public void Renders_generic_rules_categories_content_and_provenance_deterministically()
    {
        var (rules, schema, data) = Fixture();

        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);

        Assert.Contains("# Test Game", snapshot.Markdown);
        Assert.Contains("## Rules", snapshot.Markdown);
        Assert.Contains("### Creature Rule", snapshot.Markdown);
        Assert.DoesNotContain("Rule ID:", snapshot.Markdown, StringComparison.Ordinal);
        Assert.Contains("## Categories And Value Types", snapshot.Markdown);
        Assert.Contains("Scout", snapshot.Markdown);
        Assert.Contains("## Game Content", snapshot.Markdown);
        Assert.Contains("#### Glass Fox", snapshot.Markdown);
        Assert.Contains("**Role:** scout", snapshot.Markdown);
        Assert.DoesNotContain("proposal", snapshot.Markdown, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["glass-fox"], snapshot.IncludedEntityIds);
        Assert.NotNull(snapshot.Units);
        Assert.Equal(["rule:rule-1", "value-type:roleType", "content-type:creature", "content-entry:creature:glass-fox"], snapshot.Units!.Select(unit => unit.Id));
        Assert.Equal("content-type:creature", snapshot.Units.Single(unit => unit.Id == "content-entry:creature:glass-fox").ParentId);
        Assert.Contains(snapshot.Units.Single(unit => unit.Id == "rule:rule-1").Sources, source => source == new PublicationUnitSource("working-rule", "rule-1"));
        Assert.Equal(64, snapshot.GameDataFingerprint.Length);
        var manifest = JsonNode.Parse(snapshot.ManifestJson)!.AsObject();
        Assert.Equal(rules.Revision, manifest["workingRuleSetRevision"]!.GetValue<int>());
        Assert.Equal(schema.Revision, manifest["activeGameSchemaRevision"]!.GetValue<int>());
        Assert.Equal("glass-fox", manifest["includedEntityIds"]![0]!.GetValue<string>());
        Assert.Equal("rule:rule-1", manifest["publicationUnits"]![0]!["id"]!.GetValue<string>());
    }

    [Fact]
    public void Refuses_mismatched_rule_revision_or_invalid_game_data()
    {
        var (rules, schema, data) = Fixture();
        Assert.Contains("exact Working Rule Set", Assert.Throws<InvalidOperationException>(() => PublicationSnapshotService.Create("Test", rules with { Revision = 2 }, schema, data, Now)).Message);
        var invalidRoot = JsonNode.Parse(data.DataJson)!.AsObject();
        invalidRoot["entityInstances"]![0]!["values"]!.AsObject().Remove("role");
        Assert.Contains("valid canonical Game Data", Assert.Throws<InvalidOperationException>(() => PublicationSnapshotService.Create("Test", rules, schema, data with { DataJson = invalidRoot.ToJsonString() }, Now)).Message);
    }

    [Fact]
    public void Unnamed_entries_use_distinct_reader_headings_without_exposing_canonical_ids()
    {
        var (rules, schema, data) = Fixture();
        var schemaRoot = JsonNode.Parse(schema.SchemaJson)!.AsObject();
        schemaRoot["entityTypes"]![0]!["properties"]!.AsArray().RemoveAt(0);
        schema = schema with { SchemaJson = schemaRoot.ToJsonString() };
        var dataRoot = JsonNode.Parse(data.DataJson)!.AsObject();
        var entries = dataRoot["entityInstances"]!.AsArray();
        entries[0]!["values"]!.AsObject().Remove("name");
        entries.Add(JsonNode.Parse("""{"id":"private-entry-002","entityTypeId":"creature","values":{"role":"scout"}}"""));
        data = data with { DataJson = dataRoot.ToJsonString() };

        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var edition = PublicationEditionService.CreateInitial(snapshot, Now);

        Assert.Contains("#### Entry 1", edition.Markdown);
        Assert.Contains("#### Entry 2", edition.Markdown);
        Assert.DoesNotContain("glass-fox", edition.Markdown);
        Assert.DoesNotContain("private-entry-002", edition.Markdown);
        Assert.Contains("glass-fox", edition.ManifestJson);
        Assert.Contains("private-entry-002", edition.ManifestJson);
        Assert.Contains("Entry ID: `glass-fox`", snapshot.Markdown);
    }

    [Fact]
    public void Blank_entry_labels_do_not_hide_a_later_designer_label()
    {
        var (rules, schema, data) = Fixture();
        var schemaRoot = JsonNode.Parse(schema.SchemaJson)!.AsObject();
        schemaRoot["entityTypes"]![0]!["properties"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"title","name":"Title"},"valueType":{"kind":"primitive","name":"string"},"required":false,"nullable":false}"""));
        schema = schema with { SchemaJson = schemaRoot.ToJsonString() };
        var root = JsonNode.Parse(data.DataJson)!.AsObject();
        root["entityInstances"]![0]!["values"]!["name"] = " ";
        root["entityInstances"]![0]!["values"]!["title"] = "Designer Title";

        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data with { DataJson = root.ToJsonString() }, Now);

        Assert.Equal("Designer Title", Assert.Single(snapshot.Units!, unit => unit.Kind == PublicationUnitKind.ContentEntry).Title);
    }

    [Fact]
    public void Includes_only_current_game_specific_evaluation_context_with_reader_safe_output_and_provenance()
    {
        var (rules, schema, data) = Fixture();
        var signal = new BalanceSignal("role-count", "role", BalanceMeasure.CollectionCount, 1, 3, "Keep role coverage intentional.", [new("baseline", "Core Roster", 2, "The established roster uses two roles.")]);
        var profile = new ContentBalanceProfile("creature-balance", "creature", ["rule-1"], [signal]);
        var current = new ProjectContentBalanceProfile("stored-current", "project", schema.Id, schema.Revision, profile, 2, Now, Now);
        var superseded = current with { Id = "stored-superseded", Revision = 1, UpdatedAt = Now.AddMinutes(-1) };
        var stale = current with { Id = "stored-stale", ActiveGameSchemaRevision = schema.Revision - 1 };

        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now, [stale, superseded, current]);

        Assert.Equal(["stored-current"], snapshot.EvaluationProfileIds);
        Assert.Contains("## Game-Specific Evaluation Reference", snapshot.Markdown);
        Assert.Contains("Keep role coverage intentional.", snapshot.Markdown);
        var evaluation = Assert.Single(snapshot.Units!, unit => unit.Kind == PublicationUnitKind.EvaluationReference);
        Assert.Contains(new PublicationUnitSource("balance-profile", "stored-current"), evaluation.Sources);
        Assert.Contains(new PublicationUnitSource("working-rule", "rule-1"), evaluation.Sources);
        var edition = PublicationEditionService.CreateInitial(snapshot, Now);
        Assert.Contains("Core Roster: 2 — The established roster uses two roles.", edition.Markdown);
        Assert.DoesNotContain("stored-current", edition.Markdown);
        Assert.DoesNotContain("role-count", edition.Markdown);
        var manifest = JsonNode.Parse(snapshot.ManifestJson)!.AsObject();
        Assert.Equal("stored-current", manifest["evaluationProfiles"]![0]!["storedProfileId"]!.GetValue<string>());
        Assert.Equal("rule-1", manifest["evaluationProfiles"]![0]!["sourceWorkingRuleIds"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Refuses_current_evaluation_context_with_broken_provenance()
    {
        var (rules, schema, data) = Fixture();
        var profile = new ContentBalanceProfile("broken", "creature", ["invented-rule"], [new("signal", "role", BalanceMeasure.NumericValue, null, 3, "Reference", [])]);
        var stored = new ProjectContentBalanceProfile("stored", "project", schema.Id, schema.Revision, profile, 1, Now, Now);

        Assert.Contains("does not cite only Working Rules", Assert.Throws<InvalidOperationException>(() => PublicationSnapshotService.Create("Test Game", rules, schema, data, Now, [stored])).Message);
    }

    [Fact]
    public void Creates_revisioned_designer_edition_without_changing_snapshot_mechanics()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var draft = PublicationEditionService.CreateInitial(snapshot, Now);
        var descriptors = PublicationEditionService.DescribeSections(snapshot);
        Assert.Equal(["rules", "categories-and-value-types", "game-content", "relationships", "game-specific-evaluation-reference", "entity-creatures"], descriptors.Select(section => section.Id));
        var entityIds = descriptors.Where(section => section.IsEntityType).Select(section => section.Id).ToArray();
        var topIds = descriptors.Where(section => !section.IsEntityType).Select(section => section.Id).Reverse().ToArray();
        var relationshipId = descriptors.Single(section => section.Title == "Relationships").Id;
        var request = new PublicationEditionRevisionRequest("Field Guide", "Designer Edition", topIds, topIds.Where(id => id != relationshipId).ToArray(), entityIds, true, draft.Id, draft.Revision);

        var ready = PublicationEditionService.CreateRevision(snapshot, request, draft, Now.AddMinutes(1));

        Assert.Equal(2, ready.Revision);
        Assert.Equal(PublicationEditionState.Ready, ready.State);
        Assert.Contains("# Field Guide", ready.Markdown);
        Assert.Contains("_Designer Edition_", ready.Markdown);
        Assert.Contains("Glass Fox", ready.Markdown);
        Assert.DoesNotContain("## Relationships", ready.Markdown);
        Assert.DoesNotContain(snapshot.GameDataFingerprint, ready.Markdown);
        Assert.DoesNotContain(snapshot.Id, ready.Markdown);
        Assert.DoesNotContain("Edition Provenance", ready.Markdown);
        Assert.DoesNotContain("Entry ID:", ready.Markdown);
        Assert.DoesNotContain("Type: enumeration", ready.Markdown);
        Assert.DoesNotContain("(`scout`)", ready.Markdown);
        Assert.Contains("**Role:** Scout", ready.Markdown);
        var manifest = JsonNode.Parse(ready.ManifestJson)!.AsObject();
        Assert.Equal(snapshot.Id, manifest["snapshotId"]!.GetValue<string>());
        Assert.Equal(2, manifest["editionRevision"]!.GetValue<int>());
        Assert.Equal("Ready", manifest["state"]!.GetValue<string>());
        Assert.Equal(snapshot.GameDataFingerprint, manifest["gameDataFingerprint"]!.GetValue<string>());
        Assert.Contains("Creatures have a role.", snapshot.Markdown);
    }

    [Fact]
    public void Refuses_stale_or_invalid_edition_plans()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var draft = PublicationEditionService.CreateInitial(snapshot, Now);
        var invalid = new PublicationEditionRevisionRequest("Test", null, ["rules"], ["rules"], [], false, draft.Id, draft.Revision);
        Assert.Contains("every available", Assert.Throws<InvalidOperationException>(() => PublicationEditionService.CreateRevision(snapshot, invalid, draft, Now)).Message);
        var stale = invalid with { SectionOrder = draft.SectionOrder, IncludedSectionIds = draft.IncludedSectionIds, EntitySectionOrder = draft.EntitySectionOrder, BasedOnRevision = 0 };
        Assert.Contains("changed", Assert.Throws<InvalidOperationException>(() => PublicationEditionService.CreateRevision(snapshot, stale, draft, Now)).Message);
    }

    [Fact]
    public void Composes_only_approved_editorial_sections_and_records_exact_provenance()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var draft = PublicationEditionService.CreateInitial(snapshot, Now);
        var target = PublicationEditorialProposalService.DescribeTargets(snapshot).Single(value => value.Id == PublicationEditorialProposalService.RulesTargetId);
        var proposal = PublicationEditorialProposalService.Create(snapshot, target.Id, target.SourceUnitIds, "## Rules\n\nFor every creature, record its role.", Now);
        var approval = PublicationEditorialProposalService.Decide(proposal, PublicationEditorialDecisionKind.Approved, "Use this wording.", Now);
        var selection = new PublicationEditionEditorialSelection(target.Id, proposal.Id, proposal.Revision, approval.Id, proposal.SourceUnitIds);
        var request = new PublicationEditionRevisionRequest("Field Guide", null, draft.SectionOrder, draft.IncludedSectionIds, draft.EntitySectionOrder, true, draft.Id, draft.Revision, [selection]);

        var ready = PublicationEditionService.CreateRevision(snapshot, request, draft, Now.AddMinutes(1), [proposal], [approval]);

        Assert.Contains("For every creature, record its role.", ready.Markdown);
        Assert.DoesNotContain("## Rules\n\n## Rules", ready.Markdown.Replace("\r\n", "\n"));
        Assert.Equal(selection, Assert.Single(ready.EditorialSelections!));
        var manifest = JsonNode.Parse(ready.ManifestJson)!.AsObject();
        Assert.Equal(proposal.Id, manifest["editorialSelections"]![0]!["proposalId"]!.GetValue<string>());
        Assert.Equal(approval.Id, manifest["editorialSelections"]![0]!["approvalDecisionId"]!.GetValue<string>());

        var rejected = PublicationEditorialProposalService.Decide(proposal, PublicationEditorialDecisionKind.Rejected, null, Now);
        var rejectedRequest = request with { EditorialSelections = [selection with { ApprovalDecisionId = rejected.Id }] };
        Assert.Contains("only an approved", Assert.Throws<InvalidOperationException>(() => PublicationEditionService.CreateRevision(snapshot, rejectedRequest, draft, Now, [proposal], [rejected])).Message);
        var omittedRequest = request with { IncludedSectionIds = request.IncludedSectionIds.Where(id => id != "rules").ToArray() };
        Assert.Contains("unavailable", Assert.Throws<InvalidOperationException>(() => PublicationEditionService.CreateRevision(snapshot, omittedRequest, draft, Now, [proposal], [approval])).Message);
    }

    [Fact]
    public void Builds_editions_from_structured_units_without_parsing_snapshot_markdown()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now) with { Markdown = "# Presentation text without parseable sections" };

        var edition = PublicationEditionService.CreateInitial(snapshot, Now);

        Assert.Contains("## Rules", edition.Markdown);
        Assert.Contains("Creatures have a role.", edition.Markdown);
        Assert.DoesNotContain("Rule ID:", edition.Markdown, StringComparison.Ordinal);
        Assert.Contains("#### Glass Fox", edition.Markdown);
        Assert.Contains("**Role:** Scout", edition.Markdown);
    }

    [Fact]
    public void Existing_snapshots_without_structured_units_remain_edition_compatible()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now) with { Units = null };

        var edition = PublicationEditionService.CreateInitial(snapshot, Now);

        Assert.Contains("Creatures have a role.", edition.Markdown);
        Assert.Contains("#### Glass Fox", edition.Markdown);
    }

    [Fact]
    public void Creates_bounded_editorial_revisions_with_exact_snapshot_sources()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var targets = PublicationEditorialProposalService.DescribeTargets(snapshot);
        var contentTarget = targets.Single(target => target.Id == "content-type:creature");
        Assert.Equal(["content-type:creature", "content-entry:creature:glass-fox"], contentTarget.SourceUnitIds);

        var first = PublicationEditorialProposalService.Create(snapshot, contentTarget.Id, contentTarget.SourceUnitIds, "## Creatures\n\nThe Glass Fox is a scout.", Now);
        var second = PublicationEditorialProposalService.Create(snapshot, contentTarget.Id, contentTarget.SourceUnitIds, "## Creatures\n\nThe Glass Fox fills the scout role.", Now.AddMinutes(1), first);
        var decision = PublicationEditorialProposalService.Decide(first, PublicationEditorialDecisionKind.RevisionRequested, "Clarify the role.", Now.AddSeconds(30), second);

        Assert.Equal(snapshot.Id, first.SnapshotId);
        Assert.Equal(2, second.Revision);
        Assert.Equal(first.Id, second.ReplacesProposalId);
        Assert.Equal(second.Id, decision.ReplacementProposalId);
        Assert.Equal("Clarify the role.", decision.Note);
        Assert.Contains("Creatures have a role.", snapshot.Markdown);
    }

    [Fact]
    public void Refuses_unmapped_cross_section_or_legacy_editorial_proposals()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var rulesTarget = PublicationEditorialProposalService.DescribeTargets(snapshot).Single(target => target.Id == PublicationEditorialProposalService.RulesTargetId);
        Assert.Contains("every source unit", Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Create(snapshot, rulesTarget.Id, ["content-type:creature"], "Changed prose", Now)).Message);
        Assert.Contains("does not exist", Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Create(snapshot, "unknown", [], "Changed prose", Now)).Message);
        Assert.Contains("structured source units", Assert.Throws<InvalidOperationException>(() => PublicationEditorialProposalService.DescribeTargets(snapshot with { Units = null })).Message);

        var proposal = PublicationEditorialProposalService.Create(snapshot, rulesTarget.Id, rulesTarget.SourceUnitIds, "Rule prose", Now);
        Assert.Contains("designer guidance", Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Decide(proposal, PublicationEditorialDecisionKind.RevisionRequested, " ", Now)).Message);
        var forged = new PublicationEditorialDecision("decision", proposal.ProjectId, proposal.Id, proposal.Revision, PublicationEditorialDecisionKind.RevisionRequested, " ", null, Now);
        Assert.Contains("designer guidance", Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.ValidateDecision(proposal, forged)).Message);
        var otherSnapshot = snapshot with { Id = "other-snapshot" };
        Assert.Contains("immutable snapshot", Assert.Throws<ArgumentException>(() => PublicationEditorialProposalService.Create(otherSnapshot, rulesTarget.Id, rulesTarget.SourceUnitIds, "Revision", Now, proposal)).Message);
    }

    [Fact]
    public async Task Generates_one_source_bound_editorial_section_without_delegating_provenance()
    {
        var (rules, schema, data) = Fixture();
        var snapshot = PublicationSnapshotService.Create("Test Game", rules, schema, data, Now);
        var model = new CapturingEditorialModel("""{"proposedMarkdown":"## Rules\n\nCreatures have a role."}""");

        var result = await new PublicationEditorialGenerationService(model).GenerateAsync(new(snapshot, PublicationEditorialProposalService.RulesTargetId));

        Assert.Equal(snapshot.Id, result.Proposal.SnapshotId);
        Assert.Equal(["rule:rule-1"], result.Proposal.SourceUnitIds);
        Assert.Contains("Creatures have a role.", result.Proposal.ProposedMarkdown);
        var prompt = string.Join("\n", model.Request!.Messages.Select(message => message.Content));
        Assert.Contains("SOURCE UNIT rule:rule-1", prompt);
        Assert.Contains("Do not add mechanics", prompt);
        Assert.DoesNotContain("Rule ID:", result.Proposal.ProposedMarkdown);
    }

    [Fact]
    public void Rejects_malformed_or_expansive_editorial_model_output()
    {
        Assert.Throws<PublicationEditorialGenerationFormatException>(() => PublicationEditorialGenerationService.Parse("not json"));
        Assert.Throws<PublicationEditorialGenerationFormatException>(() => PublicationEditorialGenerationService.Parse("""{"proposedMarkdown":"text","extra":true}"""));
        Assert.Throws<PublicationEditorialGenerationFormatException>(() => PublicationEditorialGenerationService.Parse(JsonSerializer.Serialize(new { proposedMarkdown = new string('x', PublicationEditorialGenerationService.MaximumMarkdownCharacters + 1) })));
    }

    private sealed class CapturingEditorialModel(string content) : ILanguageModelClient
    {
        public LlmChatRequest? Request { get; private set; }
        public Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new LlmChatResponse(content, "test", null));
        }
    }

    [Fact]
    public void Reader_uses_labels_for_nested_records_collections_aliases_and_enumerations()
    {
        var (rules, schema, data) = Fixture();
        var definition = JsonNode.Parse(schema.SchemaJson)!.AsObject();
        definition["valueTypes"]!.AsArray().Add(JsonNode.Parse("""
            {"metadata":{"id":"card-record","name":"Card"},"kind":"record","properties":[
              {"metadata":{"id":"private.choice","name":"Choice"},"valueType":{"kind":"definedValueType","valueTypeId":"roleType"},"required":true,"nullable":false},
              {"metadata":{"id":"private.count","name":"Count"},"valueType":{"kind":"primitive","name":"integer"},"required":true,"nullable":false}]}
            """));
        definition["valueTypes"]!.AsArray().Add(JsonNode.Parse("""
            {"metadata":{"id":"card-alias","name":"Card Alias"},"kind":"alias","targetType":{"kind":"definedValueType","valueTypeId":"card-record"}}
            """));
        definition["entityTypes"]![0]!["properties"]!.AsArray().Add(JsonNode.Parse("""
            {"metadata":{"id":"private.cards","name":"Cards"},"valueType":{"kind":"collection","itemType":{"kind":"definedValueType","valueTypeId":"card-alias"}},"required":false,"nullable":false}
            """));
        var root = JsonNode.Parse(data.DataJson)!.AsObject();
        root["entityInstances"]![0]!["values"]!["private.cards"] = JsonNode.Parse("""[{"private.choice":"scout","private.count":2}]""");

        var snapshot = PublicationSnapshotService.Create("Test Game", rules,
            schema with { SchemaJson = definition.ToJsonString() }, data with { DataJson = root.ToJsonString() }, Now);
        var edition = PublicationEditionService.CreateInitial(snapshot, Now);

        Assert.Contains("**Cards:** Choice: Scout; Count: 2", edition.Markdown);
        Assert.DoesNotContain("private.", edition.Markdown);
        Assert.Contains("private.choice", snapshot.Markdown);
        Assert.Contains("glass-fox", edition.ManifestJson);
    }

    [Fact]
    public void Reader_uses_content_labels_for_references_and_relationships_while_manifest_keeps_ids()
    {
        var (rules, schema, data) = Fixture();
        var definition = JsonNode.Parse(schema.SchemaJson)!.AsObject();
        definition["entityTypes"]![0]!["properties"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"mentor","name":"Mentor"},"valueType":{"kind":"reference","allowedEntityTypeIds":["creature"]},"required":false,"nullable":false}"""));
        definition["relationships"] = JsonNode.Parse("""[{"metadata":{"id":"guides","name":"Guides"},"from":{"entityTypeId":"creature"},"to":{"entityTypeId":"creature"},"attributes":[]}]""");
        var root = JsonNode.Parse(data.DataJson)!.AsObject();
        root["entityInstances"]![0]!["values"]!["mentor"] = "private-target";
        root["entityInstances"]!.AsArray().Add(JsonNode.Parse("""{"id":"private-target","entityTypeId":"creature","values":{"name":"Old Friend","role":"scout"}}"""));
        root["relationshipInstances"] = JsonNode.Parse("""[{"id":"private-link","relationshipDefinitionId":"guides","fromEntityInstanceId":"glass-fox","toEntityInstanceId":"private-target","attributeValues":{}}]""");
        var snapshot = PublicationSnapshotService.Create("Game", rules, schema with { SchemaJson = definition.ToJsonString() }, data with { DataJson = root.ToJsonString() }, Now);
        var edition = PublicationEditionService.CreateInitial(snapshot, Now);
        Assert.Contains("**Mentor:** Old Friend", edition.Markdown);
        Assert.Contains("Guides: Glass Fox → Old Friend", edition.Markdown);
        Assert.DoesNotContain("private-", edition.Markdown);
        Assert.DoesNotContain("glass-fox", edition.Markdown);
        Assert.Contains("private-link", edition.ManifestJson);
    }

    private static (WorkingRuleSet Rules, ActiveGameSchema Schema, ProjectGameData Data) Fixture()
    {
        var rule = new WorkingRule("rule-1", "Creature Rule", WorkingRuleKind.Rule, "Creatures have a role.", [], [], [], [], null, [], []);
        var rules = new WorkingRuleSet("rules-1", "project", "0.1", "Rules", null, 1, Now, Now, [rule], [], [], [], []);
        var schemaJson = """{"id":"schema","name":"Schema","version":"1","valueTypes":[{"metadata":{"id":"roleType","name":"Roles"},"kind":"enumeration","entries":[{"id":"scout","name":"Scout"}]}],"entityTypes":[{"metadata":{"id":"creature","name":"Creatures"},"properties":[{"metadata":{"id":"name","name":"Name"},"valueType":{"kind":"primitive","name":"string"},"required":true,"nullable":false},{"metadata":{"id":"role","name":"Role"},"valueType":{"kind":"definedValueType","valueTypeId":"roleType"},"required":true,"nullable":false}]}]}""";
        var schema = new ActiveGameSchema("active-1", "project", "0.1", "Schema", schemaJson, "proposal", rules.Id, rules.Revision, 1, Now, Now);
        var root = JsonNode.Parse(GameDataService.CreateEmpty(schema, Now).DataJson)!.AsObject();
        root["entityInstances"]!.AsArray().Add(JsonNode.Parse("""{"id":"glass-fox","entityTypeId":"creature","values":{"name":"Glass Fox","role":"scout"}}""")!.AsObject());
        var data = GameDataService.CreateEmpty(schema, Now) with { DataJson = root.ToJsonString() };
        return (rules, schema, data);
    }
}
