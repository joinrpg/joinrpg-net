namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Отображаемое имя пользователя и, если есть, его полное ФИО.</summary>
/// <param name="DisplayName">Имя для показа: предпочтительное имя, либо локальная часть почты.</param>
/// <param name="FullName">Полное ФИО или <c>null</c>, если его нет.</param>
[method: System.Text.Json.Serialization.JsonConstructor]
public record UserDisplayName(
    string DisplayName,
    string? FullName)
{
    /// <summary>Строит имя из ФИО и почты; бросает <see cref="ArgumentNullException"/>, если один из аргументов <c>null</c>.</summary>
    public UserDisplayName(UserFullName fullName, Email email) : this(GetDisplayName(fullName, email), fullName?.FullName)
    {
    }

    private static string GetDisplayName(UserFullName fullName, Email email)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        ArgumentNullException.ThrowIfNull(email);

        if (!string.IsNullOrWhiteSpace(fullName.PrefferedName?.Value))
        {
            return fullName.PrefferedName.Value;
        }
        // ФИО намеренно не подставляем вместо ника: оно доступно отдельно, в FullName.
        return email.UserPart;
    }

    /// <summary>Имя с ФИО в скобках, например «Ник (Иван Петров)»; если ФИО пусто, только <see cref="DisplayName"/>.</summary>
    public string ToLongString() => string.IsNullOrWhiteSpace(FullName) ? DisplayName : $"{DisplayName} ({FullName})";

    /// <summary>Вид «User(имя)» без ФИО.</summary>
    public override string ToString() => $"User({DisplayName})";

}
