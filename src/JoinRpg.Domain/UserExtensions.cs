using JoinRpg.DomainTypes.Users;

namespace JoinRpg.Domain;

public static class UserExtensions
{
    public static UserIdentification GetId(this User user) => new UserIdentification(user.UserId);

    /// <summary>
    /// Returns display name of a user
    /// </summary>
    public static string GetDisplayName(this User user)
    {
        return user.ExtractDisplayName().DisplayName;
    }

    /// <summary>
    /// Сервисы пишут отображаемое имя только так: знак клуба в начале ставится или снимается по
    /// <see cref="User.IsBastiliaMember"/> (<see cref="BastiliaNameMark"/>).
    /// </summary>
    public static void SetPrefferedName(this User user, string? name)
    {
        user.PrefferedName = BastiliaNameMark.Apply(name, user.IsBastiliaMember);
        if (user.PrefferedName is null && user.IsBastiliaMember)
        {
            // Имени нет — сайт показывает начало почты (UserDisplayName), и знак ставим перед ним же.
            user.PrefferedName = BastiliaNameMark.Apply(new Email(user.Email).UserPart, isBastiliaMember: true);
        }
    }

    /// <summary>Меняет признак члена клуба и приводит к нему отображаемое имя.</summary>
    public static void SetBastiliaMember(this User user, bool isBastiliaMember)
    {
        user.IsBastiliaMember = isBastiliaMember;
        user.SetPrefferedName(user.PrefferedName);
    }
}
