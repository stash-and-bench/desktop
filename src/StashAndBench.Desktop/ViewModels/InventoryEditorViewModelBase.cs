using CommunityToolkit.Mvvm.Input;

namespace StashAndBench.Desktop.ViewModels;

/// <summary>Both save actions share validation, exclusive persistence and the editor session guard.</summary>
public abstract partial class InventoryEditorViewModelBase : EditorViewModelBase
{
    protected InventoryEditorViewModelBase(string title, string subtitle) : base(title, subtitle) { }

    private long? _submittingSession;

    public event EventHandler<int>? Saved;
    public event EventHandler? NewDraftReady;
    public event EventHandler? ValidationFailed;
    public bool CanSubmit => IsEditingEnabled || PendingPhoto is not null && !IsDecisionPending;
    public abstract bool IsEditMode { get; }

    // Each cost message covers several inputs. Keep the first invalid field for keyboard focus.
    public string? OriginalCostInput { get; protected set => SetProperty(ref field, value); }
    public string? ConvertedCostInput { get; protected set => SetProperty(ref field, value); }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsEditingEnabled)) OnPropertyChanged(nameof(CanSubmit));
    }

    protected abstract (int? Category, int? Location) DefaultsForNextItem { get; }
    protected abstract Task<bool> StartDraftAsync(int? category, int? location, CancellationToken token);
    protected abstract Task PersistAsync(Action<int> saved, CancellationToken token);

    public Task<bool> StartNewAsync(CancellationToken cancellationToken = default) =>
        StartDraftAsync(null, null, cancellationToken);

    [RelayCommand]
    private Task SaveAsync(CancellationToken cancellationToken) => SubmitAsync(false, cancellationToken);

    [RelayCommand]
    private Task SaveAndAddAnotherAsync(CancellationToken cancellationToken) =>
        IsEditMode ? Task.CompletedTask : SubmitAsync(true, cancellationToken);

    protected override async Task SaveDraftAsync(CancellationToken cancellationToken)
    {
        var session = Session;
        await PersistAsync(_ => { }, cancellationToken);
        if (Session == session && IsDirty) ValidationFailed?.Invoke(this, EventArgs.Empty);
    }

    private async Task SubmitAsync(bool another, CancellationToken token)
    {
        var session = Session;
        if (_submittingSession == session || !another && PendingPhoto is not null) return;
        _submittingSession = session;
        try
        {
            if (PendingPhoto is { } photo)
            {
                await photo.Completion.WaitAsync(token);
                if (!photo.PhotoAccepted)
                {
                    if (session == Session) ValidationFailed?.Invoke(this, EventArgs.Empty);
                    return;
                }
            }
            if (session != Session || !CanStartOperation || token.IsCancellationRequested) return;
            var defaults = DefaultsForNextItem;
            int? created = null;
            await PersistAsync(id => created = id, token);
            if (session != Session) return;
            if (IsDecisionPending)
            {
                if (IsDirty) ValidationFailed?.Invoke(this, EventArgs.Empty);
                return;
            }
            if (created is not int id)
            {
                ValidationFailed?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (another)
            {
                // BeginLoad starts exactly one new session. An intervening navigation wins.
                if (await StartDraftAsync(defaults.Category, defaults.Location, CancellationToken.None))
                {
                    NewDraftReady?.Invoke(this, EventArgs.Empty);
                    return;
                }
                if (Session != session + 1 || IsDecisionPending) return;
            }
            Saved?.Invoke(this, id);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (_submittingSession == session) _submittingSession = null;
        }
    }
}
