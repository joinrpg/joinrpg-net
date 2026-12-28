using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

#pragma warning disable MCPEXP005 // API скиллов в SDK экспериментальный

/// <summary>Скиллы — через настоящие сервер и клиент SDK: клиент сверяет размер и хеш файлов с манифестом.</summary>
public class McpSkillsTests
{
    [Fact]
    public async Task Skills_AreListedAndReadable()
    {
        await using var connection = await McpTestConnection.OpenAsync(server => server.WithJoinSkills());

        connection.Client.ServerCapabilities.SupportsSkills().ShouldBeTrue();

        var skills = await connection.Client.ListSkillsAsync();
        skills.Select(skill => skill.Uri).ShouldBe(["skill://create-character/SKILL.md"]);

        foreach (var listed in skills)
        {
            var skill = await connection.Client.GetSkillAsync(listed.Uri);
            foreach (var file in skill.Resources.Entries.ShouldNotBeNull())
            {
                var content = await connection.Client.ReadSkillResourceAsync(skill, file.Uri);
                content.Contents.ShouldHaveSingleItem();
            }
        }
    }

    /// <summary>Переименованный инструмент модель будет искать напрасно.</summary>
    [Fact]
    public async Task Skills_MentionOnlyExistingTools()
    {
        var tools = McpToolAnnotationsTests.ToolMethods()
            .Select(m => McpServerTool.Create(m, _ => throw new NotSupportedException("Инструмент не вызывается")).ProtocolTool.Name)
            .ToHashSet();

        await using var connection = await McpTestConnection.OpenAsync(server => server.WithJoinSkills());
        foreach (var skill in await connection.Client.ListSkillsAsync())
        {
            var content = await connection.Client.ReadSkillResourceAsync(skill, skill.Uri);
            var text = content.Contents.ShouldHaveSingleItem().ShouldBeOfType<TextResourceContents>().Text;

            // Нечётные куски — то, что стоит в обратных кавычках. Имена инструментов — единственное там в snake_case.
            var mentioned = text.Split('`').Where((_, index) => index % 2 == 1).Where(code => code.Contains('_')).ToArray();
            mentioned.ShouldNotBeEmpty();
            mentioned.Where(name => !tools.Contains(name)).ShouldBeEmpty($"В скилле {skill.Uri} названы несуществующие инструменты");
        }
    }
}
