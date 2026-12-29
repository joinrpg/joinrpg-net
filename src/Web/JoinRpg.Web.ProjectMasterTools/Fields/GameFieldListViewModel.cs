namespace JoinRpg.Web.ProjectMasterTools.Fields;

public record GameFieldListViewModel(FieldNavigationModel Navigation, IReadOnlyList<GameFieldListItemViewModel> Items)
{
    /// <summary>Колонка цены нужна, только если цена есть хотя бы у одного поля.</summary>
    public bool ShowPrice => Items.Any(item => item.HasPrice);
}
