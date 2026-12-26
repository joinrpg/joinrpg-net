namespace JoinRpg.Mcp;

/// <summary>
/// Scope, без которого инструмент вызвать нельзя. По атрибуту <see cref="McpScopeChallenge"/> отвечает
/// HTTP 403 ещё до вызова инструмента. Сам инструмент проверяет scope ещё раз —
/// <see cref="McpAuthContext.EnsureScopeGranted"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class McpRequiredScopeAttribute(string scope) : Attribute
{
    public string Scope { get; } = scope;
}
