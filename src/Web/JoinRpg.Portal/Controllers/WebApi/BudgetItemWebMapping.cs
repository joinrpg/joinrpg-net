using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;

namespace JoinRpg.Portal.Controllers.WebApi;

/// <summary>Общее для webapi расходов и доходов (ADR033): статьи бюджета → DTO грида.</summary>
internal static class BudgetItemWebMapping
{
    /// <summary>Отказ в правке, если в форме нет id статьи или он чужой: без id модель проверяется по правилам
    /// новой статьи, и пустое количество стало бы единицей у существующей.</summary>
    public const string OtherItemInBody = "Форма относится к другой статье бюджета";

    public static MarkdownString? ToMarkdown(string? markdown)
        => string.IsNullOrWhiteSpace(markdown) ? null : new MarkdownString(markdown);

    /// <summary>Форма статьи → доменные поля; обязательность полей уже проверила валидация модели,
    /// пустые количества новой статьи подставляются здесь.</summary>
    public static BudgetItemFields ToFields(BudgetItemEditViewModel model)
    {
        model.FillMissingQuantities();
        return new(
            model.MasterId!,
            model.Name,
            model.CategoryPath,
            model.PlannedQuantity!.Value,
            model.PlannedPrice!.Value,
            model.OccurredAt,
            ToMarkdown(model.Description),
            model.ActualQuantity,
            model.ActualPrice);
    }

    public static string CategoryPathText(BudgetItemInfo item)
        => string.Join("\\", item.CategoryPath.Select(segment => segment.Name));

    /// <summary>Имена мастеров — из метаданных проекта: UserInfoHeader есть у каждого мастера, включая бывших.</summary>
    public static Dictionary<UserIdentification, string> MasterNames(ProjectInfo projectInfo)
        => projectInfo.Masters
            .Concat(projectInfo.FormerMasters)
            .ToDictionary(master => master.UserId, master => master.UserInfo.DisplayName.DisplayName);

    public static BudgetItemViewModel[] ToDtos(ProjectInfo projectInfo, IReadOnlyCollection<BudgetItemInfo> items)
    {
        var masterNames = MasterNames(projectInfo);
        return items.Select(item => ToDto(item, masterNames)).ToArray();
    }

    private static BudgetItemViewModel ToDto(BudgetItemInfo item, Dictionary<UserIdentification, string> masterNames)
        => new(
            item.BudgetItemId,
            item.Name,
            CategoryPathText(item),
            item.PlannedQuantity,
            item.PlannedPrice,
            item.ActualQuantity,
            item.ActualPrice,
            item.OccurredAt,
            item.State.ToView(),
            masterNames[item.MasterId],
            masterNames[item.CreatedById],
            item.Description?.Value,
            item.MasterId);
}
