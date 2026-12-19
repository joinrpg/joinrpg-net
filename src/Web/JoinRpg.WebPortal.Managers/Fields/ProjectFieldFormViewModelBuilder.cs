using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;

namespace JoinRpg.WebPortal.Managers.Fields;

public static class ProjectFieldFormViewModelBuilder
{
    /// <summary>
    /// Форма правки существующего поля.
    /// </summary>
    public static ProjectFieldFormViewModel ToFormViewModel(this ProjectFieldInfo field)
        => new()
        {
            ProjectId = field.Id.ProjectId,
            FieldId = field.Id,
            Name = field.Name,
            FieldViewType = (ProjectFieldViewType)field.Type,
            FieldBoundTo = (FieldBoundToViewModel)field.BoundTo,
            MandatoryStatus = (MandatoryStatusViewType)field.MandatoryStatus,
            IsPublic = field.IsPublic,
            CanPlayerView = field.CanPlayerView,
            CanPlayerEdit = field.CanPlayerEdit,
            ShowForUnApprovedClaim = field.ShowOnUnApprovedClaims,
            DescriptionEditable = field.Description?.Value ?? "",
            MasterDescriptionEditable = field.MasterDescription?.Value ?? "",
            ShowForGroups = [.. field.GroupsAvailableForIds],
            ValidForNpc = field.ValidForNpc,
            IncludeInPrint = field.IncludeInPrint,
            Price = field.Price,
            ProgrammaticValue = field.ProgrammaticValue ?? "",
            IsNameField = field.IsName,
            IsActive = field.IsActive,
            // Как правило сервиса: цены всех значений, включая неактивные
            HasPricedVariants = field.Variants.Any(v => v.Price != 0),
        };
}
