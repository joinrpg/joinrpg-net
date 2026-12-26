namespace JoinRpg.Common.KogdaIgraClient;

/// <summary>
/// Ошибка сети при обращении к API КогдаИгры: исключение при запросе или код ответа не 2xx.
/// </summary>
/// <param name="inner">Исходное исключение.</param>
/// <param name="message">Текст ошибки; по умолчанию «Ошибка при соединении с КогдаИгрой».</param>
public class KogdaIgraConnectException(Exception inner, string message = "Ошибка при соединении с КогдаИгрой") : Exception(message, inner);

/// <summary>
/// Ответ КогдаИгры не удалось разобрать: невалидный JSON, JSON-литерал null или чужая запись вместо запрошенной игры.
/// </summary>
/// <param name="Id">Id запрошенной игры; 0, если разбирался список изменений.</param>
/// <param name="message">Текст ошибки; по умолчанию «Ошибка при разборе ответа от КогдаИгры».</param>
public class KogdaIgraParseException(int Id, string message = "Ошибка при разборе ответа от КогдаИгры") : Exception(message)
{
    /// <summary>
    /// Id запрошенной игры; 0, если разбирался список изменений.
    /// </summary>
    public int Id { get; } = Id;
}

/// <summary>
/// КогдаИгра вернула пустую строку (или только пробелы) вместо JSON.
/// </summary>
/// <param name="message">Текст ошибки; по умолчанию «КогдаИгра вернула пустой ответ вместо JSON».</param>
public class KogdaIgraEmptyResponseException(string message = "КогдаИгра вернула пустой ответ вместо JSON")
    : Exception(message);
