namespace JoinRpg.Web.ProjectMasterTools.Fields;

public record GameFieldListViewModel(FieldNavigationModel Navigation, IReadOnlyList<GameFieldListItemViewModel> Items);
