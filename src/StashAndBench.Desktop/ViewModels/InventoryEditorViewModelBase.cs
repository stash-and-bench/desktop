using CommunityToolkit.Mvvm.Input;

namespace StashAndBench.Desktop.ViewModels;

/// <summary>Both save actions share validation, exclusive persistence and the editor session guard.</summary>
public abstract partial class InventoryEditorViewModelBase : EditorViewModelBase
{
    protected InventoryEditorViewModelBase(string title, string subtitle) : base(title, subtitle) { }

    private bool _submitting;

    public event EventHandler<int>? Saved;
    public event EventHandler? NewDraftReady;
    public event EventHandler? ValidationFailed;
    public bool CanSubmit => IsEditingEnabled || PendingPhoto is not null && !IsDecisionPending;
    public abstract bool IsEditMode { get; }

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
        if (_submitting || !another && PendingPhoto is not null) return;
        _submitting = true;
        var session = Session;
        try
        {
            if (PendingPhoto is { } photo) await photo.WaitAsync(token);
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
        finally { _submitting = false; }
    }
}
