using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WorldSeed.Content;
using WorldSeed.DesignSessions;
using WorldSeed.GameData;
using WorldSeed.LlmIntegration;
using WorldSeed.Publication;
using WorldSeed.ProjectPlanning;
using WorldSeed.RuleDrafting;
using WorldSeed.SchemaTranslation;
using WorldSeed.SourceIngestion;
using WorldSeed.WorkingRules;

namespace WorldSeed.App;

public partial class MainWindow : Window
{
    // A local model may need time to load into memory and generate a complete JSON proposal.
    // Keep the desktop timeout distinct from the short API/database calls.
    private readonly HttpClient _http;
    private readonly HttpClient _apiHttp;
    private readonly bool _initializeOnOpen;
    private readonly bool _cleanUpOnClose;
    private readonly bool _autoCloseOnOpen;
    private readonly IDesignProjectStore _projectStore;
    private readonly IWorkingRuleSetStore _workingRuleStore;
    private readonly HttpWorkingRulePreparationStore _workingRulePreparations;
    private WorkingRulePreparation? _workingRulePreparation;
    private bool _isPreparingWorkingRules;
    private readonly IProjectSchemaProposalStore _schemaProposalStore;
    private readonly IProjectSchemaChangeRequestStore _schemaChangeRequestStore;
    private readonly HttpGameDataWorkspaceClient _gameDataWorkspace;
    private readonly HttpContentProposalClient _contentProposals;
    private readonly HttpContentExpansionRunClient _contentExpansionRunsClient;
    private readonly HttpEvaluationAssistanceClient _evaluationAssistanceClient;
    private readonly HttpPublicationClient _publications;
    private readonly HttpProjectInventoryClient _projectInventoriesClient;
    private readonly HttpDevelopmentPlanClient _developmentPlansClient;
    private readonly WorldSeedSettingsStore _settingsStore = new();
    private readonly DispatcherTimer _inactivityTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly List<DesignProjectSummary> _projectSummaries = [];
    private readonly List<ProjectRuleItem> _projectRules = [];
    private readonly List<WorkingRule> _workingRules = [];
    private readonly List<string> _schemaQueueRuleIds = [];
    private readonly List<SchemaClarification> _schemaClarifications = [];
    private readonly List<SchemaChangeRequest> _schemaChangeRequests = [];
    private readonly List<GameDataEntityTypeItem> _gameDataEntityTypes = [];
    private readonly List<GameDataEntityInstanceItem> _gameDataEntityInstances = [];
    private readonly List<ContentProposal> _contentProposalItems = [];
    private readonly List<ContentProposalDecision> _contentProposalDecisions = [];
    private readonly List<ContentApplication> _contentApplications = [];
    private readonly List<ProjectContentBalanceProfile> _contentBalanceProfiles = [];
    private readonly List<ContentExpansionQueueItem> _contentExpansionQueue = [];
    private readonly List<ContentExpansionStage> _plannedContentExpansionStages = [];
    private readonly List<ContentExpansionRunWorkspaceItem> _contentExpansionRuns = [];
    private readonly List<EvaluationAssistanceProposal> _evaluationProposals = [];
    private readonly List<EvaluationProposalDecision> _evaluationDecisions = [];
    private readonly List<PublicationSnapshot> _publicationSnapshots = [];
    private readonly List<PublicationEdition> _publicationEditions = [];
    private readonly List<PublicationEditorialProposal> _publicationEditorialProposals = [];
    private readonly List<PublicationEditorialDecision> _publicationEditorialDecisions = [];
    private readonly List<PublicationSectionPlanItem> _publicationSectionPlan = [];
    private readonly List<PublicationSectionPlanItem> _publicationEntityPlan = [];
    private readonly List<ProjectInventory> _projectInventories = [];
    private readonly List<DevelopmentPlanProposal> _developmentPlans = [];
    private readonly List<DevelopmentPlanDecision> _developmentPlanDecisions = [];
    private readonly List<DevelopmentRecommendationDecision> _developmentRecommendationDecisions = [];
    private readonly List<ExpansionRequest> _expansionRequests = [];
    private readonly List<ExpansionRequestProgress> _expansionProgress = [];
    private readonly List<ExpansionSchemaDecision> _expansionSchemaDecisions = [];
    private int _projectLoadGeneration;
    private bool _updatingProjectSelector;
    private string? _pendingDeletionProjectId;
    private DesignProject? _project;
    private WorkingRuleSet? _workingRuleSet;
    private ProjectSchemaProposal? _schemaProposal;
    private ProjectSchemaProposal? _accountedProposal;
    private WorkingRuleSet? _accountedRules;
    private IReadOnlyDictionary<string, SchemaRuleAssessment> _schemaAssessments = new Dictionary<string, SchemaRuleAssessment>();
    private SchemaTransitionReview? _schemaTransitionReview;
    private ActiveGameSchema? _activeGameSchema;
    private ProjectGameData? _projectGameData;
    private string? _pendingSchemaQuestion;
    private IReadOnlyList<string> _pendingSchemaQuestionRuleIds = Array.Empty<string>();
    private readonly HashSet<string> _deferredSchemaRuleIds = new(StringComparer.Ordinal);
    private bool _resolvingSchemaQuestion;
    private string? _pendingContentApplicationProposalId;
    private bool _contentExpansionRunning;
    private bool _stopContentExpansionRequested;
    private int _contentExpansionGeneration;
    private bool _processingSchemaQueue;
    private bool _stopSchemaQueueRequested;
    private bool _buildingGameStructures;
    private readonly List<SchemaStructurePlan> _pendingStructurePlans = [];
    private int _pendingStructurePlanIndex;
    private bool _pendingStructureUsesQueue;
    private readonly HashSet<string> _completedStructureRuleIds = new(StringComparer.Ordinal);
    private readonly HashSet<int> _completedStructurePlans = [];
    private readonly List<string> _structureFailures = [];
    private readonly HashSet<string> _failedStructureRuleIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _originalStructureQueueIds = new(StringComparer.Ordinal);
    private WorkingRuleSet? _pendingStructureDiscoveryRules;
    private readonly List<SchemaStructurePlan> _pendingStructureRelationships = [];
    private int _pendingStructureDiscoveryOffset;
    private readonly Dictionary<string, bool> _schemaCategoryExpansion = new(StringComparer.Ordinal);
    private bool _applyingSchemaChange;
    private string? _lastSchemaTranslationFailureDetail;
    private string? _lastSchemaChangeClarificationQuestion;
    private string? _schemaChangeDiagnosticText;
    private readonly List<TextBox> _answerInputs = [];
    private IReadOnlyList<string> _activeQuestions = [];
    private WorldSeedSettings _settings = WorldSeedSettings.Default;
    private DateTimeOffset _lastInteractionAt = DateTimeOffset.UtcNow;
    private bool _settingsDialogOpen;
    private bool _shutdownCleanupStarted;
    private bool _shutdownCleanupFinished;

    private enum SchemaQueueItemResult { Saved, NeedsClarification, Failed }

    public MainWindow() : this(
        new HttpClient { Timeout = TimeSpan.FromMinutes(10) },
        new HttpClient { BaseAddress = DesktopEnvironment.ApiBaseUri },
        initializeOnOpen: !ShutdownSmokeRequested,
        cleanUpOnClose: true,
        autoCloseOnOpen: ShutdownSmokeRequested)
    {
    }

    internal MainWindow(HttpClient modelHttp, HttpClient apiHttp, bool initializeOnOpen = false, bool cleanUpOnClose = false, bool autoCloseOnOpen = false)
    {
        _http = modelHttp;
        _apiHttp = apiHttp;
        _initializeOnOpen = initializeOnOpen;
        _cleanUpOnClose = cleanUpOnClose;
        _autoCloseOnOpen = autoCloseOnOpen;
        _projectStore = new HttpDesignProjectStore(_apiHttp);
        _workingRuleStore = new HttpWorkingRuleSetStore(_apiHttp);
        _workingRulePreparations = new HttpWorkingRulePreparationStore(_apiHttp);
        _schemaProposalStore = new HttpProjectSchemaProposalStore(_apiHttp);
        _schemaChangeRequestStore = new HttpProjectSchemaChangeRequestStore(_apiHttp);
        _gameDataWorkspace = new HttpGameDataWorkspaceClient(_apiHttp);
        _contentProposals = new HttpContentProposalClient(_apiHttp);
        _contentExpansionRunsClient = new HttpContentExpansionRunClient(_apiHttp);
        _evaluationAssistanceClient = new HttpEvaluationAssistanceClient(_apiHttp);
        _publications = new HttpPublicationClient(_apiHttp);
        _projectInventoriesClient = new HttpProjectInventoryClient(_apiHttp);
        _developmentPlansClient = new HttpDevelopmentPlanClient(_apiHttp);
        InitializeComponent();
        SourceNotesList.ItemTemplate = new FuncDataTemplate<SourceListItem>((item, _) =>
        {
            if (item is null) return new TextBlock();
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*"), ColumnSpacing = 6 };
            var icon = new TextBlock { Text = item.Status == "Draft ready" ? "✓" : item.Status == "Not started" ? "○" : "!", VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(icon, item.Status);
            var name = new TextBlock { Text = item.Note.Origin?.DisplayName ?? item.Note.Id, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(name, item.Note.Origin?.DisplayName ?? item.Note.Id);
            Grid.SetColumn(name, 1); row.Children.Add(icon); row.Children.Add(name);
            return row;
        });
        ContentExpansionQueueList.SelectionChanged += ContentExpansionQueueList_SelectionChanged;
        _settings = _settingsStore.Load();
        _inactivityTimer.Tick += InactivityTimer_Tick;
        _inactivityTimer.Start();
        RefreshContentProposalView();
    }
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        RegisterInteraction();
        AppLog.Info("Application opened.");
        if (_autoCloseOnOpen)
        {
            AppLog.Info("Native shutdown smoke test requested; closing through the normal window lifetime.");
            Dispatcher.UIThread.Post(Close);
            return;
        }
        if (_initializeOnOpen) _ = InitializeAsync();
    }

    private static bool ShutdownSmokeRequested => Environment.GetCommandLineArgs().Contains("--shutdown-smoke", StringComparer.OrdinalIgnoreCase);
    protected override void OnPointerMoved(PointerEventArgs e) { RegisterInteraction(); base.OnPointerMoved(e); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { RegisterInteraction(); base.OnPointerPressed(e); }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) { RegisterInteraction(); base.OnPointerWheelChanged(e); }
    protected override void OnKeyDown(KeyEventArgs e) { RegisterInteraction(); base.OnKeyDown(e); }
    protected override void OnTextInput(TextInputEventArgs e) { RegisterInteraction(); base.OnTextInput(e); }

    private void RegisterInteraction() => _lastInteractionAt = DateTimeOffset.UtcNow;

    private void InactivityTimer_Tick(object? sender, EventArgs e)
    {
        if (_isPreparingWorkingRules || _buildingGameStructures || _processingSchemaQueue || _sourcebookBusy) { RegisterInteraction(); return; }
        if (_settingsDialogOpen || _consolidationDialogOpen || _settings.IdleTimeoutMinutes == 0) return;
        var timeout = TimeSpan.FromMinutes(_settings.IdleTimeoutMinutes);
        if (DateTimeOffset.UtcNow - _lastInteractionAt < timeout) return;
        _inactivityTimer.Stop();
        AppLog.Info($"Closing application after {_settings.IdleTimeoutMinutes} minutes without interaction.");
        Close();
    }

    private async void OpenSettings_Click(object? sender, RoutedEventArgs e)
    {
        if (_settingsDialogOpen) return;
        _settingsDialogOpen = true;
        RegisterInteraction();
        try
        {
            var window = new SettingsWindow(_settings.IdleTimeoutMinutes);
            if (await window.ShowDialog<bool>(this) is not true) return;
            _settings = new WorldSeedSettings(window.IdleTimeoutMinutes);
            _settingsStore.Save(_settings);
            RegisterInteraction();
            var behavior = _settings.IdleTimeoutMinutes == 0 ? "Automatic closing is disabled." : $"WorldSeed will close after {_settings.IdleTimeoutMinutes} minutes without interaction.";
            StatusText.Text = behavior;
            AppLog.Info(behavior);
        }
        catch (Exception ex)
        {
            AppLog.Error("Save desktop settings", ex);
            StatusText.Text = "WorldSeed could not save the desktop settings. See the diagnostic log.";
        }
        finally
        {
            _settingsDialogOpen = false;
            RegisterInteraction();
        }
    }

    private async Task InitializeAsync()
    {
        try
        {
            await RefreshModelsAsync();
            await ImportLegacyProjectsAsync();
            await RefreshProjectsAsync();
            await ChooseStartupProjectAsync();
        }
        catch (Exception ex) { AppLog.Error("Initialize application", ex); StatusText.Text = "WorldSeed could not load its local projects. See the diagnostic log."; }
    }

    /// <summary>Copies old file-backed projects into the local database once, without deleting their JSON originals.</summary>
    private async Task ImportLegacyProjectsAsync()
    {
        var imported = 0;
        foreach (var directory in LegacyProjectDirectories().Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists))
        {
            var legacyStore = new JsonDesignProjectStore(directory);
            foreach (var summary in await legacyStore.ListAsync())
            {
                if (await ProjectStore().LoadAsync(summary.Id) is not null) continue;
                var project = await legacyStore.LoadAsync(summary.Id);
                if (project is null) continue;
                await ProjectStore().SaveAsync(DesignProjectService.EndIncompleteSessions(project));
                imported++;
            }
        }
        if (imported > 0) AppLog.Info($"Imported {imported} legacy file-backed project(s) into the local database.");
    }

