using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Extensions.Skills;

namespace JoinRpg.Mcp;

/// <summary>
/// Скиллы — подробные инструкции, которые клиент загружает по необходимости (ADR012 §7). Каждый лежит в своей
/// папке в <c>Skills</c> и подхватывается сам.
/// </summary>
internal static class McpSkillRegistration
{
    public static string SkillsDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Skills");

    // Весь API расширения в SDK помечен экспериментальным: ломающие изменения возможны при любом обновлении.
#pragma warning disable MCPEXP005
    public static IMcpServerBuilder WithJoinSkills(this IMcpServerBuilder builder)
        => builder.WithSkillsFromSubdirectories(SkillsDirectory);
#pragma warning restore MCPEXP005
}
