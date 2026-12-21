using System.Text.Json.Serialization;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Пользователь для <see cref="JoinUserLink"/>: кто он и как его показывать.
/// </summary>
/// <param name="UserId">null в режиме <see cref="ViewMode.Hide"/> — ссылки на профиль там нет.
/// Фиктивного id тут быть не должно: модель ездит по JSON, а парсер типизированных id
/// не принимает неположительные значения (был баг: сетка ролей падала на UserId(-1)).</param>
/// <param name="DisplayName">Текст ссылки.</param>
/// <param name="ViewMode">Как показывать: ссылкой, заглушкой вместо неё или пояснением.</param>
/// <param name="Slug">Человекочитаемый идентификатор профиля (например, «ivanov» для ссылки
/// вида /member/ivanov). Опционален: хост заполняет его при маппинге своей модели пользователя,
/// а локатор решает, строить ссылку по slug или по id.</param>
// JsonConstructor нужен, потому что конструкторов стало два, и System.Text.Json не умеет выбирать сам.
[method: JsonConstructor]
public record UserLinkViewModel(UserIdentification? UserId, string DisplayName, ViewMode ViewMode, string? Slug = null)
{
    /// <summary>
    /// Пользователь скрыт от смотрящего: ни имени, ни ссылки на профиль. <see cref="JoinUserLink"/>
    /// выводит вместо имени свой <see cref="JoinUserLink.HiddenLabel"/>, а не <see cref="DisplayName"/>.
    /// </summary>
    public static readonly UserLinkViewModel Hidden = new((UserIdentification?)null, "скрыто", ViewMode.Hide);

    /// <summary>
    /// Пользователь, на которого ссылались, больше не существует. Ссылки нет (см. UserId), но,
    /// в отличие от <see cref="Hidden"/>, скрывать нечего — так и пишем.
    /// </summary>
    public static readonly UserLinkViewModel Deleted = new((UserIdentification?)null, "пользователь удалён", ViewMode.Deleted);

    /// <summary>
    /// В режиме <see cref="ViewMode.Hide"/> данные пользователя не попадают в модель вообще.
    /// </summary>
    public UserLinkViewModel(UserInfoHeader user, ViewMode viewMode = ViewMode.Show)
        : this(
            viewMode == ViewMode.Hide ? Hidden.UserId : user.UserId,
            viewMode == ViewMode.Hide ? Hidden.DisplayName : user.DisplayName.DisplayName,
            viewMode)
    {
    }
}
