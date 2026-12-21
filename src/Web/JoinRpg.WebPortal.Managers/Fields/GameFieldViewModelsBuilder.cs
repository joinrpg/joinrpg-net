using JoinRpg.Markdown;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;

namespace JoinRpg.WebPortal.Managers.Fields;

internal static class GameFieldViewModelsBuilder
{
    extension(IEnumerable<ProjectFieldInfo> fields)
    {
        public IReadOnlyList<GameFieldListItemViewModel> ToViewModels(
        ProjectInfo projectInfo,
        UserIdentification userId)
        => fields.Select(f => ToListItemViewModel(f, projectInfo, userId)).ToArray();
    }

    private static GameFieldListItemViewModel ToListItemViewModel(
        ProjectFieldInfo field,
        ProjectInfo projectInfo,
        UserIdentification userId)
    {
        var canEditFields = projectInfo.HasMasterAccess(userId, Permission.CanChangeFields);
        return new GameFieldListItemViewModel
        {
            Id = field.Id,
            Name = field.Name,
            IsActive = field.IsActive,
            IsPublic = field.IsPublic,
            CanPlayerView = field.CanPlayerView,
            CanPlayerEdit = field.CanPlayerEdit,
            GroupNames = [.. projectInfo.GroupTree.GetGroupsById(field.GroupsAvailableForIds).Select(g => g.Name)],
            MandatoryStatus = (MandatoryStatusViewType)field.MandatoryStatus,
            FieldViewType = (ProjectFieldViewType)field.Type,
            FieldBoundTo = (FieldBoundToViewModel)field.BoundTo,
            Price = field.Price,
            DescriptionHtml = field.Description?.ToHtmlString().Value,
            MasterDescriptionHtml = field.MasterDescription?.ToHtmlString().Value,
            HasValueList = field.HasValueList,
            Variants = [.. field.SortedVariants.Select(v => new GameFieldVariantDisplayItem(
                v.Label,
                v.IsActive,
                v.CharacterGroupId))],
            WasEverUsed = field.WasEverUsed,
            CanEditFields = canEditFields,
            UsedInRolesLists = [.. projectInfo.ProjectRolesLists
                .Where(l => l.Fields.Contains(field.Id))
                .Select(l => l.Name)
                .Order()],
        };
    }
}
