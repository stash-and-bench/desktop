using System.ComponentModel;
using System.Globalization;
using StashAndBench.Desktop.Services;

namespace StashAndBench.Desktop.ViewModels;

/// <summary>Owns a singleton editor's draft, exclusive work, and session lifetime.</summary>
public abstract class EditorViewModelBase : PageViewModelBase
{
    private object?[]? _baseline;
    private EditorOperation? _operation;
    private bool _deciding;
    private bool _savingForLeave;
    private long _session;
    private long _saves;

    protected EditorViewModelBase(string title, string subtitle) : base(title, subtitle) { }

    public bool IsSessionReady { get; private set; } = true;
    public bool IsDecisionPending => _deciding;
    public bool IsBusy => _operation is not null;
    public bool IsDirty => IsSessionReady && _baseline is not null
        && !_baseline.SequenceEqual(CaptureDraft());
    public bool IsEditingEnabled => IsSessionReady && !IsBusy && !_deciding;
    protected bool CanStartOperation => IsSessionReady && !IsBusy && (!_deciding || _savingForLeave);
    protected long Session => _session;
    protected EditorOperation? PendingPhoto => _operation is { Kind: "Photo" } photo ? photo : null;
    protected abstract object?[] CaptureDraft();
    protected abstract Task SaveDraftAsync(CancellationToken cancellationToken);
    protected virtual void OnSessionEnded() { }

    protected void AcceptDraft()
    {
        IsSessionReady = true;
        _baseline = CaptureDraft();
        NotifyLifecycle();
    }

    // A persisted lookup was merged. Only its saved identity changes, even in a dirty draft.
    protected void RemapBaselineValue<T>(T previous, T replacement) where T : struct
    {
        if (_baseline is null) return;
        var index = Array.IndexOf(_baseline, previous);
        if (index < 0) return;
        _baseline[index] = replacement;
        OnPropertyChanged(nameof(IsDirty));
    }

    protected void CompleteSave(Action notifySaved)
    {
        ++_saves;
        AcceptDraft();
        if (!_savingForLeave)
        {
            notifySaved();
        }
    }

    protected EditorOperation? BeginOperation(string kind, CancellationToken cancellationToken)
    {
        if (!CanStartOperation) return null;
        return StartOperation(kind, cancellationToken);
    }

    protected async Task RefreshSessionLookupsAsync(Func<CancellationToken, Task> refresh,
        CancellationToken cancellationToken)
    {
        var session = _session;
        while (_operation is { } pending && session == _session)
            await pending.Completion.WaitAsync(cancellationToken);
        if (session != _session || !IsSessionReady || _baseline is null || _deciding) return;
        using var operation = BeginOperation("Lookups", cancellationToken);
        if (operation is null) return;
        try { await refresh(operation.Token); }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested) { }
        catch (Exception) when (!operation.IsCurrent) { }
    }

    protected EditorOperation? BeginLoad(CancellationToken cancellationToken)
    {
        if (_deciding || _operation is { Kind: not "Load" }) return null;
        EndSession();
        return StartOperation("Load", cancellationToken);
    }

    protected EditorOperation? BeginSearch(CancellationToken cancellationToken)
    {
        if (_operation is { Kind: "Search" } search)
        {
            _operation = null;
            search.Cancel();
        }
        return BeginOperation("Search", cancellationToken);
    }

    private EditorOperation StartOperation(string kind, CancellationToken cancellationToken)
    {
        var operation = new EditorOperation(this, kind, cancellationToken);
        _operation = operation;
        NotifyLifecycle();
        return operation;
    }

    public void EndSession()
    {
        ++_session;
        var old = _operation;
        _operation = null;
        old?.Cancel();
        IsSessionReady = false;
        _baseline = null;
        OnSessionEnded();
        NotifyLifecycle();
    }

    /// <summary>Resolve a departure without changing the draft until the caller commits it.</summary>
    public async Task<bool> CanLeaveAsync(IUserDialogService dialogs, string action)
    {
        if (_deciding) return false;
        _deciding = true;
        var session = _session;
        NotifyLifecycle();
        try
        {
            // Persistence and conversion must finish before a decision can use their results.
            if (_operation is { Kind: not "Photo" and not "Load" } work)
                await work.Completion;
            if (session != _session) return false;
            if (!IsDirty && _operation?.Kind != "Photo") return true;

            var photo = PendingPhoto;
            var choice = await dialogs.UnsavedChangesAsync(action);
            if (session != _session) return false;
            if (choice == UnsavedChangesChoice.Stay) return false;
            if (choice == UnsavedChangesChoice.Discard) return true;

            // Save includes a photo that is still being selected or processed.
            if (photo is not null)
            {
                await photo.Completion;
                if (!photo.PhotoAccepted) return false;
            }
            if (session != _session || !IsSessionReady) return false;
            var previousSaves = _saves;
            _savingForLeave = true;
            await SaveDraftAsync(CancellationToken.None);
            return session == _session && _saves != previousSaves && !IsDirty;
        }
        finally
        {
            _savingForLeave = false;
            _deciding = false;
            NotifyLifecycle();
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(IsDirty) or nameof(IsBusy)
            or nameof(IsEditingEnabled) or nameof(IsSessionReady)))
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(IsDirty)));
    }

    private void NotifyLifecycle()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(IsSessionReady));
        OnPropertyChanged(nameof(IsEditingEnabled));
    }

    protected static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    protected static object? Number(string? value)
    {
        if (Text(value) is not { } text) return null;
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var number)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out number)
            ? number : text;
    }
    protected static DateOnly? Date(DateTimeOffset? value) => value.HasValue
        ? DateOnly.FromDateTime(value.Value.DateTime) : null;

    protected static object? Integer(string? value) => int.TryParse(value,
        NumberStyles.Integer, CultureInfo.CurrentCulture, out var integer) ? integer : Text(value);

    protected sealed class EditorOperation : IDisposable
    {
        private readonly EditorViewModelBase _owner;
        private readonly CancellationTokenSource _cancellation;
        private readonly TaskCompletionSource _completion = new();
        public EditorOperation(EditorViewModelBase owner, string kind, CancellationToken token)
        {
            _owner = owner;
            Kind = kind;
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        }
        public string Kind { get; }
        public CancellationToken Token => _cancellation.Token;
        public Task Completion => _completion.Task;
        public bool PhotoAccepted { get; set; }
        public bool OwnsSession => ReferenceEquals(_owner._operation, this);
        public bool IsCurrent => OwnsSession && !Token.IsCancellationRequested;
        public void Cancel()
        {
            _cancellation.Cancel();
            // A detached processor may ignore cancellation. Release its waiting save immediately.
            if (Kind == "Photo" && !OwnsSession) _completion.TrySetResult();
        }
        public void Dispose()
        {
            if (ReferenceEquals(_owner._operation, this))
            {
                _owner._operation = null;
                _owner.NotifyLifecycle();
            }
            _completion.TrySetResult();
            _cancellation.Dispose();
        }
    }
}
