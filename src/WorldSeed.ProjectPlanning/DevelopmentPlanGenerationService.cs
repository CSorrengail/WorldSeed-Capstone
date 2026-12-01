using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WorldSeed.LlmIntegration;

namespace WorldSeed.ProjectPlanning;

public sealed class DevelopmentPlanFormatException(string message) : Exception(message);

public sealed class DevelopmentPlanGenerationService(ILanguageModelClient client)
{
    private const int MaxOutputTokens = 3600;
    private const int MaxCorrectiveRetries = 2;
    public const int MaximumContextObservations = 60;
    public const int MaximumInputCharacters = 8000;
    public const int MaximumDesignerGuidanceCharacters = 4000;
    private const string SystemPrompt = """
        You are a TTRPG project planning assistant. Produce a development plan from the supplied immutable WorldSeed inventory. Return JSON only and follow the supplied response schema.
        The inventory describes facts; it does not authorize you to invent canonical rules or content. Recommend between one and ten bounded next steps. Every recommendation must cite one or more supplied observation ids. Do not cite ids that were not supplied.
        The observations may be a bounded view of a larger saved inventory. Respect omittedObservationCount, omittedContentTypeCount, and omittedRecommendationCount; omitted details still exist in the saved project. do not claim omitted observations do not exist. Each shown observation lists allowedRecommendationCategories. Cite it only in one of those categories.
        Prefer one to three concise recommendations for a focused designer request. Keep summaries and rationales brief; do not reproduce source passages. Truncated observation descriptions are planning metadata, not complete game rules.
        Distinguish resolving uncertain rules, expanding a rule system, expanding game-specific content, adding game-specific evaluation coverage, and improving publication. Do not assume this game has monsters, items, skills, dice, levels, or any other common concept unless the inventory explicitly names it.
        Explain tradeoffs, an alternative approach where meaningful, uncertainty, and any reasonable difference of opinion with the designer direction. A difference of opinion is advice, not authority. State any designer choice needed before execution.
        Dependencies may reference only recommendation ids in this response and must not contain cycles. A plan never executes work, changes schema, generates content, or approves itself.
        Match every recommendation category to the facts it cites: ResolveSourceOrRule may cite MissingFoundation, UnresolvedQuestion, Conflict, or MissingSourceTrace; ExpandRuleSystem may cite MissingFoundation, UnresolvedQuestion, or Conflict; ExpandContent may cite EmptyContentType or MissingFoundation; AddEvaluationCoverage may cite MissingEvaluationCoverage; ImprovePublication may cite UnpublishedChanges. Do not recommend work for a category when the inventory has no compatible observation.
        ResolveSourceOrRule may also cite UncitedSourcePassage and UnincorporatedDraftRule. These indicate missing trace coverage, which may be intentional or narrative; ask for review rather than claiming a rule is missing. ExpandRuleSystem may also cite ReportedSchemaGap. Such gaps are model reports needing rule-backed review, not approved mechanics. Narrative rules can remain authoritative prose without structured fields. Never assume every rule requires a schema definition.
        """;

