using System.Globalization;
using System.Text;
using CsvHelper;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Persistence;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.Scales;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Application.Import;

internal sealed class ScalematesCsvImporter
    : IScalematesCsvImporter
{
    private readonly ILookupManagementService _lookupManagement;
    private readonly ScaleAssignmentGate _scaleAssignments;
    private readonly IModelKitService _modelKits;
    private readonly IModelKitStore _modelKitStore;
    private readonly CurrencyOptions _currencyOptions;
    private readonly TimeProvider _timeProvider;

    public ScalematesCsvImporter(
        ILookupManagementService lookupManagement,
        ScaleAssignmentGate scaleAssignments,
        IModelKitService modelKits,
        IModelKitStore modelKitStore,
        CurrencyOptions options,
        TimeProvider timeProvider)
    {
        _lookupManagement = lookupManagement;
        _scaleAssignments = scaleAssignments;
        _modelKits = modelKits;
        _modelKitStore = modelKitStore;
        _currencyOptions = options;
        _timeProvider = timeProvider;
    }

    private const int MaxExternalUrlLength = 2048;
    private const int MaxKitNameLength = 200;
    private const int MaxLookupNameLength = 100;
    private const int MaxManufacturerCodeLength = 100;
    private const int MaxNotesLength = 4000;

    private static readonly string[] RequiredHeaders =
    [
        "Scale",
        "Title",
        "Brand",
        "Number",
        "Topic",
        "Type",
        "Price",
        "Bought on",
        "Bought at",
        "Location",
        "Room",
        "Shelf",
        "Box",
        "Link"
    ];

    public Task<ScalematesImportResult> ImportAsync(
        Stream csvStream,
        KitStatus status,
        CancellationToken cancellationToken = default,
        IProgress<ScalematesImportProgress>? progress = null,
        ScalematesImportOptions? options = null)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), status, "The selected kit status is invalid.");

        return ProcessAsync(csvStream, status, false, cancellationToken, progress, options ?? new());
    }

    public Task<ScalematesImportResult> ValidateAsync(
        Stream csvStream,
        CancellationToken cancellationToken = default,
        IProgress<ScalematesImportProgress>? progress = null,
        ScalematesImportOptions? options = null) =>
        ProcessAsync(csvStream, KitStatus.Backlog, true, cancellationToken, progress, options ?? new());

    private async Task<ScalematesImportResult> ProcessAsync(
        Stream csvStream,
        KitStatus status,
        bool validateOnly,
        CancellationToken cancellationToken,
        IProgress<ScalematesImportProgress>? progress,
        ScalematesImportOptions options)
    {
        ArgumentNullException.ThrowIfNull(csvStream);
        if (!csvStream.CanRead)
            throw new ArgumentException("The Scalemates CSV stream must be readable.", nameof(csvStream));

        var errors = new List<ScalematesImportRowError>();
        var totalRows = 0;
        var importedRows = 0;
        var skippedExistingRows = 0;
        var skippedMissingLinkRows = 0;
        var missingLinkRows = 0;
        var readyRows = 0;
        var createdLookupRows = 0;
        var invalidRows = 0;
        var progressStartedAt = _timeProvider.GetTimestamp();
        long lastProgressMilliseconds = -100;
        var rowNumber = 0; // Zero denotes a file/catalog error, rather than a data row.
        var embeddedLineBreaks = 0;
        var headersRead = false;
        var readingRow = false;
        var stage = ScalematesImportErrorKind.Parsing;
        var outcome = ScalematesImportOutcome.Completed;
        Exception? failure = null;

        using var csv = CsvReader.Create(csvStream, new CsvReaderOptions
        {
            Separator = ',',
            NormalizeHeaderName = name => name.ToUpperInvariant(),
            MalformedData = CsvMalformedDataHandling.Throw,
            FieldCountMismatch = CsvFieldCountHandling.Throw,
            TrackLineNumbers = true,
            IncludeValuesInExceptions = false
        }, leaveOpen: true);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
            // Keep one currency snapshot even if preferences change during this run.
            var localCurrency = _currencyOptions.LocalCurrency;
            await csv.ReadHeaderAsync(cancellationToken);
            if (csv.Headers.Count == 0)
                throw new InvalidDataException("The selected file is empty.");
            ValidateHeaders(csv.Headers);
            embeddedLineBreaks = CountLineBreaks(csv.RawRecord);
            headersRead = true;

            stage = ScalematesImportErrorKind.Storage;
            using var assignment = validateOnly ? null : await _scaleAssignments.EnterImportAsync(cancellationToken);
            var existingLinkCounts = await LoadExistingLinkCountsAsync(cancellationToken);
            var sourceLinkCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var lookupCaches = validateOnly ? null : await LoadLookupCachesAsync(cancellationToken);

            while (true)
            {
                rowNumber = totalRows + 2;
                cancellationToken.ThrowIfCancellationRequested();
                stage = ScalematesImportErrorKind.Parsing;
                readingRow = true;
                if (!await csv.ReadAsync(cancellationToken))
                {
                    readingRow = false;
                    break;
                }
                readingRow = false;
                totalRows++;
                // Count blank lines between records, but keep each quoted multiline record on one CSV row.
                rowNumber = (int)csv.LineNumber - embeddedLineBreaks;
                embeddedLineBreaks += CountLineBreaks(csv.RawRecord);
                cancellationToken.ThrowIfCancellationRequested();
                var source = ReadSourceRow(csv);
                var rowErrors = ValidateSourceRow(source);
                if (!TryParsePrice(source.Price, out var originalCostAmount, out var originalCostCurrency, out var priceError))
                    rowErrors.Add(priceError);
                if (!TryParseBoughtDate(source.BoughtOn, out var boughtDate, out var dateError))
                    rowErrors.Add(dateError);
                var notes = CreateNotes(source);
                if (notes?.Length > MaxNotesLength)
                    rowErrors.Add($"Generated notes must be {MaxNotesLength} characters or fewer.");

                if (rowErrors.Count > 0)
                {
                    invalidRows++;
                    errors.Add(new(rowNumber, string.Join(" ", rowErrors)));
                    ReportProgress();
                    continue;
                }

                var externalUrl = ToNullIfWhiteSpace(source.Link);
                if (externalUrl is null)
                {
                    missingLinkRows++;
                    if (!options.IncludeRowsWithoutLinks)
                    {
                        skippedMissingLinkRows++;
                        errors.Add(new(rowNumber,
                            "Missing Link: skipped for retry safety. Supply a link or explicitly include rows without links.",
                            ScalematesImportErrorKind.MissingLink));
                        ReportProgress();
                        continue;
                    }
                }
                if (ShouldSkipExistingLink(externalUrl, existingLinkCounts, sourceLinkCounts))
                {
                    skippedExistingRows++;
                    ReportProgress();
                    continue;
                }

                readyRows++;
                if (validateOnly)
                {
                    ReportProgress();
                    continue;
                }

                stage = ScalematesImportErrorKind.Storage;
                var manufacturerId = await ResolveLookupAsync(LookupType.Manufacturer, source.Brand);
                var scaleId = await ResolveLookupAsync(LookupType.Scale, NormalizeScale(source.Scale));
                var kitKindId = await ResolveLookupAsync(LookupType.KitKind, source.Type);
                var sellerId = await ResolveLookupAsync(LookupType.Seller, source.BoughtAt);
                cancellationToken.ThrowIfCancellationRequested();
                var result = await _modelKits.CreateAsync(new ModelKitSaveDto
                {
                    Name = source.Title.Trim(),
                    ManufacturerId = manufacturerId,
                    ManufacturerCode = ToNullIfWhiteSpace(source.Number),
                    ScaleId = scaleId,
                    KitKindId = kitKindId,
                    Status = status,
                    SellerId = sellerId,
                    BoughtDate = boughtDate,
                    OriginalCostAmount = originalCostAmount,
                    OriginalCostCurrency = originalCostCurrency,
                    CostUsd = IsCurrency(originalCostCurrency, "USD") ? originalCostAmount : null,
                    CostEur = IsCurrency(originalCostCurrency, "EUR") ? originalCostAmount : null,
                    CostLocal = IsCurrency(originalCostCurrency, localCurrency) ? originalCostAmount : null,
                    LocalCurrencyCode = localCurrency,
                    ExternalUrl = externalUrl,
                    Notes = notes
                }, cancellationToken);

                // Count confirmed commits before checking cancellation again.
                if (result.Succeeded)
                    importedRows++;
                else
                {
                    invalidRows++;
                    errors.Add(new(rowNumber, result.NotFound ? "The kit could not be saved."
                        : string.Join(" ", result.Validation.Errors.Select(error => error.Message))));
                }
                ReportProgress();
            }

            async Task<int?> ResolveLookupAsync(LookupType type, string? name)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return await GetOrCreateLookupIdAsync(type, name, lookupCaches!,
                    () => createdLookupRows++, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = ScalematesImportOutcome.Canceled;
            errors.Add(new(readingRow ? totalRows + 2 : rowNumber,
                "Canceled. Previously committed kits and lookup values are kept. Later rows were not processed.",
                ScalematesImportErrorKind.Cancellation));
        }
        catch (Exception ex)
        {
            outcome = ScalematesImportOutcome.Failed;
            failure = ex;
            if (headersRead && readingRow)
            {
                totalRows++;
                if (ex is CsvFormatException { LineNumber: > 0 } malformed)
                    rowNumber = (int)malformed.LineNumber - embeddedLineBreaks;
            }
            var message = stage == ScalematesImportErrorKind.Storage
                ? "Storage operation failed. Import stopped; previously committed kits and lookup values are kept."
                : !headersRead && ex is InvalidDataException
                    ? ex.Message
                    : "Malformed or unreadable CSV record. Processing stopped; later rows were not read.";
            errors.Add(new(rowNumber, message, stage));
        }

        return new(totalRows, importedRows, skippedExistingRows, errors.ToArray())
        {
            Outcome = outcome,
            ReadyRows = readyRows,
            MissingLinkRows = missingLinkRows,
            SkippedMissingLinkRows = skippedMissingLinkRows,
            CreatedLookupRows = createdLookupRows,
            Failure = failure
        };

        void ReportProgress()
        {
            // Bound UI queue growth on large files. The returned result is authoritative.
            var elapsedMilliseconds = (long)_timeProvider.GetElapsedTime(progressStartedAt).TotalMilliseconds;
            if (progress is null || elapsedMilliseconds - lastProgressMilliseconds < 100) return;
            lastProgressMilliseconds = elapsedMilliseconds;
            progress.Report(new(totalRows, importedRows, skippedExistingRows + skippedMissingLinkRows, invalidRows));
        }
    }

    private async Task<Dictionary<LookupType, Dictionary<string, int>>> LoadLookupCachesAsync(
        CancellationToken cancellationToken)
    {
        var caches = new Dictionary<LookupType, Dictionary<string, int>>();

        foreach (var lookupType in Enum.GetValues<LookupType>())
        {
            var values = await _lookupManagement.ListAsync(lookupType, activeOnly: false, cancellationToken);
            caches[lookupType] = values.ToDictionary(
                value => value.Name,
                value => value.Id,
                StringComparer.OrdinalIgnoreCase);
        }

        return caches;
    }

    private async Task<int?> GetOrCreateLookupIdAsync(
        LookupType lookupType,
        string? name,
        IReadOnlyDictionary<LookupType, Dictionary<string, int>> lookupCaches,
        Action onCreated,
        CancellationToken cancellationToken)
    {
        var trimmedName = ToNullIfWhiteSpace(name);
        if (trimmedName is null)
        {
            return null;
        }

        var cache = lookupCaches[lookupType];
        if (cache.TryGetValue(trimmedName, out var existingId)
            || (lookupType == LookupType.Scale && ModelScaleParser.AlternateName(trimmedName) is { } alternate
                && cache.TryGetValue(alternate, out existingId)))
        {
            return existingId;
        }

        var result = await _lookupManagement.CreateAsync(lookupType, trimmedName, cancellationToken);
        if (!result.Succeeded || result.Lookup is null)
        {
            var validationMessage = string.Join(" ", result.Validation.Errors.Select(error => error.Message));
            throw new InvalidDataException(
                string.IsNullOrWhiteSpace(validationMessage)
                    ? $"Could not create {GetLookupLabel(lookupType)} \"{trimmedName}\"."
                    : $"Could not create {GetLookupLabel(lookupType)} \"{trimmedName}\": {validationMessage}");
        }

        onCreated();
        cache[result.Lookup.Name] = result.Lookup.Id;

        return result.Lookup.Id;
    }

    private async Task<Dictionary<string, int>> LoadExistingLinkCountsAsync(CancellationToken cancellationToken)
    {
        var existingKits = await _modelKitStore.ListAsync(cancellationToken);

        return existingKits
            .Select(modelKit => ToNullIfWhiteSpace(modelKit.ExternalUrl))
            .Where(externalUrl => externalUrl is not null)
            .GroupBy(externalUrl => externalUrl!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
    }

    private static ScalematesSourceRow ReadSourceRow(CsvReader csv)
    {
        return new ScalematesSourceRow(
            csv.GetString("Scale"),
            csv.GetString("Title"),
            csv.GetString("Brand"),
            csv.GetString("Number"),
            csv.GetString("Topic"),
            csv.GetString("Type"),
            csv.GetString("Price"),
            csv.GetString("Bought on"),
            csv.GetString("Bought at"),
            csv.GetString("Location"),
            csv.GetString("Room"),
            csv.GetString("Shelf"),
            csv.GetString("Box"),
            csv.GetString("Link"));
    }

    private static List<string> ValidateSourceRow(ScalematesSourceRow source)
    {
        var errors = new List<string>();

        AddRequiredLengthError(errors, source.Title, "Title", MaxKitNameLength);
        AddOptionalLengthError(errors, source.Brand, "Brand", MaxLookupNameLength);
        AddOptionalLengthError(errors, NormalizeScale(source.Scale), "Scale", MaxLookupNameLength);
        AddOptionalLengthError(errors, source.Type, "Type", MaxLookupNameLength);
        AddOptionalLengthError(errors, source.BoughtAt, "Bought at", MaxLookupNameLength);
        AddOptionalLengthError(errors, source.Number, "Number", MaxManufacturerCodeLength);
        AddOptionalLengthError(errors, source.Link, "Link", MaxExternalUrlLength);

        var link = ToNullIfWhiteSpace(source.Link);
        if (link is not null
            && (!Uri.TryCreate(link, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https")))
        {
            errors.Add("Link must be a valid HTTP or HTTPS URL.");
        }

        return errors;
    }

    private static bool TryParsePrice(
        string? value,
        out decimal? amount,
        out CurrencyCode? currency,
        out string error)
    {
        amount = null;
        currency = null;
        error = string.Empty;

        var trimmed = ToNullIfWhiteSpace(value);
        if (trimmed is null)
        {
            return true;
        }

        var separatorIndex = trimmed.IndexOf(' ');
        if (separatorIndex <= 0 || separatorIndex == trimmed.Length - 1)
        {
            error = "Price must contain a three-letter currency code followed by an amount.";
            return false;
        }

        if (!CurrencyCode.TryCreate(trimmed[..separatorIndex], out var parsedCurrency))
        {
            error = "Price currency must be a three-letter ISO 4217 code.";
            return false;
        }

        var amountText = trimmed[(separatorIndex + 1)..].Trim();
        if (!decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedAmount)
            || parsedAmount < 0)
        {
            error = "Price amount must be a non-negative number.";
            return false;
        }

        amount = parsedAmount;
        currency = parsedCurrency;
        return true;
    }

    private static bool TryParseBoughtDate(string? value, out DateOnly? boughtDate, out string error)
    {
        boughtDate = null;
        error = string.Empty;

        var trimmed = ToNullIfWhiteSpace(value);
        if (trimmed is null || trimmed == "0000-00-00")
        {
            return true;
        }

        if (!DateOnly.TryParseExact(
                trimmed,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            error = "Bought on must be a valid yyyy-MM-dd date or 0000-00-00.";
            return false;
        }

        boughtDate = parsed;
        return true;
    }

    private static string? CreateNotes(ScalematesSourceRow source)
    {
        var notes = new List<string>();

        AddNote(notes, "Scalemates topic", source.Topic);
        AddNote(notes, "Scalemates location", source.Location);
        AddNote(notes, "Scalemates room", source.Room);
        AddNote(notes, "Scalemates shelf", source.Shelf);
        AddNote(notes, "Scalemates box", source.Box);

        return notes.Count == 0 ? null : string.Join(Environment.NewLine, notes);
    }

    private static void AddNote(ICollection<string> notes, string label, string? value)
    {
        var trimmed = ToNullIfWhiteSpace(value);
        if (trimmed is not null)
        {
            notes.Add($"{label}: {trimmed}");
        }
    }

    private static bool ShouldSkipExistingLink(
        string? externalUrl,
        IReadOnlyDictionary<string, int> existingLinkCounts,
        IDictionary<string, int> sourceLinkCounts)
    {
        if (externalUrl is null)
        {
            return false;
        }

        var sourceCount = sourceLinkCounts.TryGetValue(externalUrl, out var currentSourceCount)
            ? currentSourceCount + 1
            : 1;
        sourceLinkCounts[externalUrl] = sourceCount;

        return existingLinkCounts.TryGetValue(externalUrl, out var existingCount)
            && sourceCount <= existingCount;
    }

    private static void ValidateHeaders(IReadOnlyList<string> headers)
    {
        var headerSet = headers.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (headerSet.Count != headers.Count)
            throw new InvalidDataException("The CSV header contains duplicate column names.");
        var missingHeaders = RequiredHeaders.Where(header => !headerSet.Contains(header)).ToArray();
        if (missingHeaders.Length > 0)
        {
            throw new InvalidDataException(
                $"The selected file is not a Scalemates stash export. Missing columns: {string.Join(", ", missingHeaders)}.");
        }
    }

    private static void AddRequiredLengthError(
        ICollection<string> errors,
        string? value,
        string field,
        int maxLength)
    {
        var trimmed = ToNullIfWhiteSpace(value);
        if (trimmed is null)
        {
            errors.Add($"{field} is required.");
        }
        else if (trimmed.Length > maxLength)
        {
            errors.Add($"{field} must be {maxLength} characters or fewer.");
        }
    }

    private static void AddOptionalLengthError(
        ICollection<string> errors,
        string? value,
        string field,
        int maxLength)
    {
        var trimmed = ToNullIfWhiteSpace(value);
        if (trimmed?.Length > maxLength)
        {
            errors.Add($"{field} must be {maxLength} characters or fewer.");
        }
    }

    private static bool IsCurrency(CurrencyCode? currency, string expectedCode)
    {
        return currency.HasValue
            && string.Equals(currency.Value.Value, expectedCode, StringComparison.OrdinalIgnoreCase);
    }

    private static string? NormalizeScale(string? scale)
    {
        var trimmed = ToNullIfWhiteSpace(scale);

        return string.Equals(trimmed, "No", StringComparison.OrdinalIgnoreCase)
            ? null
            : trimmed;
    }

    private static string GetLookupLabel(LookupType lookupType)
    {
        return lookupType switch
        {
            LookupType.Manufacturer => "manufacturer",
            LookupType.Scale => "scale",
            LookupType.Seller => "seller",
            LookupType.KitKind => "kit kind",
            _ => "lookup"
        };
    }

    private static string? ToNullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private sealed record ScalematesSourceRow(
        string Scale,
        string Title,
        string Brand,
        string Number,
        string Topic,
        string Type,
        string Price,
        string BoughtOn,
        string BoughtAt,
        string Location,
        string Room,
        string Shelf,
        string Box,
        string Link);

    private static int CountLineBreaks(ReadOnlySpan<byte> record)
    {
        var count = 0;
        var previous = (byte)0;
        foreach (var current in record)
        {
            if (current == '\r' || (current == '\n' && previous != '\r'))
                count++;
            previous = current;
        }
        return count;
    }
}
