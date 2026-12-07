using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WorldSeed.SchemaTranslation;

/// <summary>Prompt-only projection. Validation and merging always use the full schema.</summary>
internal static class SchemaPromptContext
{
    internal const int MaximumCharacters = 6000;
    private static readonly string[] Collections = ["entityTypes", "valueTypes", "relationships", "rules", "procedures", "validations", "schemaFragments"];
    private static readonly HashSet<string> StopWords = new("a an the and or of to in on is are be by for with from this that has have as at it if".Split(' '), StringComparer.OrdinalIgnoreCase);

    public static (JsonObject? Schema, JsonObject Index) Create(JsonObject? schema, string selectedText, IReadOnlySet<string>? preferredIds = null)
    {
        var index = new JsonObject();
        if (schema is null) return (null, index);
        var definitions = Collections.SelectMany(collection => (schema[collection] as JsonArray)?.OfType<JsonObject>()
            .Select(definition => (Collection: collection, Definition: definition, Id: Id(definition))) ?? [])
            .Where(item => item.Id.Length > 0).ToArray();
        foreach (var collection in Collections)
            index[collection] = new JsonArray(definitions.Where(item => item.Collection == collection).Select(item => (JsonNode?)JsonValue.Create(item.Id)).ToArray());
        var merged = new JsonObject();
        foreach (var item in definitions.Where(item => item.Collection == "entityTypes" && item.Definition["metadata"]?["mergedContentTypeIds"] is JsonArray))
            merged[item.Id] = item.Definition["metadata"]!["mergedContentTypeIds"]!.DeepClone();
        if (merged.Count > 0) index["mergedContentTypeIds"] = merged;
        if (schema.ToJsonString().Length + index.ToJsonString().Length <= MaximumCharacters) return ((JsonObject)schema.DeepClone(), index);

        var result = new JsonObject();
        foreach (var property in new[] { "id", "name", "version" }) result[property] = schema[property]?.DeepClone();
        foreach (var collection in Collections) result[collection] = new JsonArray();
        var terms = Tokens(selectedText);
        var ranked = definitions.Select(item => (Item: item, Score: Tokens(item.Id + " " + (item.Definition["metadata"]?["name"] ?? item.Definition["name"])?.ToString() + " " + item.Definition["metadata"]?["mergedContentTypeIds"]?.ToJsonString()).Count(terms.Contains)))
            .Where(item => item.Score > 0 || preferredIds?.Contains(item.Item.Id) == true)
            .OrderByDescending(item => preferredIds?.Contains(item.Item.Id) == true).ThenByDescending(item => item.Score).ToArray();
        // Keep the complete index on small projects. On large projects it must not crowd
        // every useful definition out of the prompt. The full schema remains the authority
        // for collision checks, references and merging; this is only a retrieval projection.
        var scopedIndex = index.ToJsonString().Length > MaximumCharacters / 3;
        if (scopedIndex)
        {
            index = new JsonObject { ["isPartial"] = true, ["totalDefinitions"] = definitions.Length };
            foreach (var collection in Collections) index[collection] = new JsonArray();
        }
        var byId = definitions.GroupBy(item => item.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var included = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seed in ranked)
        {
            var closure = new HashSet<string>(StringComparer.Ordinal);
            void Visit(string id)
            {
                if (included.Contains(id) || !closure.Add(id) || !byId.TryGetValue(id, out var item)) return;
                foreach (var dependency in References(item.Definition).Where(byId.ContainsKey)) Visit(dependency);
            }
            Visit(seed.Item.Id);
            var candidate = (JsonObject)result.DeepClone();
            var candidateIndex = (JsonObject)index.DeepClone();
            foreach (var id in closure)
                if (byId.TryGetValue(id, out var item))
                {
                    candidate[item.Collection]!.AsArray().Add(item.Definition.DeepClone());
                    if (scopedIndex) AddToIndex(candidateIndex, item.Collection, item.Definition, id);
                }
            if (candidate.ToJsonString().Length + candidateIndex.ToJsonString().Length > MaximumCharacters) continue;
            result = candidate; index = candidateIndex; included.UnionWith(closure);
        }
        // A large definition may not fit in full. Still expose its ID (and retired aliases)
        // when possible so the model can reuse it instead of creating a duplicate.
        if (scopedIndex)
            foreach (var seed in ranked.Where(seed => !included.Contains(seed.Item.Id)))
            {
                var candidate = (JsonObject)index.DeepClone();
                AddToIndex(candidate, seed.Item.Collection, seed.Item.Definition, seed.Item.Id);
                if (result.ToJsonString().Length + candidate.ToJsonString().Length <= MaximumCharacters) index = candidate;
            }
        return (result, index);
    }

    private static void AddToIndex(JsonObject index, string collection, JsonObject definition, string id)
    {
        index[collection]!.AsArray().Add(id);
        if (collection != "entityTypes" || definition["metadata"]?["mergedContentTypeIds"] is not JsonArray aliases) return;
        if (index["mergedContentTypeIds"] is not JsonObject) index["mergedContentTypeIds"] = new JsonObject();
        index["mergedContentTypeIds"]![id] = aliases.DeepClone();
    }

    private static string Id(JsonObject definition) => (definition["metadata"]?["id"] ?? definition["id"])?.GetValue<string>() ?? "";
    private static HashSet<string> Tokens(string text) => Regex.Matches(Regex.Replace(text, "(?<=[a-z0-9])(?=[A-Z])", " "), "[A-Za-z0-9]+")
        .Select(match => match.Value).Where(token => token.Length >= 2 && !StopWords.Contains(token)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    internal static IEnumerable<string> References(JsonNode? node)
    {
        if (node is JsonObject obj)
            foreach (var pair in obj)
            {
                if (pair.Key is "entityTypeId" or "valueTypeId" or "fragmentId")
                { if (pair.Value is JsonValue value && value.TryGetValue<string>(out var id)) yield return id; }
                else if (pair.Key is "allowedEntityTypeIds" or "fragmentIds" && pair.Value is JsonArray ids)
                { foreach (var id in ids.OfType<JsonValue>()) if (id.TryGetValue<string>(out var text)) yield return text; }
                else foreach (var reference in References(pair.Value)) yield return reference;
            }
        else if (node is JsonArray array)
            foreach (var item in array) foreach (var reference in References(item)) yield return reference;
    }
}