    public async Task<DevelopmentPlanProposal> CreateAsync(ProjectInventory inventory, string? designerDirection, DevelopmentPlanProposal? replaces = null, string? revisionGuidance = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (inventory.Observations.Count == 0) throw new ArgumentException("The inventory has no observations to support a development plan.", nameof(inventory));
        if (replaces is not null && string.IsNullOrWhiteSpace(revisionGuidance)) throw new ArgumentException("Revising a development plan requires designer guidance.", nameof(revisionGuidance));
        if ((designerDirection?.Trim().Length ?? 0) + (revisionGuidance?.Trim().Length ?? 0) > MaximumDesignerGuidanceCharacters)
            throw new ArgumentException($"Designer Direction And Revision Guidance Together Exceed {MaximumDesignerGuidanceCharacters} Characters. Shorten Those Instructions; The Saved Inventory Is Not Changed.");
        var typeLimit = 6;
        var priorLimit = 3;
        var contextObservations = SelectContextObservations(inventory, designerDirection, revisionGuidance);
        string BuildInput(IReadOnlyList<InventoryObservation> observations) => JsonSerializer.Serialize(new
        {
            inventory = Summarize(inventory, observations, typeLimit),
            designerDirection = string.IsNullOrWhiteSpace(designerDirection) ? null : designerDirection.Trim(),
            priorPlan = replaces is null ? null : new { replaces.Id, replaces.Version, Summary = Shorten(replaces.Summary, 240), summaryTruncated = replaces.Summary.Length > 240, omittedRecommendationCount = Math.Max(0, replaces.Recommendations.Count - priorLimit), recommendations = replaces.Recommendations.Take(priorLimit).Select(item => new { item.Id, Title = Shorten(item.Title, 100), category = item.Category.ToString(), Goal = Shorten(item.Goal, 180), detailTruncated = item.Title.Length > 100 || item.Goal.Length > 180 }) },
            revisionGuidance = string.IsNullOrWhiteSpace(revisionGuidance) ? null : revisionGuidance.Trim()
        });
        var inputJson = BuildInput(contextObservations);
        while (inputJson.Length > MaximumInputCharacters && (contextObservations.Count > 1 || typeLimit > 0 || priorLimit > 0))
        {
            if (contextObservations.Count > 10) contextObservations = contextObservations.Take(contextObservations.Count - 1).ToArray();
            else if (typeLimit > 0) typeLimit--;
            else if (priorLimit > 0) priorLimit--;
            else contextObservations = contextObservations.Take(contextObservations.Count - 1).ToArray();
            inputJson = BuildInput(contextObservations);
        }
        if (inputJson.Length > MaximumInputCharacters)
            throw new ArgumentException("WorldSeed Could Not Fit Its Bounded Inventory Context. The Inventory Was Kept; This Is A Planner Context-Building Problem, Not A Request To Shorten Your Game Rules.");
        var contextInventory = inventory with { Observations = contextObservations };
        var messages = new List<LlmMessage>
        {
            new(LlmMessageRole.System, SystemPrompt),
            new(LlmMessageRole.User, inputJson)
        };
        var responseSchema = ResponseSchema(contextInventory);
        for (var retryCount = 0; ; retryCount++)
        {
            var request = new LlmChatRequest(messages.ToArray(), Temperature: 0.2, MaxOutputTokens: MaxOutputTokens, RequireJsonObject: true, ResponseSchema: responseSchema);
            var response = await client.CompleteAsync(request, cancellationToken);
            try { return Parse(contextInventory, response.Content, designerDirection, replaces); }
            catch (DevelopmentPlanFormatException exception) when (retryCount < MaxCorrectiveRetries)
            {
                // Preserve the original bounded context, not an accumulating chain of
                // malformed multi-thousand-token responses that crowds out the designer's goal.
                if (messages.Count > 2) messages.RemoveRange(2, messages.Count - 2);
                var rejected = response.Content.Length <= 1800 ? response.Content : response.Content[..1800] + "\n[Rejected output truncated; return a complete compact replacement.]";
                messages.Add(new(LlmMessageRole.Assistant, rejected));
                messages.Add(new(LlmMessageRole.System,
                    $"WorldSeed rejected that response: {exception.Message} Return the complete corrected JSON plan. Do not preserve an unsupported recommendation merely by changing its wording; remove it or cite only compatible factual observations using the required category mapping."));
            }
            catch (DevelopmentPlanFormatException exception)
            {
                throw new DevelopmentPlanFormatException($"The model's initial plan was invalid; WorldSeed retried {MaxCorrectiveRetries} times, but the final retry also failed: {exception.Message}");
            }
        }
    }

    internal static DevelopmentPlanProposal Parse(ProjectInventory inventory, string content, string? designerDirection, DevelopmentPlanProposal? replaces, DateTimeOffset? now = null)
    {
        JsonObject root;
        try { root = JsonNode.Parse(content)?.AsObject() ?? throw new DevelopmentPlanFormatException("The model did not return a JSON object."); }
        catch (JsonException) { throw new DevelopmentPlanFormatException("The model did not return complete valid JSON."); }
        catch (InvalidOperationException) { throw new DevelopmentPlanFormatException("The model did not return a JSON object."); }
        var summary = Required(root, "summary");
        var tradeoffs = Strings(root["overallTradeoffs"]);
        if (root["recommendations"] is not JsonArray nodes) throw new DevelopmentPlanFormatException("A development plan requires recommendations.");
        var recommendations = nodes.OfType<JsonObject>().Select(ParseRecommendation).ToArray();
        try { return DevelopmentPlanService.Create(inventory, summary, tradeoffs, recommendations, designerDirection, now ?? DateTimeOffset.UtcNow, replaces); }
        catch (ArgumentException exception) { throw new DevelopmentPlanFormatException(exception.Message); }
    }

