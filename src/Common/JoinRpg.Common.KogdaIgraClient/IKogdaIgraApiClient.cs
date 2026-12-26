using System.Text.Json.Serialization;

namespace JoinRpg.Common.KogdaIgraClient;

/// <summary>
/// Клиент API КогдаИгры (календарь ролевых игр).
/// </summary>
public interface IKogdaIgraApiClient
{
    /// <summary>
    /// Возвращает Id и время правки игр, изменённых на КогдаИгре после <paramref name="since"/>.
    /// Момент передаётся в API как unix-секунды; значения до 1970 года заменяются на 0.
    /// Записи-переадресации и записи без даты пропускаются.
    /// </summary>
    /// <param name="since">Момент, начиная с которого искать изменения.</param>
    /// <exception cref="KogdaIgraConnectException">Ошибка сети или код ответа не 2xx.</exception>
    /// <exception cref="KogdaIgraEmptyResponseException">Пустой ответ.</exception>
    /// <exception cref="KogdaIgraParseException">Ответ не разобран (Id = 0).</exception>
    Task<KogdaIgraGameUpdateMarker[]> GetChangedGamesSince(DateTimeOffset since);

    /// <summary>
    /// Возвращает карточку игры с КогдаИгры.
    /// </summary>
    /// <param name="gameId">Id игры на КогдаИгре.</param>
    /// <returns>
    /// Карточка игры или <see langword="null"/>, если игры нет (Id или продолжительность в ответе равны 0),
    /// либо непустое поле uri не является абсолютным http(s)-адресом.
    /// </returns>
    /// <exception cref="KogdaIgraConnectException">Ошибка сети или код ответа не 2xx.</exception>
    /// <exception cref="KogdaIgraEmptyResponseException">Пустой ответ.</exception>
    /// <exception cref="KogdaIgraParseException">Ответ не разобран или вернул чужую запись с пустым названием.</exception>
    Task<KogdaIgraGameInfo?> GetGameInfo(int gameId);
}

/// <summary>
/// Id игры и время её последней правки на КогдаИгре.
/// </summary>
/// <param name="Id">Id игры на КогдаИгре.</param>
/// <param name="UpdateDate">Время последней правки игры.</param>
public record class KogdaIgraGameUpdateMarker(int Id, DateTimeOffset UpdateDate);

/// <summary>
/// Карточка игры с КогдаИгры, разобранная из ответа API.
/// </summary>
/// <param name="Id">Id игры на КогдаИгре.</param>
/// <param name="Name">Название игры.</param>
/// <param name="GameData">Исходный JSON-ответ API, из которого разобрана карточка.</param>
/// <param name="UpdateDate">Время последней правки; если API его не вернула — текущее время сервера.</param>
/// <param name="Begin">Первый день игры.</param>
/// <param name="End">Последний день игры включительно: <paramref name="Begin"/> плюс продолжительность в днях минус 1.</param>
/// <param name="RegionName">Название региона из поля <c>sub_region_disp_name</c> ответа API.</param>
/// <param name="RegionShortName">Название региона из поля <c>sub_region_name</c> ответа API.</param>
/// <param name="MasterGroupName">Название мастерской группы (поле <c>mg</c>).</param>
/// <param name="SiteUri">Ссылка на сайт игры; <see langword="null"/>, если поле пустое.</param>
/// <param name="VkClub">Клуб ВКонтакте; <see langword="null"/>, если API не вернула поле.</param>
/// <param name="LiveJournalCommunity">Сообщество LiveJournal (поле <c>lj_comm</c>); <see langword="null"/>, если API не вернула поле.</param>
/// <param name="TelegramChannel">Telegram-канал; <see langword="null"/>, если API не вернула поле.</param>
/// <param name="IsDeleted">Игра помечена удалённой на КогдаИгре (<c>deleted_flag</c> равен 1), но её данные API всё равно отдаёт.</param>
/// <param name="Status">Числовой код статуса игры (0=OK, 1=Прошла, 3=Отложена, 5=Отменена и т.д.); <see langword="null"/> — API его не вернула.</param>
/// <param name="SubRegionId">Числовой код субрегиона проведения игры (<c>sub_region_id</c>); <see langword="null"/> — API его не вернула.</param>
public record class KogdaIgraGameInfo(
    int Id,
    string Name,
    string GameData,
    [property: JsonPropertyName("update_date")]
    DateTimeOffset UpdateDate,
    DateOnly Begin,
    DateOnly End,
    string RegionName,
    string RegionShortName,
    string MasterGroupName,
    Uri? SiteUri,
    string? VkClub,
    string? LiveJournalCommunity,
    string? TelegramChannel,
    bool IsDeleted,
    int? Status,
    int? SubRegionId
    );
