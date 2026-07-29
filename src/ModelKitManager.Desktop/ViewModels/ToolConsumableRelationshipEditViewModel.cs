using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Results;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ToolConsumableRelationshipEditViewModel
    : PageViewModelBase
{
    private const int MaxNotesLength = 4000;
    private readonly IWorkshopService _workshop;
    private readonly IUserDialogService _dialogs;
    private CancellationTokenSource? _searchDebounce;
    private RelationshipEditorOrigin _origin;
    private bool _isEditMode;
    private bool _suppressSearch;
    private int _toolId;
    private int _consumableId;
    private ToolConsumableRelationshipType _originalRelationshipType;

    [ObservableProperty]
    private bool isBusy;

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
        IUserDialogService dialogs)
        : base("Add Relationship", "Connect a tool and consumable")
    {
        _workshop = workshop;
        _dialogs = dialogs;

        AddRelationshipType(ToolConsumableRelationshipType.Required);
        AddRelationshipType(ToolConsumableRelationshipType.ReplacementPart);
        AddRelationshipType(ToolConsumableRelationshipType.Recommended);
        AddRelationshipType(ToolConsumableRelationshipType.Compatible);
        SelectedRelationshipType = RelationshipTypes[0];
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
        ConsumableCandidates.Count == 0 && !IsBusy;

    public bool HasToolCandidates => ToolCandidates.Count > 0;

    public bool HasNoToolCandidates => ToolCandidates.Count == 0 && !IsBusy;

    public string SaveButtonText =>
        _isEditMode ? "Save relationship" : "Add relationship";

    public string SearchPlaceholder => ShowsConsumableCandidates
        ? "Name, manufacturer, or product code"
        : "Tool name, manufacturer, or product code";

    public async Task StartAddForToolAsync(
        int toolId,
        string toolName,
        CancellationToken cancellationToken = default)
    {
        _origin = RelationshipEditorOrigin.Tool;
        _isEditMode = false;
        _toolId = toolId;
        _consumableId = 0;
        ResetForm();
        EndpointSummary = $"Tool: {toolName}";
        UpdatePageText();
        await RefreshCandidatesAsync(cancellationToken);
    }

    public async Task StartAddForConsumableAsync(
        int consumableId,
        string consumableName,
        CancellationToken cancellationToken = default)
    {
        _origin = RelationshipEditorOrigin.Consumable;
        _isEditMode = false;
        _toolId = 0;
        _consumableId = consumableId;
        ResetForm();
        EndpointSummary = $"Consumable: {consumableName}";
        UpdatePageText();
        await RefreshCandidatesAsync(cancellationToken);
    }

    public void StartEdit(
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
    private Task RefreshCandidatesAsync(CancellationToken cancellationToken) =>
        RefreshCandidatesCoreAsync(cancellationToken);

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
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
            && SelectedConsumableCandidate is null)
        {
            CandidateValidationMessage = "Select a consumable.";
        }

        if (!_isEditMode && ShowsToolCandidates && SelectedToolCandidate is null)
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

        IsBusy = true;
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
            Saved?.Invoke(
                this,
                new ToolConsumableRelationshipSavedEventArgs(
                    toolId,
                    consumableId,
                    _origin));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            FormValidationMessage =
                "The relationship could not be saved. Review the selection and try again.";
            StatusText = "Could not save relationship";
            await _dialogs.ShowErrorAsync(
                "Could not save relationship",
                FormValidationMessage,
                ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CancelRequested?.Invoke(
            this,
            new ToolConsumableRelationshipCanceledEventArgs(
                _toolId,
                _consumableId,
                _origin));
    }

    private async Task RefreshCandidatesCoreAsync(
        CancellationToken cancellationToken)
    {
        if (_isEditMode || SelectedRelationshipType is null)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Searching";
        CandidateValidationMessage = null;
        try
        {
            if (ShowsConsumableCandidates)
            {
                var candidates =
                    await _workshop.SearchConsumableRelationshipCandidatesAsync(
                        _toolId,
                        SelectedRelationshipType.RelationshipType,
                        SearchText,
                        cancellationToken);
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
                        _consumableId,
                        SelectedRelationshipType.RelationshipType,
                        SearchText,
                        cancellationToken);
                ToolCandidates.Clear();
                foreach (var candidate in candidates)
                {
                    ToolCandidates.Add(
                        new ToolRelationshipCandidateViewModel(candidate));
                }

                SelectedToolCandidate = null;
            }

            StatusText = "Showing up to 50 matching items";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            FormValidationMessage =
                "Relationship candidates could not be searched.";
            StatusText = "Could not search";
            await _dialogs.ShowErrorAsync(
                "Could not search relationships",
                FormValidationMessage,
                ex);
        }
        finally
        {
            IsBusy = false;
            NotifyCandidateStateChanged();
        }
    }

    private void RequestCandidateRefresh()
    {
        if (_suppressSearch || _isEditMode)
        {
            return;
        }

        _searchDebounce?.Cancel();
        _searchDebounce = new CancellationTokenSource();
        _ = RefreshAfterDelayAsync(_searchDebounce.Token);
    }

    private async Task RefreshAfterDelayAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(250, cancellationToken);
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
        Title = _isEditMode ? "Edit Relationship" : "Add Relationship";
        Subtitle = _isEditMode
            ? "Update relationship type or notes"
            : "Connect a tool and consumable";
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

    partial void OnIsBusyChanged(bool value) =>
        NotifyCandidateStateChanged();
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
