using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Web.Finances.BudgetItems;

/// <summary>Подписи общих компонентов статей бюджета, зависящие от вида статьи (ADR033 §6).</summary>
internal static class BudgetItemKindTexts
{
    public static string NewItemCaption(this BudgetItemKind kind)
        => Select(kind, expense: "Новый расход", income: "Новый доход");

    public static string EditItemCaption(this BudgetItemKind kind)
        => Select(kind, expense: "Редактирование расхода", income: "Редактирование дохода");

    public static string EmptyListText(this BudgetItemKind kind)
        => Select(kind, expense: "Расходов пока нет", income: "Доходов пока нет");

    public static string AddAnotherLabel(this BudgetItemKind kind)
        => Select(kind, expense: "Продолжить добавлять расходы", income: "Продолжить добавлять доходы");

    public static string CategoryDescription(this BudgetItemKind kind)
        => Select(kind,
            expense: "Путь через «\\»: например, Аренда базы\\Жилые корпуса",
            income: "Путь через «\\»: например, Спонсоры\\Магазины");

    public static string MasterDescription(this BudgetItemKind kind)
        => Select(kind, expense: "Мастер, который несёт расход", income: "Мастер, у которого деньги на руках");

    /// <summary>Имя формы (префикс имён полей ввода): у расходов прежнее.</summary>
    public static string FormName(this BudgetItemKind kind)
        => Select(kind, expense: "ExpenseEdit", income: "IncomeEdit");

    private static string Select(BudgetItemKind kind, string expense, string income) => kind switch
    {
        BudgetItemKind.Expense => expense,
        BudgetItemKind.Income => income,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
