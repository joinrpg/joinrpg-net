using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.Fields;

public class FieldRowViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(GameFieldListItemViewModel field, IReadOnlyList<GameFieldListItemViewModel> allItems)
        => View("FieldRow", new FieldRowModel(field, allItems));
}

public record FieldRowModel(GameFieldListItemViewModel Field, IReadOnlyList<GameFieldListItemViewModel> AllItems);
