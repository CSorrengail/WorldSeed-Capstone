using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using WorldSeed.GameData;
using Avalonia;
using WorldSeed.LlmIntegration;

namespace WorldSeed.App;

public partial class ContentTypeConsolidationWindow : Window
{
    private readonly List<CheckBox> _groups = [];
    private HttpClient _api = null!;
    private string _projectId = "";
    private ContentTypeConsolidationPreview? _preview;
    private bool _busy;
    private bool _filtering;
    private TypeItem[] _types = [];
    private readonly HashSet<string> _selectedSourceIds = new(StringComparer.Ordinal);
    private readonly HashSet<CheckBox> _manualGroups = [];
    private readonly HashSet<CheckBox> _modelGroups = [];
    private ILanguageModelClient? _reviewModel;
    private JsonObject _schema = new();
    private CancellationTokenSource? _reviewCancellation;
    private ContentTypeReviewSession? _reviewSession;
    public bool WasApplied { get; private set; }
    public ContentTypeConsolidationWindow() { InitializeComponent(); Closing += (_, e) => { if (_busy) { e.Cancel = true; _reviewCancellation?.Cancel(); } }; }

    public ContentTypeConsolidationWindow(string projectId, JsonObject schema, HttpClient api, ILanguageModelClient? reviewModel = null) : this()
    {
        _projectId = projectId;
        _api = api;
        _schema = (JsonObject)schema.DeepClone();
        _reviewModel = reviewModel;
        ReviewContentTypesButton.IsEnabled = reviewModel is not null;
        ToolTip.SetTip(ReviewContentTypesButton, reviewModel is null ? "Select A Local Model In Sources Before Opening This Window." : "Plan Families, Then Review In Batches Of 12. Stop Keeps Completed Results; Resume Continues While This Window Is Open. Nothing Is Merged Automatically.");
        _types = (schema["entityTypes"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(type => new TypeItem(type["metadata"]?["id"]?.GetValue<string>() ?? type["id"]!.GetValue<string>(),
                type["metadata"]?["name"]?.GetValue<string>() ?? type["name"]?.GetValue<string>() ?? type["metadata"]?["id"]!.GetValue<string>() ?? type["id"]!.GetValue<string>()))
            .OrderBy(type => type.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        MergeTargetList.ItemsSource = _types;
        MergeSourceList.ItemsSource = _types;
        var longest = 0.0;
        foreach (var type in _types)
        {
            var label = new TextBlock { Text = type.Name, FontFamily = MergeTargetList.FontFamily, FontSize = MergeTargetList.FontSize };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            longest = Math.Max(longest, label.DesiredSize.Width);
        }
        var pickerWidth = Math.Max(360, longest + 80);
        MergeTargetList.Width = MergeSourceList.Width = pickerWidth;
        ManualMergeExpander.Width = pickerWidth;
        MinWidth = Math.Max(MinWidth, pickerWidth + 70);
        Width = Math.Max(Width, MinWidth);
        foreach (var group in ContentTypeConsolidationService.Suggest(schema)) AddGroup(group, _types, false);
        if (_groups.Count == 0) ConsolidationStatusText.Text = "No Name-Based Suggestions. Use Choose A Different Group To Select Related Types.";
    }

    private void AddGroup(ContentTypeMergeGroup group, IReadOnlyList<TypeItem> types, bool selected, bool manual = false, string? reason = null, bool model = false)
    {
        string Label(string id) => types.First(type => type.Id == id).Name;
        var check = new CheckBox { Tag = group, IsChecked = selected,
            Content = new TextBlock { Text = $"{(model ? "Model Suggestion" : manual ? "Manual Group" : "Name-Based Suggestion")}: Use {group.TargetName ?? Label(group.TargetTypeId)}; Combine {string.Join(", ", group.SourceTypeIds.Select(Label))}" + (reason is null ? "" : "\n" + reason), TextWrapping = TextWrapping.Wrap } };
        check.IsCheckedChanged += (_, _) =>
        {
            if (check.IsChecked == true)
            {
                var ids = group.SourceTypeIds.Append(group.TargetTypeId).ToHashSet(StringComparer.Ordinal);
                foreach (var other in _groups.Where(other => other != check && other.IsChecked == true))
                    if (((ContentTypeMergeGroup)other.Tag!).SourceTypeIds.Append(((ContentTypeMergeGroup)other.Tag!).TargetTypeId).Any(ids.Contains)) other.IsChecked = false;
            }
            InvalidatePreview();
        };
        _groups.Add(check);
        if (manual) _manualGroups.Add(check);
        if (model) _modelGroups.Add(check);
        MergeGroupsPanel.Children.Add(check);
        InvalidatePreview();
    }
    private void InvalidatePreview()
    {
        _preview = null;
        ApplyConsolidationButton.IsEnabled = false;
        ConsolidationPreviewText.Text = "Selection Changed. Preview Again Before Applying.";
    }
    private void SelectAll_Click(object? sender, RoutedEventArgs e)
    {
        var used = SelectedGroups().SelectMany(group => group.SourceTypeIds.Append(group.TargetTypeId)).ToHashSet(StringComparer.Ordinal);
        foreach (var check in _groups.Where(check => check.IsChecked != true && !_manualGroups.Contains(check)).OrderByDescending(_modelGroups.Contains))
        {
            var group = (ContentTypeMergeGroup)check.Tag!;
            var ids = group.SourceTypeIds.Append(group.TargetTypeId).ToArray();
            if (ids.Any(used.Contains)) continue;
            check.IsChecked = true;
            used.UnionWith(ids);
        }
    }
    private void MergeFilter_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (MergeSourceList is null || MergeTargetList is null) return;
        var search = MergeTypeFilterText.Text?.Trim() ?? "";
        var target = MergeTargetList.SelectedItem as TypeItem;
        var visible = _types.Where(type => type.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || type.Id.Contains(search, StringComparison.OrdinalIgnoreCase)).ToArray();
        _filtering = true;
        try
        {
            MergeTargetList.ItemsSource = target is not null && !visible.Contains(target) ? visible.Prepend(target).ToArray() : visible;
            MergeTargetList.SelectedItem = target;
            MergeSourceList.ItemsSource = visible;
            MergeSourceList.SelectedItems!.Clear();
            foreach (var type in visible.Where(type => _selectedSourceIds.Contains(type.Id))) MergeSourceList.SelectedItems!.Add(type);
        }
        finally { _filtering = false; }
        UpdateSelectionCount();
    }
    private void MergeSources_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_filtering) return;
        foreach (var type in e.RemovedItems.OfType<TypeItem>()) _selectedSourceIds.Remove(type.Id);
        foreach (var type in e.AddedItems.OfType<TypeItem>()) _selectedSourceIds.Add(type.Id);
        UpdateSelectionCount();
    }
    private void UpdateSelectionCount() => MergeSourceSelectionText.Text = $"{_selectedSourceIds.Count} Selected — Selections Are Kept Across Filters.";
    private void AddGroup_Click(object? sender, RoutedEventArgs e)
    {
        if (MergeTargetList.SelectedItem is not TypeItem target) { ConsolidationStatusText.Text = "Choose The Content Type To Keep."; return; }
        var sources = _types.Where(type => type.Id != target.Id && _selectedSourceIds.Contains(type.Id)).Select(type => type.Id).ToArray();
        if (sources.Length == 0) { ConsolidationStatusText.Text = "Select At Least One Other Type To Combine."; return; }
        var ids = sources.Append(target.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var check in _groups)
            if (check.Tag is ContentTypeMergeGroup group && group.SourceTypeIds.Append(group.TargetTypeId).Any(ids.Contains)) check.IsChecked = false;
        AddGroup(new(target.Id, sources, string.IsNullOrWhiteSpace(MergeFamilyNameText.Text) ? null : MergeFamilyNameText.Text.Trim()), _types, true, manual: true);
        MergeFamilyNameText.Text = string.Empty;
        _selectedSourceIds.Clear();
        MergeSourceList.SelectedItems!.Clear();
        UpdateSelectionCount();
    }
    private IReadOnlyList<ContentTypeMergeGroup> SelectedGroups() => _groups.Where(check => check.IsChecked == true).Select(check => (ContentTypeMergeGroup)check.Tag!).ToArray();
    private void SetBusy(bool busy)
    {
        _busy = busy;
        MergeGroupsPanel.IsEnabled = !busy;
        MergeTargetList.IsEnabled = MergeSourceList.IsEnabled = AddManualMergeGroupButton.IsEnabled = SelectSuggestedGroupsButton.IsEnabled = !busy;
        MergeFamilyNameText.IsEnabled = !busy;
        MergeTypeFilterText.IsEnabled = !busy;
        PreviewConsolidationButton.IsEnabled = CancelConsolidationButton.IsEnabled = !busy;
        ApplyConsolidationButton.IsEnabled = !busy && _preview is not null;
        ReviewContentTypesButton.IsEnabled = !busy && _reviewModel is not null;
        ReviewContentTypesButton.Content = _reviewSession is { IsComplete: false } ? "Resume Type Review" : "Review Types With Model";
    }
    internal async Task<bool> ReviewTypesAsync()
    {
        if (_busy || _reviewModel is null) return false;
        var reserved = SelectedGroups();
        InvalidatePreview();
        using var cancellation = new CancellationTokenSource();
        _reviewCancellation = cancellation;
        SetBusy(true);
        CancelConsolidationButton.IsEnabled = true;
        CancelConsolidationButton.Content = "Stop Model Review";
        ConsolidationStatusText.Text = "The Local Model Is Reviewing Type Names And Field Summaries. Selected Groups Are Excluded; Unselect Them First To Review Their Remaining Relatives. Nothing Will Be Merged Automatically.";
        try
        {
            var result = await new ContentTypeConsolidationSuggestionService(_reviewModel).ReviewAsync(_schema, reserved, _reviewSession, update =>
            {
                _reviewSession = update.Session;
                ConsolidationStatusText.Text = $"{update.Stage}: Reviewed {update.Session.ReviewedTypeCount} Of {update.Session.TotalTypeCount} Types." + (update.BatchCount > 0 ? $" Batch {update.BatchNumber} Of {update.BatchCount}." : "") + " Completed Results Will Be Kept.";
                ConsolidationPreviewText.Text = "Planned Families:\n" + string.Join("\n", update.FamilyNames);
            }, cancellation.Token);
            _reviewSession = result.Session.IsComplete ? null : result.Session;
            var suggestions = result.Suggestions;
            if (suggestions.Count > 0)
            {
                foreach (var suggestion in suggestions)
                {
                    var existing = _groups.Where(check => check.IsChecked != true && !_manualGroups.Contains(check) &&
                        ((ContentTypeMergeGroup)check.Tag!).TargetTypeId == suggestion.Group.TargetTypeId &&
                        (_modelGroups.Contains(check) || ((ContentTypeMergeGroup)check.Tag!).SourceTypeIds.ToHashSet(StringComparer.Ordinal).SetEquals(suggestion.Group.SourceTypeIds))).ToArray();
                    foreach (var check in existing) { _groups.Remove(check); _modelGroups.Remove(check); MergeGroupsPanel.Children.Remove(check); }
                    AddGroup(suggestion.Group, _types, false, reason: suggestion.Reason, model: true);
                }
            }
            ConsolidationStatusText.Text = $"{(result.WasStopped ? "Stopped" : "Review Finished")}: Reviewed {result.Session.ReviewedTypeCount} Of {result.Session.TotalTypeCount} Types. Kept {suggestions.Count} Family Suggestions. Other Suggestions And Selected Groups Are Kept." +
                (result.Session.IsComplete ? " Review Your Chosen Groups Before Applying." : " Use Resume Type Review For Unreviewed Types.");
            if (result.Warnings.Count > 0 || result.LastErrorOutput.Length > 0)
                ConsolidationPreviewText.Text = string.Join("\n", result.Warnings) + (result.LastErrorOutput.Length == 0 ? "" : "\n\nLast Invalid Model Output (For Diagnosis):\n" + result.LastErrorOutput);
            return !result.WasStopped && (result.Session.IsComplete || result.Session.ReviewedTypeCount > 0);
        }
        catch (OperationCanceledException) { ConsolidationStatusText.Text = "Model Review Stopped. Existing Suggestions And Selections Are Kept."; return false; }
        catch (ContentTypeSuggestionException ex)
        {
            ConsolidationStatusText.Text = ex.Message;
            ConsolidationPreviewText.Text = "Raw Model Output (For Diagnosis):\n" + ex.RawOutput;
            return false;
        }
        catch (Exception ex) { ConsolidationStatusText.Text = "Model Review Failed: " + ex.Message + " Existing Groups Are Kept."; return false; }
        finally { _reviewCancellation = null; CancelConsolidationButton.Content = "Cancel"; SetBusy(false); }
    }
    private async void ReviewTypes_Click(object? sender, RoutedEventArgs e) => await ReviewTypesAsync();
    private async Task<ContentTypeConsolidationPreview> SendAsync(string operation, ContentTypeConsolidationRequest request)
    {
        using var response = await _api.PostAsJsonAsync($"api/projects/{Uri.EscapeDataString(_projectId)}/content-type-consolidation/{operation}", request);
        if (!response.IsSuccessStatusCode)
        {
            var message = await response.Content.ReadAsStringAsync();
            try { message = JsonSerializer.Deserialize<string>(message) ?? message; } catch (JsonException) { }
            throw new InvalidOperationException(message);
        }
        return await response.Content.ReadFromJsonAsync<ContentTypeConsolidationPreview>() ?? throw new InvalidOperationException("No Consolidation Preview Was Returned.");
    }
    internal async Task<bool> PreviewAsync()
    {
        if (_busy) return false;
        InvalidatePreview();
        var groups = SelectedGroups();
        if (groups.Count == 0) { ConsolidationStatusText.Text = "Select At Least One Group."; return false; }
        SetBusy(true);
        try
        {
            _preview = await SendAsync("preview", new(groups));
            ConsolidationPreviewText.Text = $"Content Types: {_preview.PreviousTypeCount} → {_preview.ResultTypeCount}\nExisting Entries Updated: {_preview.MigratedEntryCount}\n\n" + string.Join("\n\n", _preview.Changes);
            ConsolidationStatusText.Text = "Review The Changes Above. Applying Creates A New Active Revision; Older Content Proposals And Runs Retain Their Original Revision.";
            return true;
        }
        catch (Exception ex) { ConsolidationStatusText.Text = ex.Message; return false; }
        finally { SetBusy(false); }
    }
    internal async Task<bool> ApplyAsync()
    {
        if (_busy || _preview is null) return false;
        SetBusy(true);
        try
        {
            await SendAsync("apply", new(SelectedGroups(), _preview.Fingerprint));
            WasApplied = true;
            return true;
        }
        catch (Exception ex) { InvalidatePreview(); ConsolidationStatusText.Text = ex.Message; return false; }
        finally { SetBusy(false); }
    }
    private async void Preview_Click(object? sender, RoutedEventArgs e) => await PreviewAsync();
    private async void Apply_Click(object? sender, RoutedEventArgs e) { if (await ApplyAsync()) Close(true); }
    private void Cancel_Click(object? sender, RoutedEventArgs e) { if (_reviewCancellation is not null) { _reviewCancellation.Cancel(); return; } Close(false); }
    private sealed record TypeItem(string Id, string Name) { public override string ToString() => Name; }
}
