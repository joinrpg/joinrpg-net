using JoinRpg.DomainTypes;

namespace JoinRpg.Web.Finances.Incomes;

/// <summary>Ссылки на страницы доходов проекта (ADR033 §6).</summary>
public interface IIncomesUriLocator
{
    /// <summary>Страница доходов проекта.</summary>
    Uri GetIncomesUri(ProjectIdentification projectId);
}
