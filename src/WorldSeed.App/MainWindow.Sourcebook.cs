using Avalonia.Interactivity;
using WorldSeed.LlmIntegration;
using WorldSeed.Publication;

namespace WorldSeed.App;

public partial class MainWindow
{
    private IReadOnlyList<PublicationBookChapter>? _sourcebookChapters;
    private bool _sourcebookBusy;
    private bool _stopSourcebook;

    private void RefreshSourcebookPlan()
    {
        _sourcebookChapters = SelectedPublicationEdition?.SourcebookChapters;
        SourcebookOutlineText.Text = _sourcebookChapters is null ? "" : string.Join("\n", _sourcebookChapters.Select(chapter => chapter.Title + " | " + string.Join(", ", chapter.Keywords)));
        SourcebookStatusText.Text = _sourcebookChapters is null ? "Propose Or Write A Chapter Outline, Then Save It Before Drafting."
            : $"{_sourcebookChapters.Count} Chapters; {_sourcebookChapters.Sum(chapter => chapter.SourceUnitIds.Count)} Sources Assigned. "
                + $"{SelectedPublicationEdition?.EditorialSelections?.Count ?? 0} Approved Sections. Unapproved Sections Retain Original Text.";
    }

    private void SetSourcebookBusy(bool busy)
    {
        _sourcebookBusy = busy;
        ProposeSourcebookOutlineButton.IsEnabled = SaveSourcebookOutlineButton.IsEnabled = DraftSourcebookButton.IsEnabled = !busy;
        SourcebookOutlineText.IsEnabled = !busy;
        PublicationSnapshotList.IsEnabled = PublicationEditionList.IsEnabled = !busy;
        CreatePublicationSnapshotButton.IsEnabled = !busy && _project is not null && _workingRuleSet is not null && _activeGameSchema is not null && _projectGameData is not null;
        CreatePublicationEditionButton.IsEnabled = !busy && SelectedPublicationSnapshot is not null;
        SavePublicationEditionButton.IsEnabled = ReadyPublicationEditionButton.IsEnabled = !busy && SelectedPublicationEdition is not null;
        ApprovePublicationEditorialButton.IsEnabled = RejectPublicationEditorialButton.IsEnabled = RevisePublicationEditorialButton.IsEnabled = !busy && SelectedPublicationEditorialProposal is not null;
        GeneratePublicationEditorialButton.IsEnabled = !busy;
        StopSourcebookButton.IsEnabled = busy;
        RegisterInteraction();
    }

