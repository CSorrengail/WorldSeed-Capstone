using System.Text.Json.Nodes;

namespace WorldSeed.SchemaTranslation;

/// <summary>Resolve only unambiguous saved types, including designer-consolidated aliases.</summary>
public static class SchemaStructureDependencies
{
    public static string? Resolve(JsonObject? schema, string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested)) return null;
        var types = (schema?["entityTypes"] as JsonArray)?.OfType<JsonObject>().ToArray() ?? [];
        static string Text(JsonNode? value) => value is JsonValue scalar && scalar.TryGetValue<string>(out var text) ? text : "";
        static string Key(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        static string Id(JsonObject type) => Text(type["metadata"]?["id"] ?? type["id"]);
        var exact = types.Where(type => Id(type) == requested).Select(Id).Distinct(StringComparer.Ordinal).ToArray();
        if (exact.Length == 1) return exact[0];
        var matches = types.Where(type => Key(Id(type)) == Key(requested)
            || Key(Text(type["metadata"]?["name"] ?? type["name"])) == Key(requested)
            || (type["metadata"]?["mergedContentTypeIds"] as JsonArray)?.Any(alias => Text(alias) == requested) == true)
            .Select(Id).Where(id => id.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
