using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.Users;

namespace JoinRpg.Web.UserProfile;

/// <summary>
/// Единственный способ построить карточку пользователя (<see cref="UserProfileDetailsViewModel"/>).
/// Всё, что карточке нужно от сервера, она получает здесь, так что вызывающему нечего забыть дозаполнить.
/// </summary>
public class UserProfileDetailsBuilder(IAvatarUriResolver avatarUriResolver)
{
    private const int CardAvatarSize = 64;

    /// <inheritdoc cref="UserProfileDetailsViewModel(UserInfoExtended, UserInfoExtended?)"/>
    public UserProfileDetailsViewModel Build(UserInfoExtended user, UserInfoExtended? currentUser)
        => new(user, currentUser) { Avatar = GetAvatar(user) };

    /// <inheritdoc cref="UserProfileDetailsViewModel(UserInfoExtended, ProjectInfo, UserIdentification?, bool)"/>
    public UserProfileDetailsViewModel Build(UserInfoExtended user, ProjectInfo currentProject, UserIdentification? currentUserId, bool viewAsAdmin)
        => new(user, currentProject, currentUserId, viewAsAdmin) { Avatar = GetAvatar(user) };

    /// <inheritdoc cref="UserProfileDetailsViewModel(UserInfoExtended, UserProfileAccessReason, bool)"/>
    public UserProfileDetailsViewModel Build(UserInfoExtended user, UserProfileAccessReason accessReason, bool viewAsAdmin)
        => new(user, accessReason, viewAsAdmin) { Avatar = GetAvatar(user) };

    private AvatarInfo? GetAvatar(UserInfoExtended user)
        => user.SelectedAvatar is { } avatar
            ? new AvatarInfo(avatarUriResolver.GetAvatarUri(avatar.CachedUri, avatar.OriginalUri), CardAvatarSize)
            : null;
}
