using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WorldSeed.SchemaTranslation;
using WorldSeed.SchemaValidation;
using WorldSeed.WorkingRules;

namespace WorldSeed.GameData;

public sealed record ContentTypeMergeGroup(string TargetTypeId, IReadOnlyList<string> SourceTypeIds, string? TargetName = null);
public sealed record ContentTypeConsolidationRequest(IReadOnlyList<ContentTypeMergeGroup> Groups, string? PreviewFingerprint = null);
public sealed record ContentTypeConsolidationPreview(string Fingerprint, int PreviousTypeCount, int ResultTypeCount,
    int MigratedEntryCount, IReadOnlyList<string> Changes);
public sealed record ContentTypeConsolidationAudit(IReadOnlyList<ContentTypeMergeGroup> Groups, string PreviewFingerprint,
    IReadOnlyList<string> Changes, IReadOnlyList<DefinitionSource>? PreviousDefinitionSources = null,
    IReadOnlyList<ContentTypeFieldMapping>? FieldMappings = null);
public sealed record ContentTypeFieldMapping(string SourceTypeId, string SourcePropertyId, string TargetTypeId, string TargetPropertyId);
public sealed record PreparedContentTypeConsolidation(ContentTypeConsolidationPreview Preview, ProjectSchemaProposal Proposal,
    ActiveGameSchema ActiveSchema, ProjectGameData GameData, SchemaTransitionRecord Transition);

/// <summary>Explicit designer-reviewed migration; suggestions never change project data.</summary>
public static class ContentTypeConsolidationService
{
    public static async Task<PreparedContentTypeConsolidation> ApplyAsync(ProjectSchemaProposal proposal, ActiveGameSchema active,
        ProjectGameData data, WorkingRuleSet rules, ContentTypeConsolidationRequest request,
        IProjectSchemaProposalStore proposals, IActiveGameSchemaStore activeSchemas, IProjectGameDataStore gameData,
        ISchemaTransitionStore transitions, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var prepared = Prepare(proposal, active, data, rules, request.Groups, now);
        if (request.PreviewFingerprint != prepared.Preview.Fingerprint)
            throw new GameDataFormatException("The Project Or Selected Groups Changed Since Preview. Preview The Merge Again Before Applying.");
        try
        {
            await proposals.SaveAsync(prepared.Proposal, cancellationToken);
            await activeSchemas.SaveAsync(prepared.ActiveSchema, cancellationToken);
            await gameData.SaveAsync(prepared.GameData, cancellationToken);
            await transitions.SaveAsync(prepared.Transition, cancellationToken);
        }
        catch (Exception failure)
        {
            var recoveryFailures = new List<Exception>();
            async Task Recover(Func<Task> restore) { try { await restore(); } catch (Exception ex) { recoveryFailures.Add(ex); } }
            await Recover(() => proposals.SaveAsync(proposal, CancellationToken.None));
            await Recover(() => activeSchemas.SaveAsync(active, CancellationToken.None));
            await Recover(() => gameData.SaveAsync(data, CancellationToken.None));
            if (recoveryFailures.Count > 0) throw new AggregateException("Consolidation Failed And Recovery Needs Attention. Stop Editing This Project And Check The Service Log.", new[] { failure }.Concat(recoveryFailures));
            throw;
        }
        return prepared;
    }

    public static IReadOnlyList<ContentTypeMergeGroup> Suggest(JsonObject schema)
    {
        var types = Objects(schema["entityTypes"]).ToArray();
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        string Words(JsonObject type) => " " + Regex.Replace(Regex.Replace(Name(type), "([a-z])([A-Z])", "$1 $2"), "[^a-zA-Z0-9]+", " ").Trim().ToLowerInvariant() + " ";
        var result = new List<ContentTypeMergeGroup>();
        foreach (var target in types.OrderBy(type => Words(type).Length).ThenBy(Name, StringComparer.Ordinal))
        {
            if (claimed.Contains(Id(target))) continue;
            var sources = types.Where(type => Id(type) != Id(target) && !claimed.Contains(Id(type)) && Words(type).Contains(Words(target), StringComparison.Ordinal))
                .Select(Id).ToArray();
            if (sources.Length == 0) continue;
            claimed.Add(Id(target));
            claimed.UnionWith(sources);
            result.Add(new(Id(target), sources));
        }
        return result;
    }

