using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http.Json;
using WorldSeed.App;
using WorldSeed.DesignSessions;
using WorldSeed.GameData;

namespace WorldSeed.Qa.Tests;

public class GameDataFormTests
{
    private const string Schema = """{"id":"schema","name":"Game","version":"1","entityTypes":[{"metadata":{"id":"place","name":"Place"},"properties":[{"metadata":{"id":"name","name":"Name"},"valueType":{"kind":"primitive","name":"string"},"required":true,"nullable":false},{"metadata":{"id":"rating","name":"Rating"},"valueType":{"kind":"primitive","name":"integer"},"required":false,"nullable":false},{"metadata":{"id":"mood","name":"Mood"},"valueType":{"kind":"definedValueType","valueTypeId":"moods"},"required":true,"nullable":false}]}],"valueTypes":[{"metadata":{"id":"moods","name":"Moods"},"kind":"enumeration","entries":[{"id":"calm","name":"Calm"},{"id":"tense","name":"Tense"}]}]}""";
    private const string Entry = """{"id":"place-1","entityTypeId":"place","values":{"name":"A Hamlet","mood":"calm","unknown":"Preserve Me"}}""";
    private static StackPanel Row(StackPanel form, string id) => form.Children.OfType<StackPanel>().Single(panel => Equals(panel.Tag, id));

    [AvaloniaFact]
    public void Form_edits_text_and_enum_ID_and_optional_numbers_without_losing_unknown_values()
    {
        var entry = JsonNode.Parse(Entry)!.AsObject(); var calls = 0;
        var form = GameDataEntryForm.Build(JsonNode.Parse(Schema)!.AsObject(), entry, () => calls++);
        Row(form, "name").Children.OfType<TextBox>().Single().Text = "A Haven";
        var mood = Row(form, "mood").Children.OfType<ComboBox>().Single(); mood.SelectedIndex = 1;
        var rating = Row(form, "rating"); rating.Children.OfType<CheckBox>().Single().IsChecked = true;
        rating.Children.OfType<NumericUpDown>().Single().Value = 7;
        Assert.Equal("A Haven", entry["values"]!["name"]!.GetValue<string>());
        Assert.Equal("tense", entry["values"]!["mood"]!.GetValue<string>());
        Assert.Equal(7L, entry["values"]!["rating"]!.GetValue<long>());
        rating.Children.OfType<CheckBox>().Single().IsChecked = false;
        Assert.Null(entry["values"]!["rating"]);
        Assert.Equal("Preserve Me", entry["values"]!["unknown"]!.GetValue<string>());
        Assert.True(calls >= 4);
    }

