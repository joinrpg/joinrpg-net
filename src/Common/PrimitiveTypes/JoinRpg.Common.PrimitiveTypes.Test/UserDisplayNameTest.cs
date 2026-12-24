namespace JoinRpg.Common.PrimitiveTypes.Test;

public class UserDisplayNameTest
{
    private static readonly Email Email = new("alexey@example.com");

    [Fact]
    public void ShouldUseNickname()
    {
        var name = new UserDisplayName(MakeFullName("Лёха"), Email);

        name.DisplayName.ShouldBe("Лёха");
        name.FullName.ShouldBe("Алексей Иванов");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void WithoutNickname_ShouldUseEmailUserPart_NotFullName(string? nickname)
    {
        var name = new UserDisplayName(MakeFullName(nickname), Email);

        name.DisplayName.ShouldBe("alexey");
        name.FullName.ShouldBe("Алексей Иванов");
    }

    private static UserFullName MakeFullName(string? nickname)
        => new(nickname is null ? null : new PrefferedName(nickname), new BornName("Алексей"), new SurName("Иванов"), null);
}
