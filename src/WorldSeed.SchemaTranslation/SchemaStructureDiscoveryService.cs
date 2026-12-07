using System.Text.Json;
using System.Text.Json.Nodes;
using WorldSeed.LlmIntegration;
using WorldSeed.WorkingRules;

namespace WorldSeed.SchemaTranslation;

/// <summary>
/// Finds small, related schema-building jobs from a Working Rule Set. It deliberately produces a
/// compact plan rather than a schema, so the later translation of each plan remains bounded and traceable.
/// </summary>
public sealed class SchemaStructureDiscoveryService
{
    public const int MaxRulesPerDiscoveryBatch = 12;
    public const int MaxPlansPerBatch = 4;
    public const int MaxRulesPerPlan = SchemaTranslationService.MaxWorkingRulesPerProposal;
    private const int MaxRuleTextLength = 700;
    private const int MaxOutputTokens = 1400;
    private const string SystemPrompt = """
        You organize Working Rules into small game-schema building jobs. Return JSON only.
        A content type is a kind of game content with individual entries, such as a weapon, skill, location, faction, or any game-specific equivalent. A category/value type is not a content type by itself.
        Keep variants, traits and categories within their existing shared content family. mergedContentTypeIds names retired variants consolidated by the designer: reuse the surviving id, never propose a retired variant as a new content type.
        existingSchema is focused context. existingSchemaReferenceIndex.isPartial:true means the catalog is incomplete: absence is NOT evidence that a concept is new. Reuse supplied types and consolidated aliases; do not duplicate a family merely because its complete definition is omitted. The full saved schema is still checked during translation.
        Return exactly {"plans":[...]}. Each plan has id, name, kind, workingRuleIds, and rationale. kind is either "contentType" or "relationship".
        A contentType plan must use one to three supplied workingRuleIds that collectively describe a reusable kind of content. A relationship plan must use one to three supplied workingRuleIds and include fromContentTypeId and toContentTypeId. Only propose a relationship when the supplied rules directly support it; do not infer vague associations.
        Return at most four plans. Do not create plans for categories alone or document disclaimers, attribution, interpretation guidance, or design goals that need no fields. Do not repeat existing content types unless a supplied rule supports adding a genuinely new member; then reuse the existing type ID and name. Do not invent rule ids. Keep rationales under twenty words.
        """;

    private readonly ILanguageModelClient _client;

    public SchemaStructureDiscoveryService(ILanguageModelClient client) => _client = client ?? throw new ArgumentNullException(nameof(client));

