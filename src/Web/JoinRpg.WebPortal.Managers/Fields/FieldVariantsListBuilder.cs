using JoinRpg.Markdown;
using JoinRpg.Web.ProjectMasterTools.Fields;

namespace JoinRpg.WebPortal.Managers.Fields;

/// <summary>
/// Параметры острова <see cref="FieldValuesListControl"/> — списка значений поля на странице его правки.
/// </summary>
public record FieldVariantsListModel(
    ProjectFieldIdentification FieldId,
    IList<FieldVariantListItemViewModel> Items,
    bool SupportsMassAdding,
    bool IsTimeSlot,
    TimeSlotMassAddViewModel? TimeSlotMassAdd);

internal static class FieldVariantsListBuilder
{
    /// <summary>
    /// Список значений поля; <c>null</c>, если у поля такого типа значений нет.
    /// </summary>
    public static FieldVariantsListModel? ToValuesListModel(this ProjectFieldInfo field)
    {
        if (!field.HasValueList)
        {
            return null;
        }
        return new FieldVariantsListModel(
            field.Id,
            // List, а не коллекционное выражение: остров пререндерится, и Blazor передаёт runtime-тип
            // параметра — компиляторный тип [..] на клиенте не резолвится.
            field.SortedVariants
                .Select(v => new FieldVariantListItemViewModel
                {
                    VariantId = v.Id,
                    Label = v.Label,
                    Description = v.Description.ToPlainTextWithoutHtmlEscape(),
                    Price = v.Price,
                    IsActive = v.IsActive,
                    MasterRestricted = !v.IsPlayerSelectable && field.CanPlayerEdit,
                    WasEverUsed = v.WasEverUsed,
                })
                .ToList(),
            field.SupportsMassAdding,
            field.IsTimeSlot,
            field.IsTimeSlot ? CreateTimeSlotMassAdd(field) : null);
    }

    private static TimeSlotMassAddViewModel CreateTimeSlotMassAdd(ProjectFieldInfo field)
    {
        var lastOptions = (field.LastVariant as TimeSlotFieldVariant)?.TimeSlotOptions ?? TimeSlotOptions.CreateDefault(field.ProjectTimeZone);
        return new TimeSlotMassAddViewModel(
            field.Id,
            DateOnly.FromDateTime(lastOptions.LocalEndTime),
            lastOptions.TimeSlotInMinutes);
    }
}
