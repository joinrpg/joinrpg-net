namespace JoinRpg.Mcp;

/// <summary>
/// Что делает инструмент — для человека: показывается на странице /mcp/tools. Модель этого текста не видит,
/// для неё есть <see cref="System.ComponentModel.DescriptionAttribute"/>. Меняешь одно — проверь и другое.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class McpHumanDescriptionAttribute(string description) : Attribute
{
    public string Description { get; } = description;
}
