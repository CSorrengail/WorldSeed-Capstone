using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Text.Json.Nodes;

namespace WorldSeed.App;

/// <summary>Schema-owned fields only; unknown values remain intact in the advanced editor.</summary>
internal static class GameDataEntryForm
{
    private sealed record Choice(string Id, string Name) { public override string ToString() => Name; }
    public static StackPanel Build(JsonObject schema, JsonObject entry, Action changed, JsonArray? instances = null)
    {
        var types = Index(schema["entityTypes"]); var values = entry["values"] as JsonObject;
        var panel = new StackPanel { Spacing = 12 };
        if (values is null || !types.TryGetValue(Text(entry["entityTypeId"]), out var owner)) return panel;
        panel.Children.Add(new TextBlock { Text = Text(owner["metadata"]?["name"]), FontSize = 20 });
        panel.Children.Add(new TextBlock { Text = Text(owner["metadata"]?["description"]), TextWrapping = TextWrapping.Wrap });
        var fragments = Index(schema["schemaFragments"]);
        var properties = new Dictionary<string, JsonObject>();
        foreach (var id in (owner["fragmentIds"] as JsonArray ?? []).Select(Text))
            if (fragments.TryGetValue(id, out var fragment)) foreach (var property in Index(fragment["properties"])) properties[property.Key] = property.Value;
        foreach (var property in Index(owner["properties"])) properties[property.Key] = property.Value;
        Fields(panel, properties, values, schema, changed, 0, instances);
        if (properties.Count == 0) panel.Children.Add(new TextBlock { Text = "This Content Type Has No Defined Fields. Review Its Schema Before Creating Entries.", TextWrapping = TextWrapping.Wrap });
        return panel;
    }

    private static void Fields(StackPanel panel, IReadOnlyDictionary<string, JsonObject> properties, JsonObject values, JsonObject schema, Action changed, int depth, JsonArray? instances)
    {
        foreach (var (id, property) in properties)
        {
            var row = new StackPanel { Spacing = 4, Tag = id };
            var required = property["required"]?.GetValue<bool>() == true;
            row.Children.Add(new TextBlock { Text = Text(property["metadata"]?["name"]) + (required ? " (Required)" : " (Optional)"), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            var description = Text(property["metadata"]?["description"]);
            if (description.Length > 0) row.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Opacity = .7 });
            var type = property["valueType"] as JsonObject ?? new JsonObject();
            var input = Input(type, values[id], value => { values[id] = value; changed(); }, schema, depth, instances);
            void RefreshInput(bool enabled)
            {
                row.Children.Remove(input);
                input = Input(type, values[id], value => { values[id] = value; changed(); }, schema, depth, instances);
                input.IsEnabled = enabled;
                row.Children.Add(input);
            }
            if (!required)
            {
                var include = new CheckBox { Content = "Include This Field", IsChecked = values.ContainsKey(id) };
                input.IsEnabled = include.IsChecked == true;
                include.IsCheckedChanged += (_, _) =>
                {
                    input.IsEnabled = include.IsChecked == true;
                    if (include.IsChecked == true) values[id] = property["defaultValue"]?.DeepClone() ?? Default(type, schema, depth);
                    else values.Remove(id);
                    RefreshInput(include.IsChecked == true);
                    changed();
                };
                row.Children.Add(include);
            }
            if (required && property["nullable"]?.GetValue<bool>() == true)
            {
                var unset = new CheckBox { Content = "No Value", IsChecked = values.ContainsKey(id) && values[id] is null };
                if (unset.IsChecked == true) input.IsEnabled = false;
                unset.IsCheckedChanged += (_, _) => { values[id] = unset.IsChecked == true ? null : Default(type, schema, depth); RefreshInput(unset.IsChecked != true); changed(); };
                row.Children.Add(unset);
            }
            row.Children.Add(input);
            panel.Children.Add(row);
        }
    }

