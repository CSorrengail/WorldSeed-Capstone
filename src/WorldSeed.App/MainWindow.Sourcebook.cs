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
        SourcebookOutlineText.Text = _sourcebookChapters is null ? "" : string.Join("\n", _sourcebookChapters.Where(chapter => !chapter.PlacementPending).Select(chapter => chapter.Title + " | " + string.Join(", ", chapter.Keywords)));
        var selected = (SourcebookChapterList.SelectedItem as SourcebookChapterItem)?.Chapter.Title;
        var items = (_sourcebookChapters ?? []).Where(chapter => !chapter.PlacementPending && chapter.SourceUnitIds.Count > 0).Select(chapter => new SourcebookChapterItem(chapter)).ToArray();
        SourcebookChapterList.ItemsSource = items;
        SourcebookChapterList.SelectedIndex = selected is null ? (items.Length > 0 ? 0 : -1) : Array.FindIndex(items, item => item.Chapter.Title == selected);
        SourcebookStatusText.Text = _sourcebookChapters is null ? "Propose Or Write A Chapter Outline, Then Save It Before Drafting."
            : $"{_sourcebookChapters.Count} Chapters; {_sourcebookChapters.Sum(chapter => chapter.SourceUnitIds.Count)} Sources Assigned. "
                + $"{SelectedPublicationEdition?.EditorialSelections?.Count ?? 0} Approved Prose Sections; {PublicationSourcebookService.Targets(SelectedPublicationSnapshot!, _sourcebookChapters).Count - (SelectedPublicationEdition?.EditorialSelections?.Count ?? 0)} Sections Still Use Original Text. "
                + $"{_sourcebookChapters.Where(chapter => chapter.PlacementPending).Sum(chapter => chapter.SourceUnitIds.Count)} Sources Await Placement Review."
                + (_sourcebookChapters.Any(chapter => !chapter.PlacementPending && chapter.Sections is null) ? " This Is An Old Keyword Plan; Organize And Save Outline Again." : "");
    }

    private void SetSourcebookBusy(bool busy)
    {
        _sourcebookBusy = busy;
        ProposeSourcebookOutlineButton.IsEnabled = SaveSourcebookOutlineButton.IsEnabled = DraftSourcebookButton.IsEnabled = DraftSourcebookChapterButton.IsEnabled = !busy;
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
        var model = ModelSelector.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(model)) { SourcebookStatusText.Text = "Select A Local Model To Organize The Chapter Sources."; return false; }
        var outline = SourcebookOutlineText.Text ?? "";
        SetSourcebookBusy(true); _stopSourcebook = false;
        try
        {
            if (SelectedPublicationEdition is null && !await CreatePublicationEditionAsync()) return false;
            var client = new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model) with { ContextWindowTokens = 16384 });
            var chapters = await new PublicationPlacementService(client).OrganizeAsync(snapshot, outline, previous, async state =>
            {
                if (_project?.Id != snapshot.ProjectId || SelectedPublicationSnapshot?.Id != snapshot.Id) throw new InvalidOperationException("The Project Changed; Placement Stopped.");
                _sourcebookChapters = state;
                if (!await SavePublicationEditionRevisionAsync(false)) throw new InvalidOperationException("Could Not Save The Placement Checkpoint. Earlier Saved Work Was Kept.");
                var pending = state.Where(chapter => chapter.PlacementPending).Sum(chapter => chapter.SourceUnitIds.Count);
                SourcebookStatusText.Text = $"Saved Chapter Placement For {state.Sum(chapter => chapter.SourceUnitIds.Count) - pending} Sources; {pending} Remaining. Stop Keeps Completed Batches.";
                SetSourcebookBusy(true);
            }, () => _stopSourcebook);
            var remaining = chapters.Where(chapter => chapter.PlacementPending).Sum(chapter => chapter.SourceUnitIds.Count);
            SourcebookStatusText.Text = $"{(_stopSourcebook ? "Stopped Safely" : "Placement Finished")}: {remaining} Sources Need Placement Review. Saved Progress Can Be Resumed With Organize And Save Outline. Review A Selected Chapter Before Drafting The Whole Book.";
            return remaining == 0;
        }
        catch (Exception ex) { SourcebookStatusText.Text = ex.Message + " Earlier Checkpoints Were Kept."; return false; }
        finally { SetSourcebookBusy(false); }
    }

    private void StopSourcebook_Click(object? sender, RoutedEventArgs e)
    {
        _stopSourcebook = true;
        SourcebookStatusText.Text = "Stopping After The Current Section Is Saved. Completed Drafts Will Be Kept.";
    }

    private async void DraftSourcebook_Click(object? sender, RoutedEventArgs e) => await DraftSourcebookAsync();
    private async void DraftSourcebookChapter_Click(object? sender, RoutedEventArgs e)
    {
        if (SourcebookChapterList.SelectedItem is not SourcebookChapterItem selected) { SourcebookStatusText.Text = "Select A Chapter First."; return; }
        await DraftSourcebookAsync(selected.Chapter.Title);
    }
    internal async Task<bool> DraftSourcebookAsync(string? chapterTitle = null)
    {
        var snapshot = SelectedPublicationSnapshot; var chapters = SelectedPublicationEdition?.SourcebookChapters; var model = ModelSelector.SelectedItem as string;
        if (_sourcebookBusy || snapshot is null || chapters is null || string.IsNullOrWhiteSpace(model))
        { SourcebookStatusText.Text = "Save A Sourcebook Outline And Select A Local Model First."; return false; }
        if (chapters.Any(chapter => !chapter.PlacementPending && chapter.Sections is null))
        { SourcebookStatusText.Text = "Organize And Save Outline First To Replace The Old Keyword Assignments."; return false; }
        var ready = chapters.Where(chapter => !chapter.PlacementPending && (chapterTitle is null || chapter.Title == chapterTitle)).ToArray();
        var allowed = ready.SelectMany(chapter => chapter.SourceUnitIds).ToHashSet(StringComparer.Ordinal);
        var targets = PublicationSourcebookService.Targets(snapshot, chapters).Where(target => target.SourceUnitIds.All(allowed.Contains)).ToArray();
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

    private sealed record SourcebookChapterItem(PublicationBookChapter Chapter)
    {
        public override string ToString() => $"{Chapter.Title} ({Chapter.SourceUnitIds.Count} Sources, {Chapter.Sections?.Count ?? 0} Subsections)";
    }
}
