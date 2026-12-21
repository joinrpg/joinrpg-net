namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Контакты пользователя для отображения. Заполненные поля рисуются типизированными
/// компонентами (<c>JoinEmailLink</c>, <c>JoinVkLink</c>, <c>JoinTelegramLink</c>, <c>JoinLiveJournalLink</c>);
/// пустые опускаются.
/// </summary>
public record UserContacts(Email? Email, VkSocialLink? Vk, TelegramSocialLink? Telegram, LiveJournalId? LiveJournal)
{
    /// <summary>
    /// Контакты, если есть хотя бы один; иначе <c>null</c>. Пустой <see cref="UserContacts"/>
    /// отображать нечего — вызывающий код рисует вокруг контактов обрамление (скобки)
    /// по одному факту их наличия.
    /// </summary>
    public static UserContacts? CreateIfAny(Email? email, VkSocialLink? vk, TelegramSocialLink? telegram, LiveJournalId? liveJournal)
        => email is null && vk is null && telegram is null && liveJournal is null
            ? null
            : new UserContacts(email, vk, telegram, liveJournal);
}
