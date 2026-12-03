using System.Text.Json.Nodes;

namespace WorldSeed.Content;

/// <summary>Projects the selected game's data shape into the local model's output grammar.</summary>
internal sealed class ContentRuntimeResponseSchema(JsonObject schema)
{
    private readonly Dictionary<string, JsonObject> _types = Index(schema["valueTypes"]);
    private readonly Dictionary<string, JsonObject> _fragments = Index(schema["schemaFragments"]);
    private readonly JsonObject _definitions = new();
    private readonly Dictionary<string, string> _definitionKeys = new(StringComparer.Ordinal);

    internal void Apply(JsonObject response, string entityTypeId)
    {
        var entity = Index(schema["entityTypes"]).GetValueOrDefault(entityTypeId)
            ?? throw new ArgumentException("The selected content type is missing from the active schema.");
        response["properties"]!["candidate"]!["properties"]!["values"] = ObjectShape(entity, true);
        if (_definitions.Count > 0) response["$defs"] = _definitions;
    }

    private JsonObject ObjectShape(JsonObject owner, bool includeFragments = false)
    {
        var members = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        if (includeFragments)
            foreach (var fragmentId in (owner["fragmentIds"] as JsonArray ?? []).Select(node => node?.GetValue<string>()))
                if (fragmentId is not null && _fragments.TryGetValue(fragmentId, out var fragment))
                    foreach (var member in Index(fragment["properties"])) members[member.Key] = member.Value;
        foreach (var member in Index(owner["properties"])) members[member.Key] = member.Value;
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var (id, member) in members)
        {
            var shape = ValueShape(member["valueType"] as JsonObject);
            if (member["constraints"] is JsonObject constraints)
                foreach (var (source, target) in new[] { ("minimum", "minimum"), ("maximum", "maximum"),
                    ("minimumLength", "minLength"), ("maximumLength", "maxLength"), ("pattern", "pattern"), ("distinctItems", "uniqueItems") })
                    if (constraints[source] is { } constraint) shape[target] = constraint.DeepClone();
            properties[id] = member["nullable"]?.GetValue<bool>() == true
                ? new JsonObject { ["anyOf"] = new JsonArray(shape, new JsonObject { ["type"] = "null" }) } : shape;
            if (member["required"]?.GetValue<bool>() == true && member["defaultValue"] is null) required.Add(id);
        }
        return new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["properties"] = properties, ["required"] = required };
    }

    private JsonObject ValueShape(JsonObject? type)
    {
        switch (type?["kind"]?.GetValue<string>())
        {
            case "primitive":
                var primitive = type["name"]?.GetValue<string>();
                return primitive == "any" ? new JsonObject() : new JsonObject { ["type"] = primitive switch
                { "integer" => "integer", "decimal" => "number", "boolean" => "boolean", _ => "string" } };
            case "definedValueType":
                var id = type["valueTypeId"]?.GetValue<string>();
                if (id is null || !_types.TryGetValue(id, out var definition))
                    throw new ArgumentException($"Referenced value type '{id}' is missing from the active schema.");
                if (!_definitionKeys.TryGetValue(id, out var key))
                {
                    key = "v" + _definitionKeys.Count;
                    _definitionKeys[id] = key;
                    _definitions[key] = new JsonObject();
                    _definitions[key] = definition["kind"]?.GetValue<string>() switch
                    {
                        "enumeration" => new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(
                            (definition["entries"] as JsonArray ?? []).OfType<JsonObject>()
                            .Select(entry => (JsonNode?)JsonValue.Create(Id(entry))).ToArray()) },
                        "record" => ObjectShape(definition),
                        "alias" => ValueShape(definition["targetType"] as JsonObject),
                        _ => throw new ArgumentException($"Unsupported value type '{id}'.")
                    };
                }
                return new JsonObject { ["$ref"] = "#/$defs/" + key };
            case "collection":
                var array = new JsonObject { ["type"] = "array", ["items"] = ValueShape(type["itemType"] as JsonObject) };
                if (type["minimumItems"] is { } min) array["minItems"] = min.DeepClone();
                if (type["maximumItems"] is { } max) array["maxItems"] = max.DeepClone();
                return array;
            case "map":
                return new JsonObject { ["type"] = "object", ["additionalProperties"] = ValueShape(type["valueType"] as JsonObject) };
            case "union":
                return new JsonObject { ["anyOf"] = new JsonArray((type["options"] as JsonArray ?? []).OfType<JsonObject>()
                    .Select(option => (JsonNode?)ValueShape(option)).ToArray()) };
            case "reference":
                return new JsonObject { ["type"] = "string" };
            default:
                throw new ArgumentException("A property is missing its runtime value type.");
        }
    }

    private static string? Id(JsonObject node) => node["metadata"]?["id"]?.GetValue<string>() ?? node["id"]?.GetValue<string>();
    private static Dictionary<string, JsonObject> Index(JsonNode? nodes) => (nodes as JsonArray ?? []).OfType<JsonObject>()
        .Where(node => Id(node) is not null).ToDictionary(node => Id(node)!, StringComparer.Ordinal);
}