    private static IEnumerable<string> LegacyProjectDirectories()
    {
        var worldSeedDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorldSeed");
        yield return Path.Combine(worldSeedDirectory, "projects");
        var preferencePath = Path.Combine(worldSeedDirectory, "preferences.json");
        if (!File.Exists(preferencePath)) yield break;
        string? priorDirectory = null;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(preferencePath));
            if (document.RootElement.TryGetProperty("LastProjectDirectory", out var directory)) priorDirectory = directory.GetString();
        }
        catch (JsonException) { /* A legacy preference failure must not block startup. */ }
        if (!string.IsNullOrWhiteSpace(priorDirectory)) yield return priorDirectory;
    }

    private async Task RefreshProjectsAsync()
    {
        _updatingProjectSelector = true;
        try
        {
            _projectSummaries.Clear();
            _projectSummaries.AddRange(await ProjectStore().ListAsync());
            ProjectSelector.ItemsSource = _projectSummaries.Select(project => new ProjectListItem(project)).ToArray();
            if (_project is not null) ProjectSelector.SelectedIndex = _projectSummaries.FindIndex(project => project.Id == _project.Id);
        }
        finally { _updatingProjectSelector = false; }
        ProjectLocationText.Text = "Project database: http://localhost:5080 (Docker local stack)";
    }

    private async Task ChooseStartupProjectAsync()
    {
        var chooser = new StartupProjectWindow(_projectSummaries);
        if (await chooser.ShowDialog<bool>(this) is not true) { StatusText.Text = "Choose or create a project to begin."; return; }
        if (chooser.CreateNew) { await CreateProjectAsync(); return; }
        if (chooser.SelectedProjectId is not null) await LoadProjectAsync(chooser.SelectedProjectId);
    }

    private async void CreateProject_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await CreateProjectAsync();

    private async Task CreateProjectAsync()
    {
        try
        {
            var dialog = new NewProjectWindow();
            if (await dialog.ShowDialog<bool>(this) is not true || string.IsNullOrWhiteSpace(dialog.ProjectName)) return;
            _project = DesignProjectService.Create($"project-{Guid.NewGuid():N}", dialog.ProjectName, dialog.Description);
            _workingRuleSet = null;
            _projectLoadGeneration++;
            ClearProjectView();
            await ProjectStore().SaveAsync(_project);
            await RefreshProjectsAsync();
            RefreshNotes(); ShowSelectedSource();
            ProjectLocationText.Text = "Project database: http://localhost:5080 (Docker local stack)";
            StatusText.Text = $"Project '{_project.Name}' created in the local database.";
            AppLog.Info($"Created project '{_project.Id}' in the local database.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Create project", ex);
            StatusText.Text = "Could not create the project. The application remains open.";
            DraftText.Text = $"Project creation detail: {ex.GetType().Name}: {ex.Message}\n\nDiagnostic log: {AppLog.CurrentPath}";
        }
    }

    private async void ProjectSelector_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_updatingProjectSelector) return;
        var index = ProjectSelector.SelectedIndex;
        if (index < 0 || index >= _projectSummaries.Count) return;
        await LoadProjectAsync(_projectSummaries[index].Id);
    }

    private async Task LoadProjectAsync(string projectId)
    {
        ResetDeleteConfirmation();
        var generation = ++_projectLoadGeneration;
        try
        {
            var loaded = await ProjectStore().LoadAsync(projectId);
            if (generation != _projectLoadGeneration) return;
            _project = loaded;
            ClearProjectView();
            if (_project is not null)
            {
                await LoadWorkingRuleSetAsync(_project.Id);
                await LoadSchemaProposalAsync(_project.Id);
                await LoadSchemaChangeRequestsAsync(_project.Id);
                await LoadGameDataWorkspaceAsync(_project.Id);
                await LoadContentProposalsAsync(_project.Id);
                await LoadContentExpansionRunsAsync(_project.Id);
                await LoadEvaluationAssistanceAsync(_project.Id);
                await LoadPublicationSnapshotsAsync(_project.Id);
                await LoadProjectInventoriesAsync(_project.Id);
                await LoadDevelopmentPlansAsync(_project.Id);
                RefreshNotes(); ShowSelectedSource();
                ProjectLocationText.Text = "Project database: http://localhost:5080 (Docker local stack)";
                _updatingProjectSelector = true;
                ProjectSelector.SelectedIndex = _projectSummaries.FindIndex(project => project.Id == _project.Id);
                _updatingProjectSelector = false;
                StatusText.Text = $"Loaded project '{_project.Name}' from the local database.";
                AppLog.Info($"Loaded project '{_project.Id}'.");
            }
        }
        catch (Exception ex) { AppLog.Error("Load selected project", ex); StatusText.Text = "Could not load that project. See the diagnostic log."; }
    }

    private async void CheckServer_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            using var response = await _apiHttp.GetAsync("health");
            response.EnsureSuccessStatusCode();
            StatusText.Text = "Local database service is available.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Check local database service", ex);
            StatusText.Text = "The local database service is unavailable. Start it with deploy\\worldseed-local.bat.";
        }
    }

    private async void DeleteProject_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_project is null) { StatusText.Text = "Select a project to delete."; return; }
        if (_pendingDeletionProjectId != _project.Id)
        {
            _pendingDeletionProjectId = _project.Id;
            DeleteProjectButton.Content = "Confirm Delete";
            StatusText.Text = $"Click Confirm delete to permanently remove '{_project.Name}' from this folder.";
            return;
        }
        try
        {
            var id = _project.Id;
            await WorkingRuleStore().DeleteAsync(id);
            await ProjectStore().DeleteAsync(id);
            AppLog.Info($"Deleted project '{id}'.");
            _project = null;
            _projectLoadGeneration++;
            ClearProjectView();
            ResetDeleteConfirmation();
            await RefreshProjectsAsync();
            RefreshNotes(); ShowSelectedSource();
            StatusText.Text = "Project deleted.";
        }
        catch (Exception ex) { AppLog.Error("Delete project", ex); StatusText.Text = "Could not delete the project. See the diagnostic log."; ResetDeleteConfirmation(); }
    }

    private void ResetDeleteConfirmation()
    {
        _pendingDeletionProjectId = null;
        DeleteProjectButton.Content = "Delete";
    }

    private async Task RefreshModelsAsync()
    {
        try
        {
            var models = await new OllamaModelCatalog(_http).GetInstalledModelsAsync();
            ModelSelector.ItemsSource = models.Select(model => model.Name).ToArray();
            ModelSelector.SelectedItem = models.Any(model => model.Name == "gemma3:12b") ? "gemma3:12b" : models.FirstOrDefault()?.Name;
            StatusText.Text = models.Count == 0 ? "No local models found." : "Local models refreshed.";
            RefreshSchemaChangeRequests();
        }
        catch { StatusText.Text = "Could not reach Ollama. Start it, then refresh."; RefreshSchemaChangeRequests(); }
    }

    private async void CheckLocalModels_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await RefreshModelsAsync();

    private void RefreshNotes()
    {
        var selectedId = SelectedNote?.Id;
        var notes = _project?.SourceNotes ?? [];
        SourceNotesList.ItemsSource = notes.Select(note => new SourceListItem(note, StatusFor(note))).ToArray();
        var selectedIndex = notes.ToList().FindIndex(note => note.Id == selectedId);
        SourceNotesList.SelectedIndex = selectedIndex >= 0 ? selectedIndex : (notes.Count > 0 ? 0 : -1);
    }

    private async void AddNotes_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, FileTypeFilter = [new FilePickerFileType("Plain text") { Patterns = ["*.txt"] }] });
        var requests = files.Select(file => new PlainTextSourceRequest($"source-{Guid.NewGuid():N}", file.TryGetLocalPath() ?? "")).Where(request => request.FilePath.Length > 0).ToArray();
        if (requests.Length == 0) return;
        if (_project is null) { StatusText.Text = "Create or select a project before adding source files."; return; }
        try { _project = DesignProjectService.AddSources(_project, await new PlainTextSourceImporter().ImportAsync(requests)); await ProjectStore().SaveAsync(_project); RefreshNotes(); StatusText.Text = $"{_project.SourceNotes.Count} original note(s) preserved in '{_project.Name}'."; }
        catch (Exception ex) { AppLog.Error("Import source notes", ex); StatusText.Text = ex.Message; }
    }

    private async void AddDesignIdea_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_project is null) { StatusText.Text = "Create or select a project before adding a design idea."; return; }
        var dialog = new DesignIdeaWindow();
        if (await dialog.ShowDialog<bool>(this) is not true) return;
        await PreserveDesignIdeaAsync(dialog.IdeaTitle!, dialog.IdeaText!);
    }

    internal async Task<bool> PreserveDesignIdeaAsync(string title, string originalText)
    {
        if (_project is null) { StatusText.Text = "Create or select a project before adding a design idea."; return false; }
        try
        {
            var note = DesignIdeaSourceService.Create($"source-{Guid.NewGuid():N}", title, originalText, DateTimeOffset.UtcNow);
            _project = DesignProjectService.AddSources(_project, [note]);
            await ProjectStore().SaveAsync(_project);
            RefreshNotes();
            SourceNotesList.SelectedIndex = _project.SourceNotes.ToList().FindIndex(source => source.Id == note.Id);
            ShowSelectedSource();
            StatusText.Text = $"Design idea '{title.Trim()}' was preserved as original source. Start the selected source when ready.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Preserve design idea", ex);
            StatusText.Text = "WorldSeed could not preserve the design idea. See the diagnostic log.";
            return false;
        }
    }

    private async void RemoveSelectedNote_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var note = SelectedNote; if (note is null) return;
        if (_project is null) return;
        try
        {
            _project = DesignProjectService.RemoveSource(_project, note.Id);
            await WorkingRuleStore().DeleteAsync(_project.Id);
            await ProjectStore().SaveAsync(_project);
            _workingRuleSet = null;
            RefreshWorkingRulesView();
            RefreshNotes(); ShowSelectedSource();
            StatusText.Text = $"{_project.SourceNotes.Count} original note(s) preserved. The working proposal was cleared because its evidence may have changed.";
        }
        catch (Exception ex) { AppLog.Error("Remove source note", ex); StatusText.Text = "Could not remove the note safely. See the diagnostic log."; }
    }

    private void SourceNotesList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => ShowSelectedSource();
    private void RuleList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (RuleList.SelectedIndex is var index && index >= 0 && index < _projectRules.Count) DraftText.Text = FormatRule(_projectRules[index].Rule);
    }
    private DesignSourceNote? SelectedNote => _project is not null && SourceNotesList.SelectedIndex is var index && index >= 0 && index < _project.SourceNotes.Count ? _project.SourceNotes[index] : null;

    private async void CreateSession_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var note = SelectedNote;
        if (_project is null || note is null || ModelSelector.SelectedItem is not string model) { StatusText.Text = "Select a project, one source file, and a local model."; return; }
        var service = CreateService(model, out var capture);
        var existing = SessionFor(note);
        if (existing?.LatestTurn?.Action == RuleDraftAction.AskClarifyingQuestion)
        {
            ShowSelectedSource();
            StatusText.Text = "Answer The Saved Questions Above The Original Source Text, Then Continue.";
            return;
        }
        await AdvanceAndSaveAsync(note, existing ?? service.Start($"session-{Guid.NewGuid():N}", _project.Id, "local", note), service, capture, model);
    }

    private async void SubmitAnswers_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var note = SelectedNote;
        var session = note is null ? null : SessionFor(note);
        if (_project is null || note is null || session is null || ModelSelector.SelectedItem is not string model) return;
        var answers = _answerInputs.Select(input => input.Text?.Trim() ?? "").ToArray();
        if (_activeQuestions.Count == 0 || answers.Length != _activeQuestions.Count) return;
        if (answers.Any(string.IsNullOrWhiteSpace)) { StatusText.Text = "Please answer every question before continuing."; return; }
        var text = string.Join("\n\n", _activeQuestions.Zip(answers, (question, answer) => $"Question: {question}\nAnswer: {answer}"));
        var service = CreateService(model, out var capture);
        session = service.AddDesignerMessage(session, text, new DesignSourceNote($"answer-{Guid.NewGuid():N}", text, DateTimeOffset.UtcNow, new SourceNoteOrigin("Designer answers")));
        _project = DesignProjectService.SaveSession(_project, session);
        await ProjectStore().SaveAsync(_project);
        AppLog.Info($"Saved designer answers for session '{session.Id}' before drafting.");
        await AdvanceAndSaveAsync(note, session, service, capture, model);
    }

    private DesignSessionService CreateService(string model, out CapturingClient capture)
    {
        capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
        return new DesignSessionService(new RuleDraftingService(capture));
    }

    private async Task AdvanceAndSaveAsync(DesignSourceNote note, DesignSession session, DesignSessionService service, CapturingClient capture, string model)
    {
        DraftButton.IsEnabled = false; SubmitAnswersButton.IsEnabled = false;
        StatusText.Text = $"Processing {note.Origin?.DisplayName ?? note.Id} with {model} in small passage batches…";
        try
        {
            var isExpansion = _expansionRequests.Any(item => item.SourceNoteId == note.Id);
            var result = await service.AdvanceAsync(
                session,
                isExpansion ? ExpansionRequestService.ClarificationInstruction : null,
                requireClarificationOnFirstTurn: isExpansion,
                progress: new Progress<RuleDraftProgress>(progress =>
                {
                    if (!DraftButton.IsEnabled && _project?.Id == session.ProjectId && SelectedNote?.Id == note.Id)
                        StatusText.Text = $"Processing Source Passages {progress.CompletedPassages} Of {progress.TotalPassages}…";
                }));
            if (_project is null || _project.Id != result.ProjectId) throw new InvalidOperationException("The selected project changed while drafting. Return to the original project before retrying.");
            _project = DesignProjectService.SaveSession(_project, result); await ProjectStore().SaveAsync(_project); await RefreshProjectsAsync(); RefreshNotes(); ShowSelectedSource();
            await LoadDevelopmentPlansAsync(_project.Id);
            StatusText.Text = result.LatestTurn!.Action == RuleDraftAction.PresentDraft
                ? result.LatestTurn.Draft?.OpenQuestions.Count > 0
                    ? "Draft Saved With Unresolved Material. Review The Conversation Panel And Source Evidence."
                    : "Validated draft saved in this project. Review each rule and its exact source excerpt."
                : "Clarification needed; the project was saved locally. Answer the questions in the Conversation panel.";
        }
        catch (RuleDraftFormatException ex) { AppLog.Error("Validate model draft", ex); StatusText.Text = "The model returned text WorldSeed could not safely use. Nothing was saved."; DraftText.Text = $"Format detail: {ex.Message}\n\nRaw model output (for diagnosis):\n{Preview(capture.Last?.Content)}"; }
        catch (Exception ex) { AppLog.Error("Draft source", ex); StatusText.Text = "Drafting failed before a usable result was produced."; DraftText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic log: {AppLog.CurrentPath}"; }
        finally { DraftButton.IsEnabled = true; SubmitAnswersButton.IsEnabled = true; }
    }

    private void ShowSelectedSource()
    {
        QuestionsPanel.Children.Clear(); _answerInputs.Clear(); _activeQuestions = []; SubmitAnswersButton.IsVisible = false;
        SubmitAnswersButton.Content = "Submit Answers And Continue";
        DraftButton.Content = "Start Selected Source";
        RefreshRules();
        var note = SelectedNote;
        if (note is null) { SourceText.Text = "Select a source file to inspect its original note."; QuestionHeading.Text = ""; DraftText.Text = "A validated draft will appear here with its source excerpts."; return; }
        SourceText.Text = $"Original note — {note.Origin?.DisplayName ?? note.Id}\n\n{note.OriginalText}";
        var session = SessionFor(note);
        if (session?.LatestTurn is null) { QuestionHeading.Text = "No session yet"; DraftText.Text = "Start this source when ready. It will remain separate from other imported files."; return; }
        var turn = session.LatestTurn;
        DraftButton.Content = turn.Action == RuleDraftAction.AskClarifyingQuestion ? "Resume Selected Source" : "Retry Selected Source";
        if (turn.Action == RuleDraftAction.AskClarifyingQuestion)
        {
            _activeQuestions = turn.ClarifyingQuestions.Count > 0 ? turn.ClarifyingQuestions : turn.ClarifyingQuestion is null ? [] : [turn.ClarifyingQuestion];
            SourceText.Text = "WorldSeed needs the answers below before it can create a traceable rule draft. Your original note remains preserved in this project.";
            QuestionHeading.Text = "Questions to answer";
            foreach (var question in _activeQuestions)
            {
                QuestionsPanel.Children.Add(new TextBlock { Text = question, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                var input = new TextBox { PlaceholderText = "Your answer", AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MinHeight = 58 }; _answerInputs.Add(input); QuestionsPanel.Children.Add(input);
            }
            SubmitAnswersButton.IsVisible = _answerInputs.Count > 0;
            DraftText.Text = "No processed rules yet. The model needs the answers shown in the Conversation panel before it can create a traceable draft.";
            return;
        }
        QuestionHeading.Text = "Draft ready";
        var extractionWarnings = turn.Draft?.OpenQuestions.ToArray() ?? [];
        if (extractionWarnings.Length > 0)
        {
            QuestionHeading.Text = "Draft Saved — Some Source Passages Need Review";
            _activeQuestions = extractionWarnings;
            foreach (var warning in extractionWarnings)
            {
                QuestionsPanel.Children.Add(new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap });
                var input = new TextBox { PlaceholderText = "Clarify This Material, Or Mark It As Non-Game Material Below", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 58 };
                _answerInputs.Add(input); QuestionsPanel.Children.Add(input);
                var nonGame = new Button { Content = "Mark As Non-Game Material" };
                nonGame.Click += async (_, _) =>
                {
                    if (!DraftButton.IsEnabled) return;
                    nonGame.IsEnabled = false;
                    try { await MarkSourceReviewAsNonGameMaterialAsync(session.Id, warning); }
                    catch (Exception ex) { AppLog.Error("Classify source review", ex); StatusText.Text = "Could Not Save The Review Decision. Try Again."; }
                    finally { nonGame.IsEnabled = true; }
                };
                QuestionsPanel.Children.Add(nonGame);
            }
            SubmitAnswersButton.Content = "Save Answers And Retry Source";
            SubmitAnswersButton.IsVisible = true;
        }
        var firstRule = _projectRules.FindIndex(item => item.SessionId == session.Id);
        if (firstRule >= 0) RuleList.SelectedIndex = firstRule;
    }

    public async Task MarkSourceReviewAsNonGameMaterialAsync(string sessionId, string reviewText)
    {
        var project = _project ?? throw new InvalidOperationException("Select A Project First.");
        var typedAnswers = _activeQuestions.Zip(_answerInputs, (question, input) => (question, input.Text))
            .ToDictionary(item => item.question, item => item.Text, StringComparer.Ordinal);
        var session = project.Sessions.Single(item => item.Id == sessionId);
        var updated = DesignProjectService.SaveSession(project, DesignSessionService.MarkReviewAsNonGameMaterial(session, reviewText));
        DraftButton.IsEnabled = false; SubmitAnswersButton.IsEnabled = false;
        try
        {
            await ProjectStore().SaveAsync(updated);
            if (_project?.Id != project.Id) return;
            _project = updated; RefreshNotes(); ShowSelectedSource();
            if (SelectedNote is { } selected && SessionFor(selected)?.Id == sessionId)
                for (var index = 0; index < _activeQuestions.Count; index++)
                    if (typedAnswers.TryGetValue(_activeQuestions[index], out var text)) _answerInputs[index].Text = text;
            StatusText.Text = "Review Decision Saved. Original Material And Existing Rules Were Preserved.";
        }
        finally { DraftButton.IsEnabled = true; SubmitAnswersButton.IsEnabled = true; }
    }

    private void RefreshRules()
    {
        var selectedRule = RuleList.SelectedIndex is var index && index >= 0 && index < _projectRules.Count ? _projectRules[index] : null;
        _projectRules.Clear();
        if (_project is not null)
        {
            _projectRules.AddRange(_project.Sessions
                .Where(session => session.LatestTurn?.Action == RuleDraftAction.PresentDraft && session.LatestTurn.Draft is not null)
                .SelectMany(session => session.LatestTurn!.Draft!.Rules.Select(rule => new ProjectRuleItem(session.Id, session.SourceNotes.FirstOrDefault()?.Origin?.DisplayName ?? "Source", rule))));
        }
        RuleList.ItemsSource = _projectRules;
        RuleList.SelectedIndex = selectedRule is null ? -1 : _projectRules.FindIndex(item => item.SessionId == selectedRule.SessionId && item.Rule.Id == selectedRule.Rule.Id);
    }

    private async void BuildWorkingRules_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await BuildWorkingRulesAsync(false);
    private async void AddMissingWorkingRules_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await BuildWorkingRulesAsync(true);

    internal async Task BuildWorkingRulesAsync(bool addMissingOnly)
    {
        if (_isPreparingWorkingRules) return;
        if (_project is null || ModelSelector.SelectedItem is not string model)
        {
            WorkingRulesStatusText.Text = "Select a project and a local model on the Sources tab first.";
            return;
        }
        BuildWorkingRulesButton.IsEnabled = false;
        AddMissingWorkingRulesButton.IsEnabled = false;
        _isPreparingWorkingRules = true;
        ResumeWorkingRulesButton.IsEnabled = false; DiscardWorkingRulesCheckpointButton.IsEnabled = false;
        WorkingRulesActivityBar.IsVisible = true;
        var project = _project;
        var startingRules = _workingRuleSet;
        var projectId = _project.Id;
        var active = true;
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var requestElapsed = System.Diagnostics.Stopwatch.StartNew();
        WorkingRuleSetProgress? latest = null;
        string? finalStage = null;
        void ShowProgress()
        {
            if (!active || _project?.Id != projectId) return;
            var clock = elapsed.Elapsed.ToString(@"hh\:mm\:ss");
            WorkingRulesStatusText.Text = finalStage is not null ? $"{finalStage}. Elapsed: {clock}."
                : latest is null ? $"Preparing Project Rules With {model}. Elapsed: {clock}."
                : $"{latest.PreparedRules} / {latest.TotalRules} Source Rules Prepared (Checkpointed Separately From Project Rules). Batch {latest.BatchNumber} / {latest.TotalBatches}.\n{latest.Activity}. Model Requests: {latest.RequestNumber}. Elapsed: {clock}."
                  + (latest.RequestRuleCount > 0 ? $"\nWaiting For Local Model: {requestElapsed.Elapsed.ToString(@"hh\:mm\:ss")} ({latest.RequestRuleCount} Rules In This Request)." : "");
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => ShowProgress();
        var progress = new Progress<WorkingRuleSetProgress>(value =>
        {
            if (!active || finalStage is not null) return;
            if (value.RequestNumber != latest?.RequestNumber) requestElapsed.Restart();
            latest = value; ShowProgress();
        });
        ShowProgress(); timer.Start();
        var capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
        try
        {
            var result = await new WorkingRuleSetFormalizationService(capture, preparations: _workingRulePreparations).CreateProposalAsync(project, startingRules, addMissingOnly: addMissingOnly, progress: progress);
            if (_project?.Id != projectId) throw new InvalidOperationException("The Selected Project Changed While Preparing Rules. Return To The Original Project And Retry.");
            if (result.BatchCount == 0)
            {
                WorkingRulesStatusText.Text = "All Completed Draft Rules Already Have Working Rule Citations. No Changes Were Needed.";
                return;
            }
            finalStage = "Saving Prepared Project Rules"; ShowProgress();
            await _workingRulePreparations.ApplyAsync(result.RuleSet, WorkingRulePreparationBinding.Fingerprint(project, startingRules, addMissingOnly));
            finalStage = "Project Rules Saved; Refreshing Workspace"; ShowProgress();
            _workingRuleSet = result.RuleSet;
            try { await _workingRulePreparations.DeleteAsync(projectId); }
            catch (Exception ex) { AppLog.Error("Clear saved rules checkpoint", ex); }
            await LoadDevelopmentPlansAsync(_project.Id);
            await LoadSchemaProposalAsync(_project.Id);
            _schemaTransitionReview = null;
            _schemaQueueRuleIds.Clear();
        _deferredSchemaRuleIds.Clear();
            _pendingSchemaQuestion = null;
            _pendingSchemaQuestionRuleIds = Array.Empty<string>();
            ClearPendingStructureWork();
            _schemaClarifications.Clear();
            SchemaQuestionPanel.IsVisible = false;
            RefreshWorkingRulesView();
            RefreshSchemaView();
            WorkingRulesStatusText.Text = $"Saved Project Rules Revision {_workingRuleSet.Revision} From {result.BatchCount} Validated Batches. Next: Review These Rules, Then Use Them In Schema.";
            AppLog.Info($"Saved working rule set revision {_workingRuleSet.Revision} for project '{_project.Id}'.");
        }
        catch (WorkingRuleSetFormatException ex)
        {
            AppLog.Error("Validate working rule proposal", ex);
            WorkingRulesStatusText.Text = "The Model Could Not Prepare Every Source Rule, Even After Recovery. Checkpointed Work Was Kept; Project Rules Were Not Changed. Resume To Retry The Remaining Rules.";
            WorkingRuleText.Text = $"Format detail: {ex.Message}\n\nRaw model output (for diagnosis):\n{Preview(capture.Last?.Content)}";
        }
        catch (LlmClientException ex) when (ex.InnerException is TaskCanceledException)
        {
            AppLog.Error("Build working rule proposal timeout", ex);
            WorkingRulesStatusText.Text = "The local model did not finish within 10 minutes. Nothing was saved; try a smaller/faster model or reduce the source material for this pass.";
            WorkingRuleText.Text = $"The request timed out while waiting for Ollama.\n\nDiagnostic log: {AppLog.CurrentPath}";
        }
        catch (TaskCanceledException ex)
        {
            AppLog.Error("Build working rule proposal timeout", ex);
            WorkingRulesStatusText.Text = "The local model did not finish within 10 minutes. Nothing was saved; try a smaller/faster model or reduce the source material for this pass.";
            WorkingRuleText.Text = $"The request timed out while waiting for Ollama.\n\nDiagnostic log: {AppLog.CurrentPath}";
        }
        catch (Exception ex)
        {
            AppLog.Error("Build working rule proposal", ex);
            WorkingRulesStatusText.Text = "Working-rule formalization failed before a usable proposal was produced.";
            WorkingRuleText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic log: {AppLog.CurrentPath}";
        }
        finally
        {
            active = false; timer.Stop();
            WorkingRulesActivityBar.IsVisible = false;
            _isPreparingWorkingRules = false; RegisterInteraction();
            BuildWorkingRulesButton.IsEnabled = true; AddMissingWorkingRulesButton.IsEnabled = true;
            await RefreshWorkingRulePreparationAsync(projectId);
        }
    }

    private async void ReloadWorkingRules_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_project is null) { WorkingRulesStatusText.Text = "Select a project first."; return; }
        await LoadWorkingRuleSetAsync(_project.Id);
    }

    private async Task LoadWorkingRuleSetAsync(string projectId)
    {
        try
        {
            _workingRuleSet = await WorkingRuleStore().LoadAsync(projectId);
            RefreshWorkingRulesView();
            await RefreshWorkingRulePreparationAsync(projectId);
        }
        catch (Exception ex)
        {
            AppLog.Error("Load working rule set", ex);
            _workingRuleSet = null;
            RefreshWorkingRulesView();
            WorkingRulesStatusText.Text = "Could Not Load Saved Project Rules. See The Diagnostic Log.";
        }
    }

    private async Task LoadSchemaProposalAsync(string projectId)
    {
        try
        {
            _schemaProposal = await SchemaProposalStore().LoadAsync(projectId);
            _schemaTransitionReview = null;
            _schemaClarifications.Clear();
            if (_schemaProposal?.Clarifications is not null) _schemaClarifications.AddRange(_schemaProposal.Clarifications);
            RefreshSchemaView();
        }
        catch (Exception ex)
        {
            AppLog.Error("Load schema proposal", ex);
            _schemaProposal = null;
            _schemaTransitionReview = null;
            RefreshSchemaView();
            SchemaStatusText.Text = "Could not load the saved schema proposal. See the diagnostic log.";
        }
    }

    private async Task LoadSchemaChangeRequestsAsync(string projectId)
    {
        try
        {
            _schemaChangeRequests.Clear();
            _schemaChangeRequests.AddRange(await SchemaChangeRequestStore().ListAsync(projectId));
            RefreshSchemaChangeRequests();
        }
        catch (Exception ex)
        {
            AppLog.Error("Load schema-change requests", ex);
            _schemaChangeRequests.Clear();
            RefreshSchemaChangeRequests();
            SchemaChangeRequestsText.Text = "Could not load saved schema-change requests. See the diagnostic log.";
        }
    }

    private async Task LoadGameDataWorkspaceAsync(string projectId)
    {
        try
        {
            _activeGameSchema = await _gameDataWorkspace.LoadActiveSchemaAsync(projectId);
            _projectGameData = _activeGameSchema is null ? null : await _gameDataWorkspace.LoadGameDataAsync(projectId);
            RefreshGameDataView();
        }
        catch (Exception ex)
        {
            AppLog.Error("Load game data workspace", ex);
            _activeGameSchema = null;
            _projectGameData = null;
            RefreshGameDataView();
            GameDataStatusText.Text = "Could not load the game-data workspace. See the diagnostic log.";
        }
    }

    private async void ActivateSchema_Click(object? sender, RoutedEventArgs e) => await ActivateSchemaAsync();

    internal async Task ActivateSchemaAsync()
    {
        if (_project is null || _schemaProposal is null)
        {
            SchemaStatusText.Text = "Save a schema proposal before making it active.";
            return;
        }
        ActivateSchemaButton.IsEnabled = false;
        ActivateSchemaFromReadyGameDataButton.IsEnabled = false;
        ActivateSchemaFromEmptyGameDataButton.IsEnabled = false;
        try
        {
            if (_activeGameSchema is not null && !TransitionReviewMatchesProposal())
            {
                _schemaTransitionReview = await _gameDataWorkspace.ReviewTransitionAsync(_project.Id);
                SchemaStatusText.Text = FormatSchemaTransitionReview(_schemaTransitionReview);
                RefreshSchemaActivationControls();
                return;
            }
            if (_activeGameSchema is not null && _schemaTransitionReview is { CanActivate: false })
            {
                SchemaStatusText.Text = FormatSchemaTransitionReview(_schemaTransitionReview);
                return;
            }
            _activeGameSchema = await _gameDataWorkspace.ActivateAsync(_project.Id);
            _projectGameData = await _gameDataWorkspace.LoadGameDataAsync(_project.Id);
            _schemaTransitionReview = null;
            RefreshGameDataView();
            RefreshSchemaView();
            await LoadDevelopmentPlansAsync(_project.Id);
            var detail = _projectGameData is null ? "No Game Data Document Was Returned." : GameDataService.HasAuthoredContent(_projectGameData) ? "Existing Game Data Was Preserved." : "An Empty Game Data Document Is Ready For Entries.";
            SchemaStatusText.Text = $"Active schema revision {_activeGameSchema.Revision} is ready. {detail}";
            AppLog.Info($"Activated schema revision {_activeGameSchema.Revision} for project '{_project.Id}'.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Activate saved schema proposal", ex);
            var detail = ex is HttpRequestException ? ex.Message : "See the diagnostic log.";
            SchemaStatusText.Text = "Could not activate the saved schema proposal. " + detail;
            GameDataStatusText.Text = "Activation failed. Existing game data was not changed.";
        }
        finally
        {
            RefreshSchemaActivationControls();
            RefreshGameDataControls();
        }
    }

    private async void BuildSchema_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        _deferredSchemaRuleIds.Clear();
        await ProcessSchemaQueueAsync();
    }

    private async void BuildGameStructures_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await BuildGameStructuresAsync();

    private async void BuildQueuedStructures_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await ProcessSchemaQueueAsync();

    private void StopSchemaQueue_Click(object? sender, RoutedEventArgs e)
    {
        _stopSchemaQueueRequested = true;
        SchemaStatusText.Text = "Stopping At The Next Safe Boundary. Finished Work Will Be Kept; No Further Items Will Start.";
        RefreshSchemaQueueControls();
    }

    private async void ApplySchemaChange_Click(object? sender, RoutedEventArgs e)
    {
        if (_project is null || _workingRuleSet is null)
        {
            SchemaStatusText.Text = "Load A Project And Working Rule Set Before Adding A Schema Rule.";
            return;
        }
        if (ModelSelector.SelectedItem is not string model)
        {
            SchemaStatusText.Text = "Select A Local Model Before Adding A Schema Rule.";
            return;
        }

        SchemaChangeRequest request;
        try
        {
            request = SchemaChangeRequestService.Create(
                _project.Id,
                SchemaChangeTitleText.Text ?? string.Empty,
                SchemaChangeRuleText.Text ?? string.Empty,
                SchemaChangeRequestOrigin.Designer,
                DateTimeOffset.UtcNow);
        }
        catch (ArgumentException ex)
        {
            SchemaStatusText.Text = ex.Message;
            return;
        }

        try
        {
            await SchemaChangeRequestStore().SaveAsync(request);
            _schemaChangeRequests.Insert(0, request);
            await ProcessSchemaChangeRequestAsync(request, model);
        }
        catch (Exception ex)
        {
            AppLog.Error("Create schema change request", ex);
            SchemaStatusText.Text = "Could Not Save The Schema Change Request. See The Diagnostic Log.";
        }
    }

    private async void ResumeSchemaChangeClarification_Click(object? sender, RoutedEventArgs e)
    {
        var request = _schemaChangeRequests.OrderByDescending(candidate => candidate.UpdatedAt)
            .FirstOrDefault(candidate => candidate.Status == SchemaChangeRequestStatus.NeedsClarification && !string.IsNullOrWhiteSpace(candidate.PendingClarificationQuestion));
        if (request is null) return;
        if (ModelSelector.SelectedItem is not string model)
        {
            SchemaStatusText.Text = "Select A Local Model Before Continuing The Schema Change.";
            return;
        }
        await ShowSchemaChangeClarificationAsync(request, model);
    }

    private async Task ProcessSchemaChangeRequestAsync(SchemaChangeRequest request, string model)
    {
        SchemaChangeRequest? needsClarification = null;
        _applyingSchemaChange = true;
        _schemaChangeDiagnosticText = null;
        RefreshSchemaChangeRequests();
        try
        {
            request = SchemaChangeRequestService.MarkApplying(request, DateTimeOffset.UtcNow);
            await ReplaceSchemaChangeRequestAsync(request);

            SchemaStatusText.Text = $"Applying Schema Change: {request.Title}.";
            SchemaText.Text = "WorldSeed Is Applying The Approved Rule To The Current Schema Proposal.";
            var syntheticRule = new WorkingRule(
                request.Id, request.Title, WorkingRuleKind.Rule, request.ProposedRule,
                [], [], [], [], null, [], []);
            var result = await ProcessSchemaRulesAsync([syntheticRule], model, null, request);
            if (result == SchemaQueueItemResult.NeedsClarification)
            {
                request = SchemaChangeRequestService.MarkNeedsClarification(request, _lastSchemaChangeClarificationQuestion ?? "WorldSeed needs more detail before continuing.", DateTimeOffset.UtcNow);
                await ReplaceSchemaChangeRequestAsync(request);
                SchemaStatusText.Text = $"Schema Change Needs Clarification: {request.Title}.";
                needsClarification = request;
            }
            else if (result != SchemaQueueItemResult.Saved)
            {
                var failure = _lastSchemaTranslationFailureDetail ?? "The schema change could not be translated safely.";
                _schemaChangeDiagnosticText = SchemaText.Text;
                request = SchemaChangeRequestService.MarkFailed(request, failure, DateTimeOffset.UtcNow);
                await ReplaceSchemaChangeRequestAsync(request);
            }
            else
            {
                request = SchemaChangeRequestService.MarkApplied(request, DateTimeOffset.UtcNow);
                await ReplaceSchemaChangeRequestAsync(request);
                _schemaChangeDiagnosticText = null;
                await TryActivateSchemaChangeAsync(request);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Apply schema change request", ex);
            request = SchemaChangeRequestService.MarkFailed(request, ex.Message, DateTimeOffset.UtcNow);
            try { await ReplaceSchemaChangeRequestAsync(request); } catch (Exception saveEx) { AppLog.Error("Record schema-change failure", saveEx); }
            SchemaStatusText.Text = "Could Not Apply The Schema Change. The Request Was Kept For Diagnosis.";
            SchemaText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic Log: {AppLog.CurrentPath}";
        }
        finally
        {
            _applyingSchemaChange = false;
            RefreshSchemaChangeRequests();
            RefreshSchemaView();
            if (!string.IsNullOrWhiteSpace(_schemaChangeDiagnosticText)) SchemaText.Text = _schemaChangeDiagnosticText;
            RefreshGameDataView();
        }
        if (needsClarification is not null) await ShowSchemaChangeClarificationAsync(needsClarification, model);
    }

    private async Task ShowSchemaChangeClarificationAsync(SchemaChangeRequest request, string model)
    {
        var dialog = CreateSchemaChangeClarificationWindow(request);
        if (await dialog.ShowDialog<bool>(this) is not true || string.IsNullOrWhiteSpace(dialog.Answer))
        {
            SchemaStatusText.Text = "Schema Change Is Waiting For Clarification.";
            return;
        }
        try
        {
            var answered = SchemaChangeRequestService.AnswerClarification(request, dialog.Answer, DateTimeOffset.UtcNow);
            await ReplaceSchemaChangeRequestAsync(answered);
            await ProcessSchemaChangeRequestAsync(answered, model);
        }
        catch (Exception ex)
        {
            AppLog.Error("Resume schema change after clarification", ex);
            SchemaStatusText.Text = "Could Not Continue The Schema Change. See The Diagnostic Log.";
        }
    }

    internal virtual SchemaChangeClarificationWindow CreateSchemaChangeClarificationWindow(SchemaChangeRequest request) => new(request);

    private void ClearSchemaChangeFields_Click(object? sender, RoutedEventArgs e)
    {
        if (_applyingSchemaChange) return;
        SchemaChangeTitleText.Text = string.Empty;
        SchemaChangeRuleText.Text = string.Empty;
        _schemaChangeDiagnosticText = null;
        SchemaStatusText.Text = "Schema Change Fields Cleared.";
    }

    private async Task ReplaceSchemaChangeRequestAsync(SchemaChangeRequest request)
    {
        await SchemaChangeRequestStore().SaveAsync(request);
        var index = _schemaChangeRequests.FindIndex(candidate => candidate.Id == request.Id);
        if (index < 0) _schemaChangeRequests.Insert(0, request);
        else _schemaChangeRequests[index] = request;
        RefreshSchemaChangeRequests();
    }

    private async Task TryActivateSchemaChangeAsync(SchemaChangeRequest request)
    {
        if (_project is null) return;
        try
        {
            _activeGameSchema = await _gameDataWorkspace.ActivateAsync(_project.Id);
            _projectGameData = await _gameDataWorkspace.LoadGameDataAsync(_project.Id);
            SchemaStatusText.Text = $"Applied And Activated Schema Change: {request.Title}.";
            AppLog.Info($"Applied and activated schema-change request '{request.Id}' for project '{_project.Id}'.");
        }
        catch (Exception ex)
        {
            // The proposal itself is safely saved. An authored data set can require a later migration,
            // so activation is deliberately reported rather than silently discarding that data.
            AppLog.Error("Activate applied schema change", ex);
            SchemaStatusText.Text = $"Applied Schema Change: {request.Title}. Activate It Manually After Resolving Any Migration Notice.";
        }
    }

    private void ClearSchemaQueue_Click(object? sender, RoutedEventArgs e)
    {
        if (_processingSchemaQueue || _buildingGameStructures || !string.IsNullOrWhiteSpace(_pendingSchemaQuestion)) return;
        _schemaQueueRuleIds.Clear();
        _deferredSchemaRuleIds.Clear();
        ClearPendingStructureWork();
        RefreshSchemaView();
        SchemaStatusText.Text = "Schema work queue cleared.";
    }

    private async void SubmitSchemaAnswer_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => await SubmitSchemaAnswerAsync();

    private async void DeferSchemaQuestion_Click(object? sender, RoutedEventArgs e) => await ResolveSchemaQuestionAsync(false);
    private async void NoSchemaAnswerNeeded_Click(object? sender, RoutedEventArgs e) => await ResolveSchemaQuestionAsync(true);

    internal async Task ResolveSchemaQuestionAsync(bool keepAsText)
    {
        if (_resolvingSchemaQuestion || string.IsNullOrWhiteSpace(_pendingSchemaQuestion) || _project is null || _workingRuleSet is null) return;
        _resolvingSchemaQuestion = true;
        SubmitSchemaAnswerButton.IsEnabled = DeferSchemaQuestionButton.IsEnabled = NoSchemaAnswerNeededButton.IsEnabled = false;
        try
        {
            var ids = _pendingSchemaQuestionRuleIds.ToArray();
            if (ids.Length == 0) throw new InvalidOperationException("The Question Has No Current Rule Context. Requeue The Rule Before Continuing.");
            var reason = (keepAsText ? "Designer Chose To Keep The Rule As Text Without Answering. " : "Designer Deferred This Question. ") + _pendingSchemaQuestion;
            await SaveSchemaAccountingAsync(ids.Select(id => new SchemaRuleOutcome(id, keepAsText ? "retainAsText" : "needsClarification", reason, Array.Empty<string>())).ToArray(), SavedSchemaForExtension());
            _deferredSchemaRuleIds.UnionWith(ids);
            if (keepAsText) _schemaQueueRuleIds.RemoveAll(id => ids.Contains(id, StringComparer.Ordinal));
            _pendingSchemaQuestion = null;
            _pendingSchemaQuestionRuleIds = Array.Empty<string>();
            SchemaQuestionPanel.IsVisible = false;
            SchemaAnswerText.Text = string.Empty;
            RefreshSchemaView();
            if (_pendingStructurePlanIndex < _pendingStructurePlans.Count)
            {
                _pendingStructurePlanIndex++;
                if (ModelSelector.SelectedItem is string model) await ContinueDiscoveredStructuresAsync(model);
            }
            else await ProcessSchemaQueueAsync();
        }
        catch (Exception ex)
        {
            AppLog.Error("Resolve Schema Clarification", ex);
            SchemaStatusText.Text = "The Clarification Choice Could Not Be Saved. The Question And Queued Work Were Kept.";
        }
        finally
        {
            _resolvingSchemaQuestion = false;
            SubmitSchemaAnswerButton.IsEnabled = DeferSchemaQuestionButton.IsEnabled = NoSchemaAnswerNeededButton.IsEnabled = true;
        }
    }

    internal async Task SubmitSchemaAnswerAsync()
    {
        if (_resolvingSchemaQuestion || string.IsNullOrWhiteSpace(_pendingSchemaQuestion)) return;
        var answer = SchemaAnswerText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(answer))
        {
            SchemaStatusText.Text = "Enter an answer before continuing the schema proposal.";
            return;
        }
        _schemaClarifications.Add(new SchemaClarification(_pendingSchemaQuestion, answer));
        _pendingSchemaQuestion = null;
        _pendingSchemaQuestionRuleIds = Array.Empty<string>();
        _lastSchemaTranslationFailureDetail = null;
        _schemaChangeDiagnosticText = null;
        SchemaQuestionPanel.IsVisible = false;
        if (_pendingStructurePlanIndex < _pendingStructurePlans.Count)
        {
            if (ModelSelector.SelectedItem is not string model)
            {
                SchemaStatusText.Text = "Select A Local Model Before Continuing Structure Discovery.";
                return;
            }
            await ContinueDiscoveredStructuresAsync(model);
        }
        else await ProcessSchemaQueueAsync();
    }

    private Task BuildGameStructuresAsync() => DiscoverGameStructuresAsync(_workingRules.Where(rule => !IsSchemaProcessed(rule)).ToArray(), usesQueue: false);

    internal Task BuildQueuedGameStructuresAsync()
    {
        var selected = _schemaQueueRuleIds
            .Select(id => _workingRules.SingleOrDefault(rule => rule.Id == id))
            .Where(rule => rule is not null)
            .Cast<WorkingRule>()
            .ToArray();
        return DiscoverGameStructuresAsync(selected, usesQueue: true);
    }

    private async Task DiscoverGameStructuresAsync(IReadOnlyList<WorkingRule> scope, bool usesQueue)
    {
        if (!string.IsNullOrWhiteSpace(_pendingSchemaQuestion))
        {
            SchemaStatusText.Text = "Answer The Current Schema Clarification Before Building More Structures.";
            SchemaQuestionPanel.IsVisible = true;
            return;
        }
        if (_project is null || _workingRuleSet is null || ModelSelector.SelectedItem is not string model)
        {
            SchemaStatusText.Text = "Load A Project, Working Rule Set, And Local Model First.";
            return;
        }
        if (scope.Count == 0)
        {
            SchemaStatusText.Text = usesQueue ? "Add Working Rules To The Queue Before Building Scoped Structures." : "No Unfinished Working Rules To Discover. No Model Requests Were Made.";
            return;
        }

        _deferredSchemaRuleIds.Clear();
        _stopSchemaQueueRequested = false;
        _buildingGameStructures = true;
        _pendingStructurePlans.Clear();
        _pendingStructureRelationships.Clear();
        _pendingStructurePlanIndex = 0;
        _pendingStructureUsesQueue = usesQueue;
        _completedStructureRuleIds.Clear();
        _completedStructurePlans.Clear(); _structureFailures.Clear(); _failedStructureRuleIds.Clear();
        _originalStructureQueueIds.Clear(); _originalStructureQueueIds.UnionWith(_schemaQueueRuleIds);
        RefreshSchemaQueueControls();
        try
        {
            SchemaStatusText.Text = $"Finding Game Structures Across {scope.Count} Working Rules With {model}...";
            SchemaText.Text = "WorldSeed Is Finding Related Rules, Content Types, And Directly Supported Relationships.";
            _pendingStructureDiscoveryRules = _workingRuleSet with
            {
                Rules = scope,
                Concepts = _workingRuleSet.Concepts.Where(concept => scope.SelectMany(rule => rule.ConceptIds).Contains(concept.Id, StringComparer.Ordinal)).ToArray()
            };
            _pendingStructureDiscoveryOffset = 0;
            await ContinueDiscoveredStructuresCoreAsync(model);
        }
        catch (SchemaTranslationFormatException ex)
        {
            AppLog.Error("Discover game structures", ex);
            SchemaStatusText.Text = "Structure Discovery Stopped. Previously Saved Structures Were Kept.";
            SchemaText.Text = $"Format Detail: {ex.Message}";
        }
        catch (Exception ex)
        {
            AppLog.Error("Build game structures", ex);
            SchemaStatusText.Text = "Structure Discovery Stopped. Previously Saved Structures Were Kept.";
            SchemaText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic Log: {AppLog.CurrentPath}";
        }
        finally
        {
            _buildingGameStructures = false;
            RegisterInteraction();
            RefreshSchemaView(preserveStatus: true);
            RefreshGameDataView();
        }
    }

    private async Task ContinueDiscoveredStructuresAsync(string model)
    {
        _stopSchemaQueueRequested = false;
        _buildingGameStructures = true;
        RefreshSchemaQueueControls();
        try { await ContinueDiscoveredStructuresCoreAsync(model); }
        catch (SchemaTranslationFormatException ex)
        {
            AppLog.Error("Continue discovered structures", ex);
            SchemaStatusText.Text = "Structure Discovery Stopped. Previously Saved Structures Were Kept.";
            SchemaText.Text = $"Format Detail: {ex.Message}";
        }
        catch (Exception ex)
        {
            AppLog.Error("Continue discovered structures", ex);
            SchemaStatusText.Text = "Structure Discovery Stopped. Previously Saved Structures Were Kept.";
            SchemaText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic Log: {AppLog.CurrentPath}";
        }
        finally
        {
            _buildingGameStructures = false;
            RegisterInteraction();
            RefreshSchemaView(preserveStatus: true);
            RefreshGameDataView();
        }
    }

    private async Task ContinueDiscoveredStructuresCoreAsync(string model)
    {
        while (_pendingStructurePlanIndex < _pendingStructurePlans.Count || _pendingStructureRelationships.Count > 0 ||
            _pendingStructureDiscoveryRules is { } pending && _pendingStructureDiscoveryOffset < pending.Rules.Count)
        {
            if (_stopSchemaQueueRequested) break;
            if (_pendingStructurePlanIndex >= _pendingStructurePlans.Count && _pendingStructureDiscoveryRules is { } discoveryRules && _pendingStructureDiscoveryOffset < discoveryRules.Rules.Count)
            {
                var batch = discoveryRules.Rules.Skip(_pendingStructureDiscoveryOffset).Take(SchemaStructureDiscoveryService.MaxRulesPerDiscoveryBatch).ToArray();
                SchemaStatusText.Text = $"Discovering Structures: Rules {_pendingStructureDiscoveryOffset + 1}–{_pendingStructureDiscoveryOffset + batch.Length} Of {discoveryRules.Rules.Count}. {_completedStructurePlans.Count} Structure(s) Already Saved.";
                var capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
                var plans = await new SchemaStructureDiscoveryService(capture).DiscoverAsync(discoveryRules with { Rules = batch }, SavedSchemaForExtension(), failures: _structureFailures);
                if (_project?.Id != discoveryRules.ProjectId || _workingRuleSet?.Revision != discoveryRules.Revision)
                    throw new SchemaTranslationFormatException("The Project Or Working Rules Changed During Discovery. Previously Saved Structures Were Kept.");
                _pendingStructureDiscoveryOffset += batch.Length;
                var fresh = plans.Where(plan => !SchemaAlreadyContains(plan)).ToArray();
                _pendingStructurePlans.AddRange(fresh.Where(plan => plan.Kind == SchemaStructurePlanKind.ContentType));
                _pendingStructureRelationships.AddRange(fresh.Where(plan => plan.Kind == SchemaStructurePlanKind.Relationship));
                continue;
            }
            if (_pendingStructurePlanIndex >= _pendingStructurePlans.Count && _pendingStructureRelationships.Count > 0)
            {
                var ready = _pendingStructureRelationships.Where(plan => ResolveContentTypeId(plan.FromContentTypeId) is not null && ResolveContentTypeId(plan.ToContentTypeId) is not null).ToArray();
                if (ready.Length > 0)
                {
                    _pendingStructurePlans.AddRange(ready.GroupBy(plan => (ComparableSchemaName(plan.Name), plan.FromContentTypeId, plan.ToContentTypeId))
                        .Select(group => group.First() with { WorkingRuleIds = group.SelectMany(plan => plan.WorkingRuleIds).Distinct(StringComparer.Ordinal).Take(SchemaStructureDiscoveryService.MaxRulesPerPlan).ToArray() }));
                    foreach (var readyPlan in ready) _pendingStructureRelationships.Remove(readyPlan);
                }
                else
                {
                    // Rechecked after discovery and after every ready relationship was saved.
                    // With no ready work left there is no possible dependency progress this run.
                    foreach (var blockedPlan in _pendingStructureRelationships) RecordStructureFailure(blockedPlan, MissingStructureDependencies(blockedPlan));
                    _pendingStructureRelationships.Clear();
                }
                continue;
            }
            var plan = _pendingStructurePlans[_pendingStructurePlanIndex];
            if (plan.WorkingRuleIds.Any(_deferredSchemaRuleIds.Contains)) { _pendingStructurePlanIndex++; continue; }
            var translationPlan = plan;
            if (plan.Kind == SchemaStructurePlanKind.Relationship)
            {
                var fromId = ResolveContentTypeId(plan.FromContentTypeId);
                var toId = ResolveContentTypeId(plan.ToContentTypeId);
                if (fromId is null || toId is null)
                {
                    _pendingStructureRelationships.Add(plan);
                    _pendingStructurePlanIndex++;
                    continue;
                }
                translationPlan = plan with { FromContentTypeId = fromId, ToContentTypeId = toId };
            }
            var rules = plan.WorkingRuleIds.Select(id => _workingRules.SingleOrDefault(rule => rule.Id == id)).Where(rule => rule is not null).Cast<WorkingRule>().ToArray();
            if (rules.Length != plan.WorkingRuleIds.Count)
                throw new SchemaTranslationFormatException($"The automatic plan '{plan.Name}' refers to a Working Rule that is no longer available.");

            SchemaStatusText.Text = $"Building {plan.Name} ({_pendingStructurePlanIndex + 1} Of {_pendingStructurePlans.Count}) From {rules.Length} Related Rule(s)...";
            SchemaText.Text = $"Automatic Structure Plan\n{plan.Name} ({plan.Kind})\n{plan.Rationale}\n\nSupporting Working Rules\n{string.Join("\n", rules.Select(rule => "- " + rule.Id + ": " + SchemaRulePicker.DisplayName(rule)))}";
            var result = await ProcessSchemaRulesAsync(rules, model, translationPlan.TranslationGoal);
            if (result == SchemaQueueItemResult.NeedsClarification) return;
            if (result == SchemaQueueItemResult.Failed)
            {
                RecordStructureFailure(plan, _lastSchemaTranslationFailureDetail ?? "Translation Failed.");
                _pendingStructurePlanIndex++;
                continue;
            }
            foreach (var ruleId in plan.WorkingRuleIds) _completedStructureRuleIds.Add(ruleId);
            _completedStructurePlans.Add(_pendingStructurePlanIndex);
            _schemaQueueRuleIds.RemoveAll(id => plan.WorkingRuleIds.Contains(id) && !_failedStructureRuleIds.Contains(id));
            _pendingStructurePlanIndex++;
            RefreshSchemaView();
        }
        var built = _completedStructurePlans.Count;
        var failed = _structureFailures.ToArray();
        ClearPendingStructureWork();
        SchemaStatusText.Text = _stopSchemaQueueRequested
            ? $"Discovery Stopped Safely. {built} Item(s) Saved This Run; All Previously Saved Work Was Kept. Discover Unfinished Rules To Continue Later."
            : failed.Length > 0 ? $"Saved {built} Game Structure(s); Skipped {failed.Length} Failed Item(s). Successful Work Was Kept. Failed Rules Remain Available For Retry." : built == 0
            ? "No New Game Structures Were Saved. Existing Work Was Kept."
            : $"Built {built} Game Structure(s) From The Requested Working Rules. The Saved Proposal Is Still Editable And Non-Canonical.";
        if (failed.Length > 0) SchemaText.Text = "Failed Or Skipped Items\n\n" + string.Join("\n\n", failed);
    }

    private void ClearPendingStructureWork()
    {
        _pendingStructurePlans.Clear();
        _pendingStructurePlanIndex = 0;
        _pendingStructureUsesQueue = false;
        _completedStructureRuleIds.Clear();
        _completedStructurePlans.Clear(); _structureFailures.Clear(); _failedStructureRuleIds.Clear();
        _originalStructureQueueIds.Clear();
        _pendingStructureDiscoveryRules = null; _pendingStructureDiscoveryOffset = 0;
        _pendingStructureRelationships.Clear();
    }

    private void RecordStructureFailure(SchemaStructurePlan plan, string detail)
    {
        _structureFailures.Add($"{plan.Name}: {detail}");
        _failedStructureRuleIds.UnionWith(plan.WorkingRuleIds);
        foreach (var id in plan.WorkingRuleIds)
            if ((_pendingStructureUsesQueue || _originalStructureQueueIds.Contains(id)) && !_schemaQueueRuleIds.Contains(id)) _schemaQueueRuleIds.Add(id);
    }

    private async Task ProcessSchemaQueueAsync()
    {
        if (!string.IsNullOrWhiteSpace(_pendingSchemaQuestion))
        {
            SchemaStatusText.Text = "Answer the schema clarification below before requesting another proposal.";
            SchemaQuestionPanel.IsVisible = true;
            return;
        }
        if (_project is null || _workingRuleSet is null || ModelSelector.SelectedItem is not string model)
        {
            SchemaStatusText.Text = "Load a project, Working Rule Set, and local model first.";
            return;
        }
        if (_schemaQueueRuleIds.Count == 0)
        {
            SchemaStatusText.Text = "Add one or more Working Rules to the schema work queue first.";
            return;
        }
        if (_processingSchemaQueue || _buildingGameStructures) return;
        _stopSchemaQueueRequested = false;
        _processingSchemaQueue = true;
        var items = _schemaQueueRuleIds.Where(id => !_deferredSchemaRuleIds.Contains(id)).ToArray();
        var failures = 0;
        var failureDetails = new List<string>();
        BuildSchemaButton.IsEnabled = false;
        try
        {
            for (var index = 0; index < items.Length; index++)
            {
                if (_stopSchemaQueueRequested) break;
                var ruleId = items[index];
                var rule = _workingRules.SingleOrDefault(candidate => candidate.Id == ruleId);
                if (rule is null)
                {
                    _schemaQueueRuleIds.Remove(ruleId);
                    continue;
                }
                SchemaStatusText.Text = $"Processing {SchemaRulePicker.DisplayName(rule)} ? Item {index + 1} Of {items.Length} With {model}.";
                SchemaText.Text = string.Empty;
                RefreshSchemaQueueControls();
                var started = System.Diagnostics.Stopwatch.StartNew();
                var elapsedTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                elapsedTimer.Tick += (_, _) => { if (!_stopSchemaQueueRequested) SchemaStatusText.Text = $"Processing {SchemaRulePicker.DisplayName(rule)} — Item {index + 1} Of {items.Length} — {started.Elapsed.TotalSeconds:F0}s Elapsed."; };
                elapsedTimer.Start();
                SchemaQueueItemResult result;
                try { result = await ProcessSchemaQueueItemAsync(rule, model); }
                finally { elapsedTimer.Stop(); }
                if (result == SchemaQueueItemResult.NeedsClarification) return;
                if (result == SchemaQueueItemResult.Saved) _schemaQueueRuleIds.Remove(ruleId);
                else { failures++; failureDetails.Add(rule.Name + ": " + _lastSchemaTranslationFailureDetail); }
                RefreshSchemaView(preserveStatus: result == SchemaQueueItemResult.Failed);
            }
            if (failureDetails.Count > 0) SchemaText.Text = "Failed Queue Items\n\n" + string.Join("\n\n", failureDetails);
            SchemaStatusText.Text = _stopSchemaQueueRequested
                ? $"Queue Stopped Safely. {_schemaQueueRuleIds.Count} Rule(s) Remain Queued; Saved Work Was Kept."
                : $"Queue Pass Finished. {failures} Failed Item(s) Remain Available For Retry. Saved Work Was Kept.";
        }
        finally
        {
            _processingSchemaQueue = false;
            RefreshSchemaQueueControls();
        }
    }

    private Task<SchemaQueueItemResult> ProcessSchemaQueueItemAsync(WorkingRule rule, string model) =>
        ProcessSchemaRulesAsync([rule], model, null);

    private async Task<SchemaQueueItemResult> ProcessSchemaRulesAsync(IReadOnlyList<WorkingRule> rules, string model, string? structureGoal, SchemaChangeRequest? changeRequest = null)
    {
        _lastSchemaTranslationFailureDetail = null;
        _lastSchemaChangeClarificationQuestion = null;
        var capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
        try
        {
            var baseSchema = SavedSchemaForExtension();
            var selectedRuleSet = _workingRuleSet! with
            {
                Rules = rules,
                Concepts = _workingRuleSet.Concepts.Where(concept => rules.SelectMany(rule => rule.ConceptIds).Contains(concept.Id, StringComparer.Ordinal)).ToArray()
            };
            var clarifications = changeRequest?.Clarifications ?? _schemaClarifications;
            AppLog.Info($"Schema Request {capture.DiagnosticId}: SavedSchemaCharacters={baseSchema?.ToJsonString().Length ?? 0}; SelectedRuleCount={rules.Count}; ContextWindowTokens=8192.");
            var turn = await new SchemaTranslationService(capture).TranslateAsync(new SchemaTranslationRequest(selectedRuleSet, baseSchema, clarifications, structureGoal, changeRequest));
            if (turn.Action == SchemaTranslationAction.AskClarifyingQuestion)
            {
                if (changeRequest is null)
                    await SaveSchemaAccountingAsync(rules.Select(rule => new SchemaRuleOutcome(rule.Id, "needsClarification", turn.ClarifyingQuestion!, Array.Empty<string>())).ToArray(), baseSchema);
                if (changeRequest is not null)
                {
                    _lastSchemaChangeClarificationQuestion = turn.ClarifyingQuestion ?? "WorldSeed needs more detail before continuing.";
                    SchemaStatusText.Text = "The Schema Change Needs Clarification.";
                    SchemaText.Text = $"Schema Change: {changeRequest.Title}\n\nClarification Needed\n{_lastSchemaChangeClarificationQuestion}";
                    return SchemaQueueItemResult.NeedsClarification;
                }
                SchemaStatusText.Text = "The model needs clarification before it can process the current queued rule.";
                _pendingSchemaQuestion = turn.ClarifyingQuestion ?? "No clarification question was supplied.";
                _pendingSchemaQuestionRuleIds = rules.Select(rule => rule.Id).ToArray();
                SchemaQuestionText.Text = _pendingSchemaQuestion;
                SchemaAnswerText.Text = string.Empty;
                SchemaQuestionPanel.IsVisible = true;
                SchemaText.Text = "Queue paused. Answer the question below to continue the current rule, then the remaining queue.";
                return SchemaQueueItemResult.NeedsClarification;
            }
            if (turn.Action == SchemaTranslationAction.RecordOutcomes)
            {
                if (changeRequest is not null) throw new SchemaTranslationFormatException("A designer schema-change request requires a structural proposal or a clarification, not a no-change outcome.");
                await SaveSchemaAccountingAsync(turn.Outcomes!, baseSchema);
                _pendingSchemaQuestion = null;
                _pendingSchemaQuestionRuleIds = Array.Empty<string>();
                SchemaQuestionPanel.IsVisible = false;
                SchemaText.Text = string.Join("\n\n", turn.Outcomes!.Select(outcome => $"{rules.Single(rule => rule.Id == outcome.WorkingRuleId).Name}\n{SchemaOutcomeLabel(outcome.Disposition)}: {outcome.Reason}"));
                return SchemaQueueItemResult.Saved;
            }
            var proposal = turn.Proposal ?? throw new SchemaTranslationFormatException("The model did not return a schema proposal.");
            var mergedSchema = SchemaProposalMerger.MergeSchemas(baseSchema, proposal.Schema, changeRequest is not null || proposal.Outcomes?.Any(outcome => outcome.Disposition == "extend") == true);
            var mergedSources = SchemaProposalMerger.MergeDefinitionSources(_schemaProposal?.DefinitionSources ?? Array.Empty<DefinitionSource>(), proposal.DefinitionSources);
            var mergedRuleIds = SchemaProposalMerger.MergeWorkingRuleIds(_schemaProposal?.SelectedWorkingRuleIds ?? Array.Empty<string>(), rules.Select(rule => rule.Id));
            var now = DateTimeOffset.UtcNow;
            var savedProposal = new ProjectSchemaProposal(
                "schema-proposal-" + _project!.Id,
                _project.Id,
                "0.1",
                _schemaProposal is null ? proposal.Summary : $"Accumulated schema proposal. Latest addition: {proposal.Summary}",
                mergedSchema.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                mergedSources,
                proposal.WorkingRuleSetId,
                proposal.WorkingRuleSetRevision,
                mergedRuleIds,
                _schemaProposal?.CreatedAt ?? now,
                now,
                _schemaClarifications.ToArray(),
                (_schemaProposal?.RuleAssessments ?? Array.Empty<SchemaRuleAssessment>()).Concat((proposal.Outcomes ?? Array.Empty<SchemaRuleOutcome>()).Select(outcome => SchemaRuleAccounting.Bind(outcome, _workingRuleSet!, mergedSchema, now))).ToArray());
            _schemaTransitionReview = null;
            await SchemaProposalStore().SaveAsync(savedProposal);
            _schemaProposal = savedProposal;
            await LoadDevelopmentPlansAsync(_project.Id);
            _pendingSchemaQuestion = null;
            _pendingSchemaQuestionRuleIds = Array.Empty<string>();
            SchemaQuestionPanel.IsVisible = false;
            AppLog.Info($"Saved schema proposal addition for project '{_project.Id}' from {rules.Count} Working Rule(s).");
            return SchemaQueueItemResult.Saved;
        }
        catch (SchemaTranslationFormatException ex)
        {
            _lastSchemaTranslationFailureDetail = ex.Message;
            AppLog.Error("Validate queued schema proposal", ex);
            SchemaStatusText.Text = "The Current Schema Structure Could Not Be Saved. Manual Queue Items Remain Available For Retry.";
            SchemaText.Text = $"Format detail: {ex.Message}\n\nRaw model output (for diagnosis):\n{Preview(capture.Last?.Content)}";
            return SchemaQueueItemResult.Failed;
        }
        catch (Exception ex)
        {
            _lastSchemaTranslationFailureDetail = $"{ex.GetType().Name}: {ex.Message}";
            AppLog.Error("Build queued schema proposal", ex);
            SchemaStatusText.Text = "Schema Translation Failed Before A Usable Proposal Was Produced.";
            SchemaText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic log: {AppLog.CurrentPath}";
            return SchemaQueueItemResult.Failed;
        }
    }

    private async Task SaveSchemaAccountingAsync(IReadOnlyList<SchemaRuleOutcome> outcomes, JsonObject? baseline)
    {
        var schema = baseline ?? new JsonObject { ["id"] = "schema-" + _project!.Id, ["name"] = "Project Schema", ["version"] = "0.1", ["entityTypes"] = new JsonArray() };
        var now = DateTimeOffset.UtcNow;
        var saved = new ProjectSchemaProposal(_schemaProposal?.Id ?? "schema-proposal-" + _project!.Id, _project!.Id, "0.1",
            "Rules Accounted For; Existing Structures Preserved.", schema.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            _schemaProposal?.DefinitionSources ?? Array.Empty<DefinitionSource>(), _workingRuleSet!.Id, _workingRuleSet.Revision,
            SchemaProposalMerger.MergeWorkingRuleIds(_schemaProposal?.SelectedWorkingRuleIds ?? Array.Empty<string>(), outcomes.Select(outcome => outcome.WorkingRuleId)),
            _schemaProposal?.CreatedAt ?? now, now, _schemaClarifications.ToArray(),
            (_schemaProposal?.RuleAssessments ?? Array.Empty<SchemaRuleAssessment>()).Concat(outcomes.Select(outcome => SchemaRuleAccounting.Bind(outcome, _workingRuleSet, schema, now))).ToArray());
        await SchemaProposalStore().SaveAsync(saved);
        _schemaProposal = saved;
    }

    private static string SchemaOutcomeLabel(string disposition) => disposition switch
    {
        "create" => "New Structure", "extend" => "Extended Structure", "alreadyRepresented" => "Already Represented",
        "retainAsText" => "Retained As Text", "excludeFromMechanics" => "Document Information", "needsClarification" => "Needs Clarification", _ => disposition
    };

    private void HideCompletedSchemaRules_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => RefreshSchemaView(preserveStatus: true);

    private void RefreshSchemaView(bool preserveStatus = false)
    {
        var availableIds = _workingRules.Select(rule => rule.Id).ToHashSet(StringComparer.Ordinal);
        _schemaQueueRuleIds.RemoveAll(id => !availableIds.Contains(id));
        RefreshSchemaQueueControls();
        foreach (var category in SchemaRuleGroupsPanel.Children.OfType<Expander>())
            if (category.Tag is string kind) _schemaCategoryExpansion[kind] = category.IsExpanded;
        SchemaRuleGroupsPanel.Children.Clear();
        foreach (var group in SchemaRulePicker.Group(_workingRules))
        {
            var visibleRules = group.Rules.Where(rule => HideCompletedSchemaRulesCheck.IsChecked is not true || !IsSchemaProcessed(rule)).ToArray();
            if (visibleRules.Length == 0) continue;
            var groupPanel = new StackPanel { Spacing = 4, Margin = new Thickness(8, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Stretch };
            // Keep unfinished candidates first. Retained, mapped rules move to the bottom without being hidden.
            foreach (var rule in visibleRules.OrderBy(IsSchemaProcessed))
            {
                var addButton = new Button
                {
                    Content = _schemaQueueRuleIds.Contains(rule.Id, StringComparer.Ordinal) ? "Queued" : "Add To Queue",
                    Tag = rule.Id,
                    IsEnabled = !_processingSchemaQueue && !_buildingGameStructures && !_schemaQueueRuleIds.Contains(rule.Id, StringComparer.Ordinal),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(10, 4)
                };
                addButton.Click += AddSchemaRuleToQueue_Click;
                var name = new TextBlock
                {
                    Text = SchemaRulePicker.DisplayName(rule),
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var status = new TextBlock
                {
                    Text = SchemaProposalStatus(rule),
                    Margin = new Thickness(0, 0, 0, 4),
                    Opacity = 0.65,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                row.Children.Add(addButton);
                row.Children.Add(name);
                groupPanel.Children.Add(row);
                groupPanel.Children.Add(status);
            }
            SchemaRuleGroupsPanel.Children.Add(new Expander
            {
                Header = HideCompletedSchemaRulesCheck.IsChecked is true ? $"{group.Kind} ({visibleRules.Length} Remaining)" : $"{group.Kind} ({group.Rules.Count})",
                Tag = group.Kind.ToString(),
                IsExpanded = _schemaCategoryExpansion.GetValueOrDefault(group.Kind.ToString(), true),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = groupPanel
            });
        }
        if (_schemaProposal is null)
        {
            RefreshSchemaActivationControls();
            if (!preserveStatus) SchemaStatusText.Text = _workingRuleSet is null ? "Load A Working Rule Set, Then Build Game Structures." : "Build Game Structures To Automatically Find Related Rules, Or Use The Manual Queue For A Specific Rule.";
            if (!preserveStatus) SchemaText.Text = "No schema proposal is loaded.";
            return;
        }
        RefreshSchemaActivationControls();
        var citedRuleCount = _schemaProposal.DefinitionSources.SelectMany(source => source.WorkingRuleIds).Distinct(StringComparer.Ordinal).Count();
        if (!preserveStatus) SchemaStatusText.Text = _workingRuleSet is not null &&
            (_schemaProposal.WorkingRuleSetId != _workingRuleSet.Id || _schemaProposal.WorkingRuleSetRevision != _workingRuleSet.Revision)
            ? $"Saved Schema Work Is Retained At Working Rules Revision {_schemaProposal.WorkingRuleSetRevision}. Review The New Rules And Prepare An Updated Proposal Before Activation."
            : $"Saved Proposal: {CountSchemaDefinitions(_schemaProposal.SchemaJson)} Structure(s); {_workingRules.Count(IsSchemaProcessed)} Rule(s) Accounted For; {citedRuleCount} Historically Cited.";
        if (preserveStatus) return;
        SchemaText.Text = $"Summary\n{_schemaProposal.Summary}\n\nGame Data Readiness\n{DescribeSchemaContent(_schemaProposal.SchemaJson)}\n\nSchema Clarifications\n{FormatSchemaClarifications(_schemaProposal.Clarifications)}\n\nWorking Rule Inputs ({_schemaProposal.SelectedWorkingRuleIds.Count})\n{string.Join("\n", _schemaProposal.SelectedWorkingRuleIds.Select(id => "- " + id))}\n\nDefinition Sources ({_schemaProposal.DefinitionSources.Count})\n{string.Join("\n", _schemaProposal.DefinitionSources.Select(source => $"- {source.DefinitionId}: {string.Join(", ", source.WorkingRuleIds)}"))}\n\nSchema JSON\n{PrettyJson(_schemaProposal.SchemaJson)}";
    }

    private void RefreshSchemaActivationControls()
    {
        var proposalDiffersFromActive = _schemaProposal is not null && !ActiveSchemaMatchesSavedProposal();
        ActivateSchemaButton.IsVisible = proposalDiffersFromActive;
        ActivateSchemaButton.IsEnabled = proposalDiffersFromActive && !_processingSchemaQueue && !_buildingGameStructures;
        ActivateSchemaButton.Content = _activeGameSchema is null
            ? "Activate Schema"
            : TransitionReviewMatchesProposal() && _schemaTransitionReview!.CanActivate
                ? "Activate Compatible Update"
                : "Review Updated Proposal";
        ActivateSchemaFromReadyGameDataButton.IsVisible = proposalDiffersFromActive;
        ActivateSchemaFromReadyGameDataButton.IsEnabled = proposalDiffersFromActive && !_processingSchemaQueue && !_buildingGameStructures;
        ActivateSchemaFromEmptyGameDataButton.IsVisible = proposalDiffersFromActive;
        ActivateSchemaFromEmptyGameDataButton.IsEnabled = proposalDiffersFromActive && !_processingSchemaQueue && !_buildingGameStructures;
    }

    private bool TransitionReviewMatchesProposal() =>
        _schemaProposal is not null && _schemaTransitionReview is not null &&
        string.Equals(_schemaTransitionReview.ProposalId, _schemaProposal.Id, StringComparison.Ordinal) &&
        _schemaTransitionReview.ProposalUpdatedAt == _schemaProposal.UpdatedAt;

    private static string FormatSchemaTransitionReview(SchemaTransitionReview review)
    {
        var builder = new StringBuilder()
            .Append("Schema Transition Review: ").Append(review.Kind).AppendLine()
            .AppendLine(review.Summary);
        if (review.Changes.Count > 0)
        {
            builder.AppendLine("Changes:");
            foreach (var change in review.Changes) builder.Append("- ").AppendLine(change);
        }
        if (review.Issues.Count > 0)
        {
            builder.AppendLine("Affected Game Data:");
            foreach (var issue in review.Issues) builder.Append("- ").Append(issue.Path).Append(": ").AppendLine(issue.Message);
        }
        if (review.CanActivate) builder.Append("Review complete. Select Activate Compatible Update to confirm revision ").Append(review.TargetRevision).Append('.');
        else builder.Append("Activation is unavailable. Existing data and the active schema were not changed.");
        return builder.ToString().Trim();
    }

    private bool ActiveSchemaMatchesSavedProposal()
    {
        if (_activeGameSchema is null || _schemaProposal is null) return false;
        if (_activeGameSchema.WorkingRuleSetId != _schemaProposal.WorkingRuleSetId || _activeGameSchema.WorkingRuleSetRevision != _schemaProposal.WorkingRuleSetRevision) return false;
        try
        {
            return JsonNode.DeepEquals(JsonNode.Parse(_activeGameSchema.SchemaJson), JsonNode.Parse(_schemaProposal.SchemaJson));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int CountSchemaDefinitions(string schemaJson)
    {
        try
        {
            var schema = JsonNode.Parse(schemaJson) as JsonObject;
            return new[] { "schemaFragments", "entityTypes", "valueTypes", "relationships", "rules", "procedures", "validations" }
                .Sum(name => (schema?[name] as JsonArray)?.Count ?? 0);
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    private static string DescribeSchemaContent(string schemaJson)
    {
        try
        {
            var schema = JsonNode.Parse(schemaJson) as JsonObject;
            var contentTypeCount = (schema?["entityTypes"] as JsonArray)?.Count ?? 0;
            var valueTypeCount = (schema?["valueTypes"] as JsonArray)?.Count ?? 0;
            return contentTypeCount == 0
                ? $"This proposal has {valueTypeCount} categor{(valueTypeCount == 1 ? "y" : "ies")} and no content types yet. Game Data needs at least one content type before it can store individual entries."
                : $"This proposal has {contentTypeCount} content type(s) and {valueTypeCount} categor{(valueTypeCount == 1 ? "y" : "ies")}. Game Data can create individual entries for each content type.";
        }
        catch (JsonException)
        {
            return "WorldSeed could not summarize the saved schema.";
        }
    }

    private void AddSchemaRuleToQueue_Click(object? sender, RoutedEventArgs e)
    {
        if (_processingSchemaQueue || _buildingGameStructures || sender is not Button { Tag: string ruleId }) return;
        if (SchemaRulePicker.TryEnqueue(_schemaQueueRuleIds, ruleId))
        {
            RefreshSchemaView();
            SchemaStatusText.Text = $"Added {SchemaRulePicker.DisplayName(_workingRules.Single(rule => rule.Id == ruleId))} to the schema work queue.";
        }
    }

    private void RemoveSchemaRuleFromQueue_Click(object? sender, RoutedEventArgs e)
    {
        if (_processingSchemaQueue || _buildingGameStructures || sender is not Button { Tag: string ruleId }) return;
        _schemaQueueRuleIds.Remove(ruleId);
        RefreshSchemaView();
    }

    private void RefreshSchemaQueueControls()
    {
        SchemaQueuePanel.Children.Clear();
        if (_schemaQueueRuleIds.Count == 0)
        {
            SchemaQueuePanel.Children.Add(new TextBlock { Text = "Queue is empty. Add Working Rules below.", Opacity = 0.65, TextWrapping = TextWrapping.Wrap });
        }
        else
        {
            for (var index = 0; index < _schemaQueueRuleIds.Count; index++)
            {
                var ruleId = _schemaQueueRuleIds[index];
                var rule = _workingRules.SingleOrDefault(candidate => candidate.Id == ruleId);
                if (rule is null) continue;
                var label = new TextBlock
                {
                    Text = $"{index + 1}. {SchemaRulePicker.DisplayName(rule)}" + (index == 0 ? " (next)" : string.Empty),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var remove = new Button
                {
                    Content = "Remove",
                    Tag = ruleId,
                    IsEnabled = !_processingSchemaQueue && !_buildingGameStructures && string.IsNullOrWhiteSpace(_pendingSchemaQuestion),
                    Padding = new Thickness(8, 3)
                };
                remove.Click += RemoveSchemaRuleFromQueue_Click;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
                row.Children.Add(label);
                Grid.SetColumn(remove, 1);
                row.Children.Add(remove);
                SchemaQueuePanel.Children.Add(row);
            }
        }
        var queued = _schemaQueueRuleIds.Count;
        SchemaQueueText.Text = queued == 0
            ? "No working rules are queued."
            : $"{queued} Rule(s) Queued. Each Runs Individually, In Order; No Additional Rules Are Discovered.";
        var readyForStructureBuild = _project is not null && _workingRuleSet is { Rules.Count: > 0 };
        BuildGameStructuresButton.IsEnabled = readyForStructureBuild && !_processingSchemaQueue && !_buildingGameStructures && string.IsNullOrWhiteSpace(_pendingSchemaQuestion);
        StopSchemaQueueButton.IsEnabled = (_processingSchemaQueue || _buildingGameStructures) && !_stopSchemaQueueRequested;
        BuildSchemaButton.IsEnabled = queued > 0 && !_processingSchemaQueue && !_buildingGameStructures && string.IsNullOrWhiteSpace(_pendingSchemaQuestion);
        ClearSchemaQueueButton.IsEnabled = queued > 0 && !_processingSchemaQueue && !_buildingGameStructures && string.IsNullOrWhiteSpace(_pendingSchemaQuestion);
    }

    private void RefreshSchemaChangeRequests()
    {
        ApplySchemaChangeButton.IsEnabled = _project is not null
            && _workingRuleSet is not null
            && !_applyingSchemaChange
            && !_processingSchemaQueue
            && !_buildingGameStructures;
        ClearSchemaChangeFieldsButton.IsEnabled = !_applyingSchemaChange;
        var resumable = _schemaChangeRequests.Any(request => request.Status == SchemaChangeRequestStatus.NeedsClarification && !string.IsNullOrWhiteSpace(request.PendingClarificationQuestion));
        ResumeSchemaChangeClarificationButton.IsVisible = resumable;
        ResumeSchemaChangeClarificationButton.IsEnabled = resumable && !_applyingSchemaChange;
        if (_schemaChangeRequests.Count == 0)
        {
            SchemaChangeRequestsText.Text = "No Schema Changes Have Been Requested.";
            return;
        }

        if (_schemaChangeRequests.Count > 0)
        {
            var latest = _schemaChangeRequests.OrderByDescending(request => request.UpdatedAt).First();
            var timestamp = latest.UpdatedAt.ToLocalTime().ToString("g");
            SchemaChangeRequestsText.Text = $"Latest: {latest.Status} — {latest.Title} ({timestamp})" +
                (string.IsNullOrWhiteSpace(latest.FailureDetail) ? string.Empty : $"\nDetail: {latest.FailureDetail}") +
                (_schemaChangeRequests.Count > 1 ? $"\n{_schemaChangeRequests.Count - 1} Earlier Request(s) Are Retained In The Project History." : string.Empty);
            return;
        }

        SchemaChangeRequestsText.Text = string.Join("\n", _schemaChangeRequests
            .OrderByDescending(request => request.UpdatedAt)
            .Take(5)
            .Select(request => $"{request.Status}: {request.Title}" +
                (string.IsNullOrWhiteSpace(request.FailureDetail) ? string.Empty : $" — {request.FailureDetail}")));
    }

    private string SchemaProposalStatus(WorkingRule rule)
    {
        if (_schemaProposal is null) return "No saved proposal";
        var assessment = SchemaAssessmentFor(rule);
        if (assessment is not null) return $"{SchemaOutcomeLabel(assessment.Outcome.Disposition)} — {assessment.Outcome.Reason}";
        if (_schemaProposal.RuleAssessments?.Any(item => item.Outcome.WorkingRuleId == rule.Id) == true) return "Previous Outcome Needs Rechecking — Rules Or Referenced Structures Changed";
        if (IsCitedBySavedProposal(rule)) return "Previously Cited — Coverage Not Yet Assessed";
        if (SchemaDefinesLike(rule)) return "Similar Structure Name — Coverage Not Yet Assessed";
        if (_schemaProposal.SelectedWorkingRuleIds.Contains(rule.Id, StringComparer.Ordinal)) return "Used as proposal input (not cited)";
        return "Not in saved proposal";
    }

    private SchemaRuleAssessment? SchemaAssessmentFor(WorkingRule rule)
    {
        if (!ReferenceEquals(_accountedProposal, _schemaProposal) || !ReferenceEquals(_accountedRules, _workingRuleSet))
        {
            _schemaAssessments = SchemaRuleAccounting.CurrentAssessments(_schemaProposal, _workingRuleSet);
            _accountedProposal = _schemaProposal; _accountedRules = _workingRuleSet;
        }
        return _schemaAssessments.GetValueOrDefault(rule.Id);
    }

    private bool IsSchemaProcessed(WorkingRule rule) => SchemaRuleAccounting.IsComplete(SchemaAssessmentFor(rule));

    private bool IsCitedBySavedProposal(WorkingRule rule) => _schemaProposal?.DefinitionSources.Any(source => source.WorkingRuleIds.Contains(rule.Id, StringComparer.Ordinal)) == true;

    private bool SchemaAlreadyContains(SchemaStructurePlan plan)
    {
        return plan.WorkingRuleIds.Count > 0 && plan.WorkingRuleIds.All(id => _workingRules.FirstOrDefault(rule => rule.Id == id) is { } rule && IsSchemaProcessed(rule));
    }

    private string? ResolveContentTypeId(string? plannedId)
    {
        return SchemaStructureDependencies.Resolve(SavedSchemaForExtension(), plannedId);
    }

    private string MissingStructureDependencies(SchemaStructurePlan plan)
    {
        var missing = new[] { plan.FromContentTypeId, plan.ToContentTypeId }.Where(id => ResolveContentTypeId(id) is null)
            .Select(id => string.IsNullOrWhiteSpace(id) ? "Unspecified Content Type" : id).Distinct(StringComparer.Ordinal);
        return "Relationship Waiting For Missing Or Ambiguous Content Type(s): " + string.Join(", ", missing)
            + ". Saved Work Was Kept. Process The Supporting Content-Type Rules, Then Retry This Rule.";
    }

    private bool SchemaDefinesLike(WorkingRule rule)
    {
        if (_schemaProposal is null) return false;
        var expected = new HashSet<string>(StringComparer.Ordinal)
        {
            ComparableSchemaName(SchemaRulePicker.DisplayName(rule))
        };
        foreach (var hint in rule.SchemaHints) expected.Add(ComparableSchemaName(hint.SuggestedName));
        try
        {
            var schema = JsonNode.Parse(_schemaProposal.SchemaJson) as JsonObject;
            foreach (var collection in new[] { "schemaFragments", "entityTypes", "valueTypes", "relationships", "rules", "procedures", "validations" })
                foreach (var definition in (schema?[collection] as JsonArray)?.OfType<JsonObject>() ?? [])
                {
                    var metadata = definition["metadata"] as JsonObject;
                    var name = metadata?["name"]?.GetValue<string>() ?? definition["name"]?.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(name) && expected.Contains(ComparableSchemaName(name))) return true;
                }
        }
        catch (JsonException) { /* Saved schema diagnostics remain visible elsewhere. */ }
        return false;
    }

    private JsonObject? SavedSchemaForExtension()
    {
        if (_schemaProposal is null) return null;
        try
        {
            return JsonNode.Parse(_schemaProposal.SchemaJson) as JsonObject
                ?? throw new SchemaTranslationFormatException("The saved schema proposal is not a JSON object. It cannot be safely extended.");
        }
        catch (JsonException exception)
        {
            throw new SchemaTranslationFormatException("The saved schema proposal is invalid JSON. It cannot be safely extended: " + exception.Message);
        }
    }

    private static string ComparableSchemaName(string name) => string.Join(' ', name
        .Split([' ', '-', '_', ':'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(word => !new[] { "definition", "rule", "procedure", "constraint" }.Contains(word, StringComparer.OrdinalIgnoreCase))
        .Select(word => word.ToLowerInvariant()));

    private void RefreshWorkingRulesView()
    {
        if (_workingRulePreparation?.ProjectId != _project?.Id)
        {
            _workingRulePreparation = null;
            WorkingRulesCheckpointPanel.IsVisible = false;
        }
        var selected = WorkingRuleList.SelectedIndex is var index && index >= 0 && index < _workingRules.Count ? _workingRules[index].Id : null;
        _workingRules.Clear();
        if (_workingRuleSet is not null) _workingRules.AddRange(_workingRuleSet.Rules);
        WorkingRuleList.ItemsSource = _workingRules.Select(rule => new WorkingRuleListItem(rule)).ToArray();
        if (_schemaProposal is null) _schemaQueueRuleIds.Clear();
        _deferredSchemaRuleIds.Clear();
        WorkingRuleList.SelectedIndex = selected is null ? -1 : _workingRules.FindIndex(rule => rule.Id == selected);
        RefreshReconciliationView();
        if (_workingRuleSet is null)
        {
            WorkingRulesSummaryText.Text = "Process Sources, Then Use Add New Source Rules To Prepare Your Project Rules.";
            WorkingRulesStatusText.Text = "No Project Rules Are Loaded.";
            WorkingRuleText.Text = "Add New Source Rules Or Reload Saved Rules To Inspect Their Wording And Original Evidence.";
            return;
        }
        WorkingRulesSummaryText.Text = $"{_workingRuleSet.Name} - revision {_workingRuleSet.Revision}. {_workingRuleSet.Rules.Count} rule(s), {_workingRuleSet.Concepts.Count} concept(s).";
        WorkingRulesStatusText.Text = "Select a working rule to inspect its wording, source-draft links, and exact evidence.";
        if (_workingRules.Count > 0) WorkingRuleList.SelectedIndex = Math.Max(0, WorkingRuleList.SelectedIndex);
        RefreshSchemaView();
    }

    private void WorkingRuleList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (WorkingRuleList.SelectedIndex is var index && index >= 0 && index < _workingRules.Count) WorkingRuleText.Text = FormatWorkingRule(_workingRules[index]);
    }

    private async Task LoadContentProposalsAsync(string projectId)
    {
        try
        {
            var workspace = await _contentProposals.LoadAsync(projectId);
            _contentProposalItems.Clear();
            _contentProposalItems.AddRange(workspace.Proposals);
            _contentProposalDecisions.Clear();
            _contentProposalDecisions.AddRange(workspace.Decisions);
            _contentApplications.Clear();
            _contentApplications.AddRange(workspace.Applications ?? []);
            _contentBalanceProfiles.Clear();
            _contentBalanceProfiles.AddRange(await _contentProposals.LoadBalanceProfilesAsync(projectId));
        }
        catch (Exception ex)
        {
            AppLog.Error("Load content proposals", ex);
            _contentProposalItems.Clear();
            _contentProposalDecisions.Clear();
            _contentApplications.Clear();
            _contentBalanceProfiles.Clear();
            ContentProposalStatusText.Text = "Could not load saved proposals. See the diagnostic log.";
        }
        RefreshContentProposalView();
    }

    internal async Task LoadContentExpansionRunsAsync(string projectId)
    {
        var selectedId = (SavedContentExpansionRunList.SelectedItem as ContentExpansionRunListItem)?.Workspace.Run.Id;
        try
        {
            _contentExpansionRuns.Clear();
            _contentExpansionRuns.AddRange(await _contentExpansionRunsClient.ListAsync(projectId));
            SavedContentExpansionRunList.ItemsSource = _contentExpansionRuns.Select(item => new ContentExpansionRunListItem(item)).ToArray();
            SavedContentExpansionRunList.SelectedIndex = selectedId is null
                ? (_contentExpansionRuns.Count == 0 ? -1 : 0)
                : _contentExpansionRuns.FindIndex(item => item.Run.Id == selectedId);
            RefreshSavedContentExpansionRunView();
        }
        catch (Exception ex)
        {
            AppLog.Error("Load content expansion runs", ex);
            _contentExpansionRuns.Clear();
            SavedContentExpansionRunList.ItemsSource = Array.Empty<ContentExpansionRunListItem>();
            ContentExpansionRunStatusText.Text = "Could Not Load Saved Expansion Runs. See The Diagnostic Log.";
        }
    }

    private async Task LoadEvaluationAssistanceAsync(string projectId)
    {
        var selectedId = SelectedEvaluationProposal?.Id;
        try
        {
            var workspace = await _evaluationAssistanceClient.LoadAsync(projectId);
            _evaluationProposals.Clear();
            _evaluationProposals.AddRange(workspace.Proposals);
            _evaluationDecisions.Clear();
            _evaluationDecisions.AddRange(workspace.Decisions);
            RefreshEvaluationAssistanceView(selectedId);
        }
        catch (Exception ex)
        {
            AppLog.Error("Load evaluation assistance", ex);
            _evaluationProposals.Clear();
            _evaluationDecisions.Clear();
            RefreshEvaluationAssistanceView();
            EvaluationAssistanceStatusText.Text = "Could Not Load Evaluation Proposals. See The Diagnostic Log.";
        }
    }

    private async Task LoadProjectInventoriesAsync(string projectId)
    {
        try
        {
            _projectInventories.Clear();
            _projectInventories.AddRange(await _projectInventoriesClient.ListAsync(projectId));
            RefreshProjectInventoryView();
        }
        catch (Exception ex)
        {
            AppLog.Error("Load project inventories", ex);
            _projectInventories.Clear();
            RefreshProjectInventoryView();
            ProjectInventoryStatusText.Text = "Could Not Load Project Inventories. See The Diagnostic Log.";
        }
    }

    private async void CreateProjectInventory_Click(object? sender, RoutedEventArgs e) => await CreateProjectInventoryAsync();

    internal async Task<bool> CreateProjectInventoryAsync()
    {
        if (_project is null)
        {
            ProjectInventoryStatusText.Text = "Select A Project Before Building An Inventory.";
            return false;
        }
        CreateProjectInventoryButton.IsEnabled = false;
        ProjectInventoryStatusText.Text = "Building A Factual Snapshot From The Current Project...";
        try
        {
            var inventory = await _projectInventoriesClient.CreateAsync(_project.Id);
            _projectInventories.RemoveAll(item => item.Id == inventory.Id);
            _projectInventories.Add(inventory);
            RefreshProjectInventoryView(inventory.Id);
            ProjectInventoryStatusText.Text = $"Inventory Revision {inventory.Revision} Saved. It Describes Current Project State And Contains No AI Recommendations.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Create project inventory", ex);
            ProjectInventoryStatusText.Text = "Could Not Build The Project Inventory. Existing Inventory History Was Not Changed.";
            ProjectInventorySummaryText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic Log: {AppLog.CurrentPath}";
            return false;
        }
        finally
        {
            CreateProjectInventoryButton.IsEnabled = _project is not null;
        }
    }

    private void ProjectInventoryList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshProjectInventoryDetails();

    private void RefreshProjectInventoryView(string? selectedId = null)
    {
        selectedId ??= (ProjectInventoryList.SelectedItem as ProjectInventoryListItem)?.Inventory.Id;
        var items = _projectInventories.OrderByDescending(item => item.Revision).Select(item => new ProjectInventoryListItem(item)).ToArray();
        ProjectInventoryList.ItemsSource = items;
        ProjectInventoryList.SelectedIndex = selectedId is null ? (items.Length == 0 ? -1 : 0) : Array.FindIndex(items, item => item.Inventory.Id == selectedId);
        CreateProjectInventoryButton.IsEnabled = _project is not null;
        RefreshDevelopmentPlanReadiness();
        if (items.Length == 0)
        {
            ProjectInventoryStatusText.Text = _project is null ? "Load A Project To Build An Inventory." : "No Inventory Has Been Built For This Project.";
            ProjectInventorySummaryText.Text = "Build An Inventory To Inspect The Current Rules, Schema, Content, Evaluation, And Publication Coverage.";
            ProjectInventoryObservationList.ItemsSource = Array.Empty<string>();
            InventoryCoverageList.ItemsSource = Array.Empty<InventoryCoverageItem>();
            RefreshInventoryCoverageDetails();
        }
        else RefreshProjectInventoryDetails();
    }

    private void RefreshProjectInventoryDetails()
    {
        var inventory = (ProjectInventoryList.SelectedItem as ProjectInventoryListItem)?.Inventory;
        if (inventory is null) return;
        ProjectInventoryStatusText.Text = $"Inventory Revision {inventory.Revision}, Captured {inventory.CapturedAt.LocalDateTime:g}.";
        var content = inventory.Schema.ContentTypes.Count == 0
            ? "No Content Types"
            : string.Join("\n", inventory.Schema.ContentTypes.Select(type =>
                $"- {type.Name}: {type.CanonicalEntryCount} Canonical, {type.ProposalCount} Proposed, {type.AppliedProposalCount} Applied, Balance Profile: {(type.HasCurrentBalanceProfile ? "Yes" : "No")}"));
        ProjectInventorySummaryText.Text =
            $"Revision Bindings\nWorking Rules: {inventory.Binding.WorkingRuleSetId ?? "None"} / {inventory.Binding.WorkingRuleSetRevision?.ToString() ?? "-"}\nActive Schema: {inventory.Binding.ActiveSchemaId ?? "None"} / {inventory.Binding.ActiveSchemaRevision?.ToString() ?? "-"}\nGame Data: {inventory.Binding.GameDataId ?? "None"}\nLatest Publication: {inventory.Binding.LatestPublicationSnapshotId ?? "None"}\n\n" +
            $"Sources\n{inventory.Sources.SourceCount} Source(s), {inventory.Sources.CompletedDraftCount} Completed Draft(s), {inventory.Sources.UnreferencedSourceIds.Count} Unreferenced Source(s)\n\n" +
            $"Rules\n{inventory.Rules.RuleCount} Rule(s), {inventory.Rules.EvidenceBackedRuleCount} Evidence-Backed, {inventory.Rules.OpenQuestions.Count} Open Question(s), {inventory.Rules.Conflicts.Count} Conflict(s)\n\n" +
            $"Schema And Content\n{inventory.Schema.ContentTypes.Count} Content Type(s), {inventory.Schema.ValidationCount} Validation(s), Proposal Differs From Active: {(inventory.Schema.ProposalDiffersFromActive ? "Yes" : "No")}\n{content}\n\n" +
            $"Publication\n{inventory.Publication.SnapshotCount} Snapshot(s), {inventory.Publication.PublishedCanonicalEntryCount} Canonical Entry/Entries In Latest Snapshot";
        ProjectInventoryObservationList.ItemsSource = inventory.Observations
            .GroupBy(observation => observation.Kind)
            .OrderBy(group => ObservationOrder(group.Key))
            .Select(group =>
                $"{ObservationLabel(group.Key)} ({group.Count()})\n" +
                string.Join("\n", group.OrderBy(item => item.SubjectId, StringComparer.Ordinal).Select(item =>
                    $"- {item.Description} [{(item.EvidenceIds.Count == 0 ? "Project State" : string.Join(", ", item.EvidenceIds))}]")))
            .ToArray();
        InventoryCoverageList.ItemsSource = inventory.Observations
            .Where(item => item.Kind is InventoryObservationKind.UncitedSourcePassage or InventoryObservationKind.UnincorporatedDraftRule or InventoryObservationKind.ReportedSchemaGap)
            .Select(item => new InventoryCoverageItem(item)).ToArray();
        InventoryCoverageList.SelectedIndex = -1;
        RefreshInventoryCoverageDetails();
    }

    private sealed record InventoryCoverageItem(InventoryObservation Observation)
    {
        public override string ToString() => $"{ObservationLabel(Observation.Kind)} — {Observation.SubjectId}";
    }

    private void InventoryCoverageList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshInventoryCoverageDetails();

    private void RefreshInventoryCoverageDetails()
    {
        var observation = (InventoryCoverageList.SelectedItem as InventoryCoverageItem)?.Observation;
        InventoryCoverageDetailText.Text = observation is null ? "Select A Coverage Gap To Inspect Its Evidence."
            : $"{observation.Description}\n\nEvidence\n{string.Join("\n", observation.EvidenceIds)}";
        OpenInventoryEvidenceButton.IsEnabled = _project is not null && observation is not null;
        DraftInventoryPassageButton.IsEnabled = _project is not null && observation?.Kind == InventoryObservationKind.UncitedSourcePassage;
    }

    private async void DraftInventoryPassage_Click(object? sender, RoutedEventArgs e) => await DraftInventoryPassageAsync();

    internal async Task<bool> DraftInventoryPassageAsync()
    {
        var observation = (InventoryCoverageList.SelectedItem as InventoryCoverageItem)?.Observation;
        if (_project is null || observation?.Kind != InventoryObservationKind.UncitedSourcePassage || ModelSelector.SelectedItem is not string model)
        {
            InventoryCoverageDetailText.Text = "Select An Uncited Passage And A Local Model First.";
            return false;
        }
        DraftInventoryPassageButton.IsEnabled = false;
        try
        {
            var parentId = observation.EvidenceIds.FirstOrDefault() ?? throw new ArgumentException("Source evidence is missing.");
            var recovery = SourceCoverageRecoveryService.CreateSource(_project, parentId, observation.SubjectId, DateTimeOffset.UtcNow);
            var existing = _project.SourceNotes.FirstOrDefault(source => source.Id == recovery.Id);
            if (existing is null)
            {
                var updated = DesignProjectService.AddSources(_project, [recovery]);
                await ProjectStore().SaveAsync(updated);
                if (_project?.Id != updated.Id) return false;
                _project = updated;
            }
            else recovery = existing;
            RefreshNotes();
            SourceNotesList.SelectedIndex = _project.SourceNotes.ToList().FindIndex(source => source.Id == recovery.Id);
            WorkspaceTabs.SelectedItem = SourcesTab;
            ShowSelectedSource();
            if (SessionFor(recovery) is not null) return true;
            var service = CreateService(model, out var capture);
            await AdvanceAndSaveAsync(recovery, service.Start($"session-{Guid.NewGuid():N}", _project.Id, "local", recovery), service, capture, model);
            return SessionFor(recovery) is not null;
        }
        catch (Exception exception)
        {
            AppLog.Error("Recover source coverage", exception);
            InventoryCoverageDetailText.Text = exception.Message;
            return false;
        }
        finally { DraftInventoryPassageButton.IsEnabled = _project is not null && (InventoryCoverageList.SelectedItem as InventoryCoverageItem)?.Observation.Kind == InventoryObservationKind.UncitedSourcePassage; }
    }

    private void OpenInventoryEvidence_Click(object? sender, RoutedEventArgs e) => OpenInventoryEvidence();

    internal bool OpenInventoryEvidence()
    {
        var observation = (InventoryCoverageList.SelectedItem as InventoryCoverageItem)?.Observation;
        if (_project is null || observation is null) return false;
        if (observation.Kind == InventoryObservationKind.ReportedSchemaGap)
        {
            var proposal = _contentProposalItems.FirstOrDefault(item => observation.EvidenceIds.Contains(item.Id, StringComparer.Ordinal));
            if (proposal is not null)
            {
                WorkspaceTabs.SelectedItem = ContentReviewTab;
                RefreshContentProposalView();
                SelectContentProposal(proposal.Id);
                if (SelectedContentProposal?.Id == proposal.Id) return true;
            }
        }
        else
        {
            var session = _project.Sessions.FirstOrDefault(item => observation.EvidenceIds.Contains(item.Id, StringComparer.Ordinal));
            var source = _project.SourceNotes.FirstOrDefault(item => observation.EvidenceIds.Contains(item.Id, StringComparer.Ordinal))
                ?? session?.SourceNotes.FirstOrDefault();
            if (source is not null)
            {
                RefreshNotes();
                SourceNotesList.SelectedIndex = _project.SourceNotes.ToList().FindIndex(item => item.Id == source.Id);
                if (SourceNotesList.SelectedIndex >= 0)
                {
                    WorkspaceTabs.SelectedItem = SourcesTab;
                    ShowSelectedSource();
                    if (session is not null)
                        RuleList.SelectedIndex = _projectRules.FindIndex(item => item.SessionId == session.Id && observation.EvidenceIds.Contains(item.Rule.Id, StringComparer.Ordinal));
                    SourceText.Text = $"Coverage Review\n{observation.Description}\n\nOriginal Source\n{source.OriginalText}";
                    StatusText.Text = "Review The Source And Draft Before Incorporating Any Missing Rules.";
                    return true;
                }
            }
        }
        InventoryCoverageDetailText.Text = "The Historical Evidence Is Unavailable In The Current Project. Rebuild The Inventory To Inspect Current Coverage.";
        return false;
    }

    private static string ObservationLabel(InventoryObservationKind kind) => kind switch
    {
        InventoryObservationKind.MissingFoundation => "Missing Foundation",
        InventoryObservationKind.UnresolvedQuestion => "Unresolved Question",
        InventoryObservationKind.Conflict => "Conflict",
        InventoryObservationKind.MissingSourceTrace => "Missing Source Trace",
        InventoryObservationKind.EmptyContentType => "Empty Content Type",
        InventoryObservationKind.MissingEvaluationCoverage => "Missing Evaluation Coverage",
        InventoryObservationKind.UnpublishedChanges => "Unpublished Changes",
        InventoryObservationKind.UncitedSourcePassage => "Uncited Source Passage",
        InventoryObservationKind.UnincorporatedDraftRule => "Unincorporated Draft Rule",
        InventoryObservationKind.ReportedSchemaGap => "Reported Schema Gap",
        _ => kind.ToString()
    };

    private static int ObservationOrder(InventoryObservationKind kind) => kind switch
    {
        InventoryObservationKind.MissingFoundation => 0,
        InventoryObservationKind.Conflict => 1,
        InventoryObservationKind.UnresolvedQuestion => 2,
        InventoryObservationKind.MissingSourceTrace => 3,
        InventoryObservationKind.UnpublishedChanges => 4,
        InventoryObservationKind.EmptyContentType => 5,
        InventoryObservationKind.MissingEvaluationCoverage => 6,
        _ => 99
    };

    private async Task LoadDevelopmentPlansAsync(string projectId)
    {
        try
        {
            var workspace = await _developmentPlansClient.LoadAsync(projectId);
            _developmentPlans.Clear(); _developmentPlans.AddRange(workspace.Plans);
            _developmentPlanDecisions.Clear(); _developmentPlanDecisions.AddRange(workspace.PlanDecisions);
            _developmentRecommendationDecisions.Clear(); _developmentRecommendationDecisions.AddRange(workspace.RecommendationDecisions);
            _expansionRequests.Clear(); _expansionRequests.AddRange(workspace.ExpansionRequests);
            _expansionProgress.Clear(); _expansionProgress.AddRange(workspace.ExpansionProgress);
            _expansionSchemaDecisions.Clear(); _expansionSchemaDecisions.AddRange(workspace.ExpansionSchemaDecisions);
            RefreshDevelopmentPlanView();
        }
        catch (Exception ex)
        {
            AppLog.Error("Load development plans", ex);
            _developmentPlans.Clear(); _developmentPlanDecisions.Clear(); _developmentRecommendationDecisions.Clear(); _expansionRequests.Clear(); _expansionProgress.Clear(); _expansionSchemaDecisions.Clear();
            RefreshDevelopmentPlanView();
            DevelopmentPlanStatusText.Text = "Could Not Load Development Plans. See The Diagnostic Log.";
        }
    }

    private DevelopmentPlanProposal? SelectedDevelopmentPlan => (DevelopmentPlanList.SelectedItem as DevelopmentPlanListItem)?.Plan;
    private DevelopmentRecommendation? SelectedDevelopmentRecommendation => (DevelopmentRecommendationList.SelectedItem as DevelopmentRecommendationListItem)?.Recommendation;

    private async void GenerateDevelopmentPlan_Click(object? sender, RoutedEventArgs e) => await GenerateDevelopmentPlanAsync();

    internal async Task<bool> GenerateDevelopmentPlanAsync()
    {
        if (_generatingDevelopmentPlan) return false;
        if (_project is null || ModelSelector.SelectedItem is not string model)
        {
            DevelopmentPlanStatusText.Text = "Load A Project And Select A Local Model On The Sources Tab.";
            return false;
        }
        var inventory = (ProjectInventoryList.SelectedItem as ProjectInventoryListItem)?.Inventory ?? _projectInventories.OrderByDescending(item => item.Revision).FirstOrDefault();
        if (inventory is null)
        {
            DevelopmentPlanStatusText.Text = "Build A Project Inventory Before Generating A Development Plan.";
            return false;
        }
        var selected = SelectedDevelopmentPlan;
        var planRevision = selected is null ? null : _developmentPlanDecisions.Where(item => item.PlanId == selected.Id && item.Kind == DevelopmentPlanDecisionKind.RevisionRequested).OrderByDescending(item => item.CreatedAt).FirstOrDefault();
        var itemRevisions = selected is null ? [] : _developmentRecommendationDecisions.Where(item => item.PlanId == selected.Id && item.Kind == DevelopmentRecommendationDecisionKind.RevisionRequested).OrderBy(item => item.CreatedAt).ToArray();
        var replaces = planRevision is not null || itemRevisions.Length > 0 ? selected : null;
        var guidanceParts = new List<string>();
        if (planRevision?.Note is { Length: > 0 } planNote) guidanceParts.Add("Whole-plan guidance: " + planNote);
        guidanceParts.AddRange(itemRevisions.Select(item => $"Recommendation {item.RecommendationId}: {item.Note}"));

        _generatingDevelopmentPlan = true;
        RefreshDevelopmentPlanReadiness();
        DevelopmentPlanStatusText.Text = $"Generating A Bounded Plan From Inventory Revision {inventory.Revision} With {model}...";
        var capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
        try
        {
            var plan = await new DevelopmentPlanGenerationService(capture).CreateAsync(
                inventory, DevelopmentPlanDirectionText.Text, replaces,
                guidanceParts.Count == 0 ? null : string.Join("\n", guidanceParts));
            await _developmentPlansClient.SavePlanAsync(plan);
            _developmentPlans.Add(plan);
            RefreshDevelopmentPlanView(plan.Id);
            DevelopmentPlanStatusText.Text = $"Saved Development Plan Version {plan.Version}. Review The Plan And Each Recommendation; Nothing Has Been Authorized Or Generated.";
            return true;
        }
        catch (DevelopmentPlanFormatException ex)
        {
            AppLog.Error("Validate development plan", ex);
            DevelopmentPlanStatusText.Text = "The Local Model Returned A Development Plan WorldSeed Could Not Safely Use. Nothing Was Saved.";
            DevelopmentPlanDetailText.Text = $"Format Detail: {ex.Message}\n\nRaw Model Output:\n{Preview(capture.Last?.Content)}";
            return false;
        }
        catch (Exception ex)
        {
            AppLog.Error("Generate development plan", ex);
            DevelopmentPlanStatusText.Text = "Development Plan Generation Failed. Nothing Was Saved.";
            DevelopmentPlanDetailText.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic Log: {AppLog.CurrentPath}";
            return false;
        }
        finally { _generatingDevelopmentPlan = false; RefreshDevelopmentPlanReadiness(); }
    }

    private void StartNewDevelopmentPlan_Click(object? sender, RoutedEventArgs e)
    {
        RefreshDevelopmentPlanReadiness();
        DevelopmentPlanList.SelectedIndex = -1;
        DevelopmentPlanGuidanceText.Text = string.Empty;
        RefreshDevelopmentPlanDetails();
        DevelopmentPlanStatusText.Text = "Ready To Generate A New Plan From The Selected Inventory Rather Than Revise An Existing Plan.";
    }

    private void DevelopmentPlanList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshDevelopmentPlanDetails();
    private void DevelopmentRecommendationList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshDevelopmentRecommendationDetails();
    private async void ApproveDevelopmentPlan_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentPlanAsync(DevelopmentPlanDecisionKind.Approved);
    private async void RejectDevelopmentPlan_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentPlanAsync(DevelopmentPlanDecisionKind.Rejected);
    private async void ReviseDevelopmentPlan_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentPlanAsync(DevelopmentPlanDecisionKind.RevisionRequested);
    private async void AcceptDevelopmentRecommendation_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentRecommendationAsync(DevelopmentRecommendationDecisionKind.Accepted);
    private async void RejectDevelopmentRecommendation_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentRecommendationAsync(DevelopmentRecommendationDecisionKind.Rejected);
    private async void DeferDevelopmentRecommendation_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentRecommendationAsync(DevelopmentRecommendationDecisionKind.Deferred);
    private async void ReviseDevelopmentRecommendation_Click(object? sender, RoutedEventArgs e) => await DecideDevelopmentRecommendationAsync(DevelopmentRecommendationDecisionKind.RevisionRequested);
    private async void StartExpansionRequest_Click(object? sender, RoutedEventArgs e) => await StartExpansionRequestAsync();
    private async void SendExpansionToSchema_Click(object? sender, RoutedEventArgs e) => await SendExpansionToSchemaAsync();
    private async void MarkExpansionNoSchema_Click(object? sender, RoutedEventArgs e) => await MarkExpansionNoSchemaAsync();

    internal async Task<bool> SendExpansionToSchemaAsync()
    {
        var request = SelectedExpansionRequest();
        var progress = request is null ? null : _expansionProgress.FirstOrDefault(item => item.RequestId == request.Id);
        if (_project is null || request is null || progress is null)
        {
            DevelopmentPlanStatusText.Text = "Open An Incorporated Expansion Request First.";
            return false;
        }
        if (progress.Stage is ExpansionProgressStage.SchemaProposalReady or ExpansionProgressStage.SchemaActivated)
        {
            WorkspaceTabs.SelectedItem = SchemaTab;
            RefreshSchemaView(preserveStatus: true);
            SchemaStatusText.Text = progress.Stage == ExpansionProgressStage.SchemaActivated
                ? "This Expansion's Schema Changes Are Active."
                : "This Expansion Is Included In The Saved Schema Proposal. Review It Before Activation.";
            return true;
        }
        try
        {
            var decision = await _developmentPlansClient.DecideExpansionSchemaAsync(
                _project.Id, request.Id,
                new ExpansionSchemaDecisionRequest(ExpansionSchemaDecisionKind.SchemaWorkRequested, DevelopmentPlanGuidanceText.Text));
            _expansionSchemaDecisions.Add(decision);
            foreach (var id in decision.WorkingRuleIds.Where(id => _workingRules.Any(rule => rule.Id == id)))
                if (!_schemaQueueRuleIds.Contains(id, StringComparer.Ordinal)) _schemaQueueRuleIds.Add(id);
            await LoadDevelopmentPlansAsync(_project.Id);
            WorkspaceTabs.SelectedItem = SchemaTab;
            RefreshSchemaView(preserveStatus: true);
            SchemaStatusText.Text = $"Queued {decision.WorkingRuleIds.Count} Incorporated Working Rule(s) From Expansion '{request.Title}'. Review The Queue, Then Build Structures From Queue.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Send expansion to schema", ex);
            DevelopmentPlanStatusText.Text = ex.Message;
            return false;
        }
    }

    internal async Task<bool> MarkExpansionNoSchemaAsync()
    {
        var request = SelectedExpansionRequest();
        if (_project is null || request is null)
        {
            DevelopmentPlanStatusText.Text = "Open An Incorporated Expansion Request First.";
            return false;
        }
        try
        {
            var decision = await _developmentPlansClient.DecideExpansionSchemaAsync(
                _project.Id, request.Id,
                new ExpansionSchemaDecisionRequest(ExpansionSchemaDecisionKind.NoSchemaChangeRequired, DevelopmentPlanGuidanceText.Text));
            _expansionSchemaDecisions.Add(decision);
            await LoadDevelopmentPlansAsync(_project.Id);
            DevelopmentPlanStatusText.Text = "Recorded That This Expansion Requires No Schema Change. The Rationale Is Preserved.";
            try
            {
                var active = await _gameDataWorkspace.LoadActiveSchemaAsync(_project.Id);
                if (active is not null && _workingRuleSet is not null &&
                    (active.WorkingRuleSetId != _workingRuleSet.Id || active.WorkingRuleSetRevision != _workingRuleSet.Revision))
                {
                    var saved = await SchemaProposalStore().LoadAsync(_project.Id)
                        ?? throw new InvalidOperationException("A saved proposal matching the active schema is required for a rules-only update.");
                    var schemaChanges = await SchemaChangeRequestStore().ListAsync(_project.Id);
                    var candidate = ExpansionRequestService.PrepareRuleContextUpdate(decision, _workingRuleSet, active, saved, DateTimeOffset.UtcNow, schemaChanges);
                    await SchemaProposalStore().SaveAsync(candidate);
                    _activeGameSchema = active;
                    _schemaProposal = candidate;
                    _schemaTransitionReview = null;
                    RefreshSchemaView();
                    WorkspaceTabs.SelectedItem = SchemaTab;
                    SchemaStatusText.Text = "Schema Structure Is Unchanged. Review Updated Proposal, Then Activate The Compatible Rule Context Before Publishing.";
                    DevelopmentPlanStatusText.Text = "No Schema Change Decision Saved. Updated Rule Context Is Prepared For Review In Schema; Nothing Is Activated Yet.";
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Prepare expansion rule context", ex);
                DevelopmentPlanStatusText.Text = "No Schema Change Decision Saved. Rule Context Update Was Not Prepared: " + ex.Message;
            }
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Record no schema change", ex);
            DevelopmentPlanStatusText.Text = ex.Message;
            return false;
        }
    }

    private ExpansionRequest? SelectedExpansionRequest()
    {
        var plan = SelectedDevelopmentPlan;
        var recommendation = SelectedDevelopmentRecommendation;
        if (plan is null || recommendation is null) return null;
        return _expansionRequests.Where(item => item.PlanId == plan.Id && item.RecommendationId == recommendation.Id).OrderByDescending(item => item.CreatedAt).FirstOrDefault();
    }

    internal async Task<bool> StartExpansionRequestAsync()
    {
        var plan = SelectedDevelopmentPlan;
        var recommendation = SelectedDevelopmentRecommendation;
        if (_project is null || plan is null || recommendation is null)
        {
            DevelopmentPlanStatusText.Text = "Select An Accepted Recommendation First.";
            return false;
        }
        try
        {
            var request = await _developmentPlansClient.StartExpansionAsync(_project.Id, plan.Id, recommendation.Id);
            if (_expansionRequests.All(item => item.Id != request.Id)) _expansionRequests.Add(request);
            _project = await ProjectStore().LoadAsync(_project.Id) ?? throw new InvalidOperationException("The updated project could not be reloaded.");
            await LoadDevelopmentPlansAsync(_project.Id);
            RefreshNotes();
            var progress = _expansionProgress.FirstOrDefault(item => item.RequestId == request.Id);
            if (progress?.Stage is ExpansionProgressStage.WorkingRulesIncorporated or ExpansionProgressStage.SchemaWorkRequested or ExpansionProgressStage.SchemaProposalReady or ExpansionProgressStage.SchemaActivated or ExpansionProgressStage.NoSchemaChangeRequired)
            {
                WorkspaceTabs.SelectedItem = RulesTab;
                var firstRule = progress.WorkingRuleIds.FirstOrDefault();
                WorkingRuleList.SelectedIndex = firstRule is null ? -1 : _workingRules.FindIndex(item => item.Id == firstRule);
                WorkingRulesStatusText.Text = $"Expansion '{request.Title}' Is Incorporated In Working Rule Set Revision {progress.WorkingRuleSetRevision}.";
                DevelopmentPlanStatusText.Text = "Opened The Incorporated Working Rules. No Schema Or Canonical Content Was Changed.";
            }
            else
            {
                SourceNotesList.SelectedIndex = _project.SourceNotes.ToList().FindIndex(item => item.Id == request.SourceNoteId);
                WorkspaceTabs.SelectedItem = SourcesTab;
                ShowSelectedSource();
                StatusText.Text = progress?.Stage switch
                {
                    ExpansionProgressStage.ClarificationInProgress => $"Expansion Request '{request.Title}' Is Waiting For Clarification Answers.",
                    ExpansionProgressStage.DraftReady => $"Expansion Request '{request.Title}' Has A Reviewable Source Draft. Use Add New Source Rules In The Rules Tab When Ready.",
                    _ => $"Expansion Request '{request.Title}' Is Ready. Start The Selected Source To Begin Clarification; No Rules Or Schema Were Changed."
                };
                DevelopmentPlanStatusText.Text = "Expansion Request Opened On The Sources Tab.";
            }
            RefreshDevelopmentPlanDetails();
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Start expansion request", ex);
            DevelopmentPlanStatusText.Text = ex.Message;
            return false;
        }
    }

    internal async Task<bool> DecideDevelopmentPlanAsync(DevelopmentPlanDecisionKind kind)
    {
        var plan = SelectedDevelopmentPlan;
        if (_project is null || plan is null) { DevelopmentPlanStatusText.Text = "Select A Development Plan First."; return false; }
        var note = DevelopmentPlanGuidanceText.Text;
        try
        {
            var decision = await _developmentPlansClient.DecidePlanAsync(_project.Id, plan.Id, new(kind, note));
            _developmentPlanDecisions.Add(decision);
            RefreshDevelopmentPlanDetails();
            DevelopmentPlanStatusText.Text = kind == DevelopmentPlanDecisionKind.RevisionRequested
                ? "Plan Revision Requested. Select Generate Requested Revision To Create A Linked Replacement."
                : $"Plan {kind}. This Decision Does Not Generate Or Apply Game Changes.";
            return true;
        }
        catch (Exception ex) { AppLog.Error("Save development plan decision", ex); DevelopmentPlanStatusText.Text = ex.Message; return false; }
    }

    internal async Task<bool> DecideDevelopmentRecommendationAsync(DevelopmentRecommendationDecisionKind kind)
    {
        var plan = SelectedDevelopmentPlan;
        var recommendation = SelectedDevelopmentRecommendation;
        if (_project is null || plan is null || recommendation is null) { DevelopmentPlanStatusText.Text = "Select A Recommendation First."; return false; }
        try
        {
            var decision = await _developmentPlansClient.DecideRecommendationAsync(_project.Id, plan.Id, recommendation.Id, new(kind, DevelopmentPlanGuidanceText.Text));
            _developmentRecommendationDecisions.Add(decision);
            RefreshDevelopmentPlanDetails();
            DevelopmentPlanStatusText.Text = kind == DevelopmentRecommendationDecisionKind.RevisionRequested
                ? "Recommendation Revision Requested. Generate A Requested Revision To Rebuild The Linked Plan."
                : $"Recommendation {kind}. No Game Changes Were Generated Or Applied.";
            return true;
        }
        catch (Exception ex) { AppLog.Error("Save recommendation decision", ex); DevelopmentPlanStatusText.Text = ex.Message; return false; }
    }

    private bool _generatingDevelopmentPlan;

    private void RefreshDevelopmentPlanReadiness()
    {
        GenerateDevelopmentPlanButton.IsEnabled = !_generatingDevelopmentPlan && _project is not null && _projectInventories.Count > 0;
        ToolTip.SetTip(GenerateDevelopmentPlanButton, _generatingDevelopmentPlan ? "A Plan Is Already Being Generated."
            : _project is null ? "Select A Project First."
            : _projectInventories.Count == 0 ? "Build A Project Inventory First."
            : "Generate From The Selected Inventory. Empty Content Types Do Not Block Planning.");
    }

    private void RefreshDevelopmentPlanView(string? selectedId = null)
    {
        selectedId ??= SelectedDevelopmentPlan?.Id;
        var items = _developmentPlans.OrderByDescending(item => item.CreatedAt).Select(item => new DevelopmentPlanListItem(item)).ToArray();
        DevelopmentPlanList.ItemsSource = items;
        DevelopmentPlanList.SelectedIndex = selectedId is null ? -1 : Array.FindIndex(items, item => item.Plan.Id == selectedId);
        RefreshDevelopmentPlanReadiness();
        RefreshDevelopmentPlanDetails();
    }

    private void RefreshDevelopmentPlanDetails()
    {
        var plan = SelectedDevelopmentPlan;
        if (plan is null)
        {
            DevelopmentPlanDetailText.Text = "Select A Saved Plan Or Generate One From The Latest Project Inventory.";
            DevelopmentRecommendationList.ItemsSource = Array.Empty<DevelopmentRecommendationListItem>();
            DevelopmentRecommendationDetailText.Text = "Select A Recommendation To Review Its Evidence, Tradeoffs, Alternatives, And Any Difference Of Opinion.";
            DevelopmentPlanDecisionHistoryText.Text = "No Plan Is Selected.";
            GenerateDevelopmentPlanButton.Content = "Generate Development Plan";
            RefreshExpansionRequestView();
            return;
        }
        DevelopmentPlanDetailText.Text = $"Plan Version {plan.Version}\nInventory Revision {plan.InventoryRevision}\n\nSummary\n{plan.Summary}\n\nOverall Tradeoffs\n{(plan.OverallTradeoffs.Count == 0 ? "None Stated" : string.Join("\n", plan.OverallTradeoffs.Select(item => "- " + item)))}\n\nDesigner Direction\n{plan.DesignerDirection ?? "None Supplied"}";
        var recommendations = plan.Recommendations.Select(item => new DevelopmentRecommendationListItem(item, LatestRecommendationDecision(plan.Id, item.Id)?.Kind)).ToArray();
        DevelopmentRecommendationList.ItemsSource = recommendations;
        if (recommendations.Length > 0 && DevelopmentRecommendationList.SelectedIndex < 0) DevelopmentRecommendationList.SelectedIndex = 0;
        var planHistory = _developmentPlanDecisions.Where(item => item.PlanId == plan.Id).OrderBy(item => item.CreatedAt).Select(item => $"{item.Kind}: {item.Note ?? "No Note"}");
        var itemHistory = _developmentRecommendationDecisions.Where(item => item.PlanId == plan.Id).OrderBy(item => item.CreatedAt).Select(item => $"{item.RecommendationId} — {item.Kind}: {item.Note ?? "No Note"}");
        var requestIds = _expansionRequests.Where(item => item.PlanId == plan.Id).Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var schemaHistory = _expansionSchemaDecisions.Where(item => requestIds.Contains(item.RequestId)).OrderBy(item => item.CreatedAt).Select(item => $"{item.RequestId} - {item.Kind}: {item.Note ?? "No Note"}");
        DevelopmentPlanDecisionHistoryText.Text = string.Join("\n", planHistory.Concat(itemHistory).Concat(schemaHistory).DefaultIfEmpty("No Decisions Recorded."));
        var needsRevision = _developmentPlanDecisions.Any(item => item.PlanId == plan.Id && item.Kind == DevelopmentPlanDecisionKind.RevisionRequested) || _developmentRecommendationDecisions.Any(item => item.PlanId == plan.Id && item.Kind == DevelopmentRecommendationDecisionKind.RevisionRequested);
        GenerateDevelopmentPlanButton.Content = needsRevision ? "Generate Requested Revision" : "Generate Development Plan";
        RefreshExpansionRequestView();
        RefreshDevelopmentRecommendationDetails();
    }

    private void RefreshDevelopmentRecommendationDetails()
    {
        var recommendation = SelectedDevelopmentRecommendation;
        if (recommendation is null) return;
        DevelopmentRecommendationDetailText.Text =
            $"{recommendation.Title}\n{recommendation.Category} — {recommendation.Priority}\n\nGoal\n{recommendation.Goal}\n\nRationale\n{recommendation.Rationale}\n\nExpected Outcome\n{recommendation.ExpectedOutcome}\n\nEvidence\n{string.Join("\n", recommendation.EvidenceObservationIds.Select(id => "- " + id))}\n\nDependencies\n{(recommendation.DependsOnRecommendationIds.Count == 0 ? "None" : string.Join("\n", recommendation.DependsOnRecommendationIds.Select(id => "- " + id)))}\n\nTradeoffs\n{(recommendation.Tradeoffs.Count == 0 ? "None Stated" : string.Join("\n", recommendation.Tradeoffs.Select(item => "- " + item)))}\n\nAlternative\n{recommendation.AlternativeApproach ?? "None Stated"}\n\nDifference Of Opinion\n{recommendation.DifferenceOfOpinion ?? "None Stated"}\n\nDesigner Decision Needed\n{recommendation.DesignerDecisionNeeded ?? "None Stated"}";
        RefreshExpansionRequestView();
    }

    private void RefreshExpansionRequestView()
    {
        var plan = SelectedDevelopmentPlan;
        var recommendation = SelectedDevelopmentRecommendation;
        var requests = plan is null ? [] : _expansionRequests.Where(item => item.PlanId == plan.Id).OrderByDescending(item => item.CreatedAt).Select(item => new ExpansionRequestListItem(item, _expansionProgress.FirstOrDefault(progress => progress.RequestId == item.Id))).ToArray();
        ExpansionRequestList.ItemsSource = requests;
        var latestDecision = plan is null || recommendation is null ? null : LatestRecommendationDecision(plan.Id, recommendation.Id);
        var request = recommendation is null ? null : _expansionRequests.FirstOrDefault(item => item.PlanId == plan?.Id && item.RecommendationId == recommendation.Id && item.AcceptanceDecisionId == latestDecision?.Id);
        var progress = request is null ? null : _expansionProgress.FirstOrDefault(item => item.RequestId == request.Id);
        StartExpansionRequestButton.IsEnabled = latestDecision?.Kind == DevelopmentRecommendationDecisionKind.Accepted;
        StartExpansionRequestButton.Content = progress?.Stage switch
        {
            ExpansionProgressStage.ClarificationInProgress => "Continue Clarification",
            ExpansionProgressStage.DraftReady => "Review Source Draft",
            ExpansionProgressStage.WorkingRulesIncorporated or ExpansionProgressStage.SchemaWorkRequested or ExpansionProgressStage.SchemaProposalReady or ExpansionProgressStage.SchemaActivated or ExpansionProgressStage.NoSchemaChangeRequired => "View Incorporated Rules",
            _ => request is null ? "Start Expansion Request" : "Open Expansion Source"
        };
        SendExpansionToSchemaButton.IsEnabled = progress?.WorkingRuleIds.Count > 0;
        SendExpansionToSchemaButton.Content = progress?.Stage switch
        {
            ExpansionProgressStage.SchemaWorkRequested => "Queue Schema Work Again",
            ExpansionProgressStage.SchemaProposalReady => "Open Schema Proposal",
            ExpansionProgressStage.SchemaActivated => "View Active Schema",
            _ => "Send Rules To Schema"
        };
        MarkExpansionNoSchemaButton.IsEnabled = progress?.Stage is ExpansionProgressStage.WorkingRulesIncorporated or ExpansionProgressStage.SchemaWorkRequested or ExpansionProgressStage.NoSchemaChangeRequired;
        ExpansionRequestStatusText.Text = request is null
            ? latestDecision?.Kind == DevelopmentRecommendationDecisionKind.Accepted ? "Accepted And Ready To Start." : "Accept The Selected Recommendation Before Starting Expansion."
            : DescribeExpansionProgress(request, progress);
    }

    private static string DescribeExpansionProgress(ExpansionRequest request, ExpansionRequestProgress? progress) => progress?.Stage switch
    {
        ExpansionProgressStage.ClarificationInProgress => $"Clarification In Progress From Inventory Revision {request.InventoryRevision}.",
        ExpansionProgressStage.DraftReady => $"Source Draft Ready With {progress.DraftRuleCount} Proposed Rule(s). It Is Not Yet In The Working Rule Set.",
        ExpansionProgressStage.WorkingRulesIncorporated => $"Incorporated Into Working Rule Set Revision {progress.WorkingRuleSetRevision}: {string.Join(", ", progress.WorkingRuleIds)}.",
        ExpansionProgressStage.SchemaWorkRequested => $"Schema Work Requested For Working Rule Set Revision {progress.WorkingRuleSetRevision}. Queue Or Process The Linked Rules On The Schema Tab.",
        ExpansionProgressStage.SchemaProposalReady => "The Linked Working Rules Are Included In The Saved Schema Proposal. Designer Activation Is Still Required.",
        ExpansionProgressStage.SchemaActivated => "The Schema Proposal Containing These Working Rules Is Active.",
        ExpansionProgressStage.NoSchemaChangeRequired => "The Designer Recorded That These Rules Require No Schema Change. The Decision And Rationale Are Preserved.",
        _ => $"Ready For Clarification From Inventory Revision {request.InventoryRevision}. No Canonical Rules Or Content Were Changed."
    };

    private DevelopmentRecommendationDecision? LatestRecommendationDecision(string planId, string recommendationId) => _developmentRecommendationDecisions
        .Where(item => item.PlanId == planId && item.RecommendationId == recommendationId).OrderByDescending(item => item.CreatedAt).FirstOrDefault();

    private async Task LoadPublicationSnapshotsAsync(string projectId)
    {
        try
        {
            _publicationSnapshots.Clear();
            _publicationSnapshots.AddRange(await _publications.ListAsync(projectId));
            _publicationEditions.Clear();
            _publicationEditions.AddRange(await _publications.ListEditionsAsync(projectId));
            var editorial = await _publications.LoadEditorialAsync(projectId);
            _publicationEditorialProposals.Clear();
            _publicationEditorialProposals.AddRange(editorial.Proposals);
            _publicationEditorialDecisions.Clear();
            _publicationEditorialDecisions.AddRange(editorial.Decisions);
            RefreshPublicationView();
            PublicationStatusText.Text = _publicationSnapshots.Count == 0
                ? "No Publication Snapshots Exist. Create One From The Current Valid Project State."
                : $"Loaded {_publicationSnapshots.Count} Immutable Publication Snapshot(s).";
        }
        catch (Exception exception)
        {
            AppLog.Error("Load publication snapshots", exception);
            _publicationSnapshots.Clear();
            _publicationEditions.Clear();
            _publicationEditorialProposals.Clear();
            _publicationEditorialDecisions.Clear();
            RefreshPublicationView();
            PublicationStatusText.Text = "Could Not Load Publication Snapshots. See The Diagnostic Log.";
        }
    }

    private void RefreshPublicationView()
    {
        var selectedId = SelectedPublicationSnapshot?.Id;
        var items = _publicationSnapshots.OrderByDescending(snapshot => snapshot.CreatedAt).Select(snapshot => new PublicationSnapshotListItem(snapshot)).ToArray();
        PublicationSnapshotList.ItemsSource = items;
        PublicationSnapshotList.SelectedIndex = selectedId is null ? -1 : Array.FindIndex(items, item => item.Snapshot.Id == selectedId);
        RefreshPublicationEditionList();
        RefreshPublicationEditorialView();
        RefreshSelectedPublicationView();
    }

    private PublicationSnapshot? SelectedPublicationSnapshot => (PublicationSnapshotList.SelectedItem as PublicationSnapshotListItem)?.Snapshot;
    private PublicationEdition? SelectedPublicationEdition => (PublicationEditionList.SelectedItem as PublicationEditionListItem)?.Edition;
    private PublicationEditorialProposal? SelectedPublicationEditorialProposal => (PublicationEditorialProposalList.SelectedItem as PublicationEditorialProposalListItem)?.Proposal;

    private void RefreshPublicationEditionList()
    {
        var selectedEditionId = SelectedPublicationEdition?.Id;
        var snapshotId = SelectedPublicationSnapshot?.Id;
        var items = _publicationEditions.Where(edition => edition.SnapshotId == snapshotId).OrderByDescending(edition => edition.CreatedAt).Select(edition => new PublicationEditionListItem(edition)).ToArray();
        PublicationEditionList.ItemsSource = items;
        PublicationEditionList.SelectedIndex = selectedEditionId is null ? -1 : Array.FindIndex(items, item => item.Edition.Id == selectedEditionId);
    }

    private void RefreshSelectedPublicationView()
    {
        var selected = SelectedPublicationSnapshot;
        var edition = SelectedPublicationEdition;
        CreatePublicationSnapshotButton.IsEnabled = _project is not null && _workingRuleSet is not null && _activeGameSchema is not null && _projectGameData is not null;
        ExportPublicationMarkdownButton.IsEnabled = selected is not null;
        ExportPublicationManifestButton.IsEnabled = selected is not null;
        CreatePublicationEditionButton.IsEnabled = selected is not null;
        var hasEdition = edition is not null;
        PublicationEditionTitleText.IsEnabled = hasEdition;
        PublicationEditionSubtitleText.IsEnabled = hasEdition;
        PublicationSectionPlanList.IsEnabled = hasEdition;
        PublicationEntityPlanList.IsEnabled = hasEdition;
        TogglePublicationSectionButton.IsEnabled = hasEdition;
        MovePublicationSectionUpButton.IsEnabled = hasEdition;
        MovePublicationSectionDownButton.IsEnabled = hasEdition;
        MovePublicationEntityUpButton.IsEnabled = hasEdition;
        MovePublicationEntityDownButton.IsEnabled = hasEdition;
        SavePublicationEditionButton.IsEnabled = hasEdition;
        ReadyPublicationEditionButton.IsEnabled = hasEdition;
        ExportPublicationEditionMarkdownButton.IsEnabled = edition?.State == PublicationEditionState.Ready;
        ExportPublicationEditionManifestButton.IsEnabled = hasEdition;
        PublicationMarkdownText.Text = edition?.Markdown ?? selected?.Markdown ?? "No Publication Snapshot Or Edition Is Selected.";
        PublicationManifestText.Text = edition?.ManifestJson ?? selected?.ManifestJson ?? "No Manifest Is Selected.";
        if (edition is not null)
            PublicationStatusText.Text = $"Edition Revision {edition.Revision} Is {edition.State}. It References Immutable Snapshot {edition.SnapshotId} And Uses {edition.EditorialSelections?.Count ?? 0} Approved Editorial Section(s).";
        else if (selected is not null)
            PublicationStatusText.Text = $"Snapshot {selected.Id}: Working Rule Set Revision {selected.WorkingRuleSetRevision}, Schema Revision {selected.ActiveGameSchemaRevision}, {selected.IncludedEntityIds.Count} Canonical Entry/Entries.";
    }

    private void PublicationSnapshotList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        RefreshPublicationEditionList();
        PublicationEditionTitleText.Text = string.Empty;
        PublicationEditionSubtitleText.Text = string.Empty;
        _publicationSectionPlan.Clear();
        _publicationEntityPlan.Clear();
        _projectInventories.Clear();
        _developmentPlans.Clear();
        _developmentPlanDecisions.Clear();
        _developmentRecommendationDecisions.Clear();
        _expansionRequests.Clear();
        _expansionProgress.Clear();
        _expansionSchemaDecisions.Clear();
        RefreshPublicationPlanLists();
        RefreshSourcebookPlan();
        RefreshPublicationEditorialView();
        RefreshSelectedPublicationView();
    }

    private void RefreshPublicationEditorialView()
    {
        var snapshot = SelectedPublicationSnapshot;
        var selectedTargetId = (PublicationEditorialTargetList.SelectedItem as PublicationEditorialTargetListItem)?.Target.Id;
        var targets = snapshot is null || snapshot.Units is not { Count: > 0 } ? [] :
            (SelectedPublicationEdition?.SourcebookChapters is { } chapters ? PublicationSourcebookService.Targets(snapshot, chapters) : PublicationEditorialProposalService.DescribeTargets(snapshot))
            .Select(target => new PublicationEditorialTargetListItem(target, EditorialTargetStatus(target))).ToArray();
        PublicationEditorialTargetList.ItemsSource = targets;
        PublicationEditorialTargetList.SelectedIndex = selectedTargetId is null ? -1 : Array.FindIndex(targets, item => item.Target.Id == selectedTargetId);
        var proposals = snapshot is null ? [] : _publicationEditorialProposals.Where(proposal => proposal.SnapshotId == snapshot.Id && targets.Any(target => target.Target.Id == proposal.TargetSectionId)).OrderByDescending(proposal => proposal.CreatedAt).Select(proposal => new PublicationEditorialProposalListItem(proposal)).ToArray();
        PublicationEditorialProposalList.ItemsSource = proposals;
        if (PublicationEditorialProposalList.SelectedIndex >= proposals.Length) PublicationEditorialProposalList.SelectedIndex = -1;
        GeneratePublicationEditorialButton.IsEnabled = snapshot is not null && targets.Length > 0 && ModelSelector.SelectedItem is string;
        PublicationEditorialStatusText.Text = snapshot switch
        {
            null => "Select A Snapshot To Begin Section Editing.",
            { Units.Count: > 0 } when targets.Length > 0 => "Select A Section To Compare Its Exact Sources With Proposed Reader Text.",
            { Units.Count: > 0 } => "This Snapshot Has No Editable Publication Sections.",
            _ => "This Older Snapshot Does Not Contain Editable Sections. Create A Current Snapshot To Use Section Editorial Review."
        };
        RefreshPublicationEditorialSourceView();
        RefreshSelectedPublicationEditorialView();
    }

    private void RefreshPublicationEditorialSourceView()
    {
        var snapshot = SelectedPublicationSnapshot;
        var target = (PublicationEditorialTargetList.SelectedItem as PublicationEditorialTargetListItem)?.Target;
        if (snapshot?.Units is not { Count: > 0 } || target is null)
        {
            PublicationEditorialSourceText.Text = "Select A Section To Inspect Its Exact Sources.";
            return;
        }
        var units = snapshot.Units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var sourceText = target.SourceUnitIds
            .Where(units.ContainsKey)
            .Select(id => $"{units[id].Title}\n{units[id].MarkdownBody}")
            .ToArray();
        PublicationEditorialSourceText.Text = sourceText.Length == 0
            ? "The Exact Source Material For This Section Is Unavailable."
            : string.Join("\n\n", sourceText);
        var reviewNotes = SelectedPublicationEdition?.SourcebookChapters?.SelectMany(chapter => chapter.ReviewNotes ?? new Dictionary<string, string>())
            .Where(pair => target.SourceUnitIds.Contains(pair.Key)).Select(pair => pair.Value).Distinct().ToArray() ?? [];
        if (reviewNotes.Length > 0) PublicationEditorialSourceText.Text = "Editorial Review Notes (Do Not Automatically Correct Rules):\n" + string.Join("\n", reviewNotes) + "\n\n" + PublicationEditorialSourceText.Text;
    }

    private void RefreshSelectedPublicationEditorialView()
    {
        var proposal = SelectedPublicationEditorialProposal;
        PublicationEditorialText.Text = proposal?.ProposedMarkdown ?? "Select Or Generate A Section Draft.";
        var decisions = proposal is null ? [] : _publicationEditorialDecisions.Where(decision => decision.ProposalId == proposal.Id && decision.ProposalRevision == proposal.Revision).OrderBy(decision => decision.CreatedAt).ToArray();
        PublicationEditorialDecisionText.Text = decisions.Length == 0 ? "No Designer Decision Recorded." : string.Join("\n", decisions.Select(decision => $"{decision.Kind}: {decision.Note ?? "No Note."}"));
        ApprovePublicationEditorialButton.IsEnabled = proposal is not null;
        RejectPublicationEditorialButton.IsEnabled = proposal is not null;
        RevisePublicationEditorialButton.IsEnabled = proposal is not null;
    }

    private void PublicationEditorialTargetList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshPublicationEditorialSourceView();
    private void PublicationEditorialProposalList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var proposal = SelectedPublicationEditorialProposal;
        if (proposal is not null)
        {
            var targets = PublicationEditorialTargetList.Items.Cast<PublicationEditorialTargetListItem>().ToArray();
            var index = Array.FindIndex(targets, item => item.Target.Id == proposal.TargetSectionId);
            if (index >= 0) PublicationEditorialTargetList.SelectedIndex = index;
        }
        RefreshPublicationEditorialSourceView();
        RefreshSelectedPublicationEditorialView();
    }
    private async void GeneratePublicationEditorial_Click(object? sender, RoutedEventArgs e) => await GeneratePublicationEditorialAsync();
    private async void ApprovePublicationEditorial_Click(object? sender, RoutedEventArgs e) => await DecidePublicationEditorialAsync(PublicationEditorialDecisionKind.Approved);
    private async void RejectPublicationEditorial_Click(object? sender, RoutedEventArgs e) => await DecidePublicationEditorialAsync(PublicationEditorialDecisionKind.Rejected);
    private async void RevisePublicationEditorial_Click(object? sender, RoutedEventArgs e) => await DecidePublicationEditorialAsync(PublicationEditorialDecisionKind.RevisionRequested);

    internal async Task<bool> GeneratePublicationEditorialAsync()
    {
        var snapshot = SelectedPublicationSnapshot;
        var target = (PublicationEditorialTargetList.SelectedItem as PublicationEditorialTargetListItem)?.Target;
        var model = ModelSelector.SelectedItem as string;
        if (_project is null || snapshot is null || target is null || string.IsNullOrWhiteSpace(model))
        {
            PublicationEditorialStatusText.Text = "Select A Snapshot, Editorial Section, And Local Model.";
            return false;
        }
        var selected = SelectedPublicationEditorialProposal;
        var latestDecision = selected is null ? null : _publicationEditorialDecisions.Where(value => value.ProposalId == selected.Id).OrderBy(value => value.CreatedAt).LastOrDefault();
        var prior = selected is not null && latestDecision?.Kind == PublicationEditorialDecisionKind.RevisionRequested && selected.TargetSectionId == target.Id ? selected : null;
        var guidance = PublicationEditorialGuidanceText.Text;
        if (prior is not null && string.IsNullOrWhiteSpace(guidance))
        {
            PublicationEditorialStatusText.Text = "Revision Guidance Is Required.";
            return false;
        }
        GeneratePublicationEditorialButton.IsEnabled = false;
        try
        {
            var client = new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model) with { ContextWindowTokens = 16384 });
            var result = await new PublicationEditorialGenerationService(client).GenerateAsync(new(snapshot, target.Id, guidance, prior,
                target.Id.StartsWith(PublicationSourcebookService.TargetPrefix, StringComparison.Ordinal) ? target : null));
            await _publications.SaveEditorialProposalAsync(result.Proposal);
            _publicationEditorialProposals.Insert(0, result.Proposal);
            RefreshPublicationEditorialView();
            PublicationEditorialProposalList.SelectedIndex = 0;
            PublicationEditorialStatusText.Text = $"Generated Editorial Revision {result.Proposal.Revision}. Review It Before Deciding.";
            return true;
        }
        catch (Exception exception)
        {
            AppLog.Error("Generate publication editorial proposal", exception);
            PublicationEditorialStatusText.Text = exception.Message;
            return false;
        }
        finally { GeneratePublicationEditorialButton.IsEnabled = true; }
    }

    internal async Task<bool> DecidePublicationEditorialAsync(PublicationEditorialDecisionKind kind)
    {
        var proposal = SelectedPublicationEditorialProposal;
        if (proposal is null) return false;
        try
        {
            var decision = PublicationEditorialProposalService.Decide(proposal, kind, PublicationEditorialGuidanceText.Text, DateTimeOffset.UtcNow);
            await _publications.SaveEditorialDecisionAsync(decision);
            _publicationEditorialDecisions.Add(decision);
            RefreshSelectedPublicationEditorialView();
            PublicationEditorialStatusText.Text = $"Recorded {kind} For Editorial Revision {proposal.Revision}.";
            if (SelectedPublicationEdition?.SourcebookChapters is not null) await SavePublicationEditionRevisionAsync(markReady: false);
            return true;
        }
        catch (Exception exception)
        {
            PublicationEditorialStatusText.Text = exception.Message;
            return false;
        }
    }

    private void PublicationEditionList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var edition = SelectedPublicationEdition;
        var snapshot = SelectedPublicationSnapshot;
        _publicationSectionPlan.Clear();
        _publicationEntityPlan.Clear();
        if (edition is not null && snapshot is not null)
        {
            PublicationEditionTitleText.Text = edition.Title;
            PublicationEditionSubtitleText.Text = edition.Subtitle ?? string.Empty;
            var descriptors = PublicationEditionService.DescribeSections(snapshot).ToDictionary(section => section.Id, StringComparer.Ordinal);
            var included = edition.IncludedSectionIds.ToHashSet(StringComparer.Ordinal);
            foreach (var id in edition.SectionOrder) if (descriptors.TryGetValue(id, out var section)) _publicationSectionPlan.Add(new PublicationSectionPlanItem(section.Id, section.Title, included.Contains(section.Id)));
            foreach (var id in edition.EntitySectionOrder) if (descriptors.TryGetValue(id, out var section)) _publicationEntityPlan.Add(new PublicationSectionPlanItem(section.Id, section.Title, true));
        }
        RefreshPublicationPlanLists();
        RefreshSourcebookPlan();
        RefreshPublicationEditorialView();
        RefreshSelectedPublicationView();
    }

    private void RefreshPublicationPlanLists()
    {
        PublicationSectionPlanList.ItemsSource = null;
        PublicationSectionPlanList.ItemsSource = _publicationSectionPlan.ToArray();
        PublicationEntityPlanList.ItemsSource = null;
        PublicationEntityPlanList.ItemsSource = _publicationEntityPlan.ToArray();
    }

    private async void CreatePublicationSnapshot_Click(object? sender, RoutedEventArgs e) => await CreatePublicationSnapshotAsync();

    internal async Task<bool> CreatePublicationSnapshotAsync()
    {
        if (_project is null)
        {
            PublicationStatusText.Text = "Load A Project Before Creating A Publication Snapshot.";
            return false;
        }
        CreatePublicationSnapshotButton.IsEnabled = false;
        try
        {
            var snapshot = await _publications.CreateAsync(_project.Id);
            _publicationSnapshots.Insert(0, snapshot);
            RefreshPublicationView();
            PublicationSnapshotList.SelectedIndex = 0;
            PublicationStatusText.Text = $"Created An Immutable Markdown Snapshot With {snapshot.IncludedEntityIds.Count} Canonical Entry/Entries. Review It Before Exporting.";
            return true;
        }
        catch (HttpRequestException exception)
        {
            AppLog.Error("Create publication snapshot", exception);
            PublicationStatusText.Text = exception.Message;
            return false;
        }
        catch (Exception exception)
        {
            AppLog.Error("Create publication snapshot", exception);
            PublicationStatusText.Text = "Could Not Create The Publication Snapshot. See The Diagnostic Log.";
            return false;
        }
        finally
        {
            CreatePublicationSnapshotButton.IsEnabled = _project is not null && _workingRuleSet is not null && _activeGameSchema is not null && _projectGameData is not null;
            ExportPublicationMarkdownButton.IsEnabled = SelectedPublicationSnapshot is not null;
            ExportPublicationManifestButton.IsEnabled = SelectedPublicationSnapshot is not null;
        }
    }

    private async void CreatePublicationEdition_Click(object? sender, RoutedEventArgs e) => await CreatePublicationEditionAsync();
    private async void SavePublicationEdition_Click(object? sender, RoutedEventArgs e) => await SavePublicationEditionRevisionAsync(markReady: false);
    private async void ReadyPublicationEdition_Click(object? sender, RoutedEventArgs e) => await SavePublicationEditionRevisionAsync(markReady: true);

    internal async Task<bool> CreatePublicationEditionAsync()
    {
        var snapshot = SelectedPublicationSnapshot;
        if (_project is null || snapshot is null)
        {
            PublicationStatusText.Text = "Select An Immutable Publication Snapshot Before Creating An Edition.";
            return false;
        }
        try
        {
            var sections = PublicationEditionService.DescribeSections(snapshot);
            var request = new PublicationEditionRevisionRequest(
                snapshot.ProjectName,
                null,
                sections.Where(section => !section.IsEntityType).Select(section => section.Id).ToArray(),
                sections.Where(section => !section.IsEntityType).Select(section => section.Id).ToArray(),
                sections.Where(section => section.IsEntityType).Select(section => section.Id).ToArray(),
                false,
                EditorialSelections: ApprovedEditorialSelections(snapshot, sections.Where(section => !section.IsEntityType).Select(section => section.Id)));
            var edition = await _publications.SaveEditionAsync(_project.Id, snapshot.Id, request);
            _publicationEditions.Insert(0, edition);
            RefreshPublicationEditionList();
            PublicationEditionList.SelectedIndex = 0;
            PublicationStatusText.Text = "Created Draft Edition Revision 1. Adjust Only Its Presentation Plan, Then Save A Draft Revision Or Mark It Ready.";
            return true;
        }
        catch (Exception exception)
        {
            AppLog.Error("Create publication edition", exception);
            PublicationStatusText.Text = exception is HttpRequestException ? exception.Message : "Could Not Create The Publication Edition. See The Diagnostic Log.";
            return false;
        }
    }

    internal async Task<bool> SavePublicationEditionRevisionAsync(bool markReady)
    {
        var snapshot = SelectedPublicationSnapshot;
        var edition = SelectedPublicationEdition;
        if (_project is null || snapshot is null || edition is null)
        {
            PublicationStatusText.Text = "Select A Publication Edition Before Saving A Revision.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(PublicationEditionTitleText.Text))
        {
            PublicationStatusText.Text = "An Edition Title Is Required.";
            return false;
        }
        try
        {
            var request = new PublicationEditionRevisionRequest(
                PublicationEditionTitleText.Text,
                PublicationEditionSubtitleText.Text,
                _publicationSectionPlan.Select(section => section.Id).ToArray(),
                _publicationSectionPlan.Where(section => section.Included).Select(section => section.Id).ToArray(),
                _publicationEntityPlan.Select(section => section.Id).ToArray(),
                markReady,
                edition.Id,
                edition.Revision,
                ApprovedEditorialSelections(snapshot, _publicationSectionPlan.Where(section => section.Included).Select(section => section.Id)),
                _sourcebookChapters);
            var saved = await _publications.SaveEditionAsync(_project.Id, snapshot.Id, request);
            _publicationEditions.Insert(0, saved);
            RefreshPublicationEditionList();
            PublicationEditionList.SelectedIndex = 0;
            PublicationStatusText.Text = markReady
                ? $"Marked Edition Revision {saved.Revision} Ready For Export."
                : $"Saved Draft Edition Revision {saved.Revision}. Review Its Deterministic Preview Before Marking It Ready.";
            return true;
        }
        catch (Exception exception)
        {
            AppLog.Error("Save publication edition", exception);
            PublicationStatusText.Text = exception is HttpRequestException ? exception.Message : "Could Not Save The Publication Edition Revision. See The Diagnostic Log.";
            return false;
        }
    }

    private void TogglePublicationSection_Click(object? sender, RoutedEventArgs e)
    {
        var index = PublicationSectionPlanList.SelectedIndex;
        if (index < 0 || index >= _publicationSectionPlan.Count) return;
        _publicationSectionPlan[index].Included = !_publicationSectionPlan[index].Included;
        RefreshPublicationPlanLists();
        PublicationSectionPlanList.SelectedIndex = index;
    }

    private IReadOnlyList<PublicationEditionEditorialSelection> ApprovedEditorialSelections(PublicationSnapshot snapshot, IEnumerable<string> includedSectionIds)
    {
        var included = includedSectionIds.ToHashSet(StringComparer.Ordinal);
        var availableTargets = PublicationEditorialProposalService.DescribeTargets(snapshot)
            .Where(target => target.Id.StartsWith("content-type:", StringComparison.Ordinal) ? included.Contains("game-content") : included.Contains(target.Id))
            .Select(target => target.Id)
            .ToHashSet(StringComparer.Ordinal);
        if (_sourcebookChapters is not null) availableTargets = PublicationSourcebookService.Targets(snapshot, _sourcebookChapters).Select(target => target.Id).ToHashSet(StringComparer.Ordinal);
        return _publicationEditorialProposals
            .Where(proposal => proposal.SnapshotId == snapshot.Id && availableTargets.Contains(proposal.TargetSectionId))
            .Select(proposal => new
            {
                Proposal = proposal,
                Decision = _publicationEditorialDecisions.Where(decision => decision.ProposalId == proposal.Id && decision.ProposalRevision == proposal.Revision).OrderBy(decision => decision.CreatedAt).LastOrDefault()
            })
            .Where(item => item.Decision?.Kind == PublicationEditorialDecisionKind.Approved)
            .GroupBy(item => item.Proposal.TargetSectionId, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(item => item.Proposal.Revision).ThenByDescending(item => item.Proposal.CreatedAt).First())
            .Select(item => new PublicationEditionEditorialSelection(item.Proposal.TargetSectionId, item.Proposal.Id, item.Proposal.Revision, item.Decision!.Id, item.Proposal.SourceUnitIds.ToArray()))
            .ToArray();
    }

    private void MovePublicationSectionUp_Click(object? sender, RoutedEventArgs e) => MovePublicationPlanItem(_publicationSectionPlan, PublicationSectionPlanList, -1);
    private void MovePublicationSectionDown_Click(object? sender, RoutedEventArgs e) => MovePublicationPlanItem(_publicationSectionPlan, PublicationSectionPlanList, 1);
    private void MovePublicationEntityUp_Click(object? sender, RoutedEventArgs e) => MovePublicationPlanItem(_publicationEntityPlan, PublicationEntityPlanList, -1);
    private void MovePublicationEntityDown_Click(object? sender, RoutedEventArgs e) => MovePublicationPlanItem(_publicationEntityPlan, PublicationEntityPlanList, 1);

    private void MovePublicationPlanItem(List<PublicationSectionPlanItem> items, ListBox list, int offset)
    {
        var index = list.SelectedIndex;
        var target = index + offset;
        if (index < 0 || target < 0 || target >= items.Count) return;
        (items[index], items[target]) = (items[target], items[index]);
        RefreshPublicationPlanLists();
        list.SelectedIndex = target;
    }

    private async void ExportPublicationMarkdown_Click(object? sender, RoutedEventArgs e) => await ExportPublicationAsync(manifest: false);
    private async void ExportPublicationManifest_Click(object? sender, RoutedEventArgs e) => await ExportPublicationAsync(manifest: true);

    private async Task ExportPublicationAsync(bool manifest)
    {
        var snapshot = SelectedPublicationSnapshot;
        if (snapshot is null) return;
        try
        {
            var extension = manifest ? ".manifest.json" : ".md";
            var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = manifest ? "Export Publication Provenance" : "Export Human-Readable Publication",
                SuggestedFileName = $"{snapshot.ProjectName}-{snapshot.CreatedAt:yyyyMMdd-HHmmss}{extension}",
                FileTypeChoices = [new FilePickerFileType(manifest ? "WorldSeed Manifest" : "Markdown") { Patterns = manifest ? ["*.json"] : ["*.md"] }]
            });
            if (target is null) return;
            await using var stream = await target.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(manifest ? snapshot.ManifestJson : snapshot.Markdown);
            PublicationStatusText.Text = manifest ? "Exported The Publication Provenance Manifest." : "Exported The Human-Readable Markdown Publication.";
        }
        catch (Exception exception)
        {
            AppLog.Error("Export publication", exception);
            PublicationStatusText.Text = "Could Not Export The Publication Snapshot. See The Diagnostic Log.";
        }
    }

    private async void ExportPublicationEditionMarkdown_Click(object? sender, RoutedEventArgs e) => await ExportPublicationEditionAsync(manifest: false);
    private async void ExportPublicationEditionManifest_Click(object? sender, RoutedEventArgs e) => await ExportPublicationEditionAsync(manifest: true);

    private async Task ExportPublicationEditionAsync(bool manifest)
    {
        var edition = SelectedPublicationEdition;
        if (edition is null || (!manifest && edition.State != PublicationEditionState.Ready)) return;
        try
        {
            var extension = manifest ? ".edition-manifest.json" : ".md";
            var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = manifest ? "Export Publication Edition Provenance" : "Export Ready Publication Edition",
                SuggestedFileName = $"{edition.Title}-r{edition.Revision}{extension}",
                FileTypeChoices = [new FilePickerFileType(manifest ? "WorldSeed Edition Manifest" : "Markdown") { Patterns = manifest ? ["*.json"] : ["*.md"] }]
            });
            if (target is null) return;
            await using var stream = await target.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(manifest ? edition.ManifestJson : edition.Markdown);
            PublicationStatusText.Text = manifest ? "Exported The Edition Provenance Manifest." : "Exported The Ready Publication Edition.";
        }
        catch (Exception exception)
        {
            AppLog.Error("Export publication edition", exception);
            PublicationStatusText.Text = "Could Not Export The Publication Edition. See The Diagnostic Log.";
        }
    }

    internal void RestorePublicationWorkspace(DesignProject project, IEnumerable<PublicationSnapshot> snapshots, IEnumerable<PublicationEdition>? editions = null, IEnumerable<PublicationEditorialProposal>? editorialProposals = null, IEnumerable<PublicationEditorialDecision>? editorialDecisions = null)
    {
        _project = project;
        _publicationSnapshots.Clear();
        _publicationSnapshots.AddRange(snapshots);
        _publicationEditions.Clear();
        _publicationEditions.AddRange(editions ?? []);
        _publicationEditorialProposals.Clear();
        _publicationEditorialProposals.AddRange(editorialProposals ?? []);
        _publicationEditorialDecisions.Clear();
        _publicationEditorialDecisions.AddRange(editorialDecisions ?? []);
        RefreshPublicationView();
    }

    private void RefreshContentProposalView()
    {
        var selectedProposalId = SelectedContentProposal?.Id;
        var selectedTypeId = ContentProposalEntityTypeList.SelectedIndex is var typeIndex && typeIndex >= 0 && typeIndex < _gameDataEntityTypes.Count
            ? _gameDataEntityTypes[typeIndex].Id : null;
        var expansionTypeId = ContentExpansionStageTypeList.SelectedIndex is var expansionTypeIndex && expansionTypeIndex >= 0 && expansionTypeIndex < _gameDataEntityTypes.Count
            ? _gameDataEntityTypes[expansionTypeIndex].Id : null;
        var visibleProposals = CurrentContentProposalTips().ToArray();

        ContentProposalEntityTypeList.ItemsSource = _gameDataEntityTypes.ToArray();
        ContentProposalEntityTypeList.SelectedIndex = selectedTypeId is null ? -1 : _gameDataEntityTypes.FindIndex(item => item.Id == selectedTypeId);
        ContentExpansionStageTypeList.ItemsSource = _gameDataEntityTypes.ToArray();
        ContentExpansionStageTypeList.SelectedIndex = expansionTypeId is null
            ? (_gameDataEntityTypes.Count == 0 ? -1 : 0)
            : _gameDataEntityTypes.FindIndex(item => item.Id == expansionTypeId);
        var evaluationTypeId = EvaluationEntityTypeList.SelectedIndex is var evaluationIndex && evaluationIndex >= 0 && evaluationIndex < _gameDataEntityTypes.Count
            ? _gameDataEntityTypes[evaluationIndex].Id : null;
        EvaluationEntityTypeList.ItemsSource = _gameDataEntityTypes.ToArray();
        EvaluationEntityTypeList.SelectedIndex = evaluationTypeId is null
            ? (_gameDataEntityTypes.Count == 0 ? -1 : 0)
            : _gameDataEntityTypes.FindIndex(item => item.Id == evaluationTypeId);
        ContentProposalList.ItemsSource = visibleProposals.Select(item => new ContentProposalListItem(item, ProposalState(item))).ToArray();
        ContentProposalList.SelectedIndex = selectedProposalId is null ? -1 : Array.FindIndex(visibleProposals, item => item.Id == selectedProposalId);

        RefreshSelectedContentProposalView();
        RefreshContentExpansionReadiness();
    }

    private void RefreshSelectedContentProposalView()
    {
        var ready = _project is not null && _activeGameSchema is not null && _workingRuleSet is { Rules.Count: > 0 } && _gameDataEntityTypes.Count > 0;
        ContentReviewSchemaText.Text = !ready
            ? "Activate a schema that contains a content type and load a Working Rule Set before creating a proposal."
            : $"{_activeGameSchema!.Name}, schema revision {_activeGameSchema.Revision}; Working Rule Set revision {_workingRuleSet!.Revision}.";
        GenerateContentProposalButton.IsEnabled = ready && !_contentExpansionRunning;
        SuggestContentProposalButton.IsEnabled = ready && !_contentExpansionRunning;
        StartNewContentProposalButton.IsEnabled = ready && !_contentExpansionRunning;
        StartContentExpansionButton.IsEnabled = ready && !_contentExpansionRunning;
        StopContentExpansionButton.IsEnabled = _contentExpansionRunning;
        ContentExpansionCountList.IsEnabled = !_contentExpansionRunning;
        ContentProposalEntityTypeList.IsEnabled = !_contentExpansionRunning;
        ContentProposalRequestText.IsEnabled = !_contentExpansionRunning;
        ModelSelector.IsEnabled = !_contentExpansionRunning;
        ProjectSelector.IsEnabled = !_contentExpansionRunning && _projectSummaries.Count > 0;
        NewProjectButton.IsEnabled = !_contentExpansionRunning;
        DeleteProjectButton.IsEnabled = !_contentExpansionRunning && _project is not null;
        SaveContentBalanceProfileButton.IsEnabled = ready && ContentProposalEntityTypeList.SelectedIndex >= 0;

        var selected = SelectedContentProposal;
        var revisionBase = PendingRevisionBaseProposal();
        var usesCurrentSchema = selected is not null && _activeGameSchema is not null && string.Equals(selected.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) && selected.ActiveGameSchemaRevision == _activeGameSchema.Revision;
        var selectedTypeStillExists = selected is not null && _gameDataEntityTypes.Any(item => item.Id == selected.EntityTypeId);
        GenerateContentProposalButton.Content = revisionBase is null ? "Generate Proposal" : "Generate Requested Revision";
        var canDecide = selected is not null;
        SaveContentProposalRevisionButton.IsEnabled = canDecide && ready;
        ApproveContentProposalButton.IsEnabled = canDecide;
        RejectContentProposalButton.IsEnabled = canDecide;
        RequestContentProposalRevisionButton.IsEnabled = canDecide;
        ExportContentProposalButton.IsEnabled = selected is not null && LatestContentProposalDecision(selected)?.Kind == ContentProposalDecisionKind.Approved && _activeGameSchema is not null;
        ReevaluateContentProposalButton.IsVisible = selected is not null && !usesCurrentSchema;
        ReevaluateContentProposalButton.IsEnabled = ready && selectedTypeStillExists;
        RefreshContentApplicationControl(selected, ready, usesCurrentSchema);
        if (selected is null)
        {
            ContentProposalEditor.Text = "Generated Candidates Appear Here.";
            ContentMechanicalValidationText.Text = "Select A Proposal To Validate It Against The Active Schema.";
            ContentBalanceEvaluationText.Text = "Select A Proposal To Evaluate Its Game-Specific Balance Profile.";
            ContentSchemaGapText.Text = "Select A Proposal To Review Whether The Active Schema Covers Its Request.";
            ContentGenerationContextText.Text = "No Generation Context Is Selected.";
            OpenSchemaForContentGapButton.IsVisible = false;
            ReevaluateContentProposalButton.IsVisible = false;
            ContentProposalDecisionHistoryText.Text = "No proposal is selected.";
            ContentDecisionGuidanceText.Text = "Enter An Optional Decision Note. Revision Guidance Will Be Moved To Designer Request For Regeneration.";
            if (ready) ContentProposalStatusText.Text = "Choose a content type and describe the proposal you want the local model to create.";
            return;
        }

        ContentProposalEditor.Text = PrettyJson(selected.Candidate.ToJsonString());
        ContentSchemaGapText.Text = FormatContentSchemaGaps(selected.SchemaGaps);
        ContentGenerationContextText.Text = FormatContentGenerationContext(selected) +
            "\n\nRelated Canonical IDs\n" + string.Join(", ", selected.GenerationContext?.RelatedEntityIds ?? []) +
            "\n\nProposed Relationships (Included In This Review)\n" + PrettyJson(System.Text.Json.JsonSerializer.Serialize(selected.ProposedRelationships ?? []));
        OpenSchemaForContentGapButton.IsVisible = selected.SchemaGaps is { Count: > 0 };
        ContentProposalDecisionHistoryText.Text = FormatContentProposalHistory(selected);
        RefreshContentEvaluationView(selected);
        ContentDecisionGuidanceText.Text = revisionBase is not null
            ? "Revision Requested. Review Or Edit Designer Request, Then Choose Generate Requested Revision."
            : "Enter An Optional Decision Note. Request Revision Copies Your Guidance, The Candidate, And Validation Findings Into Designer Request.";
        ContentProposalStatusText.Text = DescribeContentProposalStatus(selected);
    }

    private ContentProposal? SelectedContentProposal => (ContentProposalList.SelectedItem as ContentProposalListItem)?.Proposal;

    private void RefreshContentApplicationControl(ContentProposal? proposal, bool ready, bool usesCurrentSchema)
    {
        if (proposal is null)
        {
            ApplyApprovedContentButton.Content = "Apply Approved To Game Data";
            ApplyApprovedContentButton.IsEnabled = false;
            return;
        }
        var application = ContentApplicationFor(proposal);
        if (application is { Status: ContentApplicationStatus.Applied })
        {
            ApplyApprovedContentButton.Content = "Applied To Game Data";
            ApplyApprovedContentButton.IsEnabled = false;
            return;
        }
        ApplyApprovedContentButton.Content = string.Equals(_pendingContentApplicationProposalId, proposal.Id, StringComparison.Ordinal)
            ? "Confirm Apply With Warnings"
            : application is { Status: ContentApplicationStatus.Pending } ? "Resume Apply To Game Data" : "Apply Approved To Game Data";
        ApplyApprovedContentButton.IsEnabled = ready && usesCurrentSchema && LatestContentProposalDecision(proposal)?.Kind == ContentProposalDecisionKind.Approved;
    }

    private ContentApplication? ContentApplicationFor(ContentProposal proposal) =>
        _contentApplications.FirstOrDefault(application => application.ProposalId == proposal.Id && application.ProposalVersion == proposal.Version);

    private IEnumerable<ContentProposal> CurrentContentProposalTips()
    {
        var replacedIds = _contentProposalItems.Where(item => !string.IsNullOrWhiteSpace(item.ReplacesProposalId)).Select(item => item.ReplacesProposalId!).ToHashSet(StringComparer.Ordinal);
        return _contentProposalItems.Where(item => !replacedIds.Contains(item.Id)).OrderByDescending(item => item.CreatedAt);
    }

    private void SelectContentProposal(string proposalId)
    {
        var items = (ContentProposalList.ItemsSource as IEnumerable<ContentProposalListItem>)?.ToArray() ?? [];
        ContentProposalList.SelectedIndex = Array.FindIndex(items, item => string.Equals(item.Proposal.Id, proposalId, StringComparison.Ordinal));
    }

    private void ContentProposalEntityTypeList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var index = ContentProposalEntityTypeList.SelectedIndex;
        if (index >= 0 && index < _gameDataEntityTypes.Count && _activeGameSchema is not null)
        {
            var profile = _contentBalanceProfiles.FirstOrDefault(item => item.ActiveGameSchemaId == _activeGameSchema.Id && item.ActiveGameSchemaRevision == _activeGameSchema.Revision && item.Profile.EntityTypeId == _gameDataEntityTypes[index].Id);
            ContentBalanceProfileEditor.Text = profile is null ? string.Empty : PrettyJson(JsonSerializer.Serialize(profile.Profile));
            ContentBalanceProfileStatusText.Text = profile is null
                ? $"No Balance Profile Is Saved For {_gameDataEntityTypes[index].Name} At Schema Revision {_activeGameSchema.Revision}. Mechanical Validation Will Still Run; Add This Game's Reference Values Below To Evaluate Balance."
                : $"Using Profile {profile.Profile.Id}, Revision {profile.Revision}, For Schema Revision {profile.ActiveGameSchemaRevision}.";
        }
        else ContentBalanceProfileStatusText.Text = "Select A Content Type To Inspect Its Balance Profile.";
        RefreshContentProposalControls();
    }
    private void ContentProposalList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!string.Equals(_pendingContentApplicationProposalId, SelectedContentProposal?.Id, StringComparison.Ordinal))
            _pendingContentApplicationProposalId = null;
        RefreshSelectedContentProposalView();
    }
    private void ContentProposalRequestText_TextChanged(object? sender, TextChangedEventArgs e) => RefreshContentProposalControls();
    private void ModelSelector_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        RefreshContentProposalControls();
        RefreshPublicationEditorialView();
    }

    private void RefreshContentProposalControls()
    {
        var ready = _project is not null && _activeGameSchema is not null && _workingRuleSet is { Rules.Count: > 0 } && _gameDataEntityTypes.Count > 0;
        GenerateContentProposalButton.IsEnabled = ready && !_contentExpansionRunning;
        SuggestContentProposalButton.IsEnabled = ready && !_contentExpansionRunning;
        StartNewContentProposalButton.IsEnabled = ready && !_contentExpansionRunning;
        StartContentExpansionButton.IsEnabled = ready && !_contentExpansionRunning;
        StopContentExpansionButton.IsEnabled = _contentExpansionRunning;
        ContentExpansionCountList.IsEnabled = !_contentExpansionRunning;
        ContentProposalEntityTypeList.IsEnabled = !_contentExpansionRunning;
        ContentProposalRequestText.IsEnabled = !_contentExpansionRunning;
        ModelSelector.IsEnabled = !_contentExpansionRunning;
        ProjectSelector.IsEnabled = !_contentExpansionRunning && _projectSummaries.Count > 0;
        NewProjectButton.IsEnabled = !_contentExpansionRunning;
        DeleteProjectButton.IsEnabled = !_contentExpansionRunning && _project is not null;
        SaveContentBalanceProfileButton.IsEnabled = ready && ContentProposalEntityTypeList.SelectedIndex >= 0;
    }

    private void StartNewContentProposal_Click(object? sender, RoutedEventArgs e)
    {
        ContentProposalList.SelectedIndex = -1;
        ContentProposalRequestText.Text = string.Empty;
        ContentProposalDecisionNoteText.Text = string.Empty;
        RefreshSelectedContentProposalView();
        ContentProposalStatusText.Text = "Started A New Independent Proposal. Choose A Content Type And Enter A Designer Request.";
    }

    private async void GenerateContentProposal_Click(object? sender, RoutedEventArgs e) => await GenerateContentProposalAsync();

    private async void SuggestContentProposal_Click(object? sender, RoutedEventArgs e) => await SuggestContentProposalAsync();

    private async void StartContentExpansion_Click(object? sender, RoutedEventArgs e) => await GenerateContentExpansionAsync();

    private void StopContentExpansion_Click(object? sender, RoutedEventArgs e) => RequestContentExpansionStop();

    internal void RequestContentExpansionStop()
    {
        if (!_contentExpansionRunning) return;
        _stopContentExpansionRequested = true;
        ContentExpansionStatusText.Text = "The Queue Will Stop After The Current Model Request Finishes.";
    }

    internal Task<bool> GenerateContentProposalAsync() => GenerateContentProposalCoreAsync();

    internal Task<bool> SuggestContentProposalAsync()
    {
        var typeIndex = ContentProposalEntityTypeList.SelectedIndex;
        if (typeIndex < 0 || typeIndex >= _gameDataEntityTypes.Count)
        {
            ContentProposalStatusText.Text = "Select a content type first.";
            return Task.FromResult(false);
        }
        var selectedType = _gameDataEntityTypes[typeIndex];
        var request = $"Propose one original {selectedType.Name} that expands this project's canonical content while following the active schema and Working Rules. Use the supplied canonical entries and designer decisions as context, but do not copy an existing entry.";
        ContentProposalList.SelectedIndex = -1;
        ContentProposalDecisionNoteText.Text = string.Empty;
        return GenerateContentProposalCoreAsync(forcedInstruction: request, persistedDesignerRequest: request, usePendingRevision: false);
    }

    private EvaluationAssistanceProposal? SelectedEvaluationProposal => (EvaluationProposalList.SelectedItem as EvaluationProposalListItem)?.Proposal;

    private EvaluationProposalDecision? LatestEvaluationDecision(EvaluationAssistanceProposal proposal) =>
        _evaluationDecisions.Where(item => item.ProposalId == proposal.Id && item.ProposalVersion == proposal.Version).OrderBy(item => item.CreatedAt).LastOrDefault();

    private void RefreshEvaluationAssistanceView(string? selectedId = null)
    {
        selectedId ??= SelectedEvaluationProposal?.Id;
        var replaced = _evaluationProposals.Where(item => item.ReplacesProposalId is not null).Select(item => item.ReplacesProposalId!).ToHashSet(StringComparer.Ordinal);
        var current = _evaluationProposals.Where(item => !replaced.Contains(item.Id)).OrderByDescending(item => item.CreatedAt).ToArray();
        EvaluationProposalList.ItemsSource = current.Select(item => new EvaluationProposalListItem(item, LatestEvaluationDecision(item)?.Kind)).ToArray();
        EvaluationProposalList.SelectedIndex = selectedId is null ? -1 : Array.FindIndex(current, item => item.Id == selectedId);
        RefreshSelectedEvaluationProposalView();
    }

    private void RefreshSelectedEvaluationProposalView()
    {
        var proposal = SelectedEvaluationProposal;
        var ready = _project is not null && _activeGameSchema is not null && _workingRuleSet is { Rules.Count: > 0 } && _gameDataEntityTypes.Count > 0;
        GenerateEvaluationProposalButton.IsEnabled = ready;
        if (proposal is null)
        {
            EvaluationProposalHeadingText.Text = "Select An Evaluation Proposal.";
            EvaluationProposalDetailText.Text = "Generated Candidate Details Appear Here.";
            ApproveEvaluationProposalButton.IsEnabled = false;
            RejectEvaluationProposalButton.IsEnabled = false;
            ReviseEvaluationProposalButton.IsEnabled = false;
            UseApprovedEvaluationProposalButton.IsEnabled = false;
            return;
        }
        var decision = LatestEvaluationDecision(proposal);
        EvaluationProposalHeadingText.Text = $"{proposal.Summary} — {proposal.Kind}";
        EvaluationProposalDetailText.Text = $"Sources: {string.Join(", ", proposal.SourceWorkingRuleIds)}\nSchema Revision: {proposal.ActiveGameSchemaRevision}; Working Rules Revision: {proposal.WorkingRuleSetRevision}\nDecision: {decision?.Kind.ToString() ?? "Awaiting Review"}\n\n{PrettyJson(proposal.CandidateJson)}";
        ApproveEvaluationProposalButton.IsEnabled = true;
        RejectEvaluationProposalButton.IsEnabled = true;
        ReviseEvaluationProposalButton.IsEnabled = true;
        var currentSchema = _activeGameSchema is not null && proposal.ActiveGameSchemaId == _activeGameSchema.Id && proposal.ActiveGameSchemaRevision == _activeGameSchema.Revision;
        UseApprovedEvaluationProposalButton.Content = proposal.Kind == EvaluationProposalKind.MechanicalValidation ? "Open Approved Draft In Schema" : "Apply Approved Balance Profile";
        UseApprovedEvaluationProposalButton.IsEnabled = currentSchema && decision?.Kind == EvaluationProposalDecisionKind.Approved;
    }

    private void EvaluationProposalList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshSelectedEvaluationProposalView();
    private async void RefreshEvaluationProposals_Click(object? sender, RoutedEventArgs e) { if (_project is not null) await LoadEvaluationAssistanceAsync(_project.Id); }
    private async void GenerateEvaluationProposal_Click(object? sender, RoutedEventArgs e) => await GenerateEvaluationProposalAsync();

    internal async Task<bool> GenerateEvaluationProposalAsync()
    {
        if (_project is null || _activeGameSchema is null || _workingRuleSet is null) return false;
        if (ModelSelector.SelectedItem is not string model) { EvaluationAssistanceStatusText.Text = "Select A Local Model In Sources First."; return false; }
        var typeIndex = EvaluationEntityTypeList.SelectedIndex;
        if (typeIndex < 0 || typeIndex >= _gameDataEntityTypes.Count) { EvaluationAssistanceStatusText.Text = "Select A Content Type."; return false; }
        var goal = EvaluationGoalText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(goal)) { EvaluationAssistanceStatusText.Text = "Describe The Evaluation Coverage To Propose."; return false; }
        var kind = EvaluationKindList.SelectedIndex == 1 ? EvaluationProposalKind.AdvisoryBalanceProfile : EvaluationProposalKind.MechanicalValidation;
        var type = _gameDataEntityTypes[typeIndex];
        var selected = SelectedEvaluationProposal;
        var priorDecision = selected is null ? null : LatestEvaluationDecision(selected);
        var replaces = selected is not null && selected.EntityTypeId == type.Id && selected.Kind == kind && priorDecision?.Kind == EvaluationProposalDecisionKind.RevisionRequested
            ? selected : null;
        if (replaces is not null) goal += $"\n\nDesigner Revision Guidance: {priorDecision!.Note}";
        GenerateEvaluationProposalButton.IsEnabled = false;
        EvaluationAssistanceStatusText.Text = "Generating A Reviewable Evaluation Proposal. Nothing Will Be Applied Automatically.";
        var capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
        try
        {
            var schema = ParseJsonObject(_activeGameSchema.SchemaJson, "The active schema is not valid JSON.");
            var result = await new EvaluationAssistanceGenerationService(capture).GenerateAsync(new EvaluationAssistanceGenerationRequest(_project.Id, type.Id, kind, schema, _workingRuleSet.Rules, goal));
            var proposal = EvaluationAssistanceService.Create(_project.Id, type.Id, kind, result.Summary, result.Candidate, result.SourceWorkingRuleIds, _activeGameSchema, _workingRuleSet, DateTimeOffset.UtcNow, replaces);
            await _evaluationAssistanceClient.SaveProposalAsync(proposal);
            _evaluationProposals.Insert(0, proposal);
            RefreshEvaluationAssistanceView(proposal.Id);
            EvaluationAssistanceStatusText.Text = "Saved The Evaluation Proposal For Designer Review. It Has Not Changed The Schema Or Balance Profile.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Generate evaluation proposal", ex);
            EvaluationAssistanceStatusText.Text = ex is EvaluationAssistanceFormatException or ArgumentException ? $"Format Detail: {ex.Message}\n\nRaw Model Output:\n{Preview(capture.Last?.Content)}" : "Could Not Generate The Evaluation Proposal. See The Diagnostic Log.";
            return false;
        }
        finally { GenerateEvaluationProposalButton.IsEnabled = true; }
    }

    private async void ApproveEvaluationProposal_Click(object? sender, RoutedEventArgs e) => await DecideEvaluationProposalAsync(EvaluationProposalDecisionKind.Approved);
    private async void RejectEvaluationProposal_Click(object? sender, RoutedEventArgs e) => await DecideEvaluationProposalAsync(EvaluationProposalDecisionKind.Rejected);
    private async void ReviseEvaluationProposal_Click(object? sender, RoutedEventArgs e) => await DecideEvaluationProposalAsync(EvaluationProposalDecisionKind.RevisionRequested);

    private async Task<bool> DecideEvaluationProposalAsync(EvaluationProposalDecisionKind kind)
    {
        var proposal = SelectedEvaluationProposal;
        if (_project is null || proposal is null) return false;
        try
        {
            var decision = await _evaluationAssistanceClient.DecideAsync(_project.Id, proposal.Id, new EvaluationProposalDecisionRequest(kind, EvaluationDecisionNoteText.Text));
            _evaluationDecisions.Add(decision);
            EvaluationDecisionNoteText.Text = string.Empty;
            RefreshEvaluationAssistanceView(proposal.Id);
            EvaluationAssistanceStatusText.Text = $"Recorded {kind}. No Evaluation Setting Was Changed.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Decide evaluation proposal", ex);
            EvaluationAssistanceStatusText.Text = ex is HttpRequestException ? ex.Message : "Could Not Save The Evaluation Decision.";
            return false;
        }
    }

    private async void UseApprovedEvaluationProposal_Click(object? sender, RoutedEventArgs e)
    {
        var proposal = SelectedEvaluationProposal;
        var approval = proposal is null ? null : LatestEvaluationDecision(proposal);
        if (_project is null || _activeGameSchema is null || proposal is null || approval is null) return;
        try
        {
            if (proposal.Kind == EvaluationProposalKind.MechanicalValidation)
            {
                var draft = EvaluationAssistanceService.BuildApprovedSchemaChangeDraft(proposal, approval);
                SchemaChangeTitleText.Text = draft.Title;
                SchemaChangeRuleText.Text = draft.RuleText;
                WorkspaceTabs.SelectedItem = SchemaTab;
                EvaluationAssistanceStatusText.Text = "Opened The Approved Mechanical Draft In Schema. The Existing Schema Review And Activation Steps Still Apply.";
                return;
            }
            var existing = _contentBalanceProfiles.FirstOrDefault(item => item.ActiveGameSchemaId == _activeGameSchema.Id && item.ActiveGameSchemaRevision == _activeGameSchema.Revision && item.Profile.EntityTypeId == proposal.EntityTypeId);
            var saved = EvaluationAssistanceService.BuildApprovedBalanceProfile(proposal, approval, DateTimeOffset.UtcNow, existing);
            await _contentProposals.SaveBalanceProfileAsync(saved);
            _contentBalanceProfiles.RemoveAll(item => item.Id == existing?.Id);
            _contentBalanceProfiles.Insert(0, saved);
            RefreshContentProposalView();
            EvaluationAssistanceStatusText.Text = $"Applied Approved Balance Profile Revision {saved.Revision}.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Use approved evaluation proposal", ex);
            EvaluationAssistanceStatusText.Text = ex is ArgumentException or InvalidOperationException ? ex.Message : "Could Not Use The Approved Evaluation Proposal.";
        }
    }

    private void AddContentExpansionStage_Click(object? sender, RoutedEventArgs e)
    {
        var typeIndex = ContentExpansionStageTypeList.SelectedIndex;
        if (typeIndex < 0 || typeIndex >= _gameDataEntityTypes.Count)
        {
            ContentExpansionRunStatusText.Text = "Select A Content Type For The New Stage.";
            return;
        }
        if (!int.TryParse(ContentExpansionStageQuantityText.Text, out var quantity) || quantity is < 1 or > 20)
        {
            ContentExpansionRunStatusText.Text = "Stage Quantity Must Be Between 1 And 20.";
            return;
        }
        var instruction = ContentExpansionStageInstructionText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(instruction))
        {
            ContentExpansionRunStatusText.Text = "Describe What This Stage Should Add.";
            return;
        }
        var type = _gameDataEntityTypes[typeIndex];
        var id = $"stage-{_plannedContentExpansionStages.Count + 1}-{type.Id}";
        var dependencies = ContentExpansionDependsOnEarlierCheck.IsChecked == true
            ? _plannedContentExpansionStages.Select(stage => stage.Id).ToArray()
            : [];
        _plannedContentExpansionStages.Add(new ContentExpansionStage(id, type.Id, quantity, instruction, dependencies));
        PlannedContentExpansionStageList.ItemsSource = _plannedContentExpansionStages.Select(stage => new ContentExpansionStageListItem(stage, _gameDataEntityTypes.FirstOrDefault(item => item.Id == stage.EntityTypeId)?.Name ?? stage.EntityTypeId)).ToArray();
        ContentExpansionStageInstructionText.Text = string.Empty;
        ContentExpansionStageQuantityText.Text = "1";
        ContentExpansionRunStatusText.Text = $"Added {type.Name}. Save The Run When The Stage Order Is Ready.";
    }

    private void ClearContentExpansionPlan_Click(object? sender, RoutedEventArgs e)
    {
        _plannedContentExpansionStages.Clear();
        PlannedContentExpansionStageList.ItemsSource = Array.Empty<ContentExpansionStageListItem>();
        ContentExpansionRunStatusText.Text = "Cleared The Unsaved Expansion Plan.";
    }

    private async void SaveContentExpansionRun_Click(object? sender, RoutedEventArgs e) => await SaveContentExpansionRunAsync();

    internal async Task<bool> SaveContentExpansionRunAsync()
    {
        if (_project is null) return false;
        if (_plannedContentExpansionStages.Count == 0)
        {
            ContentExpansionRunStatusText.Text = "Add At Least One Stage Before Saving The Run.";
            return false;
        }
        if (ContentExpansionRunService.ContextIssue(_activeGameSchema, _workingRuleSet?.Id, _workingRuleSet?.Revision) is { } contextIssue)
        {
            ContentExpansionRunStatusText.Text = contextIssue;
            RefreshContentExpansionReadiness();
            return false;
        }
        try
        {
            var saved = await _contentExpansionRunsClient.CreateAsync(_project.Id, new ContentExpansionRunCreationRequest(ContentExpansionRunNameText.Text ?? string.Empty, _plannedContentExpansionStages.ToArray()));
            _plannedContentExpansionStages.Clear();
            PlannedContentExpansionStageList.ItemsSource = Array.Empty<ContentExpansionStageListItem>();
            await LoadContentExpansionRunsAsync(_project.Id);
            SavedContentExpansionRunList.SelectedIndex = _contentExpansionRuns.FindIndex(item => item.Run.Id == saved.Id);
            ContentExpansionRunStatusText.Text = "Saved The Expansion Run. Generate Its Next Ready Stage When You Are Ready To Use The Local Model.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Save content expansion run", ex);
            if (ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Conflict })
            {
                await RefreshExpansionContextAsync();
                if (ContentExpansionRunService.ContextIssue(_activeGameSchema, _workingRuleSet?.Id, _workingRuleSet?.Revision) is { } issue)
                {
                    ContentExpansionRunStatusText.Text = issue;
                    return false;
                }
            }
            ContentExpansionRunStatusText.Text = ex is HttpRequestException ? ex.Message : "Could Not Save The Expansion Run. See The Diagnostic Log.";
            return false;
        }
    }

    private async void RefreshContentExpansionRuns_Click(object? sender, RoutedEventArgs e)
    {
        if (_project is not null) await LoadContentExpansionRunsAsync(_project.Id);
    }

    private async void RefreshExpansionContext_Click(object? sender, RoutedEventArgs e) => await RefreshExpansionContextAsync();

    internal async Task<bool> RefreshExpansionContextAsync()
    {
        if (_project is null || _contentExpansionRunning) return false;
        var projectId = _project.Id;
        try
        {
            var schema = await _gameDataWorkspace.LoadActiveSchemaAsync(projectId);
            var rules = await WorkingRuleStore().LoadAsync(projectId);
            var data = schema is null ? null : await _gameDataWorkspace.LoadGameDataAsync(projectId);
            if (_project?.Id != projectId) return false;
            _activeGameSchema = schema;
            _workingRuleSet = rules;
            _projectGameData = data;
            RefreshWorkingRulesView();
            RefreshGameDataView();
            RefreshSavedContentExpansionRunView();
            ContentExpansionRunStatusText.Text = ContentExpansionRunService.ContextIssue(schema, rules?.Id, rules?.Revision, SelectedContentExpansionRun?.Run)
                ?? "Schema Status Refreshed. Your Unsaved Stages Are Kept; You Can Save A New Run.";
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Refresh expansion schema status", ex);
            ContentExpansionRunStatusText.Text = "Could Not Refresh Schema Status. Your Unsaved Stages Are Kept. See The Diagnostic Log.";
            return false;
        }
    }

    private void RefreshContentExpansionReadiness()
    {
        var issue = ContentExpansionRunService.ContextIssue(_activeGameSchema, _workingRuleSet?.Id, _workingRuleSet?.Revision);
        ContentExpansionContextText.Text = issue ?? $"Ready: Schema Revision {_activeGameSchema!.Revision}, Working Rules Revision {_workingRuleSet!.Revision}.";
        OpenSchemaForExpansionButton.IsVisible = issue is not null && _project is not null;
        SaveContentExpansionRunButton.IsEnabled = _project is not null && issue is null && !_contentExpansionRunning;
        RefreshExpansionContextButton.IsEnabled = _project is not null && !_contentExpansionRunning;
        var workspace = SelectedContentExpansionRun;
        GenerateNextExpansionStageButton.IsEnabled = workspace?.Progress.NextStageId is not null && !_contentExpansionRunning
            && ContentExpansionRunService.ContextIssue(_activeGameSchema, _workingRuleSet?.Id, _workingRuleSet?.Revision, workspace.Run) is null;
    }

    private void SavedContentExpansionRunList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshSavedContentExpansionRunView();

    private ContentExpansionRunWorkspaceItem? SelectedContentExpansionRun => (SavedContentExpansionRunList.SelectedItem as ContentExpansionRunListItem)?.Workspace;

    private void RefreshSavedContentExpansionRunView()
    {
        var workspace = SelectedContentExpansionRun;
        RefreshContentExpansionReadiness();
        var contextIssue = ContentExpansionRunService.ContextIssue(_activeGameSchema, _workingRuleSet?.Id, _workingRuleSet?.Revision, workspace?.Run);
        GenerateNextExpansionStageButton.IsEnabled = workspace?.Progress.NextStageId is not null && contextIssue is null && !_contentExpansionRunning;
        if (workspace is null)
        {
            ContentExpansionRunDetailText.Text = "Select A Saved Expansion Run To Review Its Stages And Progress.";
            ContentExpansionRunStatusText.Text = "No Multi-Type Expansion Run Is Selected.";
            return;
        }
        ContentExpansionRunDetailText.Text = string.Join("\n\n", workspace.Progress.Stages.Select(progress =>
        {
            var stage = workspace.Run.Stages.Single(item => item.Id == progress.StageId);
            var typeName = _gameDataEntityTypes.FirstOrDefault(item => item.Id == stage.EntityTypeId)?.Name ?? stage.EntityTypeId;
            var dependencyText = stage.DependsOnStageIds.Count == 0 ? "None" : string.Join(", ", stage.DependsOnStageIds);
            return $"{typeName} — {ExpansionStageLabel(progress.State)}\nGenerated: {progress.GeneratedCount}/{progress.Quantity}; Applied: {progress.AppliedCount}/{progress.Quantity}; Rejected: {progress.RejectedCount}\nDependencies: {dependencyText}\nInstruction: {stage.DesignerInstruction}";
        }));
        ContentExpansionRunStatusText.Text = contextIssue ?? (workspace.Progress.IsComplete
            ? "This Expansion Run Is Complete. Every Planned Proposal Was Applied To Canonical Game Data."
            : workspace.Progress.NextStageId is not null
                ? "The Next Stage Is Ready To Generate. Nothing Will Be Approved Or Applied Automatically."
                : workspace.Progress.HasRejections
                    ? "This Run Has Rejected Content. Dependent Stages Stay Blocked; Start A New Run To Try Different Content."
                    : "Review, Approve, And Apply The Generated Proposals In Content Review Before The Next Dependency Stage Can Begin.");
    }

    private static string ExpansionStageLabel(ContentExpansionStageState state) => state switch
    {
        ContentExpansionStageState.BlockedByDependencies => "Blocked By Dependencies",
        ContentExpansionStageState.BlockedByRejection => "Blocked By Rejection",
        ContentExpansionStageState.ReadyToGenerate => "Ready To Generate",
        ContentExpansionStageState.AwaitingDesignerReview => "Awaiting Designer Review",
        _ => state.ToString()
    };

    private async void GenerateNextExpansionStage_Click(object? sender, RoutedEventArgs e) => await GenerateNextExpansionStageAsync();

    internal async Task<int> GenerateNextExpansionStageAsync()
    {
        var workspace = SelectedContentExpansionRun;
        if (_project is null || workspace?.Progress.NextStageId is null || _contentExpansionRunning) return 0;
        if (ContentExpansionRunService.ContextIssue(_activeGameSchema, _workingRuleSet?.Id, _workingRuleSet?.Revision, workspace.Run) is { } contextIssue)
        {
            ContentExpansionRunStatusText.Text = contextIssue;
            RefreshSavedContentExpansionRunView();
            return 0;
        }
        var stage = workspace.Run.Stages.Single(item => item.Id == workspace.Progress.NextStageId);
        var progress = workspace.Progress.Stages.Single(item => item.StageId == stage.Id);
        var typeIndex = _gameDataEntityTypes.FindIndex(item => item.Id == stage.EntityTypeId);
        if (typeIndex < 0)
        {
            ContentExpansionRunStatusText.Text = "This Run Uses A Content Type That Is Not In The Current Active Schema.";
            return 0;
        }
        if (ModelSelector.SelectedItem is not string)
        {
            ContentExpansionRunStatusText.Text = "Select A Local Model In Sources Before Generating This Stage.";
            return 0;
        }

        ContentProposalEntityTypeList.SelectedIndex = typeIndex;
        _contentExpansionRunning = true;
        GenerateNextExpansionStageButton.IsEnabled = false;
        var generation = ++_contentExpansionGeneration;
        RefreshContentProposalControls();
        var generated = 0;
        try
        {
            var previousIds = workspace.ProposalLinks
                .Select(link => _contentProposalItems.FirstOrDefault(proposal => proposal.Id == link.ProposalId)?.Candidate["id"]?.GetValue<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id)).Cast<string>().ToList();
            for (var ordinal = progress.GeneratedCount + 1; ordinal <= stage.Quantity; ordinal++)
            {
                ContentExpansionRunStatusText.Text = $"Generating {ordinal} Of {stage.Quantity} For {stage.EntityTypeId}. The Result Will Remain An Unapproved Proposal.";
                var instruction = BuildContentExpansionInstruction(stage.DesignerInstruction, stage.EntityTypeId, ordinal, stage.Quantity, previousIds);
                var saved = await GenerateContentProposalCoreAsync(
                    forcedInstruction: instruction,
                    persistedDesignerRequest: $"{stage.DesignerInstruction}\n\nExpansion Run: {workspace.Run.Name}; Stage: {stage.Id}; Item {ordinal} Of {stage.Quantity}.",
                    usePendingRevision: false,
                    expectedExpansionGeneration: generation);
                if (!saved || SelectedContentProposal is not { } proposal || generation != _contentExpansionGeneration) break;
                await _contentExpansionRunsClient.LinkProposalAsync(_project.Id, workspace.Run.Id, stage.Id, proposal.Id);
                previousIds.Add(proposal.Candidate["id"]?.GetValue<string>() ?? proposal.Id);
                generated++;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Generate content expansion stage", ex);
            ContentExpansionRunStatusText.Text = ex is HttpRequestException ? ex.Message : "Could Not Complete The Expansion Stage. See The Diagnostic Log.";
        }
        finally
        {
            _contentExpansionRunning = false;
            RefreshContentProposalControls();
            await LoadContentExpansionRunsAsync(_project.Id);
        }
        return generated;
    }

    internal async Task<int> GenerateContentExpansionAsync()
    {
        if (_contentExpansionRunning) return 0;
        var typeIndex = ContentProposalEntityTypeList.SelectedIndex;
        if (_project is null || _activeGameSchema is null || _workingRuleSet is null || _gameDataEntityTypes.Count == 0)
        {
            ContentExpansionStatusText.Text = "Load A Project, Active Schema Content Type, And Working Rule Set First.";
            return 0;
        }
        if (ModelSelector.SelectedItem is not string)
        {
            ContentExpansionStatusText.Text = "Select A Local Model First.";
            return 0;
        }
        if (typeIndex < 0 || typeIndex >= _gameDataEntityTypes.Count)
        {
            ContentExpansionStatusText.Text = "Select A Content Type First.";
            return 0;
        }
        var goal = ContentProposalRequestText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(goal))
        {
            ContentExpansionStatusText.Text = "Describe The Content Set You Want To Expand.";
            return 0;
        }
        var requestedCount = ContentExpansionCountList.SelectedIndex + 2;
        if (requestedCount is < 2 or > 5) requestedCount = 3;
        var selectedType = _gameDataEntityTypes[typeIndex];
        _contentExpansionQueue.Clear();
        for (var index = 1; index <= requestedCount; index++)
            _contentExpansionQueue.Add(new ContentExpansionQueueItem(index));
        _contentExpansionRunning = true;
        _stopContentExpansionRequested = false;
        var generation = ++_contentExpansionGeneration;
        var queue = _contentExpansionQueue.ToArray();
        RefreshContentExpansionQueue();
        RefreshContentProposalControls();

        var completed = new List<ContentProposal>();
        try
        {
            foreach (var item in queue)
            {
                if (_stopContentExpansionRequested)
                {
                    item.Status = "Stopped";
                    continue;
                }
                item.Status = "Generating";
                ContentExpansionStatusText.Text = $"Generating {item.Index} Of {requestedCount} {selectedType.Name} Proposals. Nothing Will Be Approved Or Applied Automatically.";
                RefreshContentExpansionQueue();
                var previousIds = completed
                    .Select(proposal => proposal.Candidate["id"]?.GetValue<string>())
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Cast<string>()
                    .ToArray();
                var instruction = BuildContentExpansionInstruction(goal, selectedType.Name, item.Index, requestedCount, previousIds);
                var saved = await GenerateContentProposalCoreAsync(
                    forcedInstruction: instruction,
                    persistedDesignerRequest: $"{goal}\n\nSequential Expansion Item {item.Index} Of {requestedCount}.",
                    usePendingRevision: false,
                    expectedExpansionGeneration: generation);
                if (generation != _contentExpansionGeneration) return completed.Count;
                if (saved && SelectedContentProposal is { } proposal)
                {
                    completed.Add(proposal);
                    item.Status = $"Ready For Review: {proposal.Candidate["id"]?.GetValue<string>() ?? proposal.Id}";
                    item.ProposalId = proposal.Id;
                }
                else item.Status = "Failed — Review The Proposal Error";
                RefreshContentExpansionQueue();
            }
        }
        finally
        {
            if (generation == _contentExpansionGeneration)
            {
                _contentExpansionRunning = false;
                StopContentExpansionButton.IsEnabled = false;
                RefreshContentProposalControls();
            }
        }
        if (generation != _contentExpansionGeneration) return completed.Count;
        var stopped = _stopContentExpansionRequested;
        _stopContentExpansionRequested = false;
        ContentExpansionStatusText.Text = stopped
            ? $"Expansion Stopped. {completed.Count} Of {requestedCount} Separate Proposals Are Ready For Review."
            : $"Expansion Finished. {completed.Count} Of {requestedCount} Separate Proposals Are Ready For Individual Review.";
        return completed.Count;
    }

    private static string BuildContentExpansionInstruction(string goal, string contentTypeName, int index, int total, IReadOnlyList<string> previousIds)
    {
        var exclusions = previousIds.Count == 0 ? "No Earlier Queue Results Exist." : $"Do Not Reuse These Earlier Queue IDs: {string.Join(", ", previousIds)}.";
        return $"Create item {index} of {total} for this bounded {contentTypeName} expansion. Overall designer goal: {goal}\n{exclusions}\nReturn one distinct entry only. Follow the active schema and Working Rules. This proposal will be validated, reviewed, approved or rejected, and applied independently.";
    }

    private void RefreshContentExpansionQueue()
    {
        ContentExpansionQueueList.ItemsSource = null;
        ContentExpansionQueueList.ItemsSource = _contentExpansionQueue.ToArray();
    }

    private void ContentExpansionQueueList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ContentExpansionQueueList.SelectedItem is ContentExpansionQueueItem { ProposalId: { } proposalId })
            SelectContentProposal(proposalId);
    }

    private async Task<bool> GenerateContentProposalCoreAsync(ContentProposal? forcedBase = null, string? forcedInstruction = null, string? persistedDesignerRequest = null, bool usePendingRevision = true, int? expectedExpansionGeneration = null)
    {
        var typeIndex = ContentProposalEntityTypeList.SelectedIndex;
        if (_project is null || _activeGameSchema is null || _workingRuleSet is null || _gameDataEntityTypes.Count == 0)
        {
            ContentProposalStatusText.Text = "Load a project, active schema content type, and Working Rule Set first.";
            return false;
        }
        if (ModelSelector.SelectedItem is not string model) { ContentProposalStatusText.Text = "Select a local model first."; return false; }
        if (typeIndex < 0 || typeIndex >= _gameDataEntityTypes.Count) { ContentProposalStatusText.Text = "Select a content type first."; return false; }
        var project = _project;
        var activeSchema = _activeGameSchema;
        var workingRuleSet = _workingRuleSet;
        var requestText = forcedInstruction?.Trim() ?? ContentProposalRequestText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(requestText)) { ContentProposalStatusText.Text = "Describe the content you want to propose."; return false; }
        var selectedType = _gameDataEntityTypes[typeIndex];
        var replaces = forcedBase ?? (usePendingRevision ? PendingRevisionBaseProposal() : null);
        if (replaces is not null && !string.Equals(replaces.EntityTypeId, selectedType.Id, StringComparison.Ordinal))
        {
            ContentProposalStatusText.Text = "A revision must use the same content type as the selected proposal.";
            return false;
        }
        var designerRequest = persistedDesignerRequest?.Trim() ?? replaces?.DesignerRequest ?? ContentProposalRequestText.Text?.Trim() ?? requestText;

        GenerateContentProposalButton.IsEnabled = false;
        ContentProposalStatusText.Text = $"Generating a reviewable {selectedType.Name} proposal with {model}. Nothing will be added to game data.";
        var capture = new CapturingClient(new OllamaChatClient(_http, OllamaDefaults.CreateProfile("local", "Local", model)));
        try
        {
            var schema = ParseJsonObject(activeSchema.SchemaJson, "The active schema is not valid JSON.");
            var canonicalContext = CanonicalContentContext(selectedType.Id);
            var decisionContext = DesignerDecisionContext(selectedType.Id);
            var relatedContext = _projectGameData is not null && _projectGameData.ActiveGameSchemaId == activeSchema.Id && _projectGameData.ActiveGameSchemaRevision == activeSchema.Revision
                ? ContentReferenceContext.Select(schema, selectedType.Id, ParseJsonObject(_projectGameData.DataJson, "Canonical Game Data Is Invalid.")) : [];
            var result = await new ContentProposalGenerationService(capture).GenerateAsync(new ContentProposalGenerationRequest(project.Id, selectedType.Id, schema, workingRuleSet.Rules, requestText, canonicalContext, decisionContext, relatedContext));
            if (!string.Equals(_project?.Id, project.Id, StringComparison.Ordinal)
                || !string.Equals(_activeGameSchema?.Id, activeSchema.Id, StringComparison.Ordinal)
                || _activeGameSchema?.Revision != activeSchema.Revision
                || !string.Equals(_workingRuleSet?.Id, workingRuleSet.Id, StringComparison.Ordinal)
                || _workingRuleSet?.Revision != workingRuleSet.Revision)
                throw new InvalidOperationException("The project, active schema, or Working Rule Set changed while the local model was generating. Nothing was saved; start the proposal again in the current workspace.");
            var proposal = ContentProposalLifecycleService.Create(project.Id, selectedType.Id, result.Candidate, activeSchema.Id, activeSchema.Revision, workingRuleSet.Id, workingRuleSet.Revision, DateTimeOffset.UtcNow, replaces, result.SchemaGaps, designerRequest, result.GenerationContext, result.SimilarityWarnings, result.ProposedRelationships);
            await _contentProposals.SaveProposalAsync(proposal);
            _contentProposalItems.Insert(0, proposal);
            ContentProposalRequestText.Text = designerRequest;
            RefreshContentProposalView();
            SelectContentProposal(proposal.Id);
            ContentProposalStatusText.Text = replaces is null
                ? $"Saved proposal version {proposal.Version}. Review its candidate and decision history before approving it."
                : $"Saved replacement version {proposal.Version} against schema revision {activeSchema.Revision}. Review it before approving or rejecting it.";
            AppLog.Info($"Saved content proposal '{proposal.Id}' for project '{project.Id}'.");
            return true;
        }
        catch (ContentProposalGenerationFormatException ex)
        {
            if (expectedExpansionGeneration is int expected && expected != _contentExpansionGeneration) return false;
            AppLog.Error("Generate content proposal", ex);
            ContentProposalStatusText.Text = "The local model returned a candidate WorldSeed could not safely use. Nothing was saved.";
            ContentProposalEditor.Text = $"Format Detail: {ex.Message}\n\nRaw Model Output (For Diagnosis):\n{Preview(capture.Last?.Content)}";
            return false;
        }
        catch (Exception ex)
        {
            if (expectedExpansionGeneration is int expected && expected != _contentExpansionGeneration) return false;
            AppLog.Error("Generate content proposal", ex);
            ContentProposalStatusText.Text = "Could not generate a proposal. Nothing was added to game data.";
            ContentProposalEditor.Text = $"{ex.GetType().Name}: {ex.Message}\n\nDiagnostic Log: {AppLog.CurrentPath}";
            return false;
        }
        finally { RefreshContentProposalControls(); }
    }

    private IReadOnlyList<JsonObject> CanonicalContentContext(string entityTypeId)
    {
        if (_projectGameData is null || _activeGameSchema is null || !string.Equals(_projectGameData.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) || _projectGameData.ActiveGameSchemaRevision != _activeGameSchema.Revision)
            return [];
        try
        {
            var data = ParseJsonObject(_projectGameData.DataJson, "Game data is not valid JSON.");
            return (data["entityInstances"] as JsonArray)?.OfType<JsonObject>()
                .Where(entry => string.Equals(entry["entityTypeId"]?.GetValue<string>(), entityTypeId, StringComparison.Ordinal))
                .OrderBy(entry => entry["id"]?.GetValue<string>(), StringComparer.Ordinal)
                .Take(ContentProposalGenerationService.MaximumCanonicalEntries)
                .Select(entry => (JsonObject)entry.DeepClone())
                .ToArray() ?? [];
        }
        catch (Exception exception)
        {
            AppLog.Error("Select canonical content context", exception);
            return [];
        }
    }

    private IReadOnlyList<ContentGenerationDecisionContext> DesignerDecisionContext(string entityTypeId)
    {
        if (_activeGameSchema is null) return [];
        var proposals = _contentProposalItems.ToDictionary(item => item.Id, StringComparer.Ordinal);
        return _contentProposalDecisions
            .OrderByDescending(decision => decision.CreatedAt)
            .Where(decision => proposals.TryGetValue(decision.ProposalId, out var proposal) &&
                string.Equals(proposal.EntityTypeId, entityTypeId, StringComparison.Ordinal) &&
                string.Equals(proposal.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) &&
                proposal.ActiveGameSchemaRevision == _activeGameSchema.Revision)
            .Take(ContentProposalGenerationService.MaximumDesignerDecisions)
            .Select(decision => new ContentGenerationDecisionContext(decision.Id, decision.Kind, decision.Note))
            .ToArray();
    }

    private async void ReevaluateContentProposal_Click(object? sender, RoutedEventArgs e) => await ReevaluateContentProposalAsync();

    internal async Task<bool> ReevaluateContentProposalAsync()
    {
        var proposal = SelectedContentProposal;
        if (proposal is null || _activeGameSchema is null)
        {
            ContentProposalStatusText.Text = "Select a historical proposal and activate the updated schema first.";
            return false;
        }
        if (string.Equals(proposal.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) && proposal.ActiveGameSchemaRevision == _activeGameSchema.Revision)
        {
            ContentProposalStatusText.Text = "This proposal already uses the current active schema revision.";
            return false;
        }
        var typeIndex = _gameDataEntityTypes.FindIndex(item => string.Equals(item.Id, proposal.EntityTypeId, StringComparison.Ordinal));
        if (typeIndex < 0)
        {
            ContentProposalStatusText.Text = "The current schema no longer contains this proposal's content type. Review the schema before re-evaluating it.";
            return false;
        }
        var originalRequest = proposal.DesignerRequest ?? ContentProposalRequestText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(originalRequest))
        {
            ContentProposalStatusText.Text = "This older proposal did not retain its designer request. Enter the original request in Designer Request, then try again.";
            return false;
        }
        ContentProposalEntityTypeList.SelectedIndex = typeIndex;
        var instruction = BuildSchemaReevaluationRequest(proposal, originalRequest);
        return await GenerateContentProposalCoreAsync(proposal, instruction, originalRequest);
    }

    private string BuildSchemaReevaluationRequest(ContentProposal proposal, string designerRequest)
    {
        var text = new StringBuilder()
            .AppendLine($"Re-evaluate proposal version {proposal.Version} against the current active schema revision {_activeGameSchema!.Revision}.")
            .AppendLine()
            .AppendLine("Original Designer Request:")
            .AppendLine(designerRequest)
            .AppendLine()
            .AppendLine("Existing Candidate:")
            .AppendLine(PrettyJson(proposal.Candidate.ToJsonString()))
            .AppendLine()
            .AppendLine("Existing Proposed Relationships:")
            .AppendLine(System.Text.Json.JsonSerializer.Serialize(proposal.ProposedRelationships ?? []))
            .AppendLine("Use newly available fields when they represent the original request. Preserve compatible content and links, update link endpoints if the candidate ID changes, omit unsupported fields, and report any remaining schema gaps.");
        return text.ToString().Trim();
    }

    internal void RestoreContentReviewWorkspace(
        DesignProject project,
        WorkingRuleSet workingRuleSet,
        ActiveGameSchema activeGameSchema,
        ProjectGameData projectGameData,
        IEnumerable<ProjectContentBalanceProfile>? balanceProfiles = null,
        IEnumerable<ContentProposal>? proposals = null,
        IEnumerable<ContentProposalDecision>? decisions = null,
        IEnumerable<ContentApplication>? applications = null)
    {
        _contentExpansionGeneration++;
        _contentExpansionQueue.Clear();
        _contentExpansionRunning = false;
        _stopContentExpansionRequested = false;
        ContentExpansionQueueList.ItemsSource = Array.Empty<ContentExpansionQueueItem>();
        ContentExpansionStatusText.Text = "No Expansion Queue Is Running.";
        _project = project;
        _workingRuleSet = workingRuleSet;
        _activeGameSchema = activeGameSchema;
        _projectGameData = projectGameData;
        _contentBalanceProfiles.Clear();
        if (balanceProfiles is not null) _contentBalanceProfiles.AddRange(balanceProfiles);
        _contentProposalItems.Clear();
        if (proposals is not null) _contentProposalItems.AddRange(proposals);
        _contentProposalDecisions.Clear();
        if (decisions is not null) _contentProposalDecisions.AddRange(decisions);
        _contentApplications.Clear();
        if (applications is not null) _contentApplications.AddRange(applications);
        RefreshWorkingRulesView();
        RefreshGameDataView();
        RefreshContentProposalView();
        RefreshEvaluationAssistanceView();
    }

    private async void SaveContentProposalRevision_Click(object? sender, RoutedEventArgs e)
    {
        var selected = SelectedContentProposal;
        if (_project is null || _activeGameSchema is null || _workingRuleSet is null || selected is null) return;
        try
        {
            var candidate = ParseContentCandidate(ContentProposalEditor.Text ?? string.Empty, selected.EntityTypeId);
            var revision = ContentProposalLifecycleService.Create(_project.Id, selected.EntityTypeId, candidate, _activeGameSchema.Id, _activeGameSchema.Revision, _workingRuleSet.Id, _workingRuleSet.Revision, DateTimeOffset.UtcNow, selected, selected.SchemaGaps, selected.DesignerRequest);
            await _contentProposals.SaveProposalAsync(revision);
            _contentProposalItems.Insert(0, revision);
            RefreshContentProposalView();
            SelectContentProposal(revision.Id);
            ContentProposalStatusText.Text = $"Saved version {revision.Version} as a replacement proposal. It remains outside canonical game data.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Save content proposal revision", ex);
            ContentProposalStatusText.Text = ex is GameDataFormatException ? ex.Message : "Could not save the edited proposal. Ensure the candidate JSON is complete and has the selected content type.";
        }
    }

    private async void SaveContentBalanceProfile_Click(object? sender, RoutedEventArgs e)
    {
        var index = ContentProposalEntityTypeList.SelectedIndex;
        if (_project is null || _activeGameSchema is null || index < 0 || index >= _gameDataEntityTypes.Count) return;
        try
        {
            var profile = JsonSerializer.Deserialize<ContentBalanceProfile>(ContentBalanceProfileEditor.Text ?? string.Empty, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                ?? throw new GameDataFormatException("The balance profile must be a complete JSON object.");
            if (!string.Equals(profile.EntityTypeId, _gameDataEntityTypes[index].Id, StringComparison.Ordinal)) throw new GameDataFormatException("The balance profile must use the selected content type.");
            var existing = _contentBalanceProfiles.FirstOrDefault(item => item.ActiveGameSchemaId == _activeGameSchema.Id && item.ActiveGameSchemaRevision == _activeGameSchema.Revision && item.Profile.EntityTypeId == profile.EntityTypeId);
            var saved = ContentBalanceProfileService.Create(_project.Id, _activeGameSchema.Id, _activeGameSchema.Revision, profile, DateTimeOffset.UtcNow, existing);
            await _contentProposals.SaveBalanceProfileAsync(saved);
            _contentBalanceProfiles.Insert(0, saved);
            ContentProposalStatusText.Text = $"Saved game-specific balance profile {profile.Id}, revision {saved.Revision}.";
            RefreshContentProposalView();
        }
        catch (Exception ex)
        {
            AppLog.Error("Save balance profile", ex);
            ContentProposalStatusText.Text = ex is JsonException or ArgumentException or GameDataFormatException ? ex.Message : "Could not save the balance profile. See the diagnostic log.";
        }
    }

    private async void ApproveContentProposal_Click(object? sender, RoutedEventArgs e) => await SaveContentProposalDecisionAsync(ContentProposalDecisionKind.Approved);
    private async void RejectContentProposal_Click(object? sender, RoutedEventArgs e) => await SaveContentProposalDecisionAsync(ContentProposalDecisionKind.Rejected);
    private async void RequestContentProposalRevision_Click(object? sender, RoutedEventArgs e) => await RequestContentProposalRevisionAsync();

    internal async Task<bool> RequestContentProposalRevisionAsync()
    {
        var proposal = SelectedContentProposal;
        if (proposal is null) return false;
        var guidance = ContentProposalDecisionNoteText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(guidance))
        {
            ContentProposalStatusText.Text = "Enter revision guidance before requesting a revision.";
            return false;
        }
        if (!await SaveContentProposalDecisionAsync(ContentProposalDecisionKind.RevisionRequested)) return false;
        ContentProposalRequestText.Text = BuildRevisionRequest(proposal, guidance);
        RefreshSelectedContentProposalView();
        ContentProposalStatusText.Text = $"Revision requested for version {proposal.Version}. Review Designer Request, then choose Generate Requested Revision.";
        return true;
    }

    private async void ExportContentProposal_Click(object? sender, RoutedEventArgs e)
    {
        var proposal = SelectedContentProposal;
        var decision = proposal is null ? null : LatestContentProposalDecision(proposal);
        if (proposal is null || decision?.Kind != ContentProposalDecisionKind.Approved || _activeGameSchema is null) return;
        try
        {
            var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Export Approved Content", SuggestedFileName = proposal.Candidate["id"]?.GetValue<string>() + ".worldseed.json", FileTypeChoices = [new FilePickerFileType("WorldSeed JSON") { Patterns = ["*.json"] }] });
            if (target is null) return;
            await using var stream = await target.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(ContentExportService.ExportApproved(proposal, decision, _activeGameSchema));
            ContentProposalStatusText.Text = "Exported the approved proposal with its schema, rules, version, and decision provenance.";
        }
        catch (Exception ex) { AppLog.Error("Export approved content", ex); ContentProposalStatusText.Text = "Could not export the approved proposal. See the diagnostic log."; }
    }

    private async void ApplyApprovedContent_Click(object? sender, RoutedEventArgs e) => await ApplyApprovedContentAsync();

    internal async Task<bool> ApplyApprovedContentAsync()
    {
        var proposal = SelectedContentProposal;
        if (_project is null || _activeGameSchema is null || _projectGameData is null || proposal is null) return false;
        if (LatestContentProposalDecision(proposal)?.Kind != ContentProposalDecisionKind.Approved)
        {
            ContentProposalStatusText.Text = "Approve this exact proposal version before applying it to canonical Game Data.";
            return false;
        }
        var evaluation = EvaluateContentProposal(proposal, out _);
        if (evaluation is null || !evaluation.IsMechanicallyValid)
        {
            ContentProposalStatusText.Text = "The proposal must pass mechanical validation against the current active schema before it can be applied.";
            return false;
        }
        var application = ContentApplicationFor(proposal);
        var warningCount = (proposal.SchemaGaps?.Count ?? 0) + (proposal.SimilarityWarnings?.Count ?? 0) + evaluation.BalanceConcerns.Count;
        if (application is not { Status: ContentApplicationStatus.Pending } && warningCount > 0 && !string.Equals(_pendingContentApplicationProposalId, proposal.Id, StringComparison.Ordinal))
        {
            _pendingContentApplicationProposalId = proposal.Id;
            RefreshSelectedContentProposalView();
            ContentProposalStatusText.Text = $"This approved proposal has {warningCount} advisory schema, similarity, or balance warning(s). Review the visible warnings, then choose Confirm Apply With Warnings to add it to canonical Game Data.";
            return false;
        }

        ApplyApprovedContentButton.IsEnabled = false;
        try
        {
            var applied = await _contentProposals.ApplyApprovedAsync(_project.Id, proposal.Id);
            _contentApplications.RemoveAll(item => item.ProposalId == applied.ProposalId && item.ProposalVersion == applied.ProposalVersion);
            _contentApplications.Add(applied);
            _projectGameData = await _gameDataWorkspace.LoadGameDataAsync(_project.Id);
            _pendingContentApplicationProposalId = null;
            RefreshGameDataView();
            RefreshSelectedContentProposalView();
            await LoadContentExpansionRunsAsync(_project.Id);
            ContentProposalStatusText.Text = $"Applied approved proposal version {proposal.Version} as canonical {applied.EntityInstanceId}. The proposal, approval, and application event remain in history.";
            return true;
        }
        catch (HttpRequestException exception)
        {
            AppLog.Error("Apply approved content", exception);
            ContentProposalStatusText.Text = exception.Message;
            return false;
        }
        catch (Exception exception)
        {
            AppLog.Error("Apply approved content", exception);
            ContentProposalStatusText.Text = "Could not apply the approved proposal. Canonical Game Data was not intentionally overwritten; see the diagnostic log.";
            return false;
        }
        finally
        {
            var current = SelectedContentProposal;
            var ready = _project is not null && _activeGameSchema is not null && _workingRuleSet is { Rules.Count: > 0 } && _gameDataEntityTypes.Count > 0;
            var usesCurrentSchema = current is not null && _activeGameSchema is not null && string.Equals(current.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) && current.ActiveGameSchemaRevision == _activeGameSchema.Revision;
            RefreshContentApplicationControl(current, ready, usesCurrentSchema);
        }
    }

    internal async Task<bool> SaveContentProposalDecisionAsync(ContentProposalDecisionKind kind)
    {
        var proposal = SelectedContentProposal;
        if (proposal is null) return false;
        try
        {
            var decision = ContentProposalLifecycleService.Decide(proposal, kind, ContentProposalDecisionNoteText.Text, DateTimeOffset.UtcNow);
            await _contentProposals.SaveDecisionAsync(decision);
            _contentProposalDecisions.Add(decision);
            _pendingContentApplicationProposalId = null;
            ContentProposalDecisionNoteText.Text = string.Empty;
            RefreshContentProposalView();
            if (_contentExpansionRuns.Count > 0) await LoadContentExpansionRunsAsync(proposal.ProjectId);
            ContentProposalStatusText.Text = $"Recorded {DisplayDecision(kind)} for proposal version {proposal.Version}.";
            AppLog.Info($"Recorded content decision '{decision.Id}' for proposal '{proposal.Id}'.");
            return true;
        }
        catch (ArgumentException ex)
        {
            ContentProposalStatusText.Text = ex.Message;
            return false;
        }
        catch (Exception ex)
        {
            AppLog.Error("Save content proposal decision", ex);
            ContentProposalStatusText.Text = "Could not record the designer decision. See the diagnostic log.";
            return false;
        }
    }

    private string BuildRevisionRequest(ContentProposal proposal, string guidance)
    {
        var evaluation = EvaluateContentProposal(proposal, out _);
        var text = new StringBuilder()
            .AppendLine($"Create a corrected replacement for proposal version {proposal.Version}.")
            .AppendLine()
            .AppendLine("Existing Candidate:")
            .AppendLine(PrettyJson(proposal.Candidate.ToJsonString()))
            .AppendLine()
            .AppendLine("Designer Revision Guidance:")
            .AppendLine(guidance)
            .AppendLine("Existing Proposed Relationships (Preserve Unless The Guidance Changes Them; Update Endpoints If The Candidate ID Changes):")
            .AppendLine(System.Text.Json.JsonSerializer.Serialize(proposal.ProposedRelationships ?? []));
        if (evaluation is { MechanicalViolations.Count: > 0 })
        {
            text.AppendLine().AppendLine("Mechanical Violations To Correct:");
            foreach (var issue in evaluation.MechanicalViolations) text.AppendLine($"- {issue.Path}: {issue.Message}");
        }
        if (evaluation is { BalanceConcerns.Count: > 0 })
        {
            text.AppendLine().AppendLine("Advisory Balance Concerns To Consider:");
            foreach (var concern in evaluation.BalanceConcerns) text.AppendLine($"- {concern.Message} Observed {concern.ObservedValue}.");
        }
        if (proposal.SchemaGaps is { Count: > 0 })
        {
            text.AppendLine().AppendLine("Previously Reported Schema Gaps:");
            foreach (var gap in proposal.SchemaGaps) text.AppendLine($"- {gap.RequestedConcept}: {gap.Reason}");
        }
        text.AppendLine().AppendLine($"Keep entityTypeId '{proposal.EntityTypeId}' and return one complete replacement candidate.");
        return text.ToString().Trim();
    }

    private static string FormatContentSchemaGaps(IReadOnlyList<ContentSchemaGap>? gaps)
    {
        if (gaps is null) return "Schema Coverage Was Not Reported For This Earlier Proposal. Review Its Request And Candidate Manually.";
        if (gaps.Count == 0) return "The Model Reported That The Designer Request Fits The Active Schema. This Is Advisory; Mechanical Validation Still Checks The Candidate.";
        return "The Active Schema Cannot Represent Every Requested Concept:\n" + string.Join("\n", gaps.Select(gap => $"- {gap.RequestedConcept}: {gap.Reason}" + (string.IsNullOrWhiteSpace(gap.SuggestedSchemaChange) ? string.Empty : $" Suggested Schema Change: {gap.SuggestedSchemaChange}"))) + "\nOpen The Schema Workspace To Review A Game-Specific Change Before Relying On The Omitted Concept.";
    }

    private static string FormatContentGenerationContext(ContentProposal proposal)
    {
        if (proposal.GenerationContext is null)
            return "Generation Context Was Not Recorded For This Earlier Proposal.";
        var canonical = proposal.GenerationContext.CanonicalEntityIds.Count == 0
            ? "Canonical Entries: None"
            : "Canonical Entries: " + string.Join(", ", proposal.GenerationContext.CanonicalEntityIds);
        var decisions = proposal.GenerationContext.DesignerDecisionIds.Count == 0
            ? "Designer Decisions: None"
            : "Designer Decisions: " + string.Join(", ", proposal.GenerationContext.DesignerDecisionIds);
        var warnings = proposal.SimilarityWarnings is not { Count: > 0 }
            ? "Similarity Review: No Obvious Duplicate Values Were Detected."
            : "Similarity Review:\n" + string.Join("\n", proposal.SimilarityWarnings.Select(warning => $"- {warning.CanonicalEntityId}: {warning.Reason}"));
        return $"Bounded Context Used For This Proposal.\n{canonical}\n{decisions}\n{warnings}";
    }

    private static JsonObject ParseContentCandidate(string text, string entityTypeId)
    {
        var root = ParseJsonObject(text, "The candidate editor must contain a complete JSON object.");
        var candidate = root["candidate"] as JsonObject ?? root;
        if (string.IsNullOrWhiteSpace(candidate["id"]?.GetValue<string>()) || candidate["values"] is not JsonObject || !string.Equals(candidate["entityTypeId"]?.GetValue<string>(), entityTypeId, StringComparison.Ordinal))
            throw new GameDataFormatException("A replacement candidate needs an id, the same entityTypeId, and a values object.");
        return (JsonObject)candidate.DeepClone();
    }

    private string DescribeContentProposalStatus(ContentProposal proposal)
    {
        var schemaStatus = _activeGameSchema is not null && string.Equals(proposal.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) && proposal.ActiveGameSchemaRevision == _activeGameSchema.Revision
            ? $"Current Schema Revision {proposal.ActiveGameSchemaRevision}."
            : $"Historical Schema Revision {proposal.ActiveGameSchemaRevision}; Re-Evaluate This Proposal After Activating The Updated Schema.";
        return $"Proposal {proposal.Candidate["id"]?.GetValue<string>() ?? proposal.Id}, Version {proposal.Version} ({ProposalState(proposal)}). {schemaStatus} Working Rule Set Revision {proposal.WorkingRuleSetRevision}. Older Versions Stay In This Proposal's History Instead Of Appearing As Separate Current Proposals.";
    }

    private void RefreshContentEvaluationView(ContentProposal proposal)
    {
        var evaluation = EvaluateContentProposal(proposal, out var profile);
        var presentation = ContentEvaluationPresenter.Present(evaluation, profile);
        ContentMechanicalValidationText.Text = presentation.Mechanical;
        ContentBalanceEvaluationText.Text = presentation.Balance;
    }

    private ContentEvaluationResult? EvaluateContentProposal(ContentProposal proposal, out ProjectContentBalanceProfile? profile)
    {
        profile = _contentBalanceProfiles.FirstOrDefault(item => string.Equals(item.ActiveGameSchemaId, proposal.ActiveGameSchemaId, StringComparison.Ordinal) && item.ActiveGameSchemaRevision == proposal.ActiveGameSchemaRevision && string.Equals(item.Profile.EntityTypeId, proposal.EntityTypeId, StringComparison.Ordinal));
        if (_activeGameSchema is null || !string.Equals(proposal.ActiveGameSchemaId, _activeGameSchema.Id, StringComparison.Ordinal) || proposal.ActiveGameSchemaRevision != _activeGameSchema.Revision) return null;
        var data = _projectGameData is not null && _projectGameData.ProjectId == proposal.ProjectId && _projectGameData.ActiveGameSchemaId == _activeGameSchema.Id && _projectGameData.ActiveGameSchemaRevision == _activeGameSchema.Revision
            ? _projectGameData : GameDataService.CreateEmpty(_activeGameSchema, DateTimeOffset.UtcNow);
        var evaluated = ContentApplicationService.Preview(proposal, data, DateTimeOffset.UtcNow);
        if (profile is not null) return new ContentEvaluationService().Evaluate(new ContentEvaluationRequest(_activeGameSchema, evaluated, profile.Profile));
        var validation = GameDataService.Validate(_activeGameSchema, evaluated);
        return new ContentEvaluationResult(validation.Issues.Select(issue => new MechanicalViolation(issue.Path, issue.Message)).ToArray(), []);
    }

    private string ProposalState(ContentProposal proposal)
    {
        var decision = LatestContentProposalDecision(proposal);
        return decision is null ? "Awaiting Review" : DisplayDecision(decision.Kind);
    }

    private ContentProposalDecision? LatestContentProposalDecision(ContentProposal proposal) => _contentProposalDecisions.Where(item => item.ProposalId == proposal.Id).OrderBy(item => item.CreatedAt).LastOrDefault();

    private ContentProposal? PendingRevisionBaseProposal()
    {
        var proposal = SelectedContentProposal;
        if (proposal is null || LatestContentProposalDecision(proposal)?.Kind != ContentProposalDecisionKind.RevisionRequested) return null;
        return _contentProposalItems.Any(item => string.Equals(item.ReplacesProposalId, proposal.Id, StringComparison.Ordinal)) ? null : proposal;
    }

    private string FormatContentProposalHistory(ContentProposal proposal)
    {
        var lineage = new List<ContentProposal>();
        var current = proposal;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (visited.Add(current.Id))
        {
            lineage.Add(current);
            if (string.IsNullOrWhiteSpace(current.ReplacesProposalId)) break;
            var previous = _contentProposalItems.FirstOrDefault(item => string.Equals(item.Id, current.ReplacesProposalId, StringComparison.Ordinal));
            if (previous is null) break;
            current = previous;
        }

        return string.Join("\n\n", lineage.Select((version, index) =>
        {
            var decisions = _contentProposalDecisions.Where(item => item.ProposalId == version.Id).OrderBy(item => item.CreatedAt).ToArray();
            var decisionText = decisions.Length == 0
                ? "Decision: Awaiting Review"
                : string.Join("\n", decisions.Select(item => $"Decision: {DisplayDecision(item.Kind)}" + (string.IsNullOrWhiteSpace(item.Note) ? string.Empty : $" - {item.Note}")));
            var requestText = string.IsNullOrWhiteSpace(version.DesignerRequest) ? "Request: Not Retained For This Earlier Version" : $"Request: {version.DesignerRequest}";
            return $"Version {version.Version}{(index == 0 ? " (Current)" : string.Empty)} - Schema Revision {version.ActiveGameSchemaRevision} - {version.CreatedAt.LocalDateTime:g}\n{requestText}\n{decisionText}";
        }));
    }

    private static string DisplayDecision(ContentProposalDecisionKind kind) => kind switch
    {
        ContentProposalDecisionKind.Approved => "Approved",
        ContentProposalDecisionKind.Rejected => "Rejected",
        ContentProposalDecisionKind.RevisionRequested => "Revision Requested",
        _ => kind.ToString()
    };

    private void RefreshGameDataView()
    {
        var selectedTypeId = (GameDataEntityTypeList.SelectedItem as GameDataEntityTypeItem)?.Id;
        var selectedInstanceId = GameDataEntityList.SelectedIndex is var instanceIndex && instanceIndex >= 0 && instanceIndex < _gameDataEntityInstances.Count
            ? _gameDataEntityInstances[instanceIndex].Id
            : null;
        _gameDataEntityTypes.Clear();
        _gameDataEntityInstances.Clear();

        if (_activeGameSchema is null || _projectGameData is null)
        {
            ActiveSchemaText.Text = _activeGameSchema is null
                ? "Activate a saved schema proposal to begin entering game data."
                : "The active schema is loaded, but its game-data document is unavailable.";
            SetGameDataEntryCapability(false, _activeGameSchema is null
                ? "Activate a saved schema proposal in the Schema workspace before adding game data."
                : "Reload the project to try loading its game-data document again.");
            GameDataFieldsPanel.Children.Clear();
            GameDataTypeCountText.Text = "No Active Content Types";
            GameDataEntityTypeList.ItemsSource = Array.Empty<GameDataEntityTypeItem>();
            GameDataEntityList.ItemsSource = Array.Empty<GameDataEntityInstanceItem>();
            GameDataEntityEditor.Text = "Select an entry or add one from a content type.";
            GameDataJsonText.Text = "Activate a schema to create a game-data document.";
            GameDataStatusText.Text = _activeGameSchema is null ? "No active schema is loaded." : "No game-data document is loaded.";
            RefreshGameDataControls();
            RefreshContentProposalView();
            return;
        }

        try
        {
            var schema = ParseJsonObject(_activeGameSchema.SchemaJson, "The active schema snapshot is not a JSON object.");
            var data = ParseJsonObject(_projectGameData.DataJson, "The saved game-data document is not a JSON object.");
            foreach (var entity in (schema["entityTypes"] as JsonArray)?.OfType<JsonObject>() ?? [])
            {
                var metadata = entity["metadata"] as JsonObject;
                var id = metadata?["id"]?.GetValue<string>();
                var name = metadata?["name"]?.GetValue<string>() ?? id;
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name)) _gameDataEntityTypes.Add(new GameDataEntityTypeItem(id, name));
            }
            foreach (var instance in (data["entityInstances"] as JsonArray)?.OfType<JsonObject>() ?? [])
            {
                var id = instance["id"]?.GetValue<string>();
                var entityTypeId = instance["entityTypeId"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(entityTypeId)) continue;
                var typeName = _gameDataEntityTypes.SingleOrDefault(type => type.Id == entityTypeId)?.Name ?? entityTypeId;
                var displayName = instance["values"]?["name"] is JsonValue named && named.TryGetValue<string>(out var label) ? label : null;
                _gameDataEntityInstances.Add(new GameDataEntityInstanceItem(id, entityTypeId, typeName, displayName));
            }
            var valueTypeCount = (schema["valueTypes"] as JsonArray)?.Count ?? 0;
            var savedProposalHasUpdates = _schemaProposal is not null && !ActiveSchemaMatchesSavedProposal();
            ActiveSchemaText.Text = $"{_activeGameSchema.Name}\nRevision {_activeGameSchema.Revision}; {_gameDataEntityTypes.Count} content type(s), {valueTypeCount} categor{(valueTypeCount == 1 ? "y" : "ies")}.";
            FilterGameDataTypes(selectedTypeId);
            GameDataEntityList.ItemsSource = _gameDataEntityInstances.ToArray();

            GameDataEntityList.SelectedIndex = selectedInstanceId is null ? -1 : _gameDataEntityInstances.FindIndex(item => item.Id == selectedInstanceId);
            GameDataJsonText.Text = PrettyJson(_projectGameData.DataJson);
            if (_gameDataEntityTypes.Count == 0)
            {
                SetGameDataEntryCapability(false, "This active schema currently defines categories and value types, but no content types. Add a Working Rule that identifies a kind of game content with individual entries, then activate the updated proposal.");
                GameDataStatusText.Text = savedProposalHasUpdates
                    ? "A Newer Saved Proposal Is Available. Activate Updated Proposal To Use Its New Structures."
                    : "Game Data Cannot Be Entered Until The Active Schema Defines At Least One Content Type.";
                RefreshGameDataControls();
                RefreshContentProposalView();
                return;
            }
            SetGameDataEntryCapability(true, string.Empty);
            GameDataStatusText.Text = savedProposalHasUpdates
                ? "A Newer Saved Proposal Is Available. Activate Updated Proposal To Use Its New Structures."
                : $"{_gameDataEntityInstances.Count} saved entr{(_gameDataEntityInstances.Count == 1 ? "y" : "ies")}. Edit one entry at a time, then validate and save the complete document.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Render game data workspace", ex);
            SetGameDataEntryCapability(false, "WorldSeed could not read this active schema or game-data document. See the diagnostic log for details.");
            GameDataStatusText.Text = "Could not display the saved game-data document. See the diagnostic log.";
            GameDataJsonText.Text = _projectGameData.DataJson;
        }
        RefreshGameDataControls();
        RefreshContentProposalView();
    }

    private void RefreshGameDataControls()
    {
        var hasDocument = _activeGameSchema is not null && _projectGameData is not null && _gameDataEntityTypes.Count > 0;
        AddGameDataEntityButton.IsEnabled = hasDocument && GameDataEntityTypeList.SelectedItem is GameDataEntityTypeItem;
        RemoveGameDataEntityButton.IsEnabled = hasDocument && GameDataEntityList.SelectedIndex >= 0;
        ApplyGameDataEntityButton.IsEnabled = hasDocument && GameDataEntityList.SelectedIndex >= 0;
        ValidateAndSaveGameDataButton.IsEnabled = hasDocument;
        ApplyFullGameDataButton.IsEnabled = hasDocument;
        GameDataJsonText.IsReadOnly = !hasDocument;
        RefreshSchemaActivationControls();
    }

    private void SetGameDataEntryCapability(bool hasEntityTypes, string explanation)
    {
        GameDataReadyPanel.IsVisible = hasEntityTypes;
        GameDataEmptyStatePanel.IsVisible = !hasEntityTypes;
        GameDataEmptyStateSchemaText.Text = ActiveSchemaText.Text;
        GameDataNoEntitiesText.Text = explanation;
    }

    private void OpenSchemaWorkspace_Click(object? sender, RoutedEventArgs e)
    {
        WorkspaceTabs.SelectedItem = SchemaTab;
    }

    private async void RefreshGameDataWorkspace_Click(object? sender, RoutedEventArgs e)
    {
        if (_project is null)
        {
            GameDataStatusText.Text = "Select A Project Before Refreshing Game Data.";
            return;
        }

        GameDataStatusText.Text = "Refreshing The Active Schema And Game Data.";
        await LoadGameDataWorkspaceAsync(_project.Id);
    }

    private void GameDataEntityList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var index = GameDataEntityList.SelectedIndex;
        if (_projectGameData is null || index < 0 || index >= _gameDataEntityInstances.Count)
        {
            GameDataFieldsPanel.Children.Clear();
            GameDataFieldsPanel.Children.Add(new TextBlock { Text = "Select A Saved Entry Or Create One For The Content You Need.", TextWrapping = TextWrapping.Wrap });
            RefreshGameDataControls();
            return;
        }
        try
        {
            var root = ParseJsonObject(_projectGameData.DataJson, "The saved game-data document is not a JSON object.");
            var selected = _gameDataEntityInstances[index];
            var entry = (root["entityInstances"] as JsonArray)?.OfType<JsonObject>().SingleOrDefault(candidate => candidate["id"]?.GetValue<string>() == selected.Id);
            _gameDataFormSnapshotJson = null;
            GameDataEntityEditor.Text = entry is null ? "Selected entry is no longer present." : PrettyJson(entry.ToJsonString());
            GameDataEntityEditor_TextChanged(null, null!);
        }
        catch (Exception ex)
        {
            AppLog.Error("Select game-data entry", ex);
            GameDataEntityEditor.Text = "Could not load this entry. See the diagnostic log.";
        }
        RefreshGameDataControls();
    }

    private bool _updatingGameDataForm;
    private string? _gameDataFormSnapshotJson;

    private void GenerateSelectedGameDataType_Click(object? sender, RoutedEventArgs e)
    {
        WorkspaceTabs.SelectedItem = ContentReviewTab;
    }

    private void GameDataTypeSearch_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (GameDataEntityTypeList is not null) FilterGameDataTypes((GameDataEntityTypeList.SelectedItem as GameDataEntityTypeItem)?.Id);
    }

    private void FilterGameDataTypes(string? selectedId)
    {
        var search = GameDataTypeSearch.Text?.Trim() ?? "";
        var visible = _gameDataEntityTypes.Where(type => type.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || type.Id.Contains(search, StringComparison.OrdinalIgnoreCase)).OrderBy(type => type.Name).ToArray();
        GameDataEntityTypeList.ItemsSource = visible;
        GameDataEntityTypeList.SelectedItem = visible.FirstOrDefault(type => type.Id == selectedId);
        GameDataTypeCountText.Text = $"{visible.Length} Of {_gameDataEntityTypes.Count} Available Types — No Entry Is Required For Each Type.";
    }

    private void GameDataEntityEditor_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_updatingGameDataForm || GameDataFieldsPanel is null || GameDataEntityEditor.Text == _gameDataFormSnapshotJson) return;
        _gameDataFormSnapshotJson = null;
        GameDataFieldsPanel.Children.Clear();
        if (_activeGameSchema is null) return;
        try
        {
            var entry = ParseJsonObject(GameDataEntityEditor.Text ?? "", "Select An Entry To Edit Its Fields.");
            var schema = ParseJsonObject(_activeGameSchema.SchemaJson, "The Active Schema Cannot Be Read.");
            GameDataFieldsPanel.Children.Add(GameDataEntryForm.Build(schema, entry, () =>
            {
                _updatingGameDataForm = true;
                try { _gameDataFormSnapshotJson = PrettyJson(entry.ToJsonString()); GameDataEntityEditor.Text = _gameDataFormSnapshotJson; }
                finally { _updatingGameDataForm = false; }
            }, _projectGameData is null ? null : ParseJsonObject(_projectGameData.DataJson, "Invalid Game Data.")["entityInstances"] as JsonArray));
        }
        catch (Exception ex) when (ex is GameDataFormatException or System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
        { GameDataFieldsPanel.Children.Add(new TextBlock { Text = "Select An Entry To Edit. If Advanced JSON Is Incomplete, Correct It There First.", TextWrapping = TextWrapping.Wrap }); }
    }

    private void GameDataEntityTypeList_SelectionChanged(object? sender, SelectionChangedEventArgs e) => RefreshGameDataControls();

    private void AddGameDataEntity_Click(object? sender, RoutedEventArgs e)
    {
        if (_projectGameData is null || GameDataEntityTypeList.SelectedItem is not GameDataEntityTypeItem type) return;
        try
        {
            var root = ParseJsonObject(_projectGameData.DataJson, "The saved game-data document is not a JSON object.");
            var entries = root["entityInstances"] as JsonArray ?? throw new GameDataFormatException("Game data requires an entityInstances array.");
            var id = $"{type.Id}-{Guid.NewGuid():N}"[..Math.Min(type.Id.Length + 9, type.Id.Length + 33)];
            var schema = ParseJsonObject(_activeGameSchema?.SchemaJson ?? string.Empty, "The active schema snapshot is not a JSON object.");
            entries.Add(GameDataEntryTemplateService.Create(schema, type.Id, id));
            SetGameDataDocument(root);
            RefreshGameDataView();
            GameDataEntityList.SelectedIndex = _gameDataEntityInstances.FindIndex(item => item.Id == id);
            GameDataStatusText.Text = $"Added a new {type.Name} entry with its required schema fields. Review the starter values, then validate and save.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Add game-data entity", ex);
            GameDataStatusText.Text = "Could not add the entry. See the diagnostic log.";
        }
    }

    private void RemoveGameDataEntity_Click(object? sender, RoutedEventArgs e)
    {
        var index = GameDataEntityList.SelectedIndex;
        if (_projectGameData is null || index < 0 || index >= _gameDataEntityInstances.Count) return;
        try
        {
            var root = ParseJsonObject(_projectGameData.DataJson, "The saved game-data document is not a JSON object.");
            var id = _gameDataEntityInstances[index].Id;
            var entries = root["entityInstances"] as JsonArray ?? throw new GameDataFormatException("Game data requires an entityInstances array.");
            var entryIndex = entries.Select((node, itemIndex) => (node, itemIndex)).FirstOrDefault(item => item.node is JsonObject entry && entry["id"]?.GetValue<string>() == id).itemIndex;
            if (entryIndex >= entries.Count || entries[entryIndex] is not JsonObject entry || entry["id"]?.GetValue<string>() != id) entryIndex = -1;
            if (entryIndex < 0) throw new GameDataFormatException("The selected entry no longer exists.");
            entries.RemoveAt(entryIndex);
            SetGameDataDocument(root);
            RefreshGameDataView();
            GameDataStatusText.Text = "Removed the selected entry. Validate and save to persist the change.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Remove game-data entity", ex);
            GameDataStatusText.Text = "Could not remove the entry. See the diagnostic log.";
        }
    }

    private void ApplyGameDataEntity_Click(object? sender, RoutedEventArgs e)
    {
        if (TryApplySelectedGameDataEntry(out var message))
            GameDataStatusText.Text = message;
        else
            GameDataStatusText.Text = message;
    }

    private void ApplyFullGameData_Click(object? sender, RoutedEventArgs e)
    {
        if (_projectGameData is null) return;
        try
        {
            var root = ParseJsonObject(GameDataJsonText.Text ?? string.Empty, "The full game-data editor must contain a JSON object.");
            SetGameDataDocument(root);
            RefreshGameDataView();
            GameDataStatusText.Text = "Applied full-document changes. Validate and save to persist them.";
        }
        catch (GameDataFormatException ex)
        {
            GameDataStatusText.Text = ex.Message;
        }
    }

    private async void ValidateAndSaveGameData_Click(object? sender, RoutedEventArgs e) => await SaveGameDataAsync();

    internal async Task SaveGameDataAsync()
    {
        if (_activeGameSchema is null || _projectGameData is null) return;
        if (!TryApplySelectedGameDataEntry(out var applyMessage))
        {
            GameDataStatusText.Text = applyMessage;
            return;
        }
        try
        {
            var validation = GameDataService.Validate(_activeGameSchema, _projectGameData);
            if (!validation.IsValid)
            {
                GameDataStatusText.Text = "Validation failed: " + string.Join(" ", validation.Issues.Select(issue => issue.Message));
                return;
            }
            ValidateAndSaveGameDataButton.IsEnabled = false;
            await _gameDataWorkspace.SaveGameDataAsync(_projectGameData);
            GameDataStatusText.Text = "Game data is valid and saved in the local database.";
            AppLog.Info($"Saved validated game data for project '{_projectGameData.ProjectId}'.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Save game data", ex);
            GameDataStatusText.Text = "Could not save game data. " + (ex is HttpRequestException ? ex.Message : "See the diagnostic log.");
        }
        finally
        {
            RefreshGameDataControls();
        }
    }

    private bool TryApplySelectedGameDataEntry(out string message)
    {
        message = "";
        var index = GameDataEntityList.SelectedIndex;
        if (_projectGameData is null || index < 0 || index >= _gameDataEntityInstances.Count)
        {
            message = "Select an entry before applying changes.";
            return false;
        }
        try
        {
            var edited = ParseJsonObject(GameDataEntityEditor.Text ?? string.Empty, "An entry must be a JSON object.");
            var id = edited["id"]?.GetValue<string>();
            var entityTypeId = edited["entityTypeId"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(entityTypeId) || edited["values"] is not JsonObject)
                throw new GameDataFormatException("An entry requires a non-empty id, an entityTypeId, and a values object.");
            if (_gameDataEntityTypes.All(type => type.Id != entityTypeId))
                throw new GameDataFormatException($"'{entityTypeId}' is not an entity type in the active schema.");
            var root = ParseJsonObject(_projectGameData.DataJson, "The saved game-data document is not a JSON object.");
            var entries = root["entityInstances"] as JsonArray ?? throw new GameDataFormatException("Game data requires an entityInstances array.");
            var originalId = _gameDataEntityInstances[index].Id;
            var entryIndex = entries.Select((node, itemIndex) => (node, itemIndex)).FirstOrDefault(item => item.node is JsonObject entry && entry["id"]?.GetValue<string>() == originalId).itemIndex;
            if (entryIndex >= entries.Count || entries[entryIndex] is not JsonObject entry || entry["id"]?.GetValue<string>() != originalId) entryIndex = -1;
            if (entryIndex < 0) throw new GameDataFormatException("The selected entry no longer exists.");
            if (entries.OfType<JsonObject>().Any(entry => entry["id"]?.GetValue<string>() == id && entry["id"]?.GetValue<string>() != originalId))
                throw new GameDataFormatException("Every entity entry needs a unique id.");
            entries[entryIndex] = edited;
            SetGameDataDocument(root);
            RefreshGameDataView();
            GameDataEntityList.SelectedIndex = _gameDataEntityInstances.FindIndex(item => item.Id == id);
            message = "Applied entry changes. Validate and save to persist them.";
            return true;
        }
        catch (GameDataFormatException ex)
        {
            message = ex.Message;
            return false;
        }
        catch (JsonException)
        {
            message = "The entry editor must contain complete JSON before changes can be applied.";
            return false;
        }
    }

    private void SetGameDataDocument(JsonObject root)
    {
        if (_projectGameData is null) return;
        _projectGameData = _projectGameData with { DataJson = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), UpdatedAt = DateTimeOffset.UtcNow };
    }

    private static JsonObject ParseJsonObject(string json, string message)
    {
        try { return JsonNode.Parse(json) as JsonObject ?? throw new GameDataFormatException(message); }
        catch (JsonException) { throw new GameDataFormatException(message); }
    }

    private void ClearProjectView()
    {
        SourceNotesList.SelectedIndex = -1;
        RuleList.SelectedIndex = -1;
        _projectRules.Clear();
        RuleList.ItemsSource = Array.Empty<ProjectRuleItem>();
        DraftText.Text = "Select a rule to review its wording and evidence.";
        QuestionsPanel.Children.Clear();
        QuestionHeading.Text = "";
        _workingRuleSet = null;
        _schemaProposal = null;
        _schemaTransitionReview = null;
        _activeGameSchema = null;
        _projectGameData = null;
        _pendingSchemaQuestion = null;
        _pendingSchemaQuestionRuleIds = Array.Empty<string>();
        ClearPendingStructureWork();
        _lastSchemaTranslationFailureDetail = null;
        _schemaChangeDiagnosticText = null;
        _schemaClarifications.Clear();
        _workingRules.Clear();
        WorkingRuleList.ItemsSource = Array.Empty<WorkingRuleListItem>();
        RefreshReconciliationView();
        WorkingRuleList.SelectedIndex = -1;
        WorkingRulesSummaryText.Text = "Process Sources, Then Use Add New Source Rules To Prepare Your Project Rules.";
        WorkingRulesStatusText.Text = "No Project Rules Are Loaded.";
        WorkingRuleText.Text = "Build or load a proposal to inspect its project-level rules and exact evidence.";
        _schemaQueueRuleIds.Clear();
        _deferredSchemaRuleIds.Clear();
        SchemaRuleGroupsPanel.Children.Clear();
        SchemaQueuePanel.Children.Clear();
        SchemaQueueText.Text = "No working rules are queued.";
        BuildSchemaButton.IsEnabled = false;
        StopSchemaQueueButton.IsEnabled = false;
        ClearSchemaQueueButton.IsEnabled = false;
        SchemaStatusText.Text = "Load a Working Rule Set, then select related rules to build a schema proposal.";
        SchemaText.Text = "No schema proposal is loaded.";
        SchemaQuestionText.Text = string.Empty;
        SchemaAnswerText.Text = string.Empty;
        SchemaQuestionPanel.IsVisible = false;
        _schemaChangeRequests.Clear();
        SchemaChangeTitleText.Text = string.Empty;
        SchemaChangeRuleText.Text = string.Empty;
        SchemaChangeRequestsText.Text = "No Schema Changes Have Been Requested.";
        ResumeSchemaChangeClarificationButton.IsVisible = false;
        ApplySchemaChangeButton.IsEnabled = false;
        _gameDataEntityTypes.Clear();
        _gameDataEntityInstances.Clear();
        GameDataEntityTypeList.ItemsSource = Array.Empty<GameDataEntityTypeItem>();
        GameDataEntityList.ItemsSource = Array.Empty<GameDataEntityInstanceItem>();
        GameDataEntityEditor.Text = "Select an entry or add one from a content type.";
        GameDataJsonText.Text = "Activate a schema to create a game-data document.";
        ActiveSchemaText.Text = "Activate a saved schema proposal to begin entering game data.";
        GameDataStatusText.Text = "No active schema is loaded.";
        SetGameDataEntryCapability(false, "Activate a saved schema proposal in the Schema workspace before adding game data.");
        RefreshGameDataControls();
        _contentProposalItems.Clear();
        _contentProposalDecisions.Clear();
        _contentApplications.Clear();
        _pendingContentApplicationProposalId = null;
        _contentBalanceProfiles.Clear();
        _contentExpansionQueue.Clear();
        _plannedContentExpansionStages.Clear();
        _contentExpansionRuns.Clear();
        _evaluationProposals.Clear();
        _evaluationDecisions.Clear();
        _contentExpansionGeneration++;
        _contentExpansionRunning = false;
        _stopContentExpansionRequested = false;
        _publicationSnapshots.Clear();
        _publicationEditions.Clear();
        _publicationEditorialProposals.Clear();
        _publicationEditorialDecisions.Clear();
        _publicationSectionPlan.Clear();
        _publicationEntityPlan.Clear();
        ContentProposalEntityTypeList.ItemsSource = Array.Empty<GameDataEntityTypeItem>();
        ContentProposalList.ItemsSource = Array.Empty<ContentProposalListItem>();
        ContentProposalRequestText.Text = string.Empty;
        ContentProposalEditor.Text = "Generated candidates and their validation results appear here.";
        ContentSchemaGapText.Text = "Select A Proposal To Review Whether The Active Schema Covers Its Request.";
        ContentGenerationContextText.Text = "No Generation Context Is Selected.";
        OpenSchemaForContentGapButton.IsVisible = false;
        ReevaluateContentProposalButton.IsVisible = false;
        ContentProposalDecisionNoteText.Text = string.Empty;
        ContentProposalDecisionHistoryText.Text = "No decisions recorded.";
        ContentDecisionGuidanceText.Text = "Enter An Optional Decision Note. Revision Guidance Will Be Moved To Designer Request For Regeneration.";
        ContentBalanceProfileEditor.Text = string.Empty;
        ContentBalanceProfileStatusText.Text = "Select A Content Type To Inspect Its Balance Profile.";
        ContentExpansionQueueList.ItemsSource = Array.Empty<ContentExpansionQueueItem>();
        ContentExpansionStatusText.Text = "No Expansion Queue Is Running.";
        ContentExpansionCountList.SelectedIndex = 1;
        ContentExpansionStageTypeList.ItemsSource = Array.Empty<GameDataEntityTypeItem>();
        ContentExpansionStageInstructionText.Text = string.Empty;
        ContentExpansionStageQuantityText.Text = "1";
        ContentExpansionRunNameText.Text = string.Empty;
        PlannedContentExpansionStageList.ItemsSource = Array.Empty<ContentExpansionStageListItem>();
        SavedContentExpansionRunList.ItemsSource = Array.Empty<ContentExpansionRunListItem>();
        ContentExpansionRunDetailText.Text = "Select A Saved Expansion Run To Review Its Stages And Progress.";
        ContentExpansionRunStatusText.Text = "No Multi-Type Expansion Run Is Selected.";
        EvaluationEntityTypeList.ItemsSource = Array.Empty<GameDataEntityTypeItem>();
        EvaluationGoalText.Text = string.Empty;
        EvaluationKindList.SelectedIndex = 0;
        EvaluationProposalList.ItemsSource = Array.Empty<EvaluationProposalListItem>();
        EvaluationProposalHeadingText.Text = "Select An Evaluation Proposal.";
        EvaluationProposalDetailText.Text = "Generated Candidate Details Appear Here.";
        EvaluationDecisionNoteText.Text = string.Empty;
        EvaluationAssistanceStatusText.Text = "Load A Project With An Active Schema And Working Rules.";
        ApproveEvaluationProposalButton.IsEnabled = false;
        RejectEvaluationProposalButton.IsEnabled = false;
        ReviseEvaluationProposalButton.IsEnabled = false;
        UseApprovedEvaluationProposalButton.IsEnabled = false;
        ContentReviewSchemaText.Text = "Load an active schema and Working Rule Set before creating a proposal.";
        ContentProposalStatusText.Text = "No proposal is selected.";
        GenerateContentProposalButton.Content = "Generate Proposal";
        PublicationSnapshotList.ItemsSource = Array.Empty<PublicationSnapshotListItem>();
        PublicationEditionList.ItemsSource = Array.Empty<PublicationEditionListItem>();
        PublicationSectionPlanList.ItemsSource = Array.Empty<PublicationSectionPlanItem>();
        PublicationEntityPlanList.ItemsSource = Array.Empty<PublicationSectionPlanItem>();
        PublicationEditorialTargetList.ItemsSource = Array.Empty<PublicationEditorialTargetListItem>();
        PublicationEditorialProposalList.ItemsSource = Array.Empty<PublicationEditorialProposalListItem>();
        PublicationEditorialGuidanceText.Text = string.Empty;
        PublicationEditorialSourceText.Text = "Select A Section To Inspect Its Exact Sources.";
        PublicationEditorialText.Text = "Select Or Generate A Section Draft.";
        PublicationEditorialDecisionText.Text = "No Designer Decision Recorded.";
        PublicationEditorialStatusText.Text = "Select A Snapshot To Begin Section Editing.";
        PublicationEditionTitleText.Text = string.Empty;
        PublicationEditionSubtitleText.Text = string.Empty;
        PublicationMarkdownText.Text = "No Publication Snapshot Or Edition Is Selected.";
        PublicationManifestText.Text = "No Manifest Is Selected.";
        PublicationStatusText.Text = "Load A Project To Build Or Review Publication Snapshots.";
        ProjectInventoryList.ItemsSource = Array.Empty<ProjectInventoryListItem>();
        ProjectInventoryObservationList.ItemsSource = Array.Empty<string>();
        InventoryCoverageList.ItemsSource = Array.Empty<InventoryCoverageItem>();
        RefreshInventoryCoverageDetails();
        ProjectInventoryStatusText.Text = "Load A Project To Build An Inventory.";
        ProjectInventorySummaryText.Text = "Build An Inventory To Inspect The Current Rules, Schema, Content, Evaluation, And Publication Coverage.";
        CreateProjectInventoryButton.IsEnabled = false;
        DevelopmentPlanList.ItemsSource = Array.Empty<DevelopmentPlanListItem>();
        DevelopmentRecommendationList.ItemsSource = Array.Empty<DevelopmentRecommendationListItem>();
        DevelopmentPlanDirectionText.Text = string.Empty;
        DevelopmentPlanGuidanceText.Text = string.Empty;
        DevelopmentPlanDetailText.Text = "Select A Saved Plan Or Generate One From The Latest Project Inventory.";
        DevelopmentRecommendationDetailText.Text = "Select A Recommendation To Review Its Evidence, Tradeoffs, Alternatives, And Any Difference Of Opinion.";
        DevelopmentPlanDecisionHistoryText.Text = "No Plan Is Selected.";
        ExpansionRequestList.ItemsSource = Array.Empty<ExpansionRequestListItem>();
        ExpansionRequestStatusText.Text = "Accept A Recommendation To Start A Traceable Expansion Request.";
        StartExpansionRequestButton.IsEnabled = false;
        SendExpansionToSchemaButton.IsEnabled = false;
        MarkExpansionNoSchemaButton.IsEnabled = false;
        DevelopmentPlanStatusText.Text = "Load A Project And Build An Inventory Before Generating A Development Plan.";
        GenerateDevelopmentPlanButton.IsEnabled = false;
        CreatePublicationSnapshotButton.IsEnabled = false;
        ExportPublicationMarkdownButton.IsEnabled = false;
        ExportPublicationManifestButton.IsEnabled = false;
        CreatePublicationEditionButton.IsEnabled = false;
        SavePublicationEditionButton.IsEnabled = false;
        ReadyPublicationEditionButton.IsEnabled = false;
        ExportPublicationEditionMarkdownButton.IsEnabled = false;
        ExportPublicationEditionManifestButton.IsEnabled = false;
        GeneratePublicationEditorialButton.IsEnabled = false;
        ApprovePublicationEditorialButton.IsEnabled = false;
        RejectPublicationEditorialButton.IsEnabled = false;
        RevisePublicationEditorialButton.IsEnabled = false;
        RefreshContentProposalControls();
    }

    private DesignSession? SessionFor(DesignSourceNote note) => _project?.Sessions.SingleOrDefault(session => session.SourceNotes.Any(source => source.Id == note.Id));
    private string StatusFor(DesignSourceNote note) => SessionFor(note) is not { LatestTurn: { } turn } ? "Not started" : turn.Action != RuleDraftAction.PresentDraft ? "Needs answers" : turn.Draft?.OpenQuestions.Count > 0 ? "Extraction needs review" : "Draft ready";
    private static string FormatDraft(StructuredRuleDraft draft) => $"{draft.Title}\n{draft.Intent}\n\n" + string.Join("\n\n", draft.Rules.Select(rule => $"{rule.Name} ({rule.Kind})\n{rule.Text}\n\nSource evidence:\n{string.Join("\n", rule.SourceSupport.Select(support => $"• {support.SourceNoteId}: “{support.Excerpt}”"))}"));
    private static string FormatRule(RuleStatement rule) => $"{rule.Name}\nType: {rule.Kind}\n\nProposed rule\n{rule.Text}\n\nSource evidence\n{string.Join("\n", rule.SourceSupport.Select(support => $"• {support.SourceNoteId}: “{support.Excerpt}”"))}";
    private static string FormatWorkingRule(WorkingRule rule) => $"{rule.Name}\nType: {rule.Kind}\n\nWorking rule\n{rule.AuthoritativeText}\n\nDerived from source drafts\n{string.Join("\n", rule.SourceDraftRules.Select(reference => $"- {reference.SessionId} / {reference.RuleId}"))}\n\nExact source evidence\n{string.Join("\n", rule.Evidence.Select(evidence => $"- {evidence.SourceNoteId} ({evidence.PassageId ?? "source text"}): {evidence.Excerpt}"))}\n\nOpen questions\n{(rule.OpenQuestions.Count == 0 ? "None" : string.Join("\n", rule.OpenQuestions.Select(question => $"- {question}")))}\n\nSchema hints\n{(rule.SchemaHints.Count == 0 ? "None" : string.Join("\n", rule.SchemaHints.Select(hint => $"- {hint.Kind}: {hint.SuggestedName} - {hint.Rationale}")))}";
    private static string FormatSchemaClarifications(IReadOnlyList<SchemaClarification>? clarifications) => clarifications is not { Count: > 0 }
        ? "None"
        : string.Join("\n\n", clarifications.Select((clarification, index) => $"{index + 1}. Question: {clarification.Question}\nAnswer: {clarification.Answer}"));
    private IDesignProjectStore ProjectStore() => _projectStore;
    private IWorkingRuleSetStore WorkingRuleStore() => _workingRuleStore;
    private IProjectSchemaProposalStore SchemaProposalStore() => _schemaProposalStore;
    private IProjectSchemaChangeRequestStore SchemaChangeRequestStore() => _schemaChangeRequestStore;
    private static string Preview(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "No model response was received.";
        var display = text;
        try
        {
            using var document = JsonDocument.Parse(text);
            display = JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException) { /* Preserve malformed model output exactly for diagnosis. */ }
        return display.Length > 6000 ? display[..6000] + "\n[truncated]" : display;
    }
    private static string PrettyJson(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException) { return text; }
    }
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (_cleanUpOnClose && !_shutdownCleanupFinished)
        {
            e.Cancel = true;
            if (!_shutdownCleanupStarted)
            {
                _shutdownCleanupStarted = true;
                _inactivityTimer.Stop();
                _ = CompleteShutdownCleanupAsync();
            }
            return;
        }
        base.OnClosing(e);
    }

    private async Task CompleteShutdownCleanupAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try { await EndIncompleteSessionsOnCloseAsync(timeout.Token); }
        catch (OperationCanceledException) { AppLog.Info("Application-close housekeeping reached its time limit; shutdown continued."); }
        catch (Exception ex) { AppLog.Error("End incomplete sessions on application close", ex); }
        finally
        {
            _shutdownCleanupFinished = true;
            AppLog.Info("Application close housekeeping finished; completing shutdown.");
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _inactivityTimer.Stop();
        _http.Dispose();
        _apiHttp.Dispose();
        base.OnClosed(e);
    }

    private async Task EndIncompleteSessionsOnCloseAsync(CancellationToken cancellationToken)
    {
        var store = ProjectStore();
        var endedCount = 0;
        foreach (var summary in await store.ListAsync(cancellationToken))
        {
            var project = await store.LoadAsync(summary.Id, cancellationToken);
            if (project is null) continue;
            var cleaned = DesignProjectService.EndIncompleteSessions(project);
            if (ReferenceEquals(cleaned, project)) continue;
            endedCount += project.Sessions.Count - cleaned.Sessions.Count;
            await store.SaveAsync(cleaned, cancellationToken);
        }
        if (endedCount > 0) AppLog.Info($"Ended {endedCount} incomplete design session(s) when the application closed.");
    }

    private sealed record SourceListItem(DesignSourceNote Note, string Status) { public override string ToString() => $"{Note.Origin?.DisplayName ?? Note.Id} — {Status}"; }
    private sealed record ProjectRuleItem(string SessionId, string SourceName, RuleStatement Rule)
    {
        public override string ToString() => $"{Rule.Name} — {SourceName}";
    }
    private sealed record WorkingRuleListItem(WorkingRule Rule)
    {
        public override string ToString() => Rule.Name;
    }
    private sealed record ProjectListItem(DesignProjectSummary Project)
    {
        public override string ToString() => Project.Name;
    }
    private sealed record GameDataEntityTypeItem(string Id, string Name)
    {
        public override string ToString() => Name;
    }
    private sealed record GameDataEntityInstanceItem(string Id, string EntityTypeId, string EntityTypeName, string? DisplayName = null)
    {
        public override string ToString() => string.IsNullOrWhiteSpace(DisplayName) ? $"Unnamed {EntityTypeName} ({Id[^Math.Min(6, Id.Length)..]})" : $"{DisplayName} ({EntityTypeName})";
    }
    private sealed record ContentProposalListItem(ContentProposal Proposal, string State)
    {
        public override string ToString() => $"{Proposal.Candidate["id"]?.GetValue<string>() ?? Proposal.EntityTypeId} - {Proposal.EntityTypeId} v{Proposal.Version} - {State}";
    }
    private sealed class ContentExpansionQueueItem(int index)
    {
        public int Index { get; } = index;
        public string Status { get; set; } = "Waiting";
        public string? ProposalId { get; set; }
        public override string ToString() => $"{Index}. {Status}";
    }
    private sealed record ContentExpansionStageListItem(ContentExpansionStage Stage, string TypeName)
    {
        public override string ToString() => $"{TypeName} × {Stage.Quantity} — Depends On: {(Stage.DependsOnStageIds.Count == 0 ? "None" : string.Join(", ", Stage.DependsOnStageIds))}";
    }
    private sealed record ContentExpansionRunListItem(ContentExpansionRunWorkspaceItem Workspace)
    {
        public override string ToString() => $"{Workspace.Run.Name} — {(Workspace.Progress.IsComplete ? "Complete" : Workspace.Progress.NextStageId is not null ? "Ready" : Workspace.Progress.HasRejections ? "Stopped By Rejection" : "Awaiting Review")}";
    }
    private sealed record EvaluationProposalListItem(EvaluationAssistanceProposal Proposal, EvaluationProposalDecisionKind? Decision)
    {
        public override string ToString() => $"{Proposal.Summary} — {Proposal.Kind} — {Decision?.ToString() ?? "Awaiting Review"}";
    }
    private sealed record PublicationSnapshotListItem(PublicationSnapshot Snapshot)
    {
        public override string ToString() => $"{Snapshot.CreatedAt.LocalDateTime:g} - Rules r{Snapshot.WorkingRuleSetRevision} / Schema r{Snapshot.ActiveGameSchemaRevision}";
    }

    private sealed record ProjectInventoryListItem(ProjectInventory Inventory)
    {
        public override string ToString() => $"Revision {Inventory.Revision} — {Inventory.CapturedAt.LocalDateTime:g}";
    }
    private sealed record DevelopmentPlanListItem(DevelopmentPlanProposal Plan)
    {
        public override string ToString() => $"Version {Plan.Version} — Inventory r{Plan.InventoryRevision} — {Plan.CreatedAt.LocalDateTime:g}";
    }
    private sealed record DevelopmentRecommendationListItem(DevelopmentRecommendation Recommendation, DevelopmentRecommendationDecisionKind? Decision)
    {
        public override string ToString() => $"{Recommendation.Priority} — {Recommendation.Title} — {Decision?.ToString() ?? "Undecided"}";
    }
    private sealed record ExpansionRequestListItem(ExpansionRequest Request, ExpansionRequestProgress? Progress)
    {
        public override string ToString() => $"{Request.Title} - {Progress?.Stage.ToString() ?? "Status Unavailable"}";
    }
    private sealed record PublicationEditionListItem(PublicationEdition Edition)
    {
        public override string ToString() => $"{Edition.Title} - r{Edition.Revision} ({Edition.State})";
    }
    private string EditorialTargetStatus(PublicationEditorialTarget target)
    {
        var proposal = _publicationEditorialProposals.Where(proposal => proposal.SnapshotId == SelectedPublicationSnapshot?.Id && proposal.TargetSectionId == target.Id).OrderByDescending(proposal => proposal.CreatedAt).FirstOrDefault();
        if (proposal is null) return "Original Text";
        var decision = _publicationEditorialDecisions.Where(decision => decision.ProposalId == proposal.Id).OrderByDescending(decision => decision.CreatedAt).FirstOrDefault();
        return decision?.Kind == PublicationEditorialDecisionKind.Approved ? "Approved Prose" : "Draft Needs Review";
    }
    private sealed record PublicationEditorialTargetListItem(PublicationEditorialTarget Target, string Status = "")
    {
        public override string ToString() => $"{Target.Title} ({Target.SourceUnitIds.Count} Source Unit(s)) — {Status}";
    }
    private sealed record PublicationEditorialProposalListItem(PublicationEditorialProposal Proposal)
    {
        public override string ToString() => $"{Proposal.TargetSectionId} - Revision {Proposal.Revision}";
    }
    private sealed class PublicationSectionPlanItem(string id, string title, bool included)
    {
        public string Id { get; } = id;
        public string Title { get; } = title;
        public bool Included { get; set; } = included;
        public override string ToString() => $"{(Included ? "Included" : "Omitted")} - {Title}";
    }
    private sealed class CapturingClient(ILanguageModelClient inner) : ILanguageModelClient
    {
        public string DiagnosticId { get; } = Guid.NewGuid().ToString("N")[..8];
        public LlmChatResponse? Last { get; private set; }
        public async Task<LlmChatResponse> CompleteAsync(LlmChatRequest request, CancellationToken cancellationToken = default)
        {
            Last = null;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            AppLog.Info($"Model Request {DiagnosticId}: MessageCount={request.Messages.Count}; MessageCharacters={request.Messages.Sum(message => message.Content.Length)}; FormatCharacters={request.ResponseSchema?.ToJsonString().Length ?? 0}; OutputTokenLimit={request.MaxOutputTokens}.");
            try
            {
                var response = await inner.CompleteAsync(request, cancellationToken);
                Last = response;
                var reason = response.FinishReason is "stop" or "length" ? response.FinishReason : response.FinishReason is null ? "unknown" : "other";
                var model = response.Model.Length <= 120 && response.Model.All(character => char.IsLetterOrDigit(character) || "._:/-".Contains(character)) ? response.Model : "other";
                AppLog.Info($"Model Response {DiagnosticId}: Model={model}; ElapsedMs={timer.ElapsedMilliseconds}; ResponseCharacters={response.Content.Length}; InputTokens={response.Usage?.InputTokens}; OutputTokens={response.Usage?.OutputTokens}; FinishReason={reason}.");
                return response;
            }
            catch
            {
                AppLog.Info($"Model Request {DiagnosticId} Failed: ElapsedMs={timer.ElapsedMilliseconds}; No Usable Completion Metadata.");
                throw;
            }
        }
    }
}
