using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>Клиенты молча обрезают длинные тексты, и модель не узнаёт правил из их конца (ADR012 §7).</summary>
public class McpTextLengthTests
{
    private const int MaxToolDescriptionLength = 2000;

    [Fact]
    public void Instructions_AreNotTruncatedByClient()
        => McpInstructions.Text.Length.ShouldBeLessThan(
            McpInstructions.MaxLength,
            $"Claude Code обрезает инструкции сервера на {McpInstructions.MaxLength}-м символе, и правила из конца пропадают. "
            + "Подробности об отдельном инструменте перенеси в его описание.");

    [Fact]
    public void ToolDescriptions_AreNotTruncatedByClient()
    {
        var tooLong = McpToolAnnotationsTests.ToolMethods()
            .Select(m => McpServerTool.Create(m, _ => throw new NotSupportedException("Инструмент не вызывается")).ProtocolTool)
            .Where(tool => (tool.Description ?? "").Length > MaxToolDescriptionLength)
            .Select(tool => $"{tool.Name}: {tool.Description!.Length}");

        tooLong.ShouldBeEmpty(
            $"Описание инструмента длиннее {MaxToolDescriptionLength} символов: клиент может обрезать его конец "
            + "(по непроверенным сведениям, Claude Code оставляет 2 КБ). Сократи его или перенеси часть в описания параметров.");
    }
}
