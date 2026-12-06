using Avalonia.Interactivity;
using System.Text.Json.Nodes;
using WorldSeed.LlmIntegration;

namespace WorldSeed.App;

public partial class MainWindow
{
    private bool _consolidationDialogOpen;
    private async void ConsolidateContentTypes_Click(object? sender, RoutedEventArgs e)
    {
        if (_project is null) { SchemaStatusText.Text = "Load A Project First."; return; }
        var projectId = _project.Id;
        try
        {
            var active = await _gameDataWorkspace.LoadActiveSchemaAsync(projectId);
            if (active is null) { SchemaStatusText.Text = "Activate Your Schema Before Consolidating Content Types."; return; }
            if (_project?.Id != projectId) return;
            var reviewModel = ModelSelector.SelectedItem is string model
                ? new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model) with { ContextWindowTokens = 16384 }) : null;
            var dialog = new ContentTypeConsolidationWindow(projectId, JsonNode.Parse(active.SchemaJson)!.AsObject(), _apiHttp, reviewModel);
            _consolidationDialogOpen = true;
            bool applied;
            try { applied = await dialog.ShowDialog<bool>(this); }
            finally { _consolidationDialogOpen = false; RegisterInteraction(); }
            if (!applied) return;
            await LoadSchemaProposalAsync(projectId);
            await LoadGameDataWorkspaceAsync(projectId);
            await LoadContentProposalsAsync(projectId);
            await LoadContentExpansionRunsAsync(projectId);
            RefreshSchemaView();
            SchemaStatusText.Text = "Content Types Consolidated And Existing Entries Validated. Rebuild Project Inventory And Create A New Publication Snapshot To Use This Revision.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Consolidate content types", ex);
            SchemaStatusText.Text = "Could Not Consolidate Content Types. " + ex.Message;
        }
    }
}
