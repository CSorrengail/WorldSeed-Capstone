using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using WorldSeed.App;
using WorldSeed.Content;
using WorldSeed.DesignSessions;
using WorldSeed.GameData;
using WorldSeed.WorkingRules;

namespace WorldSeed.Qa.Tests;

public sealed class ContentExpansionRecoveryTests
{
    [AvaloniaFact]
    public async Task Refreshing_schema_context_keeps_unsaved_stages_and_allows_saving_after_explicit_activation()
    {
        var server = new ExpansionApi();
        using var api = new HttpClient(server) { BaseAddress = new Uri("http://qa.invalid/") };
        using var model = new HttpClient(new NoModel());
        var window = new MainWindow(model, api);
        try
        {
            window.RestoreContentReviewWorkspace(server.Project, server.Rules, server.Schema, GameDataService.CreateEmpty(server.Schema, server.Now));
            window.FindControl<TextBox>("ContentExpansionRunNameText")!.Text = "Keep This Plan";
            window.FindControl<TextBox>("ContentExpansionStageInstructionText")!.Text = "Create a location.";
            window.FindControl<Button>("AddContentExpansionStageButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Single(window.FindControl<ListBox>("PlannedContentExpansionStageList")!.Items);
            Assert.False(window.FindControl<Button>("SaveContentExpansionRunButton")!.IsEnabled);
            Assert.True(window.FindControl<Button>("OpenSchemaForExpansionButton")!.IsVisible);
            Assert.False(await window.SaveContentExpansionRunAsync());
            Assert.Equal(0, server.CreateCalls);
            Assert.Contains("Review And Activate", window.FindControl<TextBlock>("ContentExpansionRunStatusText")!.Text);

            // Represents an explicit, successful activation elsewhere; refreshing never activates.
            server.Schema = server.Schema with { WorkingRuleSetRevision = 2, Revision = 2 };
            Assert.True(await window.RefreshExpansionContextAsync());
            Assert.True(window.FindControl<Button>("SaveContentExpansionRunButton")!.IsEnabled);
            Assert.Single(window.FindControl<ListBox>("PlannedContentExpansionStageList")!.Items);
            Assert.Equal("Keep This Plan", window.FindControl<TextBox>("ContentExpansionRunNameText")!.Text);
            Assert.True(await window.SaveContentExpansionRunAsync());
            Assert.Equal(1, server.CreateCalls);
            Assert.Empty(window.FindControl<ListBox>("PlannedContentExpansionStageList")!.Items);
            Assert.Equal(2, server.Run!.WorkingRuleSetRevision);
            Assert.Equal(2, server.Run.ActiveGameSchemaRevision);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Rejecting_linked_content_refreshes_run_label_and_prevents_downstream_generation()
    {
        var server = new ExpansionApi();
        server.Schema = server.Schema with { WorkingRuleSetRevision = 2 };
        server.Run = ContentExpansionRunService.Create(server.Project.Id, "Rejected Run", server.Schema, "rules", 2,
            [new("first", "location", 1, "Create a location.", []), new("second", "location", 1, "Create a connected location.", ["first"])], server.Now);
        server.Proposal = ContentProposalLifecycleService.Create(server.Project.Id, "location", JsonNode.Parse("""{"id":"place","entityTypeId":"location","values":{}}""")!.AsObject(), server.Schema.Id, server.Schema.Revision, "rules", 2, server.Now);
        server.Links = [ContentExpansionRunService.LinkProposal(server.Run, "first", server.Proposal, [], [server.Proposal], [], server.Now)];
        using var api = new HttpClient(server) { BaseAddress = new Uri("http://qa.invalid/") };
        using var model = new HttpClient(new NoModel());
        var window = new MainWindow(model, api);
        try
        {
            window.RestoreContentReviewWorkspace(server.Project, server.Rules, server.Schema, GameDataService.CreateEmpty(server.Schema, server.Now), proposals: [server.Proposal]);
            window.FindControl<ListBox>("ContentProposalList")!.SelectedIndex = 0;
            await window.LoadContentExpansionRunsAsync(server.Project.Id);
            Assert.Contains("Awaiting Review", window.FindControl<ListBox>("SavedContentExpansionRunList")!.Items[0]!.ToString());
            Assert.True(await window.SaveContentProposalDecisionAsync(ContentProposalDecisionKind.Rejected));
            Assert.Contains("Stopped By Rejection", window.FindControl<ListBox>("SavedContentExpansionRunList")!.Items[0]!.ToString());
            Assert.Contains("Rejected: 1", window.FindControl<TextBox>("ContentExpansionRunDetailText")!.Text);
            Assert.Contains("Blocked By Rejection", window.FindControl<TextBox>("ContentExpansionRunDetailText")!.Text);
            Assert.False(window.FindControl<Button>("GenerateNextExpansionStageButton")!.IsEnabled);
            Assert.Equal(0, await window.GenerateNextExpansionStageAsync());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Server_revision_conflict_refreshes_context_without_losing_stages()
    {
        var server = new ExpansionApi { ConflictOnCreate = true };
        var clientSchema = server.Schema with { WorkingRuleSetRevision = 2 };
        using var api = new HttpClient(server) { BaseAddress = new Uri("http://qa.invalid/") };
        using var model = new HttpClient(new NoModel());
        var window = new MainWindow(model, api);
        try
        {
            window.RestoreContentReviewWorkspace(server.Project, server.Rules, clientSchema, GameDataService.CreateEmpty(clientSchema, server.Now));
            window.FindControl<TextBox>("ContentExpansionStageInstructionText")!.Text = "Create a location.";
            window.FindControl<Button>("AddContentExpansionStageButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await window.SaveContentExpansionRunAsync());
            Assert.Equal(1, server.CreateCalls);
            Assert.Single(window.FindControl<ListBox>("PlannedContentExpansionStageList")!.Items);
            Assert.Contains("Review And Activate", window.FindControl<TextBlock>("ContentExpansionRunStatusText")!.Text);
            Assert.False(window.FindControl<Button>("SaveContentExpansionRunButton")!.IsEnabled);
        }
        finally { window.Close(); }
    }

    private sealed class NoModel : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            throw new InvalidOperationException("These recovery checks must not contact a model.");
    }

    private sealed class ExpansionApi : HttpMessageHandler
    {
        public DateTimeOffset Now { get; } = DateTimeOffset.UtcNow;
        public DesignProject Project { get; } = DesignProjectService.Create("expansion-recovery", "Recovery");
        public WorkingRuleSet Rules => new("rules", Project.Id, "0.1", "Rules", null, 2, Now, Now,
            [new("r1", "Locations", WorkingRuleKind.Definition, "Locations exist.", [], [], [], [], null, [], [])], [], [], [], []);
        public ActiveGameSchema Schema { get; set; }
        public ContentExpansionRun? Run { get; set; }
        public ContentProposal? Proposal { get; set; }
        public ContentExpansionProposalLink[] Links { get; set; } = [];
        public List<ContentProposalDecision> Decisions { get; } = [];
        public bool ConflictOnCreate { get; init; }
        public int CreateCalls { get; private set; }
        public ExpansionApi() => Schema = new("active", Project.Id, "0.1", "Locations", """{"id":"locations","name":"Locations","version":"1","entityTypes":[{"metadata":{"id":"location","name":"Location"},"properties":[]}]}""", "proposal", "rules", 1, 1, Now, Now);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Get)
            {
                if (path.EndsWith("/active-schema")) return Json(Schema);
                if (path.EndsWith("/working-rules")) return Json(Rules);
                if (path.EndsWith("/game-data")) return Json(GameDataService.CreateEmpty(Schema, Now));
                if (path.EndsWith("/content-expansion-runs")) return Json(Run is null ? Array.Empty<ContentExpansionRunWorkspaceItem>() :
                    new[] { new ContentExpansionRunWorkspaceItem(Run, Links, ContentExpansionRunService.Evaluate(Run, Links, Proposal is null ? [] : [Proposal], [], Decisions)) });
            }
            if (request.Method == HttpMethod.Post && path.EndsWith("/decisions"))
            {
                Decisions.Add((await request.Content!.ReadFromJsonAsync<ContentProposalDecision>(cancellationToken: token))!);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            if (request.Method == HttpMethod.Post && path.EndsWith("/content-expansion-runs"))
            {
                CreateCalls++;
                if (ConflictOnCreate) return new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent("The active schema needs updating.") };
                var body = (await request.Content!.ReadFromJsonAsync<ContentExpansionRunCreationRequest>(cancellationToken: token))!;
                Run = ContentExpansionRunService.Create(Project.Id, body.Name, Schema, Rules.Id, Rules.Revision, body.Stages, Now);
                return Json(Run);
            }
            throw new InvalidOperationException("Unexpected request: " + request.Method + " " + path);
        }
        private static HttpResponseMessage Json<T>(T value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
    }
}