    private async void ProposeSourcebookOutline_Click(object? sender, RoutedEventArgs e) => await ProposeSourcebookOutlineAsync();
    internal async Task<bool> ProposeSourcebookOutlineAsync()
    {
        var snapshot = SelectedPublicationSnapshot; var model = ModelSelector.SelectedItem as string;
        if (_sourcebookBusy || snapshot is null || string.IsNullOrWhiteSpace(model)) { SourcebookStatusText.Text = "Select A Snapshot And Local Model First."; return false; }
        SetSourcebookBusy(true);
        try
        {
            SourcebookStatusText.Text = "Proposing Chapters From A Representative Sample Of Source Titles...";
            var outline = await PublicationSourcebookService.ProposeOutlineAsync(snapshot, new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
            if (_project?.Id != snapshot.ProjectId || SelectedPublicationSnapshot?.Id != snapshot.Id) throw new InvalidOperationException("The Project Changed. The Outline Was Not Applied.");
            SourcebookOutlineText.Text = outline;
            SourcebookStatusText.Text = "Review Chapter Order And Keywords Below. Save Outline Assigns Every Source; Unmatched Sources Stay In Additional Material.";
            return true;
        }
        catch (Exception ex) { SourcebookStatusText.Text = ex.Message; AppLog.Error("Propose sourcebook outline", ex); return false; }
        finally { SetSourcebookBusy(false); }
    }

    private async void SaveSourcebookOutline_Click(object? sender, RoutedEventArgs e) => await SaveSourcebookOutlineAsync();
    internal async Task<bool> SaveSourcebookOutlineAsync()
    {
        if (_sourcebookBusy || SelectedPublicationSnapshot is not { } snapshot) return false;
        var previous = _sourcebookChapters;
        try
        {
            var chapters = PublicationSourcebookService.Assign(snapshot, SourcebookOutlineText.Text ?? "");
            if (SelectedPublicationEdition is null && !await CreatePublicationEditionAsync()) return false;
            _sourcebookChapters = chapters;
            if (!await SavePublicationEditionRevisionAsync(false)) { _sourcebookChapters = previous; return false; }
            SourcebookStatusText.Text = $"Saved {chapters.Count} Chapters And {PublicationSourcebookService.Targets(snapshot, chapters).Count} Bounded Sections. Review Chapter Assignments In Section Source Material Before Drafting.";
            return true;
        }
        catch (Exception ex) { _sourcebookChapters = previous; SourcebookStatusText.Text = ex.Message; return false; }
    }

    private void StopSourcebook_Click(object? sender, RoutedEventArgs e)
    {
        _stopSourcebook = true;
        SourcebookStatusText.Text = "Stopping After The Current Section Is Saved. Completed Drafts Will Be Kept.";
    }

    private async void DraftSourcebook_Click(object? sender, RoutedEventArgs e) => await DraftSourcebookAsync();
    internal async Task<bool> DraftSourcebookAsync()
    {
        var snapshot = SelectedPublicationSnapshot; var chapters = SelectedPublicationEdition?.SourcebookChapters; var model = ModelSelector.SelectedItem as string;
        if (_sourcebookBusy || snapshot is null || chapters is null || string.IsNullOrWhiteSpace(model))
        { SourcebookStatusText.Text = "Save A Sourcebook Outline And Select A Local Model First."; return false; }
        var targets = PublicationSourcebookService.Targets(snapshot, chapters);
        var pending = targets.Where(target => !_publicationEditorialProposals.Any(proposal => proposal.SnapshotId == snapshot.Id && proposal.TargetSectionId == target.Id)).ToArray();
        _stopSourcebook = false; SetSourcebookBusy(true);
        var saved = 0; var failures = new List<string>(); var streak = 0;
        try
        {
            var client = new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model) with { ContextWindowTokens = 16384 });
            foreach (var target in pending)
            {
                if (_stopSourcebook || _project?.Id != snapshot.ProjectId) break;
                SourcebookStatusText.Text = $"Drafting {target.Title}: {saved + failures.Count + 1} Of {pending.Length}. {saved} Saved This Run. Stop Will Keep Completed Drafts.";
                try
                {
                    var result = await new PublicationEditorialGenerationService(client).GenerateAsync(new(snapshot, target.Id, PublicationEditorialGuidanceText.Text, SourcebookTarget: target));
                    if (_project?.Id != snapshot.ProjectId) break;
                    await _publications.SaveEditorialProposalAsync(result.Proposal);
                    _publicationEditorialProposals.Insert(0, result.Proposal); saved++; streak = 0;
                }
                catch (Exception ex) { failures.Add(target.Title + ": " + ex.Message); AppLog.Error("Draft sourcebook section", ex); if (++streak >= 3) break; }
                RefreshPublicationEditorialView();
                SetSourcebookBusy(true);
            }
            RefreshPublicationEditorialView();
            SourcebookStatusText.Text = $"{(_stopSourcebook ? "Stopped Safely" : "Drafting Finished")}: {saved} New Drafts Saved; {failures.Count} Failed. Review And Approve Drafts Below. Run Again To Draft Only Missing Sections. Rejected Drafts Require Revision, Not Automatic Regeneration.";
            if (failures.Count > 0) SourcebookStatusText.Text += "\n" + string.Join("\n", failures);
            return failures.Count == 0;
        }
        finally { SetSourcebookBusy(false); }
    }
}
