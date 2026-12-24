namespace JoinRpg.Common.Postbox;

/// <summary>Адрес с именем — для полей «От кого» и «Ответить».</summary>
/// <param name="DisplayName">Имя как есть: кавычки вокруг имени со спецсимволами добавит отправка.</param>
/// <param name="Email">Адрес.</param>
public sealed record PostboxAddress(string DisplayName, Email Email);
