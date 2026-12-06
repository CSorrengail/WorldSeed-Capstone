using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using WorldSeed.App;
using WorldSeed.GameData;

namespace WorldSeed.Qa.Tests;

public class ContentTypeConsolidationWorkspaceTests
{
    private static JsonObject Schema() => JsonNode.Parse("""{"entityTypes":[{"metadata":{"id":"scene","name":"Scene"}},{"metadata":{"id":"scenePrompt","name":"Scene Prompt"}},{"metadata":{"id":"sceneOutcome","name":"Scene Outcome"}}]}""")!.AsObject();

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
}
