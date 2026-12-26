using Microsoft.AspNetCore.Mvc.Filters;
using Serilog;

namespace JoinRpg.Common.WebInfrastructure.Logging.Filters;

/// <summary>
/// Добавляет в диагностический контекст Serilog данные Razor Pages: обработчик, маршрут, имя и валидность модели.
/// </summary>
public class SerilogRazorPagesFilter(IDiagnosticContext diagnosticContext) : IPageFilter
{
    /// <summary>
    /// Записывает имя обработчика страницы (если известно) и данные маршрута.
    /// </summary>
    public void OnPageHandlerSelected(PageHandlerSelectedContext context)
    {
        var name = context.HandlerMethod?.Name ?? context.HandlerMethod?.MethodInfo.Name;
        if (name != null)
        {
            diagnosticContext.Set("RazorPageHandler", name);
        }

        diagnosticContext.Set("RouteData", context.ActionDescriptor.RouteValues);
        diagnosticContext.Set("ActionName", context.ActionDescriptor.DisplayName);
        diagnosticContext.Set("ActionId", context.ActionDescriptor.Id);
        diagnosticContext.Set("ValidationState", context.ModelState.IsValid);
    }

    // Required by the interface
    /// <summary>
    /// Пустая реализация.
    /// </summary>
    public void OnPageHandlerExecuted(PageHandlerExecutedContext context) { }

    /// <summary>
    /// Пустая реализация.
    /// </summary>
    public void OnPageHandlerExecuting(PageHandlerExecutingContext context) { }
}
