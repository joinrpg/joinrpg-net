using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers;
using JoinRpg.WebPortal.Managers.Fields;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Pages.GamePages;

/// <summary>
/// Правка поля проекта и список его значений. Без [ProjectShouldBeActive]: поля можно настраивать
/// и в заблокированном проекте (ADR023).
/// </summary>
[RequireMaster(Permission.CanChangeFields)]
public class FieldEditModel(IProjectFieldOperationsClient client, FieldSetupManager manager) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public required ProjectIdentification ProjectId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int ProjectFieldId { get; set; }

    public FieldNavigationModel Navigation { get; private set; } = null!;

    public ProjectFieldFormViewModel Form { get; private set; } = null!;

    /// <summary>Список значений поля; <c>null</c>, если у поля такого типа значений нет.</summary>
    public FieldValuesListModel? ValuesList { get; private set; }

    public async Task<IActionResult> OnGet()
    {
        var fieldId = new ProjectFieldIdentification(ProjectId, ProjectFieldId);
        try
        {
            Form = await client.GetFieldForEdit(fieldId);
        }
        catch (JoinRpgEntityNotFoundException)
        {
            return NotFound();
        }
        Navigation = await manager.GetNavigationAsync(ProjectId, FieldNavigationPage.EditField);
        ValuesList = await manager.GetValuesListAsync(fieldId);
        return Page();
    }
}
