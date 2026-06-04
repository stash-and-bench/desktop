using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.Import;

internal sealed class ScalematesCsvImporter(
    ILookupManagementService lookupManagement,
    IModelKitService modelKits,
    IModelKitStore modelKitStore,
    CurrencyOptions currencyOptions)
    : IScalematesCsvImporter
{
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

    public async Task<ScalematesImportResult> ImportAsync(
        Stream csvStream,
        KitStatus status,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(csvStream);

        if (!csvStream.CanRead)
        {
            throw new ArgumentException("The Scalemates CSV stream must be readable.", nameof(csvStream));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "The selected kit status is invalid.");
        }

        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);

        var existingLinkCounts = await LoadExistingLinkCountsAsync(cancellationToken);
        var sourceLinkCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var lookupCaches = await LoadLookupCachesAsync(cancellationToken);
        var errors = new List<ScalematesImportRowError>();
        var totalRows = 0;
        var importedRows = 0;
        var skippedExistingRows = 0;

        using var reader = new StreamReader(
            csvStream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 1024,
            leaveOpen: true);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = ",",
            HasHeaderRecord = true
        });

        if (!await csv.ReadAsync())
        {
            throw new InvalidDataException("The selected file is empty.");
        }

        csv.ReadHeader();
        ValidateHeaders(csv.HeaderRecord);

        while (await csv.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();

            totalRows++;
            var rowNumber = csv.Context.Parser?.Row ?? totalRows + 1;
            var source = ReadSourceRow(csv);
            var rowErrors = ValidateSourceRow(source);

            if (!TryParsePrice(source.Price, out var originalCostAmount, out var originalCostCurrency, out var priceError))
            {
                rowErrors.Add(priceError);
            }

            if (!TryParseBoughtDate(source.BoughtOn, out var boughtDate, out var dateError))
            {
                rowErrors.Add(dateError);
            }

            var notes = CreateNotes(source);
            if (notes?.Length > MaxNotesLength)
            {
                rowErrors.Add($"Generated notes must be {MaxNotesLength} characters or fewer.");
            }

            if (rowErrors.Count > 0)
            {
                errors.Add(new ScalematesImportRowError(rowNumber, string.Join(" ", rowErrors)));
                continue;
            }

            var externalUrl = ToNullIfWhiteSpace(source.Link);
            if (ShouldSkipExistingLink(externalUrl, existingLinkCounts, sourceLinkCounts))
            {
                skippedExistingRows++;
                continue;
            }

            var manufacturerId = await GetOrCreateLookupIdAsync(
                LookupType.Manufacturer,
                source.Brand,
                lookupCaches,
                cancellationToken);
            var scaleId = await GetOrCreateLookupIdAsync(
                LookupType.Scale,
                NormalizeScale(source.Scale),
                lookupCaches,
                cancellationToken);
            var kitKindId = await GetOrCreateLookupIdAsync(
                LookupType.KitKind,
                source.Type,
                lookupCaches,
                cancellationToken);
            var sellerId = await GetOrCreateLookupIdAsync(
                LookupType.Seller,
                source.BoughtAt,
                lookupCaches,
                cancellationToken);

            var result = await modelKits.CreateAsync(
                new ModelKitSaveDto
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
                    CostLocal = IsCurrency(originalCostCurrency, currencyOptions.LocalCurrency) ? originalCostAmount : null,
                    LocalCurrencyCode = currencyOptions.LocalCurrency,
                    ExternalUrl = externalUrl,
                    Notes = notes
                },
                cancellationToken);

            if (!result.Succeeded)
            {
                var message = result.NotFound
                    ? "The kit could not be saved."
                    : string.Join(" ", result.Validation.Errors.Select(error => error.Message));

                errors.Add(new ScalematesImportRowError(rowNumber, message));
                continue;
            }

            importedRows++;
        }

        return new ScalematesImportResult(totalRows, importedRows, skippedExistingRows, errors);
    }

    private async Task<Dictionary<LookupType, Dictionary<string, int>>> LoadLookupCachesAsync(
        CancellationToken cancellationToken)
    {
        var caches = new Dictionary<LookupType, Dictionary<string, int>>();

        foreach (var lookupType in Enum.GetValues<LookupType>())
        {
            var values = await lookupManagement.ListAsync(lookupType, activeOnly: false, cancellationToken);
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
        CancellationToken cancellationToken)
    {
        var trimmedName = ToNullIfWhiteSpace(name);
        if (trimmedName is null)
        {
            return null;
        }

        var cache = lookupCaches[lookupType];
        if (cache.TryGetValue(trimmedName, out var existingId))
        {
            return existingId;
        }

        var result = await lookupManagement.CreateAsync(lookupType, trimmedName, cancellationToken);
        if (!result.Succeeded || result.Lookup is null)
        {
            var validationMessage = string.Join(" ", result.Validation.Errors.Select(error => error.Message));
            throw new InvalidDataException(
                string.IsNullOrWhiteSpace(validationMessage)
                    ? $"Could not create {GetLookupLabel(lookupType)} \"{trimmedName}\"."
                    : $"Could not create {GetLookupLabel(lookupType)} \"{trimmedName}\": {validationMessage}");
        }

        cache[result.Lookup.Name] = result.Lookup.Id;

        return result.Lookup.Id;
    }

    private async Task<Dictionary<string, int>> LoadExistingLinkCountsAsync(CancellationToken cancellationToken)
    {
        var existingKits = await modelKitStore.ListAsync(cancellationToken);

        return existingKits
            .Select(modelKit => ToNullIfWhiteSpace(modelKit.ExternalUrl))
            .Where(externalUrl => externalUrl is not null)
            .GroupBy(externalUrl => externalUrl!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
    }

    private static ScalematesSourceRow ReadSourceRow(CsvReader csv)
    {
        return new ScalematesSourceRow(
            csv.GetField<string>("Scale") ?? string.Empty,
            csv.GetField<string>("Title") ?? string.Empty,
            csv.GetField<string>("Brand") ?? string.Empty,
            csv.GetField<string>("Number") ?? string.Empty,
            csv.GetField<string>("Topic") ?? string.Empty,
            csv.GetField<string>("Type") ?? string.Empty,
            csv.GetField<string>("Price") ?? string.Empty,
            csv.GetField<string>("Bought on") ?? string.Empty,
            csv.GetField<string>("Bought at") ?? string.Empty,
            csv.GetField<string>("Location") ?? string.Empty,
            csv.GetField<string>("Room") ?? string.Empty,
            csv.GetField<string>("Shelf") ?? string.Empty,
            csv.GetField<string>("Box") ?? string.Empty,
            csv.GetField<string>("Link") ?? string.Empty);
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

    private static void ValidateHeaders(string[]? headers)
    {
        if (headers is null)
        {
            throw new InvalidDataException("The selected file does not contain a CSV header row.");
        }

        var headerSet = headers.ToHashSet(StringComparer.OrdinalIgnoreCase);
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
}
