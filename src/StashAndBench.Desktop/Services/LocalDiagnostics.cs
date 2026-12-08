using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using StashAndBench.Application.Configuration;

namespace StashAndBench.Desktop.Services;

/// <summary>Synchronous, bounded diagnostics, available before configuration and DI.</summary>
public sealed class LocalDiagnostics : ILoggerProvider
{
    public const int MaximumFileBytes = 1024 * 1024;
    public const int RetainedFileCount = 5;
    private readonly object _gate = new();
    private readonly string[] _directories;
    private readonly int _maximumBytes;
    private readonly int _retainedFiles;
    private readonly TimeProvider _timeProvider;
    private bool _disposed;

    public LocalDiagnostics(TimeProvider timeProvider, string directory, string? fallbackDirectory = null,
        int maximumBytes = MaximumFileBytes, int retainedFiles = RetainedFileCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, 1024);
        ArgumentOutOfRangeException.ThrowIfLessThan(retainedFiles, 1);
        _maximumBytes = maximumBytes;
        _retainedFiles = retainedFiles;
        _timeProvider = timeProvider;
        _directories = fallbackDirectory is null ? [directory] : [directory, fallbackDirectory];
        LogDirectory = directory;
        Write(LogLevel.Information, "StashAndBench.Startup", "Diagnostics started.", null);
    }

    public static LocalDiagnostics CreateDefault() => new(
        TimeProvider.System,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ApplicationPaths.ApplicationFolderName, "Logs"),
        Path.Combine(Path.GetTempPath(), ApplicationPaths.ApplicationFolderName, "Logs"));

    public string LogDirectory { get; private set; }
    public bool IsAvailable { get; private set; }
    public string LocationMessage => IsAvailable
        ? $"Diagnostic logs: {LogDirectory}"
        : $"Diagnostic logs could not be written. Check folder access and free disk space: {LogDirectory}";

    public ILogger CreateLogger(string categoryName) => new LocalLogger(this, categoryName);

    internal void Write(LogLevel level, string category, string message, Exception? exception)
    {
        lock (_gate)
        {
            if (_disposed) return;
            // Never serialize exception messages/Data, scope values, entities, SQL, or BLOBs.
            // CSV/parser and database exceptions can embed arbitrary memo/photo content.
            var entry = new StringBuilder().Append(_timeProvider.GetUtcNow().ToString("O"))
                .Append(" PID=").Append(Environment.ProcessId).Append(' ').Append(level).Append(' ').Append(category).Append(' ')
                .AppendLine(message);
            AppendException(entry, exception, 0);
            var bytes = Encoding.UTF8.GetBytes(entry.ToString());
            if (bytes.Length > _maximumBytes)
            {
                var suffix = Encoding.UTF8.GetBytes("\n[entry truncated]\n");
                Array.Resize(ref bytes, _maximumBytes - suffix.Length);
                bytes = [.. bytes, .. suffix];
            }
            foreach (var directory in _directories)
            {
                try
                {
                    Directory.CreateDirectory(directory);
                    var path = Path.Combine(directory, ApplicationPaths.FileNameStem + ".log");
                    // Coordinate rotation with other application processes using the same folder.
                    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(directory).ToUpperInvariant())));
                    using var mutex = new Mutex(false, $"Local\\{ApplicationPaths.ApplicationFolderName}Logs-{hash}");
                    var acquired = false;
                    try
                    {
                        try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(1)); }
                        catch (AbandonedMutexException) { acquired = true; }
                        if (!acquired) continue;
                        if (File.Exists(path) && new FileInfo(path).Length + bytes.Length > _maximumBytes)
                        {
                            for (var index = _retainedFiles - 1; index >= 1; index--)
                            {
                                var source = index == 1 ? path : path + $".{index - 1}";
                                if (File.Exists(source)) File.Move(source, path + $".{index}", overwrite: true);
                            }
                            if (_retainedFiles == 1) File.Delete(path);
                        }
                        using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
                        stream.Write(bytes);
                        stream.Flush(flushToDisk: true);
                        LogDirectory = directory;
                        IsAvailable = true;
                        return;
                    }
                    finally { if (acquired) mutex.ReleaseMutex(); }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    // Diagnostics must never replace the original application failure.
                }
            }
            IsAvailable = false;
        }
    }

    private static void AppendException(StringBuilder output, Exception? exception, int depth)
    {
        if (exception is null || depth >= 8) return;
        output.Append(exception.GetType().FullName).Append(" HResult=0x").AppendLine(exception.HResult.ToString("X8"));
        if (exception is SqliteException sqlite)
            output.Append("SQLite error=").Append(sqlite.SqliteErrorCode).Append(" extended=").AppendLine(sqlite.SqliteExtendedErrorCode.ToString());
        output.AppendLine(exception.StackTrace);
        if (exception is AggregateException aggregate)
        {
            foreach (var inner in aggregate.InnerExceptions.Take(8)) AppendException(output, inner, depth + 1);
        }
        else AppendException(output, exception.InnerException, depth + 1);
    }

    public void Dispose() { lock (_gate) _disposed = true; }

    private sealed class LocalLogger : ILogger
    {
        private readonly LocalDiagnostics _owner;
        private readonly string _category;

        public LocalLogger(
            LocalDiagnostics owner,
            string category)
        {
            _owner = owner;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level < LogLevel.None
            && level >= (_category.StartsWith("StashAndBench.", StringComparison.Ordinal) ? LogLevel.Information : LogLevel.Warning);
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(level)) return;
            // Application message templates are constants. Omit argument values entirely;
            // external categories (including EF) also omit SQL/message templates.
            var template = _category.StartsWith("StashAndBench.", StringComparison.Ordinal)
                && state is IEnumerable<KeyValuePair<string, object?>> values
                ? values.FirstOrDefault(pair => pair.Key == "{OriginalFormat}").Value as string
                : null;
            _owner.Write(level, _category, template ?? $"Event {eventId.Id}", exception);
        }
    }
}