    [AvaloniaFact]
    public void Nested_record_and_reference_fields_preserve_declared_shapes()
    {
        var schema = JsonNode.Parse(Schema)!.AsObject();
        schema["valueTypes"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"details","name":"Details"},"kind":"record","properties":[{"metadata":{"id":"note","name":"Note"},"valueType":{"kind":"primitive","name":"string"},"required":true,"nullable":false}]}"""));
        var properties = schema["entityTypes"]![0]!["properties"]!.AsArray();
        properties.Add(JsonNode.Parse("""{"metadata":{"id":"details","name":"Details"},"valueType":{"kind":"definedValueType","valueTypeId":"details"},"required":true,"nullable":false}"""));
        properties.Add(JsonNode.Parse("""{"metadata":{"id":"neighbor","name":"Neighbor"},"valueType":{"kind":"reference","allowedEntityTypeIds":["place"]},"required":false,"nullable":false}"""));
        var entry = JsonNode.Parse(Entry)!.AsObject(); entry["values"]!["details"] = new JsonObject { ["note"] = "Original" };
        var candidates = JsonNode.Parse("""[{"id":"other","entityTypeId":"place","values":{"name":"Other Haven"}}]""")!.AsArray();
        var form = GameDataEntryForm.Build(schema, entry, () => { }, candidates);
        var nested = Row(form, "details").Children.OfType<StackPanel>().Single();
        Row(nested, "note").Children.OfType<TextBox>().Single().Text = "Updated";
        var reference = Row(form, "neighbor"); reference.Children.OfType<CheckBox>().Single().IsChecked = true;
        reference.Children.OfType<ComboBox>().Single().SelectedIndex = 0;
        Assert.Equal("Updated", entry["values"]!["details"]!["note"]!.GetValue<string>());
        Assert.Equal("other", entry["values"]!["neighbor"]!.GetValue<string>());
    }

    [AvaloniaFact]
    public async Task Searching_160_types_creates_only_the_selected_type_and_form_edits_are_saved()
    {
        var schema = JsonNode.Parse(Schema)!.AsObject();
        for (var i = 0; i < 159; i++) schema["entityTypes"]!.AsArray().Add(JsonNode.Parse($$"""{"metadata":{"id":"type{{i}}","name":"Other {{i}}"},"properties":[]}"""));
        var now = DateTimeOffset.UtcNow; var handler = new SaveHandler();
        using var model = new HttpClient(); using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new MainWindow(model, api);
        try
        {
            Set(window, "_project", DesignProjectService.Create("form-project", "Form"));
            Set(window, "_activeGameSchema", new ActiveGameSchema("active", "form-project", "0.1", "Game", schema.ToJsonString(), "proposal", "rules", 1, 1, now, now));
            Set(window, "_projectGameData", new ProjectGameData("data", "form-project", "0.1", "active", 1, """{"id":"data","gameSchemaId":"schema","gameSchemaVersion":"1","entityInstances":[],"relationshipInstances":[]}""", now, now));
            Invoke(window, "RefreshGameDataView");
            Assert.Equal(160, window.FindControl<ListBox>("GameDataEntityTypeList")!.ItemCount);
            window.FindControl<TextBox>("GameDataTypeSearch")!.Text = "Place";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var list = window.FindControl<ListBox>("GameDataEntityTypeList")!; Assert.Equal(1, list.ItemCount); list.SelectedIndex = 0;
            typeof(MainWindow).GetMethod("AddGameDataEntity_Click", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [null, new Avalonia.Interactivity.RoutedEventArgs()]);
            var editor = window.FindControl<TextBox>("GameDataEntityEditor")!;
            Assert.Equal("place", JsonNode.Parse(editor.Text!)!["entityTypeId"]!.GetValue<string>());
            var form = window.FindControl<StackPanel>("GameDataFieldsPanel")!.Children.OfType<StackPanel>().Single();
            Row(form, "name").Children.OfType<TextBox>().Single().Text = "Saved Haven";
            var validJson = editor.Text;
            editor.Text = "{";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            editor.Text = validJson;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Single(window.FindControl<StackPanel>("GameDataFieldsPanel")!.Children.OfType<StackPanel>());
            await window.SaveGameDataAsync();
            Assert.NotNull(handler.Saved);
            var stored = JsonNode.Parse(handler.Saved!.DataJson)!;
            Assert.Single(stored["entityInstances"]!.AsArray());
            Assert.Equal("Saved Haven", stored["entityInstances"]![0]!["values"]!["name"]!.GetValue<string>());
            Set(window, "_projectGameData", handler.Saved);
            Invoke(window, "RefreshGameDataView");
            Assert.Contains("Saved Haven", window.FindControl<ListBox>("GameDataEntityList")!.SelectedItem!.ToString());
        }
        finally { window.Close(); }
    }

    private static void Set(MainWindow window, string name, object value) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, value);
    private static void Invoke(MainWindow window, string name) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, null);
    private sealed class SaveHandler : HttpMessageHandler
    {
        public ProjectGameData? Saved { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.EndsWith("/game-data", request.RequestUri!.AbsolutePath);
            Saved = await request.Content!.ReadFromJsonAsync<ProjectGameData>(cancellationToken: cancellationToken);
            return new(HttpStatusCode.NoContent);
        }
    }
}
