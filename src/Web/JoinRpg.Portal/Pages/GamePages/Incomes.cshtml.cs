using JoinRpg.Portal.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Pages.GamePages;

/// <summary>Страница «Финансы → Доходы» (ADR033 §6): грид и диалоги — остров <c>IncomesPage</c>.</summary>
[RequireMaster]
public class IncomesModel : PageModel
{
    [BindProperty(SupportsGet = true)]
    public required ProjectIdentification ProjectId { get; set; }
}
