using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using WorldSeed.GameData;

namespace WorldSeed.App;

public partial class ContentTypeConsolidationWindow : Window
{
    private readonly List<CheckBox> _groups = [];
    private HttpClient _api = null!;
    private string _projectId = "";
    private ContentTypeConsolidationPreview? _preview;
    private bool _busy;
    public bool WasApplied { get; private set; }
    public ContentTypeConsolidationWindow() { InitializeComponent(); Closing += (_, e) => { if (_busy) e.Cancel = true; }; }

    public ContentTypeConsolidationWindow(string projectId, JsonObject schema, HttpClient api) : this()
    {
        _projectId = projectId;
        _api = api;
        var types = (schema["entityTypes"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(type => new TypeItem(type["metadata"]?["id"]?.GetValue<string>() ?? type["id"]!.GetValue<string>(),
                type["metadata"]?["name"]?.GetValue<string>() ?? type["name"]?.GetValue<string>() ?? type["metadata"]?["id"]!.GetValue<string>() ?? type["id"]!.GetValue<string>()))
            .OrderBy(type => type.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        MergeTargetList.ItemsSource = types;
        MergeSourceList.ItemsSource = types;
        foreach (var group in ContentTypeConsolidationService.Suggest(schema)) AddGroup(group, types, false);
        if (_groups.Count == 0) ConsolidationStatusText.Text = "No Name-Based Suggestions. Use Choose A Different Group To Select Related Types.";
    }

    private void AddGroup(ContentTypeMergeGroup group, IReadOnlyList<TypeItem> types, bool selected)
    {
        string Label(string id) => types.First(type => type.Id == id).Name;
        var check = new CheckBox { Tag = group, IsChecked = selected,
            Content = new TextBlock { Text = $"Use {group.TargetName ?? Label(group.TargetTypeId)}; Combine {string.Join(", ", group.SourceTypeIds.Select(Label))}", TextWrapping = TextWrapping.Wrap } };
        check.IsCheckedChanged += (_, _) => InvalidatePreview();
        _groups.Add(check);
        MergeGroupsPanel.Children.Add(check);
        InvalidatePreview();
    }
    private void InvalidatePreview()
    {
        _preview = null;
        ApplyConsolidationButton.IsEnabled = false;
        ConsolidationPreviewText.Text = "Selection Changed. Preview Again Before Applying.";
    }
    private void SelectAll_Click(object? sender, RoutedEventArgs e) { foreach (var check in _groups) check.IsChecked = true; }
    private void AddGroup_Click(object? sender, RoutedEventArgs e)
    {
        if (MergeTargetList.SelectedItem is not TypeItem target) { ConsolidationStatusText.Text = "Choose The Content Type To Keep."; return; }
        var sources = MergeSourceList.SelectedItems?.OfType<TypeItem>().Where(type => type.Id != target.Id).Select(type => type.Id).ToArray() ?? [];
        if (sources.Length == 0) { ConsolidationStatusText.Text = "Select At Least One Other Type To Combine."; return; }
        var ids = sources.Append(target.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var check in _groups)
            if (check.Tag is ContentTypeMergeGroup group && group.SourceTypeIds.Append(group.TargetTypeId).Any(ids.Contains)) check.IsChecked = false;
        AddGroup(new(target.Id, sources, string.IsNullOrWhiteSpace(MergeFamilyNameText.Text) ? null : MergeFamilyNameText.Text.Trim()), MergeTargetList.Items.Cast<TypeItem>().ToArray(), true);
        MergeFamilyNameText.Text = string.Empty;
    }
    private IReadOnlyList<ContentTypeMergeGroup> SelectedGroups() => _groups.Where(check => check.IsChecked == true).Select(check => (ContentTypeMergeGroup)check.Tag!).ToArray();
    private void SetBusy(bool busy)
    {
        _busy = busy;
        MergeGroupsPanel.IsEnabled = !busy;
        MergeTargetList.IsEnabled = MergeSourceList.IsEnabled = AddManualMergeGroupButton.IsEnabled = SelectSuggestedGroupsButton.IsEnabled = !busy;
        MergeFamilyNameText.IsEnabled = !busy;
        PreviewConsolidationButton.IsEnabled = CancelConsolidationButton.IsEnabled = !busy;
        ApplyConsolidationButton.IsEnabled = !busy && _preview is not null;
    }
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
    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
    private sealed record TypeItem(string Id, string Name) { public override string ToString() => Name; }
}
