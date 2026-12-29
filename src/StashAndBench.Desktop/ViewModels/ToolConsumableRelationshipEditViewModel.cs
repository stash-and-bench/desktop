using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Results;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class ToolConsumableRelationshipEditViewModel
    : EditorViewModelBase
{
    private const int MaxNotesLength = 4000;
    private readonly IWorkshopService _workshop;
    private readonly TimeProvider _timeProvider;
    private readonly IUserDialogService _dialogs;
    private CancellationTokenSource? _searchDebounce;
    private long _candidateRequestVersion;
    private bool _isSearchPending;
    private RelationshipEditorOrigin _origin;
    private bool _isEditMode;
    private bool _suppressSearch;
    private int _toolId;
    private int _consumableId;
    private ToolConsumableRelationshipType _originalRelationshipType;
    private string _endpointName = string.Empty;

    [ObservableProperty]
    private string? searchText;

    [ObservableProperty]
    private ToolConsumableRelationshipTypeOption? selectedRelationshipType;

    [ObservableProperty]
    private ConsumableRelationshipCandidateViewModel?
        selectedConsumableCandidate;

    [ObservableProperty]
    private ToolRelationshipCandidateViewModel? selectedToolCandidate;

    [ObservableProperty]
    private string? notes;

    [ObservableProperty]
    private string endpointSummary = string.Empty;

    [ObservableProperty]
    private string? relationshipTypeValidationMessage;

    [ObservableProperty]
    private string? candidateValidationMessage;

    [ObservableProperty]
    private string? notesValidationMessage;

    [ObservableProperty]
    private string? formValidationMessage;

    [ObservableProperty]
    private string statusText = "Ready";

    public ToolConsumableRelationshipEditViewModel(
        IWorkshopService workshop,
        IUserDialogService dialogs,
        TimeProvider timeProvider)
        : base("Add Relationship", "Connect a tool and material")
    {
        _workshop = workshop;
        _dialogs = dialogs;
        _timeProvider = timeProvider;

        AddRelationshipType(ToolConsumableRelationshipType.Required);
        AddRelationshipType(ToolConsumableRelationshipType.ReplacementPart);
        AddRelationshipType(ToolConsumableRelationshipType.Recommended);
        AddRelationshipType(ToolConsumableRelationshipType.Compatible);
        SelectedRelationshipType = RelationshipTypes[0];
        AcceptDraft();
    }

    public event EventHandler<ToolConsumableRelationshipSavedEventArgs>? Saved;

    public event EventHandler<ToolConsumableRelationshipCanceledEventArgs>?
        CancelRequested;

    public ObservableCollection<ToolConsumableRelationshipTypeOption>
        RelationshipTypes
    { get; } = new();

    public ObservableCollection<ConsumableRelationshipCandidateViewModel>
        ConsumableCandidates
    { get; } = new();

    public ObservableCollection<ToolRelationshipCandidateViewModel>
        ToolCandidates
    { get; } = new();

    public bool IsEditMode => _isEditMode;

    public bool IsAddMode => !_isEditMode;

    public bool ShowsConsumableCandidates =>
        !_isEditMode && _origin == RelationshipEditorOrigin.Tool;

    public bool ShowsToolCandidates =>
        !_isEditMode && _origin == RelationshipEditorOrigin.Consumable;

    public bool HasConsumableCandidates => ConsumableCandidates.Count > 0;

    public bool HasNoConsumableCandidates =>
        ConsumableCandidates.Count == 0 && !IsBusy && !_isSearchPending;

    public bool HasToolCandidates => ToolCandidates.Count > 0;

    public bool HasNoToolCandidates => ToolCandidates.Count == 0 && !IsBusy && !_isSearchPending;

    public string EmptySearchMessage =>
        $"No matching {(ShowsConsumableCandidates ? "materials" : "tools")}. "
        + "Try a different search or relationship type. Items already linked with this type are excluded; "
        + "the same pair can use another type.";

    public string SaveButtonText =>
        _isEditMode ? "Save changes" : ShowsConsumableCandidates ? "Link material" : "Link tool";

    public string SearchPlaceholder => ShowsConsumableCandidates
        ? "Name, manufacturer, or product code"
        : "Tool name, manufacturer, or product code";

    public async Task<bool> StartAddForToolAsync(
        int toolId,
        string toolName,
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;
        ToolDetailsDto? tool;
        try { tool = await _workshop.GetToolDetailsAsync(toolId, cancellationToken); }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return false;
            await _dialogs.ShowErrorAsync("Could not load tool", "The selected tool could not be loaded. Try again.", ex);
            return false;
        }
        if (!operation.IsCurrent) return false;
        if (tool is null)
        {
            await _dialogs.ShowErrorAsync("Tool not found", "The selected tool no longer exists.");
            return false;
        }
        _origin = RelationshipEditorOrigin.Tool;
        _isEditMode = false;
        _toolId = toolId;
        _consumableId = 0;
        _endpointName = tool.Name;
        ResetForm();
        EndpointSummary = $"Tool: {tool.Name}";
        UpdatePageText();
        if (!await RefreshCandidatesCoreAsync(cancellationToken, operation)) return false;
        if (!operation.IsCurrent) return false;
        AcceptDraft();
        return true;
    }

    public async Task<bool> StartAddForConsumableAsync(
        int consumableId,
        string consumableName,
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;
        ConsumableDetailsDto? consumable;
        try { consumable = await _workshop.GetConsumableDetailsAsync(consumableId, cancellationToken); }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return false;
            await _dialogs.ShowErrorAsync("Could not load material", "The selected material could not be loaded. Try again.", ex);
            return false;
        }
        if (!operation.IsCurrent) return false;
        if (consumable is null)
        {
            await _dialogs.ShowErrorAsync("Material not found", "The selected material no longer exists.");
            return false;
        }
        _origin = RelationshipEditorOrigin.Consumable;
        _isEditMode = false;
        _toolId = 0;
        _consumableId = consumableId;
        _endpointName = consumable.Name;
        ResetForm();
        EndpointSummary = $"Material: {consumable.Name}";
        UpdatePageText();
        if (!await RefreshCandidatesCoreAsync(cancellationToken, operation)) return false;
        if (!operation.IsCurrent) return false;
        AcceptDraft();
        return true;
    }

    public Task<bool> StartEditAsync(
        ToolConsumableRelationshipDto relationship,
        RelationshipEditorOrigin origin,
        CancellationToken cancellationToken = default) =>
        LoadRelationshipAsync(relationship.ToolId, relationship.ConsumableId,
            relationship.RelationshipType, origin, cancellationToken);

    private async Task<bool> LoadRelationshipAsync(int toolId, int consumableId,
        ToolConsumableRelationshipType type, RelationshipEditorOrigin origin,
        CancellationToken cancellationToken)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        try
        {
            var relationships = await _workshop.ListToolConsumableRelationshipsForToolAsync(
                toolId, operation.Token);
            if (!operation.IsCurrent) return false;
            var current = relationships.FirstOrDefault(x => x.ConsumableId == consumableId
                && x.RelationshipType == type);
            if (current is null)
            {
                await _dialogs.ShowErrorAsync("Relationship not found", "The selected relationship no longer exists.");
                return false;
            }
            ApplyRelationship(current, origin);
            AcceptDraft();
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return false;
            await _dialogs.ShowErrorAsync("Could not load relationship",
                "The selected relationship could not be loaded. Try again.", ex);
            return false;
        }
    }

    private void ApplyRelationship(
        ToolConsumableRelationshipDto relationship,
        RelationshipEditorOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(relationship);

        _suppressSearch = true;
        try
        {
            _origin = origin;
            _isEditMode = true;
            _toolId = relationship.ToolId;
            _consumableId = relationship.ConsumableId;
            _originalRelationshipType = relationship.RelationshipType;
            SearchText = null;
            ConsumableCandidates.Clear();
            ToolCandidates.Clear();
            SelectedConsumableCandidate = null;
            SelectedToolCandidate = null;
            SelectedRelationshipType = RelationshipTypes.First(
                option =>
                    option.RelationshipType == relationship.RelationshipType);
            Notes = relationship.Notes;
            EndpointSummary =
                $"{relationship.ToolName} ↔ {relationship.ConsumableName}";
            ClearValidation();
            StatusText = "Ready";
        }
        finally
        {
            _suppressSearch = false;
        }

        UpdatePageText();
    }

    [RelayCommand]
    private Task RefreshCandidatesAsync(CancellationToken cancellationToken)
    {
        // An explicit refresh supersedes the scheduled search as well as its response.
        _searchDebounce?.Cancel();
        _searchDebounce?.Dispose();
        _searchDebounce = null;
        return RefreshCandidatesCoreAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Save", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        ClearValidation();

        if (SelectedRelationshipType is null)
        {
            RelationshipTypeValidationMessage = "Relationship type is required.";
        }

        if (Notes?.Trim().Length > MaxNotesLength)
        {
            NotesValidationMessage =
                $"Notes must be {MaxNotesLength} characters or fewer.";
        }

        if (!_isEditMode && ShowsConsumableCandidates
            && (SelectedConsumableCandidate is null || !ConsumableCandidates.Contains(SelectedConsumableCandidate)))
        {
            CandidateValidationMessage = "Select a material.";
        }

        if (!_isEditMode && ShowsToolCandidates
            && (SelectedToolCandidate is null || !ToolCandidates.Contains(SelectedToolCandidate)))
        {
            CandidateValidationMessage = "Select a tool.";
        }

        if (RelationshipTypeValidationMessage is not null
            || NotesValidationMessage is not null
            || CandidateValidationMessage is not null)
        {
            StatusText = "Fix validation errors";
            return;
        }

        var toolId = _isEditMode || ShowsConsumableCandidates
            ? _toolId
            : SelectedToolCandidate!.Id;
        var consumableId = _isEditMode || ShowsToolCandidates
            ? _consumableId
            : SelectedConsumableCandidate!.Id;
        var relationship = new ToolConsumable
        {
            ToolId = toolId,
            ConsumableId = consumableId,
            RelationshipType =
                SelectedRelationshipType!.RelationshipType,
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim()
        };

        StatusText = "Saving relationship";
        try
        {
            var result = _isEditMode
                ? await _workshop.UpdateToolConsumableAsync(
                    toolId,
                    consumableId,
                    _originalRelationshipType,
                    relationship,
                    cancellationToken)
                : await _workshop.AddToolConsumableAsync(
                    relationship,
                    cancellationToken);

            if (!operation.IsCurrent) return;
            if (result.IsMissing)
            {
                FormValidationMessage =
                    "The relationship no longer exists.";
                StatusText = "Relationship not found";
                return;
            }

            if (!result.IsSuccess)
            {
                ApplyValidationErrors(result.Validation.Errors);
                FormValidationMessage ??= string.Join(
                    " ",
                    result.Validation.Errors.Select(error => error.Message));
                StatusText = "Fix validation errors";
                return;
            }

            StatusText = "Relationship saved";
            _toolId = toolId;
            _consumableId = consumableId;
            _isEditMode = true;
            _originalRelationshipType = relationship.RelationshipType;
            CompleteSave(() => Saved?.Invoke(
                this,
                new ToolConsumableRelationshipSavedEventArgs(
                    toolId,
                    consumableId,
                    _origin)));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            FormValidationMessage =
                "The relationship could not be saved. Review the selection and try again.";
            StatusText = "Could not save relationship";
            await _dialogs.ShowErrorAsync(
                "Could not save relationship",
                FormValidationMessage,
                ex);
        }
    }

    [RelayCommand]
    private async Task ResetAsync(CancellationToken cancellationToken)
    {
        if (!await CanLeaveAsync(_dialogs, "reset this form")) return;
        if (_isEditMode)
            await LoadRelationshipAsync(_toolId, _consumableId, _originalRelationshipType,
                _origin, cancellationToken);
        else if (_origin == RelationshipEditorOrigin.Tool)
            await StartAddForToolAsync(_toolId, _endpointName, cancellationToken);
        else
            await StartAddForConsumableAsync(_consumableId, _endpointName, cancellationToken);
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!await CanLeaveAsync(_dialogs, "leave this editor")) return;
        var args = new ToolConsumableRelationshipCanceledEventArgs(_toolId, _consumableId, _origin);
        EndSession();
        CancelRequested?.Invoke(
            this,
            args);
    }

    private async Task<bool> RefreshCandidatesCoreAsync(
        CancellationToken cancellationToken, EditorOperation? loadOperation = null)
    {
        using var searchOperation = loadOperation is null ? BeginSearch(cancellationToken) : null;
        var operation = loadOperation ?? searchOperation;
        if (operation is null) return false;
        cancellationToken = operation.Token;
        if (_isEditMode || SelectedRelationshipType is null)
        {
            return false;
        }

        var version = ++_candidateRequestVersion;
        var origin = _origin;
        var toolId = _toolId;
        var consumableId = _consumableId;
        var type = SelectedRelationshipType.RelationshipType;
        var search = SearchText;
        bool IsCurrent() => operation.IsCurrent && version == _candidateRequestVersion
            && !_isEditMode && origin == _origin && toolId == _toolId && consumableId == _consumableId
            && type == SelectedRelationshipType?.RelationshipType && search == SearchText;
        _isSearchPending = true;
        ConsumableCandidates.Clear();
        ToolCandidates.Clear();
        SelectedConsumableCandidate = null;
        SelectedToolCandidate = null;
        NotifyCandidateStateChanged();
        StatusText = "Searching";
        CandidateValidationMessage = null;
        FormValidationMessage = null;
        try
        {
            if (origin == RelationshipEditorOrigin.Tool)
            {
                var candidates =
                    await _workshop.SearchConsumableRelationshipCandidatesAsync(
                        toolId,
                        type,
                        search,
                        cancellationToken);
                if (!IsCurrent()) return false;
                ConsumableCandidates.Clear();
                foreach (var candidate in candidates)
                {
                    ConsumableCandidates.Add(
                        new ConsumableRelationshipCandidateViewModel(candidate));
                }

                SelectedConsumableCandidate = null;
            }
            else
            {
                var candidates =
                    await _workshop.SearchToolRelationshipCandidatesAsync(
                        consumableId,
                        type,
                        search,
                        cancellationToken);
                if (!IsCurrent()) return false;
                ToolCandidates.Clear();
                foreach (var candidate in candidates)
                {
                    ToolCandidates.Add(
                        new ToolRelationshipCandidateViewModel(candidate));
                }

                SelectedToolCandidate = null;
            }

            var count = origin == RelationshipEditorOrigin.Tool ? ConsumableCandidates.Count : ToolCandidates.Count;
            StatusText = count == 0 ? EmptySearchMessage
                : $"Showing {count} matching items (up to 50). Already-linked types are excluded.";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!IsCurrent()) return false;
            FormValidationMessage =
                "Relationship candidates could not be searched.";
            StatusText = "Could not search";
            await _dialogs.ShowErrorAsync(
                "Could not search relationships",
                FormValidationMessage,
                ex);
            return false;
        }
        finally
        {
            if (operation.OwnsSession && version == _candidateRequestVersion)
            {
                _isSearchPending = false;
                if (cancellationToken.IsCancellationRequested) StatusText = "Search canceled. Refresh to try again.";
                NotifyCandidateStateChanged();
            }
        }
    }

    private void RequestCandidateRefresh()
    {
        if (_suppressSearch || _isEditMode || (_toolId <= 0 && _consumableId <= 0))
        {
            return;
        }

        InvalidateCandidateSearch();
        if (!IsSessionReady) return;
        _isSearchPending = true;
        StatusText = "Searching";
        NotifyCandidateStateChanged();
        _searchDebounce = new CancellationTokenSource();
        _ = RefreshAfterDelayAsync(_searchDebounce.Token);
    }

    private async Task RefreshAfterDelayAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), _timeProvider, cancellationToken);
            await RefreshCandidatesCoreAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ResetForm()
    {
        _suppressSearch = true;
        try
        {
            _originalRelationshipType =
                ToolConsumableRelationshipType.Required;
            SearchText = null;
            SelectedRelationshipType = RelationshipTypes[0];
            SelectedConsumableCandidate = null;
            SelectedToolCandidate = null;
            ConsumableCandidates.Clear();
            ToolCandidates.Clear();
            Notes = null;
            ClearValidation();
            StatusText = "Ready";
        }
        finally
        {
            _suppressSearch = false;
        }
    }

    private void UpdatePageText()
    {
        Title = _isEditMode ? "Edit link" : ShowsConsumableCandidates ? "Link material" : "Link tool";
        Subtitle = _isEditMode
            ? "Update relationship type or notes"
            : "Connect a tool and material";
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(IsAddMode));
        OnPropertyChanged(nameof(ShowsConsumableCandidates));
        OnPropertyChanged(nameof(ShowsToolCandidates));
        OnPropertyChanged(nameof(SaveButtonText));
        OnPropertyChanged(nameof(SearchPlaceholder));
        NotifyCandidateStateChanged();
    }

    private void ApplyValidationErrors(
        IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(ToolConsumable.RelationshipType):
                    RelationshipTypeValidationMessage = error.Message;
                    break;
                case nameof(ToolConsumable.Notes):
                    NotesValidationMessage = error.Message;
                    break;
                case nameof(ToolConsumable.ToolId):
                case nameof(ToolConsumable.ConsumableId):
                    CandidateValidationMessage = error.Message;
                    break;
                default:
                    FormValidationMessage = error.Message;
                    break;
            }
        }
    }

    private void ClearValidation()
    {
        RelationshipTypeValidationMessage = null;
        CandidateValidationMessage = null;
        NotesValidationMessage = null;
        FormValidationMessage = null;
    }

    private void NotifyCandidateStateChanged()
    {
        OnPropertyChanged(nameof(HasConsumableCandidates));
        OnPropertyChanged(nameof(HasNoConsumableCandidates));
        OnPropertyChanged(nameof(HasToolCandidates));
        OnPropertyChanged(nameof(HasNoToolCandidates));
        OnPropertyChanged(nameof(EmptySearchMessage));
    }

    private void InvalidateCandidateSearch()
    {
        ++_candidateRequestVersion;
        _searchDebounce?.Cancel();
        _searchDebounce?.Dispose();
        _searchDebounce = null;
        _isSearchPending = false;
        ConsumableCandidates.Clear();
        ToolCandidates.Clear();
        SelectedConsumableCandidate = null;
        SelectedToolCandidate = null;
        ClearValidation();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy)) NotifyCandidateStateChanged();
    }

    private void AddRelationshipType(
        ToolConsumableRelationshipType relationshipType)
    {
        RelationshipTypes.Add(
            new ToolConsumableRelationshipTypeOption(
                relationshipType.ToDisplayName(),
                relationshipType));
    }

    partial void OnSearchTextChanged(string? value) =>
        RequestCandidateRefresh();

    partial void OnSelectedRelationshipTypeChanged(
        ToolConsumableRelationshipTypeOption? value) =>
        RequestCandidateRefresh();

    protected override object?[] CaptureDraft() =>
    [
        SelectedRelationshipType?.RelationshipType, Text(Notes),
        SelectedConsumableCandidate?.Id, SelectedToolCandidate?.Id
    ];

    protected override Task SaveDraftAsync(CancellationToken cancellationToken) => SaveAsync(cancellationToken);

    protected override void OnSessionEnded()
    {
        InvalidateCandidateSearch();
        ResetForm();
        _toolId = 0;
        _consumableId = 0;
        _isEditMode = false;
        EndpointSummary = string.Empty;
        UpdatePageText();
    }
}

public enum RelationshipEditorOrigin
{
    Tool = 0,
    Consumable = 1
}

public sealed class ToolConsumableRelationshipSavedEventArgs : EventArgs
{
    public ToolConsumableRelationshipSavedEventArgs(
        int toolId,
        int consumableId,
        RelationshipEditorOrigin origin)
    {
        ToolId = toolId;
        ConsumableId = consumableId;
        Origin = origin;
    }

    public int ToolId { get; }

    public int ConsumableId { get; }

    public RelationshipEditorOrigin Origin { get; }
}

public sealed class ToolConsumableRelationshipCanceledEventArgs : EventArgs
{
    public ToolConsumableRelationshipCanceledEventArgs(
        int toolId,
        int consumableId,
        RelationshipEditorOrigin origin)
    {
        ToolId = toolId;
        ConsumableId = consumableId;
        Origin = origin;
    }

    public int ToolId { get; }

    public int ConsumableId { get; }

    public RelationshipEditorOrigin Origin { get; }
}
