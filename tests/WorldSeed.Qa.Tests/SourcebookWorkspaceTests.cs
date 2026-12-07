using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using WorldSeed.App;
using WorldSeed.DesignSessions;
using WorldSeed.Publication;

namespace WorldSeed.Qa.Tests;

public class SourcebookWorkspaceTests
{
    [AvaloniaFact]
    public async Task Sourcebook_saves_outline_stops_after_checkpoint_reloads_resumes_and_approves_for_export()
    {
        var project = DesignProjectService.Create("book-project", "Book Project");
        var snapshot = new PublicationSnapshot("snapshot", project.Id, project.Name, "rules", 1, "schema", 1, "data", "hash", [], DateTimeOffset.UtcNow, "", "{}",
            Enumerable.Range(1, 60).Select(i => new PublicationUnit("rule:" + i, PublicationUnitKind.Rule, "Journey " + i, null, [], "A journey costs two supplies unless the group rests.")).ToArray());
        var store = new Store(snapshot);
        var modelHandler = new Model();
        using var model = new HttpClient(modelHandler);
        using var api = new HttpClient(store) { BaseAddress = new Uri("http://qa.invalid/") };
        var window = new MainWindow(model, api);
        try
        {
            window.RestorePublicationWorkspace(project, [snapshot]);
            window.FindControl<ListBox>("PublicationSnapshotList")!.SelectedIndex = 0;
            window.FindControl<ComboBox>("ModelSelector")!.ItemsSource = new[] { "test-model" };
            window.FindControl<ComboBox>("ModelSelector")!.SelectedIndex = 0;
            window.FindControl<TextBox>("SourcebookOutlineText")!.Text = "Journeys | journey, supplies";
            Assert.True(await window.SaveSourcebookOutlineAsync());
            Assert.Single(store.Editions.Last().SourcebookChapters!);
            Assert.Equal(3, window.FindControl<ComboBox>("PublicationEditorialTargetList")!.ItemCount);
            modelHandler.OnRequest = () => typeof(MainWindow).GetMethod("StopSourcebook_Click", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [null, new Avalonia.Interactivity.RoutedEventArgs()]);
            Assert.True(await window.DraftSourcebookAsync());
            Assert.Single(store.Proposals);
            Assert.Equal(1, modelHandler.Calls);
            Assert.Contains("Stopped Safely", window.FindControl<TextBlock>("SourcebookStatusText")!.Text);
            modelHandler.OnRequest = null;

            // Rehydrate serialized database-shaped records, not a surviving in-memory queue.
            var editions = JsonSerializer.Deserialize<PublicationEdition[]>(JsonSerializer.Serialize(store.Editions))!;
            window.RestorePublicationWorkspace(project, [snapshot], editions, store.Proposals, store.Decisions);
            window.FindControl<ListBox>("PublicationSnapshotList")!.SelectedIndex = 0;
            window.FindControl<ListBox>("PublicationEditionList")!.SelectedIndex = 0;
            Assert.True(await window.DraftSourcebookAsync());
            Assert.Equal(3, store.Proposals.Count);
            Assert.Equal(3, modelHandler.Calls);
            window.FindControl<ListBox>("PublicationEditorialProposalList")!.SelectedIndex = 0;
            Assert.True(await window.DecidePublicationEditorialAsync(PublicationEditorialDecisionKind.Approved));
            Assert.Contains("Connected journey prose", window.FindControl<TextBox>("PublicationMarkdownText")!.Text);
            Assert.Contains("A journey costs two supplies", window.FindControl<TextBox>("PublicationMarkdownText")!.Text);
            Assert.True(await window.SavePublicationEditionRevisionAsync(true));
            Assert.True(window.FindControl<Button>("ExportPublicationEditionMarkdownButton")!.IsEnabled);
            Assert.Contains("## Contents", store.Editions.Last().Markdown);
        }
        finally { window.Close(); }
    }

    private sealed class Model : HttpMessageHandler
    {
        public int Calls;
        public Action? OnRequest;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var payload = await request.Content!.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>(cancellationToken: token);
            var system = payload!["messages"]![0]!["content"]!.GetValue<string>();
            string content;
            if (system.StartsWith("Assign every supplied source", StringComparison.Ordinal))
            {
                var input = System.Text.Json.Nodes.JsonNode.Parse(payload["messages"]![1]!["content"]!.GetValue<string>())!;
                var assignments = new System.Text.Json.Nodes.JsonObject();
                foreach (var unit in input["units"]!.AsArray()) assignments[unit!["id"]!.GetValue<string>()] = JsonSerializer.SerializeToNode(new { chapter = "c01", section = "Journeys", reviewNote = "" });
                content = new System.Text.Json.Nodes.JsonObject { ["assignments"] = assignments }.ToJsonString();
            }
            else { Calls++; OnRequest?.Invoke(); content = "{\"proposedMarkdown\":\"Connected journey prose: travel costs two supplies unless the group rests.\"}"; }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
            { model = "test-model", message = new { role = "assistant", content }, done = true }) };
        }
    }

    private sealed class Store(PublicationSnapshot snapshot) : HttpMessageHandler
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
        public List<PublicationEdition> Editions = [];
        public List<PublicationEditorialProposal> Proposals = [];
        public List<PublicationEditorialDecision> Decisions = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/editions", StringComparison.Ordinal))
            {
                var input = (await request.Content!.ReadFromJsonAsync<PublicationEditionRevisionRequest>(Options, token))!;
                var prior = input.BasedOnEditionId is null ? null : Editions.Last(edition => edition.Id == input.BasedOnEditionId);
                var edition = PublicationEditionService.CreateRevision(snapshot, input, prior, DateTimeOffset.UtcNow, Proposals, Decisions);
                Editions.Add(edition);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(edition, options: Options) };
            }
            if (request.Method == HttpMethod.Put)
            {
                var proposal = (await request.Content!.ReadFromJsonAsync<PublicationEditorialProposal>(Options, token))!;
                PublicationEditorialProposalService.Validate(snapshot, proposal); Proposals.Add(proposal);
            }
            else Decisions.Add((await request.Content!.ReadFromJsonAsync<PublicationEditorialDecision>(Options, token))!);
            return new(HttpStatusCode.NoContent);
        }
    }
}
