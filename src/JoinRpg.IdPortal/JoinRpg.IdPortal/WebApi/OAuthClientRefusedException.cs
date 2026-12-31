using JoinRpg.Common.WebComponents;

namespace JoinRpg.IdPortal.WebApi;

/// <summary>Отказ в действии с OAuth-клиентом: текст показывают администратору, код уходит в ответ API.</summary>
internal class OAuthClientRefusedException(int statusCode, string message) : ServerProblemException(message)
{
    public int StatusCode { get; } = statusCode;
}
