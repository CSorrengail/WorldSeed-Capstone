using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using WorldSeed.App;
using WorldSeed.GameData;
using WorldSeed.LlmIntegration;

namespace WorldSeed.Qa.Tests;

public class ContentTypeConsolidationWorkspaceTests
{
    private static JsonObject Schema() => JsonNode.Parse("""{"entityTypes":[{"metadata":{"id":"scene","name":"Scene"}},{"metadata":{"id":"scenePrompt","name":"Scene Prompt"}},{"metadata":{"id":"sceneOutcome","name":"Scene Outcome"}}]}""")!.AsObject();

    [AvaloniaFact]
    public async Task Manual_filter_keeps_hidden_selections_target_and_picker_width()
    {
        var handler = new PreviewApi();
        using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new ContentTypeConsolidationWindow("project", Schema(), api);
        try
        {
            var target = window.FindControl<ComboBox>("MergeTargetList")!;
            var source = window.FindControl<ListBox>("MergeSourceList")!;
            target.SelectedIndex = 0;
            var originalTarget = target.SelectedItem;
            var width = target.Width;
            source.SelectedItems!.Add(source.Items[1]);
            window.FindControl<TextBox>("MergeTypeFilterText")!.Text = "Prompt";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Single(source.Items);
            source.SelectedItems!.Add(source.Items[0]);
            Assert.Same(originalTarget, target.SelectedItem);
            Assert.Contains("2 Selected", window.FindControl<TextBlock>("MergeSourceSelectionText")!.Text);
            window.FindControl<TextBox>("MergeTypeFilterText")!.Text = "";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, source.SelectedItems!.Count);
            Assert.Equal(width, target.Width);
            Assert.Equal(width, source.Width);
            window.FindControl<Button>("AddManualMergeGroupButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(await window.PreviewAsync());
            Assert.Equal(2, Assert.Single(handler.Previewed!.Groups).SourceTypeIds.Count);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Model_suggestions_are_unchecked_reasoned_and_do_not_write_to_api()
    {
        var handler = new PreviewApi();
        using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var model = new ReviewModel();
        var window = new ContentTypeConsolidationWindow("project", Schema(), api, model);
        try
        {
            Assert.True(await window.ReviewTypesAsync());
            Assert.Single(model.Requests);
            Assert.Equal(0, handler.Calls);
            var suggestion = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>());
            Assert.False(suggestion.IsChecked);
            Assert.Contains("Related scenes", ((TextBlock)suggestion.Content!).Text);
            Assert.False(window.FindControl<Button>("ApplyConsolidationButton")!.IsEnabled);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Partial_model_review_enhances_matching_family_and_keeps_other_suggestions()
    {
        var schema = Schema();
        schema["entityTypes"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"place","name":"Place"}}"""));
        schema["entityTypes"]!.AsArray().Add(JsonNode.Parse("""{"metadata":{"id":"placeDetail","name":"Place Detail"}}"""));
        using var api = new HttpClient(new PreviewApi()) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new ContentTypeConsolidationWindow("project", schema, api, new ReviewModel());
        try
        {
            Assert.Equal(2, window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>().Count());
            Assert.True(await window.ReviewTypesAsync());
            var groups = window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>().Select(check => (ContentTypeMergeGroup)check.Tag!).ToArray();
            Assert.Equal(2, groups.Length);
            Assert.Contains(groups, group => group.TargetTypeId == "place" && group.SourceTypeIds.Contains("placeDetail"));
            Assert.Contains(groups, group => group.TargetTypeId == "scene" && group.SourceTypeIds.Count == 2);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Stopped_batched_review_keeps_only_reviewed_model_members_and_resumes_without_replanning()
    {
        var schema = Schema();
        for (var index = 4; index <= 17; index++) schema["entityTypes"]!.AsArray().Add(new JsonObject { ["metadata"] = new JsonObject { ["id"] = "extra" + index, ["name"] = "Scene Extra " + index } });
        using var api = new HttpClient(new PreviewApi()) { BaseAddress = new Uri("http://qa.invalid/") };
        var model = new ReviewModel { BlockAfterFirstBatch = true };
        var window = new ContentTypeConsolidationWindow("project", schema, api, model);
        try
        {
            var pending = window.ReviewTypesAsync();
            await model.LaterBatchStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            window.FindControl<Button>("CancelConsolidationButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await pending);
            Assert.Contains("Reviewed 15 Of 17", window.FindControl<TextBlock>("ConsolidationStatusText")!.Text);
            var partial = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>(), check => ((TextBlock)check.Content!).Text!.StartsWith("Model Suggestion"));
            Assert.Equal(14, ((ContentTypeMergeGroup)partial.Tag!).SourceTypeIds.Count);
            Assert.Equal("Resume Type Review", window.FindControl<Button>("ReviewContentTypesButton")!.Content);
            model.BlockAfterFirstBatch = false;
            var previousRequests = model.Requests.Count;
            Assert.True(await window.ReviewTypesAsync());
            Assert.Equal(previousRequests + 1, model.Requests.Count);
            Assert.Contains("Reviewed 17 Of 17", window.FindControl<TextBlock>("ConsolidationStatusText")!.Text);
            var complete = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>());
            Assert.Equal(16, ((ContentTypeMergeGroup)complete.Tag!).SourceTypeIds.Count);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Model_review_keeps_selected_groups_and_can_be_stopped_without_losing_existing_suggestions()
    {
        var handler = new PreviewApi();
        using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var model = new ReviewModel { Block = true };
        var window = new ContentTypeConsolidationWindow("project", Schema(), api, model);
        try
        {
            var original = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>());
            original.IsChecked = true;
            Assert.True(await window.ReviewTypesAsync()); // All types reserved: no model call.
            Assert.Empty(model.Requests);
            Assert.True(original.IsChecked);
            original.IsChecked = false;
            var pending = window.ReviewTypesAsync();
            await model.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            window.FindControl<Button>("CancelConsolidationButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await pending);
            Assert.Same(original, Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>()));
            Assert.Contains("Stopped", window.FindControl<TextBlock>("ConsolidationStatusText")!.Text);
            Assert.True(window.FindControl<Button>("ReviewContentTypesButton")!.IsEnabled);
            Assert.Equal(0, handler.Calls);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Consolidation_requires_selection_and_preview_and_sends_the_reviewed_fingerprint()
    {
        var handler = new PreviewApi();
        using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new ContentTypeConsolidationWindow("project", Schema(), api);
        try
        {
            Assert.False(await window.PreviewAsync());
            Assert.False(await window.ApplyAsync());
            Assert.Equal(0, handler.Calls);
            var check = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>());
            Assert.False(check.IsChecked);
            check.IsChecked = true;
            Assert.True(await window.PreviewAsync());
            Assert.Contains("3 → 1", window.FindControl<TextBox>("ConsolidationPreviewText")!.Text);
            Assert.True(window.FindControl<Button>("ApplyConsolidationButton")!.IsEnabled);
            Assert.True(await window.ApplyAsync());
            Assert.True(window.WasApplied);
            Assert.Equal("fingerprint", handler.Applied!.PreviewFingerprint);
            Assert.Equal("scene", Assert.Single(handler.Applied.Groups).TargetTypeId);
            Assert.Equal(2, handler.Calls);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Selection_changes_and_server_conflicts_require_a_new_preview()
    {
        var handler = new PreviewApi();
        using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new ContentTypeConsolidationWindow("project", Schema(), api);
        try
        {
            var check = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>());
            check.IsChecked = true;
            Assert.True(await window.PreviewAsync());
            check.IsChecked = false;
            Assert.False(window.FindControl<Button>("ApplyConsolidationButton")!.IsEnabled);
            Assert.False(await window.ApplyAsync());
            check.IsChecked = true;
            Assert.True(await window.PreviewAsync());
            handler.Conflict = true;
            Assert.False(await window.ApplyAsync());
            Assert.False(window.WasApplied);
            Assert.False(window.FindControl<Button>("ApplyConsolidationButton")!.IsEnabled);
            Assert.Contains("Preview Again", window.FindControl<TextBlock>("ConsolidationStatusText")!.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Manual_group_can_override_a_suggestion_and_name_the_shared_family()
    {
        var handler = new PreviewApi();
        using var api = new HttpClient(handler) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new ContentTypeConsolidationWindow("project", Schema(), api);
        try
        {
            var original = Assert.Single(window.FindControl<StackPanel>("MergeGroupsPanel")!.Children.OfType<CheckBox>());
            original.IsChecked = true;
            window.FindControl<ComboBox>("MergeTargetList")!.SelectedIndex = 0;
            var sources = window.FindControl<ListBox>("MergeSourceList")!;
            sources.SelectedItems!.Add(sources.Items[1]);
            window.FindControl<TextBox>("MergeFamilyNameText")!.Text = "Narrative";
            window.FindControl<Button>("AddManualMergeGroupButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(original.IsChecked);
            Assert.True(await window.PreviewAsync());
            Assert.Equal("Narrative", Assert.Single(handler.Previewed!.Groups).TargetName);
            Assert.Single(handler.Previewed.Groups[0].SourceTypeIds);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Workflow_tabs_are_ordered_and_optional_workspaces_follow_content_review()
    {
        using var model = new HttpClient(new NoRequests());
        using var api = new HttpClient(new NoRequests()) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new MainWindow(model, api);
        try
        {
            var tabs = window.FindControl<TabControl>("WorkspaceTabs")!;
            Assert.Equal(new[] { "Sources", "Rules", "Schema", "Project Inventory", "Development Plan", "Content Expansion", "Content Review", "Game Data", "Evaluation Assistance", "Publication" },
                tabs.Items.Cast<TabItem>().Select(tab => tab.Header!.ToString()));
            Assert.NotNull(window.FindControl<Button>("ConsolidateContentTypesButton"));
        }
        finally { window.Close(); }
    }

    private sealed class PreviewApi : HttpMessageHandler
    {
        public int Calls;
        public bool Conflict;
        public ContentTypeConsolidationRequest? Applied;
        public ContentTypeConsolidationRequest? Previewed;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Assert.Equal(HttpMethod.Post, request.Method);
            if (request.RequestUri!.AbsolutePath.EndsWith("/preview")) Previewed = await request.Content!.ReadFromJsonAsync<ContentTypeConsolidationRequest>(cancellationToken: token);
            if (request.RequestUri!.AbsolutePath.EndsWith("/apply"))
            {
                Applied = await request.Content!.ReadFromJsonAsync<ContentTypeConsolidationRequest>(cancellationToken: token);
                if (Conflict) return new HttpResponseMessage(HttpStatusCode.Conflict) { Content = JsonContent.Create("The Project Changed. Preview Again.") };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new ContentTypeConsolidationPreview("fingerprint", 3, 1, 2, ["Keep Existing Values."])) };
        }
    }
    private sealed class NoRequests : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => throw new InvalidOperationException("No Service Calls Expected.");
    }
    private sealed class ReviewModel : ILanguageModelClient
    {
        public bool Block;
        public bool BlockAfterFirstBatch;
        public List<LlmChatRequest> Requests { get; } = [];
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LaterBatchStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken token = default)
        {
            Requests.Add(request);
            Started.TrySetResult();
            if (Block) await Task.Delay(Timeout.Infinite, token);
            if (request.ResponseSchema!["properties"]!["assignments"] is JsonObject)
            {
                if (BlockAfterFirstBatch && Requests.Count >= 3) { LaterBatchStarted.TrySetResult(); await Task.Delay(Timeout.Infinite, token); }
                var rows = JsonNode.Parse(request.Messages[1].Content)!["types"]!.AsArray();
                return new LlmChatResponse(new JsonObject { ["assignments"] = new JsonObject(rows.Select(row => KeyValuePair.Create<string, JsonNode?>(row![0]!.GetValue<string>(), JsonValue.Create(row[1]!.GetValue<string>().StartsWith("Scene", StringComparison.Ordinal) ? "f001" : "separate")))) }.ToJsonString(), "test", null);
            }
            return new LlmChatResponse("""{"families":[{"target":"t001","examples":["t002","t003"],"familyName":"Scenes","reason":"Related scenes share a family."}]}""", "test", null);
        }
    }
}