    private static Control Input(JsonObject type, JsonNode? value, Action<JsonNode?> set, JsonObject schema, int depth, JsonArray? instances)
    {
        if (depth > 6) return new TextBlock { Text = "Deeply Nested Value — Available In Advanced JSON.", TextWrapping = TextWrapping.Wrap };
        var kind = Text(type["kind"]);
        if (kind == "definedValueType" && Index(schema["valueTypes"]).TryGetValue(Text(type["valueTypeId"]), out var definition))
        {
            var definitionKind = Text(definition["kind"]);
            if (definitionKind == "alias") return Input(definition["targetType"]!.AsObject(), value, set, schema, depth + 1, instances);
            if (definitionKind == "enumeration")
            {
                var options = (definition["entries"] as JsonArray ?? []).OfType<JsonObject>().Select(item => new Choice(Text(item["id"]), Text(item["name"]))).ToArray();
                var combo = new ComboBox { ItemsSource = options, HorizontalAlignment = HorizontalAlignment.Stretch, SelectedItem = options.FirstOrDefault(item => item.Id == Text(value)), PlaceholderText = "Choose A Value" };
                combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is Choice choice) set(JsonValue.Create(choice.Id)); };
                return combo;
            }
            if (definitionKind == "record")
            {
                var nested = value?.DeepClone() as JsonObject ?? new JsonObject(); var panel = new StackPanel { Spacing = 8, Margin = new Avalonia.Thickness(12, 0, 0, 0) };
                Fields(panel, Index(definition["properties"]), nested, schema, () => set(nested.DeepClone()), depth + 1, instances);
                return panel;
            }
        }
        if (kind == "reference")
        {
            var allowed = (type["allowedEntityTypeIds"] as JsonArray ?? []).Select(Text).ToHashSet(StringComparer.Ordinal);
            var options = (instances ?? []).OfType<JsonObject>().Where(item => allowed.Contains(Text(item["entityTypeId"])))
                .Select(item => new Choice(Text(item["id"]), string.IsNullOrWhiteSpace(Text(item["values"]?["name"])) ? "Unnamed Entry (" + Text(item["id"]) + ")" : Text(item["values"]?["name"]))).ToArray();
            var combo = new ComboBox { ItemsSource = options, SelectedItem = options.FirstOrDefault(item => item.Id == Text(value)), PlaceholderText = options.Length == 0 ? "No Matching Saved Entries" : "Choose A Saved Entry", HorizontalAlignment = HorizontalAlignment.Stretch };
            combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is Choice choice) set(JsonValue.Create(choice.Id)); };
            return combo;
        }
        if (kind == "primitive")
        {
            var name = Text(type["name"]);
            if (name == "boolean")
            {
                var check = new CheckBox { Content = "Enabled", IsChecked = value?.ToJsonString() == "true" };
                check.IsCheckedChanged += (_, _) => set(JsonValue.Create(check.IsChecked == true)); return check;
            }
            if (name is "integer" or "decimal" or "number")
            {
                var number = new NumericUpDown { Value = decimal.TryParse(value?.ToJsonString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var initial) ? initial : null, Increment = name == "integer" ? 1 : .1m, FormatString = name == "integer" ? "0" : "0.########", HorizontalAlignment = HorizontalAlignment.Stretch };
                number.ValueChanged += (_, _) => set(number.Value is { } current ? name == "integer" && current >= long.MinValue && current <= long.MaxValue && decimal.Truncate(current) == current ? JsonValue.Create((long)current) : JsonValue.Create(current) : null); return number;
            }
            var text = new TextBox { Text = Text(value), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 36 };
            text.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) set(JsonValue.Create(text.Text ?? "")); }; return text;
        }
        if (kind == "collection" && Text(type["itemType"]?["kind"]) == "primitive" && Text(type["itemType"]?["name"]) == "string")
        {
            var lines = new TextBox { Text = string.Join("\n", (value as JsonArray ?? []).Select(Text)), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 72, PlaceholderText = "One Value Per Line" };
            lines.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) set(new JsonArray((lines.Text ?? "").Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => (JsonNode?)JsonValue.Create(line)).ToArray())); };
            return lines;
        }
        var container = new StackPanel { Spacing = 4 };
        container.Children.Add(new TextBlock { Text = "This Structured Value Is Preserved. Edit It In Advanced Entry JSON.", TextWrapping = TextWrapping.Wrap, Opacity = .7 });
        container.Children.Add(new TextBox { Text = value?.ToJsonString() ?? "No Value", IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 48 });
        return container;
    }

    private static JsonNode? Default(JsonObject type, JsonObject schema, int depth)
    {
        if (depth > 6) return null;
        if (Text(type["kind"]) == "definedValueType" && Index(schema["valueTypes"]).TryGetValue(Text(type["valueTypeId"]), out var definition))
            return Text(definition["kind"]) switch { "record" => new JsonObject(), "alias" => Default(definition["targetType"]!.AsObject(), schema, depth + 1), _ => null };
        return Text(type["kind"]) switch { "collection" => new JsonArray(), "map" => new JsonObject(), "primitive" => Text(type["name"]) switch { "boolean" => JsonValue.Create(false), "integer" or "decimal" or "number" => JsonValue.Create(0), _ => JsonValue.Create("") }, _ => null };
    }
    private static Dictionary<string, JsonObject> Index(JsonNode? node) => (node as JsonArray ?? []).OfType<JsonObject>().ToDictionary(item => Text(item["metadata"]?["id"]), StringComparer.Ordinal);
    private static string Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : "";
}