    public static PreparedContentTypeConsolidation Prepare(ProjectSchemaProposal proposal, ActiveGameSchema active,
        ProjectGameData data, WorkingRuleSet rules, IReadOnlyList<ContentTypeMergeGroup> groups, DateTimeOffset now)
    {
        if (groups is null || groups.Count == 0) throw new GameDataFormatException("Select At Least One Content-Type Group To Merge.");
        if (proposal.ProjectId != active.ProjectId || data.ProjectId != active.ProjectId || rules.ProjectId != active.ProjectId)
            throw new GameDataFormatException("Consolidation Inputs Must Belong To The Same Project.");
        if (proposal.WorkingRuleSetId != rules.Id || proposal.WorkingRuleSetRevision != rules.Revision || active.WorkingRuleSetId != rules.Id || active.WorkingRuleSetRevision != rules.Revision)
            throw new GameDataFormatException("Process The Current Rules And Activate The Updated Schema Before Consolidating Content Types.");
        var schema = JsonNode.Parse(active.SchemaJson)!.AsObject();
        if (!JsonNode.DeepEquals(schema, JsonNode.Parse(proposal.SchemaJson)))
            throw new GameDataFormatException("The Saved Schema Proposal Has Unactivated Changes. Review And Activate It Before Consolidation; Nothing Was Overwritten.");
        RequireValid(new GameSchemaValidator().Validate(schema), "The Existing Schema Needs Repair Before Consolidation");
        RequireValid(GameDataService.Validate(active, data), "Existing Game Data Must Validate Before Consolidation");
        var fingerprint = SchemaRuleAccounting.Fingerprint(JsonSerializer.SerializeToNode(new { proposal, active, data, rules, groups })!);
        var entities = schema["entityTypes"]!.AsArray();
        var types = Objects(entities).ToDictionary(Id, StringComparer.Ordinal);
        var typeMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            if (group is null || string.IsNullOrWhiteSpace(group.TargetTypeId) || group.SourceTypeIds is not { Count: > 0 } || group.SourceTypeIds.Any(string.IsNullOrWhiteSpace))
                throw new GameDataFormatException("Each Merge Group Needs An Existing Target And At Least One Source Type.");
            var ids = group.SourceTypeIds?.Append(group.TargetTypeId).ToArray() ?? [];
            if (ids.Length < 2 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length || ids.Any(id => !types.ContainsKey(id) || !claimed.Add(id)))
                throw new GameDataFormatException("Each Merge Group Needs A Different Existing Target And Source Types; Groups Must Not Overlap.");
            foreach (var id in group.SourceTypeIds!) typeMap.Add(id, group.TargetTypeId);
        }
        string Mapped(string id) => typeMap.GetValueOrDefault(id, id);
        var changes = new List<string>();
        var variantSources = new List<(string ValueTypeId, string TargetId)>();
        var fieldMappings = new List<ContentTypeFieldMapping>();
        var root = JsonNode.Parse(data.DataJson)!.AsObject();
        var migratedCount = 0;
        var allIds = AllObjects(schema).Select(Id).Where(id => id.Length > 0).ToHashSet(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var target = types[group.TargetTypeId];
            var members = group.SourceTypeIds.Prepend(group.TargetTypeId).Select(id => types[id]).ToArray();
            var originalNames = members.ToDictionary(Id, Name, StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(group.TargetName)) target["metadata"]!["name"] = group.TargetName.Trim();
            var memberFields = members.Select(member => EffectiveFields(schema, member)).ToArray();
            var merged = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            var mappings = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var variants = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (var memberIndex = 0; memberIndex < members.Length; memberIndex++)
            {
                var member = members[memberIndex];
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                mappings[Id(member)] = map;
                foreach (var (id, field) in memberFields[memberIndex])
                {
                    if (!variants.TryGetValue(id, out var existing)) variants[id] = existing = [];
                    var destinationId = existing.FirstOrDefault(candidate => JsonNode.DeepEquals(Contract(merged[candidate]), Contract(field)));
                    if (destinationId is null)
                    {
                        destinationId = existing.Count == 0 ? id : Unique(Id(member) + "." + id, allIds);
                        allIds.Add(destinationId);
                        var copy = (JsonObject)field.DeepClone();
                        copy["metadata"]!["id"] = destinationId;
                        if (destinationId != id)
                        {
                            copy["metadata"]!["name"] = Name(field) + " (" + Name(member) + ")";
                            changes.Add($"{Name(target)}: Keep The Different '{Name(field)}' Definition From {Name(member)} As A Separate Field Named '{Name(copy)}'. Its Type, Constraints, Defaults And Existing Values Are Preserved.");
                        }
                        merged[destinationId] = copy;
                        existing.Add(destinationId);
                    }
                    map[id] = destinationId;
                    fieldMappings.Add(new(Id(member), id, group.TargetTypeId, destinationId));
                }
            }
            var optionalized = new List<string>();
            foreach (var (id, field) in merged)
            {
                var required = members.Select((member, index) => (Map: mappings[Id(member)], Fields: memberFields[index]))
                    .All(member => member.Map.Any(pair => pair.Value == id && member.Fields[pair.Key]["required"]?.GetValue<bool>() == true));
                if (!required && field["required"]?.GetValue<bool>() == true) optionalized.Add(id);
                field["required"] = required;
            }
            // Keep the original variant as explicit data instead of losing its category on retyping.
            var variantId = Unique(group.TargetTypeId + "-original-type", allIds);
            allIds.Add(variantId);
            var valueTypeId = Unique(group.TargetTypeId + "-variants", allIds);
            allIds.Add(valueTypeId);
            if (schema["valueTypes"] is null) schema["valueTypes"] = new JsonArray();
            var valueTypes = schema["valueTypes"]!.AsArray();
            valueTypes.Add(new JsonObject { ["metadata"] = new JsonObject { ["id"] = valueTypeId, ["name"] = Name(target) + " Variant" },
                ["kind"] = "enumeration", ["entries"] = new JsonArray(members.Select(member => (JsonNode?)new JsonObject { ["id"] = Id(member), ["name"] = originalNames[Id(member)] }).ToArray()) });
            variantSources.Add((valueTypeId, group.TargetTypeId));
            merged[variantId] = new JsonObject { ["metadata"] = new JsonObject { ["id"] = variantId, ["name"] = "Original Content Type" },
                ["valueType"] = new JsonObject { ["kind"] = "definedValueType", ["valueTypeId"] = valueTypeId }, ["required"] = false, ["nullable"] = false };
            target.Remove("fragmentIds");
            target["properties"] = new JsonArray(merged.Values.Select(field => (JsonNode?)field).ToArray());
            var aliases = members.SelectMany(member => Strings(member["metadata"]?["mergedContentTypeIds"]).Append(Id(member)))
                .Where(id => id != group.TargetTypeId).Distinct(StringComparer.Ordinal).ToArray();
            target["metadata"]!["mergedContentTypeIds"] = new JsonArray(aliases.Select(id => (JsonNode?)JsonValue.Create(id)).ToArray());
            foreach (var instance in Objects(root["entityInstances"]))
            {
                var oldType = instance["entityTypeId"]?.GetValue<string>() ?? "";
                if (!members.Any(member => Id(member) == oldType)) continue;
                instance["entityTypeId"] = group.TargetTypeId;
                var values = new JsonObject();
                foreach (var pair in instance["values"]!.AsObject()) values[mappings[oldType].GetValueOrDefault(pair.Key, pair.Key)] = pair.Value?.DeepClone();
                values[variantId] = oldType;
                instance["values"] = values;
                migratedCount++;
            }
            foreach (var sourceId in group.SourceTypeIds) entities.Remove(types[sourceId]);
            changes.Add($"Merge {string.Join(", ", members.Skip(1).Select(Name))} Into {Name(target)}. Keep {merged.Count - 1} Fields And Record Each Existing Entry's Original Type.");
            if (optionalized.Count > 0) changes.Add($"{Name(target)}: {optionalized.Count} Variant-Specific Required Fields Become Optional On The Shared Type. Original Working Rules Remain Unchanged.");
            changes.Add($"{Name(target)}: References To A Merged Variant Now Accept The Shared Type. Review Variant-Specific Restrictions In The Working Rules.");
        }
        RewritePropertyTargets(schema, fieldMappings);
        RewriteTypeReferences(schema, typeMap);
        RequireValid(new GameSchemaValidator().Validate(schema), "The Selected Merge Would Leave Invalid Schema References");
        var sources = proposal.DefinitionSources.GroupBy(source => Mapped(source.DefinitionId), StringComparer.Ordinal)
            .Select(group => new DefinitionSource(group.Key, group.SelectMany(source => source.WorkingRuleIds).Distinct(StringComparer.Ordinal).ToArray())).ToList();
        foreach (var variant in variantSources)
            sources.Add(new DefinitionSource(variant.ValueTypeId, sources.FirstOrDefault(source => source.DefinitionId == variant.TargetId)?.WorkingRuleIds ?? []));
        var assessments = (proposal.RuleAssessments ?? []).ToList();
        foreach (var assessment in SchemaRuleAccounting.CurrentAssessments(proposal, rules).Values)
        {
            var outcome = assessment.Outcome with { DefinitionIds = assessment.Outcome.DefinitionIds.Select(Mapped).Distinct(StringComparer.Ordinal).ToArray() };
            assessments.Add(SchemaRuleAccounting.Bind(outcome, rules, schema, now));
        }
        var updatedProposal = proposal with { SchemaJson = schema.ToJsonString(), UpdatedAt = now,
            Summary = "Designer-Reviewed Content-Type Consolidation. " + string.Join(" ", changes), DefinitionSources = sources, RuleAssessments = assessments };
        SchemaRuleAccounting.ValidateHistory(updatedProposal, rules, proposal);
        var updatedActive = active with { SchemaJson = schema.ToJsonString(), Revision = active.Revision + 1, UpdatedAt = now };
        var updatedData = data with { ActiveGameSchemaRevision = updatedActive.Revision, DataJson = root.ToJsonString(), UpdatedAt = now };
        RequireValid(GameDataService.Validate(updatedActive, updatedData), "The Selected Merge Would Invalidate Saved Entries Or Relationships");
        var preview = new ContentTypeConsolidationPreview(fingerprint, types.Count, entities.Count, migratedCount, changes);
        var audit = new ContentTypeConsolidationAudit(groups.Select(group => group with { SourceTypeIds = group.SourceTypeIds.ToArray() }).ToArray(), fingerprint, changes,
            proposal.DefinitionSources.Select(source => source with { WorkingRuleIds = source.WorkingRuleIds.ToArray() }).ToArray(), fieldMappings);
        var transition = new SchemaTransitionRecord("schema-consolidation-" + Guid.NewGuid().ToString("N"), active.ProjectId, "0.1", proposal.Id,
            active.Revision, updatedActive.Revision, SchemaTransitionKind.ContentTypeConsolidation, active.SchemaJson, data.DataJson,
            updatedActive.SchemaJson, updatedData.DataJson, now, audit);
        return new(preview, updatedProposal, updatedActive, updatedData, transition);
    }

    private static void RewritePropertyTargets(JsonObject schema, IReadOnlyList<ContentTypeFieldMapping> mappings)
    {
        foreach (var definition in Objects(schema["rules"]).Concat(Objects(schema["validations"])))
            foreach (var target in Objects(definition["targets"]))
            {
                if (target["propertyIds"] is not JsonArray properties) continue;
                var scope = Strings(target["definitionIds"]).ToHashSet(StringComparer.Ordinal);
                var ids = new List<string>();
                foreach (var propertyId in Strings(properties))
                {
                    var mapped = mappings.Where(mapping => mapping.SourcePropertyId == propertyId && (scope.Count == 0 || scope.Contains(mapping.SourceTypeId))).ToArray();
                    ids.AddRange(mapped.Select(mapping => mapping.TargetPropertyId));
                    // Unscoped targets keep their original meaning for unrelated owners too.
                    if (mapped.Length == 0 || scope.Count == 0 || scope.Any(id => !mappings.Any(mapping => mapping.SourceTypeId == id))) ids.Add(propertyId);
                }
                target["propertyIds"] = new JsonArray(ids.Distinct(StringComparer.Ordinal).Select(id => (JsonNode?)JsonValue.Create(id)).ToArray());
            }
    }

    private static void RewriteTypeReferences(JsonNode? node, IReadOnlyDictionary<string, string> map)
    {
        if (node is JsonObject obj)
            foreach (var pair in obj.ToArray())
            {
                if (pair.Key is "entityTypeId" && pair.Value is JsonValue value && value.TryGetValue<string>(out var id) && map.TryGetValue(id, out var target)) obj[pair.Key] = target;
                else if (pair.Key is "allowedEntityTypeIds" or "definitionIds" && pair.Value is JsonArray array)
                    obj[pair.Key] = new JsonArray(Strings(array).Select(id => map.GetValueOrDefault(id, id)).Distinct(StringComparer.Ordinal).Select(id => (JsonNode?)JsonValue.Create(id)).ToArray());
                else RewriteTypeReferences(pair.Value, map);
            }
        else if (node is JsonArray array) foreach (var child in array) RewriteTypeReferences(child, map);
    }

    private static Dictionary<string, JsonObject> EffectiveFields(JsonObject schema, JsonObject owner)
    {
        var fragments = Objects(schema["schemaFragments"]).ToDictionary(Id);
        var fields = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var id in Strings(owner["fragmentIds"]))
            if (fragments.TryGetValue(id, out var fragment)) foreach (var field in Objects(fragment["properties"])) fields[Id(field)] = field;
        foreach (var field in Objects(owner["properties"])) fields[Id(field)] = field;
        return fields;
    }
    private static JsonObject Contract(JsonObject field)
    {
        var contract = new JsonObject { ["valueType"] = field["valueType"]?.DeepClone(), ["nullable"] = field["nullable"]?.GetValue<bool>() == true };
        if (field["constraints"] is JsonObject { Count: > 0 } constraints) contract["constraints"] = constraints.DeepClone();
        if (field["defaultValue"] is { } defaultValue) contract["defaultValue"] = defaultValue.DeepClone();
        return contract;
    }
    private static IEnumerable<JsonObject> AllObjects(JsonNode? node)
    {
        if (node is JsonObject obj) { yield return obj; foreach (var child in obj.SelectMany(pair => AllObjects(pair.Value))) yield return child; }
        else if (node is JsonArray array) foreach (var child in array.SelectMany(AllObjects)) yield return child;
    }
    private static string Unique(string seed, HashSet<string> ids) { var id = seed; for (var suffix = 2; ids.Contains(id); suffix++) id = seed + "-" + suffix; return id; }
    private static void RequireValid(SchemaValidationResult result, string prefix) { if (!result.IsValid) throw new GameDataFormatException(prefix + ": " + string.Join("; ", result.Issues.Take(8).Select(issue => issue.Path + ": " + issue.Message))); }
    private static IEnumerable<JsonObject> Objects(JsonNode? nodes) => (nodes as JsonArray ?? []).OfType<JsonObject>();
    private static IEnumerable<string> Strings(JsonNode? nodes) => (nodes as JsonArray ?? []).Select(node => node!.GetValue<string>());
    private static string Id(JsonObject node) => node["metadata"]?["id"]?.GetValue<string>() ?? node["id"]?.GetValue<string>() ?? "";
    private static string Name(JsonObject node) => node["metadata"]?["name"]?.GetValue<string>() ?? node["name"]?.GetValue<string>() ?? Id(node);
}
