namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Назначение поля <see cref="JoinPasswordInput"/>: задаёт атрибут <c>autocomplete</c>.
/// </summary>
public enum PasswordPurpose
{
    /// <summary>Текущий пароль — вход, подтверждение старого пароля (<c>current-password</c>).</summary>
    Current,

    /// <summary>Новый пароль и его повтор — регистрация, сброс, смена (<c>new-password</c>).</summary>
    New,
}