    public async Task<IReadOnlyList<SchemaStructurePlan>> DiscoverAsync(WorkingRuleSet workingRuleSet, JsonObject? existingSchema, CancellationToken cancellationToken = default, ICollection<string>? failures = null)
    {
        ArgumentNullException.ThrowIfNull(workingRuleSet);
        if (workingRuleSet.Rules.Count == 0) return [];

        var plans = new List<SchemaStructurePlan>();
        async Task DiscoverBatch(WorkingRule[] batch, bool maySplit)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var context = SchemaPromptContext.Create(existingSchema, string.Join(" ", batch.Select(rule => rule.Name + " " + rule.AuthoritativeText)));
            var input = new
            {
                existingSchema = SummarizeSchema(context.Schema),
                existingSchemaReferenceIndex = context.Index,
                workingRules = batch.Select(rule => new
                {
                    rule.Id,
                    rule.Name,
                    kind = rule.Kind.ToString(),
                    text = Truncate(rule.AuthoritativeText, MaxRuleTextLength),
                    conceptIds = rule.ConceptIds
                })
            };
            var messages = new[]
            {
                new LlmMessage(LlmMessageRole.System, SystemPrompt),
                new LlmMessage(LlmMessageRole.User, JsonSerializer.Serialize(input))
            };
            try
            {
                var response = await _client.CompleteAsync(new LlmChatRequest(messages, Temperature: 0, MaxOutputTokens: MaxOutputTokens,
                    RequireJsonObject: true, ResponseSchema: ResponseSchema(batch)), cancellationToken);
                plans.AddRange(Parse(response.Content, batch.Select(rule => rule.Id).ToHashSet(StringComparer.Ordinal)));
            }
            catch (Exception ex) when (ex is SchemaTranslationFormatException ||
                ex is LlmClientException && ex.Message.Contains("empty assistant response", StringComparison.OrdinalIgnoreCase))
            {
                // At most two smaller recovery calls per original batch; never recursively
                // split down an entire corpus or replay already accepted plans.
                if (maySplit && batch.Length > 1)
                    foreach (var smaller in batch.Chunk((batch.Length + 1) / 2)) await DiscoverBatch(smaller, false);
                else if (failures is not null)
                    failures.Add($"Discovery For [{string.Join(", ", batch.Select(rule => rule.Id))}]: {ex.Message}");
                else throw;
            }
        }
        foreach (var batch in workingRuleSet.Rules.Chunk(MaxRulesPerDiscoveryBatch)) await DiscoverBatch(batch, true);
        return MergePlans(plans);
    }

    internal static IReadOnlyList<SchemaStructurePlan> Parse(string content, IReadOnlySet<string> allowedRuleIds)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(content)?.AsObject() ?? throw new SchemaTranslationFormatException("Structure discovery did not return a JSON object.");
            Materialize(root);
        }
        catch (JsonException) { throw new SchemaTranslationFormatException("Structure discovery did not return complete valid JSON."); }
        catch (InvalidOperationException) { throw new SchemaTranslationFormatException("Structure discovery did not return a JSON object."); }
        catch (ArgumentException ex) when (ex.ParamName == "propertyName")
        { throw new SchemaTranslationFormatException("Structure discovery returned duplicate JSON property names. The ambiguous batch was skipped rather than choosing a value."); }

        if (root["plans"] is not JsonArray planNodes) throw new SchemaTranslationFormatException("Structure discovery requires a plans array.");
        // Four is the requested generation size, not a reason to throw away a complete,
        // supported fifth plan. Retain bounded overflow; excessive output gets split/retried.
        if (planNodes.Count > MaxRulesPerDiscoveryBatch * 2) throw new SchemaTranslationFormatException("Structure discovery returned an excessive number of plans; retry with fewer rules.");
        var plans = new List<SchemaStructurePlan>();
        foreach (var node in planNodes.OfType<JsonObject>())
        {
            var id = Optional(node, "id");
            var name = Optional(node, "name");
            SchemaStructurePlanKind? kind = Optional(node, "kind") switch
            {
                "contentType" => SchemaStructurePlanKind.ContentType,
                "relationship" => SchemaStructurePlanKind.Relationship,
                _ => null
            };
            if (id is null || name is null || kind is null) continue;
            // A local model may accidentally cite a nearby batch. Retain only rules that were actually
            // shown in this request; plans with no local support are discarded instead of aborting a
            // whole automatic pass that may contain other valid structures.
            var ruleIds = Strings(node["workingRuleIds"]).Where(allowedRuleIds.Contains).Take(MaxRulesPerPlan).ToArray();
            if (ruleIds.Length == 0) continue;
            var from = Optional(node, "fromContentTypeId");
            var to = Optional(node, "toContentTypeId");
            if (kind == SchemaStructurePlanKind.Relationship && (from is null || to is null)) continue;
            plans.Add(new SchemaStructurePlan(id, name, kind.Value, ruleIds, Optional(node, "rationale") ?? string.Empty, from, to));
        }
        return plans;
    }

    private static JsonObject ResponseSchema(IReadOnlyList<WorkingRule> rules)
    {
        static JsonObject Text() => new() { ["type"] = "string" };
        var properties = new JsonObject
        {
            ["id"] = Text(), ["name"] = Text(), ["rationale"] = Text(),
            ["kind"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("contentType", "relationship") },
            ["workingRuleIds"] = new JsonObject { ["type"] = "array", ["minItems"] = 1, ["maxItems"] = MaxRulesPerPlan,
                ["items"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(rules.Select(rule => (JsonNode?)JsonValue.Create(rule.Id)).ToArray()) } },
            ["fromContentTypeId"] = Text(), ["toContentTypeId"] = Text()
        };
        return new JsonObject
        {
            ["type"] = "object", ["required"] = new JsonArray("plans"), ["additionalProperties"] = false,
            ["properties"] = new JsonObject { ["plans"] = new JsonObject
            {
                ["type"] = "array", ["maxItems"] = MaxPlansPerBatch,
                ["items"] = new JsonObject { ["type"] = "object", ["properties"] = properties,
                    ["required"] = new JsonArray("id", "name", "kind", "workingRuleIds", "rationale"), ["additionalProperties"] = false }
            } }
        };
    }

    private static void Materialize(JsonNode? node)
    {
        // JsonObject materializes dictionaries lazily. Visit nested plans inside
        // the format-error boundary so duplicate names cannot abort the pass.
        if (node is JsonObject obj) foreach (var property in obj) Materialize(property.Value);
        else if (node is JsonArray array) foreach (var item in array) Materialize(item);
    }

    private static IReadOnlyList<SchemaStructurePlan> MergePlans(IEnumerable<SchemaStructurePlan> plans)
    {
        var merged = new Dictionary<(SchemaStructurePlanKind Kind, string Name, string? From, string? To), SchemaStructurePlan>();
        foreach (var plan in plans)
        {
            var key = (plan.Kind, ComparableName(plan.Name),
                plan.Kind == SchemaStructurePlanKind.Relationship ? plan.FromContentTypeId : null,
                plan.Kind == SchemaStructurePlanKind.Relationship ? plan.ToContentTypeId : null);
            if (!merged.TryGetValue(key, out var previous))
            {
                merged[key] = plan;
                continue;
            }
            var ruleIds = previous.WorkingRuleIds.Concat(plan.WorkingRuleIds).Distinct(StringComparer.Ordinal).Take(MaxRulesPerPlan).ToArray();
            merged[key] = previous with { WorkingRuleIds = ruleIds };
        }
        return merged.Values
            .OrderBy(plan => plan.Kind)
            .ThenBy(plan => plan.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static object? SummarizeSchema(JsonObject? schema) => schema is null ? null : new
    {
        contentTypes = (schema["entityTypes"] as JsonArray)?.OfType<JsonObject>().Select(DefinitionSummary).ToArray() ?? [],
        valueTypes = (schema["valueTypes"] as JsonArray)?.OfType<JsonObject>().Select(DefinitionSummary).ToArray() ?? []
    };

    private static object DefinitionSummary(JsonObject definition) => new
    {
        id = Optional(definition["metadata"] as JsonObject ?? definition, "id"),
        name = Optional(definition["metadata"] as JsonObject ?? definition, "name"),
        mergedContentTypeIds = definition["metadata"]?["mergedContentTypeIds"]?.DeepClone()
    };

    private static string Truncate(string text, int maximum) => text.Length <= maximum ? text : text[..maximum] + "…";
    private static string ComparableName(string value) => string.Concat(value.Where(char.IsLetterOrDigit)).ToLowerInvariant();
    private static string? Optional(JsonObject node, string name) => node[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;
    private static IReadOnlyList<string> Strings(JsonNode? node) => node is JsonArray values
        ? values.OfType<JsonValue>().Select(value => value.TryGetValue<string>(out var text) ? text : null).Where(text => !string.IsNullOrWhiteSpace(text)).Cast<string>().Distinct(StringComparer.Ordinal).ToArray()
        : [];
}

public enum SchemaStructurePlanKind { ContentType, Relationship }

/// <summary>A small, rule-cited job that the normal schema translator can execute without a manual grouping step.</summary>
public sealed record SchemaStructurePlan(
    string Id,
    string Name,
    SchemaStructurePlanKind Kind,
    IReadOnlyList<string> WorkingRuleIds,
    string Rationale,
    string? FromContentTypeId = null,
    string? ToContentTypeId = null)
{
    public string TranslationGoal => Kind == SchemaStructurePlanKind.ContentType
        ? $"Create one content type named '{Name}' from these rules."
        : $"Create one directly supported relationship named '{Name}' from content type '{FromContentTypeId}' to content type '{ToContentTypeId}' using these rules.";
}
