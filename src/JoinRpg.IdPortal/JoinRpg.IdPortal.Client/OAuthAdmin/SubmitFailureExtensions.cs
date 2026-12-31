using JoinRpg.Common.WebComponents;

namespace JoinRpg.IdPortal.Client.OAuthAdmin;

internal static class SubmitFailureExtensions
{
    /// <summary>
    /// Выполняет действие и возвращает <c>null</c>, если оно удалось, иначе — текст ошибки для пользователя.
    /// Пара к <see cref="LoadFailureExtensions.TryLoadAsync"/>: без неё сбой уронил бы остров вместе с заполненной формой.
    /// </summary>
    public static async Task<string?> TrySubmitAsync(this ILogger logger, Func<Task> submit)
    {
        try
        {
            await submit();
            return null;
        }
        catch (ServerProblemException exception)
        {
            return exception.Message;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Сбой при выполнении действия");
            return "Не удалось выполнить действие. Попробуйте ещё раз.";
        }
    }
}
