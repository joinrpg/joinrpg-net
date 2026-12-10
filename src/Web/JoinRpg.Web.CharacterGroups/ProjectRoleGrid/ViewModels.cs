using System.Text.Json.Serialization;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Web.CharacterGroups.ProjectRoleGrid;

/// <summary>
/// Результат запроса сетки ролей. При отсутствии доступа (непубличный список без
/// мастер-доступа) <see cref="HasAccess"/> == false и заполнен <see cref="NoAccess"/> —
/// показываем панель, а не ошибку. Если запрошенной группы или сетки в проекте нет
/// (битая ссылка, закладка на удалённое), <see cref="NotFound"/> == true — это тоже
/// ожидаемая ситуация, а не сбой: остров показывает панель, сервер не отдаёт 500.
/// </summary>
public record ProjectRoleGridViewResult(
    bool HasAccess,
    ProjectRoleGridViewModel? Grid,
    NoAccessToProjectViewModel? NoAccess,
    bool NotFound = false)
{
    public static ProjectRoleGridViewResult CreateNotFound()
        => new(HasAccess: true, Grid: null, NoAccess: null, NotFound: true);
}

/// <summary>
/// Сетка ролей для отображения. В табличных режимах колонки в фиксированном порядке:
/// Персонаж → Игрок (если есть) → Группы (если есть) → Поля. В режиме дерева поля и группы
/// показываются под именем персонажа.
/// </summary>
/// <param name="CanEditGroups">Можно настраивать группы и сетку, переставлять группы и персонажей —
/// и в заблокированном проекте (ADR023)</param>
/// <param name="CanEditRoles">Можно править и добавлять персонажей, удалять группы — только в активном проекте</param>
/// <param name="RootGroupId">Корневая группа сетки — для меню управления группой у заголовка</param>
/// <param name="SuppressFieldLabels">Не подписывать значения полей в режиме дерева
/// (выбрано единственное поле и это «Описание персонажа»)</param>
/// <param name="DefaultClaimProjectStatus">Статус проекта для большой кнопки «Заявиться» у заголовка
/// (заявка на шаблон по умолчанию). null — кнопки нет: шаблона у проекта нет или проект в архиве.</param>
/// <param name="PlayerAvatar">Аватарки в колонке «Игрок»: у строк без открытого игрока — заглушка того же размера</param>
/// <param name="DeletedFieldNames">Удалённые поля, оставшиеся в настройках сетки: колонки для них
/// показываются, пока их не уберут из настроек, а мастеру — предупреждение. Не мастеру — всегда пусто.</param>
public record ProjectRoleGridViewModel(
    ProjectRolesListIdentification? RolesListId,
    string Name,
    bool CanEditGroups,
    bool CanEditRoles,
    bool HasMasterAccess,
    bool HasPlayerColumn,
    bool HasGroupsColumn,
    IReadOnlyList<string> FieldColumnNames,
    IReadOnlyList<ProjectRoleGridRowViewModel> Rows,
    RolesGridGroupsViewMode GroupsViewMode,
    CharacterGroupIdentification RootGroupId,
    CharacterGroupType RootGroupType,
    bool SuppressFieldLabels,
    ProjectLifecycleStatus? DefaultClaimProjectStatus,
    PlayerAvatarMode PlayerAvatar = PlayerAvatarMode.None,
    IReadOnlyList<string>? DeletedFieldNames = null);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(ProjectRoleGridCharacterRowViewModel), "character")]
[JsonDerivedType(typeof(ProjectRoleGridGroupHeaderRowViewModel), "group")]
public abstract record ProjectRoleGridRowViewModel;

/// <param name="Player">null — колонка «Игрок» в этой сетке скрыта</param>
public record ProjectRoleGridCharacterRowViewModel(
    CharacterLinkWithEditViewModel Character,
    PlayerCellViewModel? Player,
    GroupsCellViewModel? Groups,
    IReadOnlyList<ProjectRoleGridFieldValueViewModel> FieldValues,
    CharacterGroupIdentification GroupId,
    int ActiveClaimsCount = 0,
    bool FirstCopy = true) : ProjectRoleGridRowViewModel, IMoveableListItem
{
    string IMoveableListItem.Id => Character.Character.CharacterId.ToString();
    string IMoveableListItem.ParentId => GroupId.ToString();
    string IMoveableListItem.DisplayText => Character.Character.Name;
    string IMoveableListItem.Subtext => "";
}

/// <summary>
/// Значение поля в сетке ролей.
/// </summary>
/// <param name="Html">Готовый HTML значения (markdown или экранированный текст)</param>
/// <param name="UserLinks">
/// Задан — поле ссылается на пользователей (ADR017), показываем их, а не <paramref name="Html"/>:
/// там лежали бы сырые id.
/// </param>
public record ProjectRoleGridFieldValueViewModel(string Html, IReadOnlyList<UserLinkViewModel>? UserLinks = null)
{
    // Это нужно, потому что MarkupString не умеет нормально десереиализоваться из JSON
    [JsonIgnore]
    public MarkupString Markup { get; } = new MarkupString(Html);

    [JsonIgnore]
    public bool HasValue => UserLinks is { } userLinks ? userLinks.Count > 0 : !string.IsNullOrWhiteSpace(Html);
}

/// <param name="Depth">Глубина вложенности в режиме дерева (0 = корневая группа сетки)</param>
/// <param name="FirstCopy">false — группа уже встречалась выше по дереву (у другого родителя), содержимое не повторяется</param>
/// <param name="Path">Путь по дереву «А→Б→В» для всплывающей подсказки (режим дерева)</param>
/// <param name="BoundExpression">Для спецгрупп — выражение «Поле = Значение», по которому группа заполняется</param>
public record ProjectRoleGridGroupHeaderRowViewModel(
    CharacterGroupLinkSlimViewModel Group,
    string? DescriptionHtml,
    CharacterGroupType GroupType,
    int Depth = 0,
    bool FirstCopy = true,
    string? Path = null,
    string? BoundExpression = null,
    CharacterGroupIdentification? ParentGroupId = null) : ProjectRoleGridRowViewModel, IMoveableListItem
{
    string IMoveableListItem.Id => Group.CharacterGroupId.ToString();
    string IMoveableListItem.ParentId => ParentGroupId?.ToString() ?? "";
    string IMoveableListItem.DisplayText => Group.Name;
    string IMoveableListItem.Subtext => "";

    // Это нужно, потому что MarkupString не умеет нормально десереиализоваться из JSON
    [JsonIgnore]
    public MarkupString? Description { get; } = DescriptionHtml is null ? null : new MarkupString(DescriptionHtml);

    public bool IsSpecial => GroupType is CharacterGroupType.SpecialToField or CharacterGroupType.SpecialToValue;
}

// Contacts — null, если показывать нечего; пустыми (без единого контакта) не бывают:
// ячейка рисует скобки вокруг контактов по одному факту их наличия.
// AvatarUri — только если сетка настроена показывать аватарки и игрок не скрыт.
public record PlayerCellViewModel(
    CharacterApplyViewModel ApplyStatus,
    UserContacts? Contacts,
    UserLinkViewModel? Link = null,
    Uri? AvatarUri = null);

public record GroupsCellViewModel(IReadOnlyList<CharacterGroupLinkSlimViewModel> Groups);