    private static DevelopmentRecommendation ParseRecommendation(JsonObject node) => new(
        Required(node, "id"), Required(node, "title"),
        EnumValue<DevelopmentRecommendationCategory>(node, "category"),
        EnumValue<DevelopmentRecommendationPriority>(node, "priority"),
        Required(node, "goal"), Required(node, "rationale"), Required(node, "expectedOutcome"),
        Strings(node["evidenceObservationIds"]), Strings(node["dependsOnRecommendationIds"]), Strings(node["tradeoffs"]),
        Optional(node, "alternativeApproach"), Optional(node, "differenceOfOpinion"), Optional(node, "designerDecisionNeeded"));

    private static IReadOnlyList<InventoryObservation> SelectContextObservations(ProjectInventory inventory, string? direction, string? revisionGuidance)
    {
        if (inventory.Observations.Count <= MaximumContextObservations) return inventory.Observations;
        var terms = Regex.Matches((direction ?? "") + " " + (revisionGuidance ?? ""), @"[\p{L}\p{N}]{4,}")
            .Select(match => match.Value.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        var ranked = inventory.Observations.Select((observation, index) => new
        {
            Observation = observation, Index = index,
            Relevance = Regex.Matches(observation.SubjectId + " " + observation.Description, @"[\p{L}\p{N}]+")
                .Select(match => match.Value.ToLowerInvariant()).Distinct().Count(terms.Contains),
            Priority = observation.Kind is InventoryObservationKind.Conflict or InventoryObservationKind.UnresolvedQuestion or InventoryObservationKind.MissingFoundation ? 0 : 1
        }).OrderByDescending(item => item.Relevance).ThenBy(item => item.Priority).ThenBy(item => item.Index).Select(item => item.Observation).ToArray();
        // Keep representative evidence from every observed category before filling
        // the remainder by designer direction; source-coverage rows cannot crowd out all other work.
        return ranked.GroupBy(item => item.Kind).Select(group => group.First())
            .Concat(ranked.GroupBy(item => item.Kind).SelectMany(group => group.Skip(1).Take(1))).Concat(ranked)
            .DistinctBy(item => item.Id).Take(MaximumContextObservations).ToArray();
    }

    private static string Shorten(string text, int limit) => text.Length <= limit ? text : text[..limit] + "...";

    private static object Summarize(ProjectInventory inventory, IReadOnlyList<InventoryObservation> observations, int typeLimit) => new
    {
        inventory.Id,
        inventory.Revision,
        sources = new { inventory.Sources.SourceCount, inventory.Sources.SourceCharacterCount, inventory.Sources.CompletedDraftCount, unreferencedSourceCount = inventory.Sources.UnreferencedSourceIds.Count },
        rules = new
        {
            inventory.Rules.RuleCount, inventory.Rules.CountsByKind, inventory.Rules.EvidenceBackedRuleCount,
            rulesWithoutEvidenceCount = inventory.Rules.RulesWithoutEvidence.Count,
            unresolvedQuestionCount = inventory.Rules.OpenQuestions.Count,
            conflictCount = inventory.Rules.Conflicts.Count,
            exclusionCount = inventory.Rules.Exclusions.Count
        },
        schema = new
        {
            inventory.Schema.DefinitionCounts, inventory.Schema.ValidationCount, inventory.Schema.ProposalDiffersFromActive,
            contentTypeCount = inventory.Schema.ContentTypes.Count,
            emptyContentTypeCount = inventory.Schema.ContentTypes.Count(type => type.CanonicalEntryCount == 0),
            canonicalEntryCount = inventory.Schema.ContentTypes.Sum(type => type.CanonicalEntryCount),
            omittedContentTypeCount = Math.Max(0, inventory.Schema.ContentTypes.Count - typeLimit),
            contentTypes = inventory.Schema.ContentTypes.OrderByDescending(type => observations.Any(observation => observation.SubjectId == type.Id || observation.EvidenceIds.Contains(type.Id, StringComparer.Ordinal)))
                .Take(typeLimit).Select(type => new { type.Id, Name = Shorten(type.Name, 120), nameTruncated = type.Name.Length > 120, type.PropertyCount, type.RequiredPropertyCount, type.CanonicalEntryCount, type.ProposalCount, type.HasCurrentBalanceProfile })
        },
        inventory.Publication,
        observationCount = inventory.Observations.Count,
        omittedObservationCount = inventory.Observations.Count - observations.Count,
        observations = observations.Select(item => new { item.Id, kind = item.Kind.ToString(), item.SubjectId,
            description = item.Description.Length <= 240 ? item.Description : item.Description[..240] + "...",
            descriptionTruncated = item.Description.Length > 240,
            evidenceIds = item.EvidenceIds.Take(4), omittedEvidenceIdCount = Math.Max(0, item.EvidenceIds.Count - 4),
            allowedRecommendationCategories = Enum.GetValues<DevelopmentRecommendationCategory>().Where(category => DevelopmentPlanService.Supports(category, item.Kind)).Select(category => category.ToString()) })
    };

    private static JsonObject ResponseSchema(ProjectInventory inventory)
    {
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray("summary", "overallTradeoffs", "recommendations"),
            ["properties"] = new JsonObject
            {
                ["summary"] = StringSchema(),
                ["overallTradeoffs"] = StringArray(),
                ["recommendations"] = new JsonObject
                {
                    ["type"] = "array", ["minItems"] = 1, ["maxItems"] = 10,
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object", ["additionalProperties"] = false,
                        ["required"] = new JsonArray("id", "title", "category", "priority", "goal", "rationale", "expectedOutcome", "evidenceObservationIds", "dependsOnRecommendationIds", "tradeoffs", "alternativeApproach", "differenceOfOpinion", "designerDecisionNeeded"),
                        ["properties"] = new JsonObject
                        {
                            ["id"] = StringSchema(), ["title"] = StringSchema(),
                            ["category"] = EnumSchema(Enum.GetNames<DevelopmentRecommendationCategory>()),
                            ["priority"] = EnumSchema(Enum.GetNames<DevelopmentRecommendationPriority>()),
                            ["goal"] = StringSchema(), ["rationale"] = StringSchema(), ["expectedOutcome"] = StringSchema(),
                            ["evidenceObservationIds"] = new JsonObject { ["type"] = "array", ["minItems"] = 1, ["items"] = EnumSchema(inventory.Observations.Select(item => item.Id)) },
                            ["dependsOnRecommendationIds"] = StringArray(), ["tradeoffs"] = StringArray(),
                            ["alternativeApproach"] = NullableString(), ["differenceOfOpinion"] = NullableString(), ["designerDecisionNeeded"] = NullableString()
                        }
                    }
                }
            }
        };
        var recommendations = schema["properties"]!["recommendations"]!;
        var template = recommendations["items"]!.AsObject();
        var choices = new JsonArray();
        foreach (var category in Enum.GetValues<DevelopmentRecommendationCategory>())
        {
            var compatibleIds = inventory.Observations.Where(item => DevelopmentPlanService.Supports(category, item.Kind)).Select(item => item.Id).ToArray();
            if (compatibleIds.Length == 0) continue;
            var choice = (JsonObject)template.DeepClone();
            choice["properties"]!["category"] = EnumSchema([category.ToString()]);
            choice["properties"]!["evidenceObservationIds"]!["items"] = EnumSchema(compatibleIds);
            choices.Add(choice);
        }
        if (choices.Count == 0) throw new ArgumentException("No supported recommendation categories exist for the supplied inventory.", nameof(inventory));
        recommendations["items"] = new JsonObject { ["anyOf"] = choices };
        return schema;
    }

    private static JsonObject StringSchema() => new() { ["type"] = "string", ["minLength"] = 1 };
    private static JsonObject NullableString() => new() { ["type"] = new JsonArray("string", "null") };
    private static JsonObject StringArray() => new() { ["type"] = "array", ["items"] = StringSchema() };
    private static JsonObject EnumSchema(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray()) };
    private static string Required(JsonObject node, string name) => Optional(node, name) ?? throw new DevelopmentPlanFormatException($"'{name}' is required.");
    private static string? Optional(JsonObject node, string name) => node[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;
    private static IReadOnlyList<string> Strings(JsonNode? node) => node is JsonArray array ? array.OfType<JsonValue>().Select(value => value.TryGetValue<string>(out var text) ? text?.Trim() : null).Where(value => !string.IsNullOrWhiteSpace(value)).Cast<string>().Distinct(StringComparer.Ordinal).ToArray() : [];
    private static T EnumValue<T>(JsonObject node, string name) where T : struct, Enum => Enum.TryParse<T>(Required(node, name), out var value) ? value : throw new DevelopmentPlanFormatException($"'{name}' is not supported.");
}
