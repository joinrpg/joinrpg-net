using Microsoft.AspNetCore.Mvc.Filters;
using Serilog;

namespace JoinRpg.Common.WebInfrastructure.Logging.Filters;

/// <summary>
/// Добавляет в диагностический контекст Serilog данные MVC-действия: маршрут, имя, id и валидность модели.
/// </summary>
public class SerilogMvcFilter(IDiagnosticContext diagnosticContext) : IActionFilter
{
    /// <summary>
    /// Записывает данные действия до его выполнения.
    /// </summary>
    public void OnActionExecuting(ActionExecutingContext context)
    {
        diagnosticContext.Set("RouteData", context.ActionDescriptor.RouteValues);
        diagnosticContext.Set("ActionName", context.ActionDescriptor.DisplayName);
        diagnosticContext.Set("ActionId", context.ActionDescriptor.Id);
        diagnosticContext.Set("ValidationState", context.ModelState.IsValid);
    }

    // Required by the interface
    /// <summary>
    /// Пустая реализация: данные пишутся до выполнения действия.
    /// </summary>
    public void OnActionExecuted(ActionExecutedContext context) { }
}
