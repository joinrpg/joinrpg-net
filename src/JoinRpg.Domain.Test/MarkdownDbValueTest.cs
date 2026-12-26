using JoinRpg.DataModel;

namespace JoinRpg.Domain.Test;

public class MarkdownDbValueTest
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(" \r\n ", null)]
    [InlineData("  Заговор **эльфов**\n", "Заговор **эльфов**")]
    public void FromOptional(string? input, string? expected)
        => MarkdownDbValue.FromOptional(input).Contents.ShouldBe(expected);
}
