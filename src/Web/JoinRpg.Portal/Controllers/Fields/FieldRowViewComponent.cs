using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.Fields;

public class FieldRowViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(GameFieldListItemViewModel field, IReadOnlyList<GameFieldListItemViewModel> allItems, bool showPrice)
        => View("FieldRow", new FieldRowModel(field, allItems, showPrice));
}

public record FieldRowModel(GameFieldListItemViewModel Field, IReadOnlyList<GameFieldListItemViewModel> AllItems, bool ShowPrice);
