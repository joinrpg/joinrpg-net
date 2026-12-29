using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Pages.GamePages;

/// <summary>
/// Создание поля проекта. Без [ProjectShouldBeActive]: поля можно настраивать и в заблокированном проекте (ADR023).
/// </summary>
[RequireMaster(Permission.CanChangeFields)]
public class FieldCreateModel(FieldSetupManager manager) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public required ProjectIdentification ProjectId { get; set; }

    public FieldNavigationModel Navigation { get; private set; } = null!;

    public ProjectFieldFormViewModel Form { get; private set; } = null!;

    public async Task OnGet()
    {
        Navigation = await manager.GetNavigationAsync(ProjectId, FieldNavigationPage.AddField);
        Form = new ProjectFieldFormViewModel { ProjectId = ProjectId, EditAccess = FieldEditAccessViewModel.MasterOnly };
    }
}
