using System.Collections.ObjectModel;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Scales;

namespace ModelKitManager.Desktop.ViewModels;

internal static class LookupChoices
{
    public static WorkshopLookupValueDto? ReplaceLocations(ObservableCollection<WorkshopLookupValueDto> target,
        IReadOnlyList<WorkshopLookupValueDto> values, WorkshopLookupValueDto? selected, int? chooseId = null)
    {
        var choice = chooseId.HasValue
            ? values.FirstOrDefault(value => value.Id == chooseId && value.IsActive) ?? selected
            : selected;
        var previous = target.ToDictionary(value => value.Id);
        var replacement = values.Where(value => value.IsActive || value.Id == choice?.Id)
            .Select(value => previous.TryGetValue(value.Id, out var existing) && existing == value ? existing : value)
            .ToArray();
        target.Clear();
        foreach (var value in replacement) target.Add(value);
        return target.FirstOrDefault(value => value.Id == choice?.Id);
    }

    public static LookupItemDto? Replace(ObservableCollection<LookupItemDto> target,
        IReadOnlyList<LookupItemDto> values, LookupItemDto? selected, bool activeOnly, bool scales = false)
    {
        var choices = values.Where(value => !activeOnly || value.IsActive || value.Id == selected?.Id).ToList();
        // Assigned legacy values may be absent from an active-only source.
        if (selected is not null && choices.All(value => value.Id != selected.Id)) choices.Add(selected);
        IEnumerable<LookupItemDto> ordered = scales
            ? choices.OrderBy(value => value.Name, ModelScaleComparer.Instance).ThenBy(value => value.Id)
            : choices;
        var previous = target.ToDictionary(value => value.Id);
        var replacement = ordered.Select(value => selected == value ? selected
            : previous.TryGetValue(value.Id, out var existing) && existing == value ? existing : value).ToArray();
        target.Clear();
        foreach (var value in replacement) target.Add(value);
        return selected is null ? null : target.FirstOrDefault(value => value.Id == selected.Id);
    }
}
