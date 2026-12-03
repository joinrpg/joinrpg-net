using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Users;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;

namespace JoinRpg.Data.Interfaces;

public interface IUserRepository
{
    Task<User> GetById(int id);

    Task<User> WithProfile(int userId);
    Task<User> GetWithSubscribe(int currentUserId);

    /// <summary>
    /// Пользователи без выбранной аватарки, страница по id.
    /// </summary>
    Task<IReadOnlyCollection<UserIdentification>> GetUsersWithoutSelectedAvatar(KeySetPagination pagination);

    /// <summary>
    /// Пользователи вместе с аватарками — для правки.
    /// </summary>
    Task<IReadOnlyCollection<User>> GetUsersWithAvatars(IReadOnlyCollection<UserIdentification> userIds);
    Task<UserAvatar> LoadAvatar(AvatarIdentification userAvatarId);

    /// <summary>
    /// Аватарки пачкой, одним запросом. Отсутствующих в БД в ответе нет; повторы во входе не размножают ответ.
    /// </summary>
    Task<IReadOnlyCollection<UserAvatar>> LoadAvatars(IReadOnlyCollection<AvatarIdentification> avatarIds);

    Task<UserInfoExtended?> GetUserInfoExtended(UserIdentification userId);

    /// <summary>
    /// Профили пользователей пачкой — без связей (заявок и доступов к проектам), для списков.
    /// Полный <see cref="UserInfoExtended"/> со связями грузится по одному через <see cref="GetUserInfoExtended"/>.
    /// </summary>
    Task<IReadOnlyCollection<UserInfo>> GetUserInfos(IReadOnlyCollection<UserIdentification> userIds);

    Task<IReadOnlyCollection<UserInfoHeader>> GetUserInfoHeaders(IReadOnlyCollection<UserIdentification> userIds);

    /// <summary>
    /// Телефоны пользователей пачкой. Пользователи без телефона в словарь не попадают.
    /// </summary>
    /// <remarks>
    /// Отдельно от <see cref="GetUserInfos"/>: тому нужен весь профиль, и он тянет вложенными
    /// проекциями заявки, доступы к проектам и внешние логины. Печать конвертов открывается на
    /// весь проект — это до тысячи игроков, — а из профиля ей нужен ровно телефон.
    /// </remarks>
    Task<IReadOnlyDictionary<UserIdentification, PhoneNumber>> GetPhoneNumbers(
        IReadOnlyCollection<UserIdentification> userIds);

    async Task<UserInfoExtended> GetRequiredUserInfoExtended(UserIdentification userId)
    {
        return await GetUserInfoExtended(userId) ?? throw new JoinRpgEntityNotFoundException(userId, "user");
    }
    async Task<IReadOnlyCollection<UserInfo>> GetRequiredUserInfos(IReadOnlyCollection<UserIdentification> userIds)
    {
        var result = await GetUserInfos(userIds);
        if (result.Count != userIds.Count)
        {
            throw new JoinRpgEntityNotFoundException(userIds.Except(result.Select(x => x.UserId)).First(), "user");
        }
        return result;
    }


    async Task<IReadOnlyCollection<UserInfoHeader>> GetRequiredUserInfoHeaders(IReadOnlyCollection<UserIdentification> userIds)
    {
        var result = await GetUserInfoHeaders(userIds);
        if (result.Count != userIds.Count)
        {
            throw new JoinRpgEntityNotFoundException(userIds.Except(result.Select(x => x.UserId)).First(), "user");
        }
        return result;
    }

    async Task<UserInfoHeader> GetRequiredUserInfoHeader(UserIdentification userId)
    {
        return (await GetRequiredUserInfoHeaders([userId])).Single();
    }

    Task<IReadOnlyCollection<UserInfoHeader>> GetAdminUserInfoHeaders();

    Task<UserIdentification?> FindByVk(string vkId);
    Task<UserIdentification?> FindByTelegram(string telegramUsername);
    Task<UserIdentification?> FindByEmail(string email);
}
