using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.Claims.UnifiedGrid;

/// <summary>
/// Фильтр «Проблемы» грида (ADR027, #6087). Только мастерский скоуп: капитан проблем не видит.
/// Варианты не зависят от статуса и пересекаются с ним.
/// </summary>
/// <remarks>
/// Имена значений попадают в query string и в 301-редиректы старых списков — не переименовывать.
/// </remarks>
public enum UgProblemFilterView
{
    /// <summary>
    /// Без фильтра
    /// </summary>
    [Display(Name = "Без фильтра", Description = "Заявки с проблемами и без")]
    None,
    /// <summary>
    /// Заявки с проблемами от <see cref="ProblemSeverity.Warning"/> и выше (старая страница «Проблемные»)
    /// </summary>
    [Display(Name = "С проблемами", Description = "Заявки с предупреждениями и ошибками")]
    WithProblems,
    /// <summary>
    /// Принятые заявки с долгом по взносу и неактивные (отклонённые, отозванные, в листе ожидания)
    /// с уплаченным взносом (старые «Неоплаченные принятые» и «Оплаченные отклонённые»)
    /// </summary>
    // Коротко: полное «С финансовыми проблемами» не помещается в кнопку выпадашки и обрезается.
    // Полная формулировка — в сводке и заголовке выгрузки, см. UgProblemFilterViewExtensions.
    [Display(Name = "Финансы", Description = "Принятые с долгом и неактивные с оплатой")]
    Finance,
    /// <summary>
    /// Заявки с проблемами, которые блокируют регистрацию и которые может исправить игрок
    /// (старая страница «Игрокам нужно заполнить»)
    /// </summary>
    [Display(Name = "Игроку нужно заполнить", Description = "Игрок должен заполнить поля или профиль")]
    PlayerToFill,
}

public static class UgProblemFilterViewExtensions
{
    /// <summary>
    /// Фильтр проблем в сводной строке грида и заголовке выгрузки. Там нет подписи «Проблемы» над
    /// значением, поэтому короткое имя кнопки («Финансы») заменяется полной формулировкой.
    /// </summary>
    public static string GetSummaryText(this UgProblemFilterView problems)
        => problems switch
        {
            UgProblemFilterView.None => "",
            UgProblemFilterView.WithProblems => "с проблемами",
            UgProblemFilterView.Finance => "с финансовыми проблемами",
            UgProblemFilterView.PlayerToFill => "игроку нужно заполнить",
            _ => throw new ArgumentOutOfRangeException(nameof(problems), problems, null),
        };
}
