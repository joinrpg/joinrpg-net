namespace JoinRpg.Common.WebComponents;

/// <summary>Тип поля <see cref="JoinTextInput"/> (атрибут <c>type</c>).</summary>
public enum TextInputType
{
    /// <summary>Обычное текстовое поле (<c>text</c>).</summary>
    Text,

    /// <summary>Email (<c>email</c>).</summary>
    Email,

    /// <summary>Пароль (<c>password</c>).</summary>
    Password,

    /// <summary>Скрытое поле (<c>hidden</c>).</summary>
    Hidden,
}
