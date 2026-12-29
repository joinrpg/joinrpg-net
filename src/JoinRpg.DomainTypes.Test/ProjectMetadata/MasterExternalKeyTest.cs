using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

public class MasterExternalKeyTest
{
    [Theory]
    [InlineData("can_change_player_spells")]
    [InlineData("App:Economy.view-1")]
    public void WellFormed_KeptAsIs(string value)
    {
        MasterExternalKey.IsWellFormed(value).ShouldBeTrue();
        ((MasterExternalKey)value).Value.ShouldBe(value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("с_кириллической_с")]
    [InlineData("сan_view")] // первая «с» — кириллическая
    [InlineData("two words")]
    [InlineData("a,b")]
    [InlineData("quote\"")]
    public void Malformed_Rejected(string value)
    {
        MasterExternalKey.IsWellFormed(value).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => (MasterExternalKey)value);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void LengthIsLimited(int length, bool expected)
        => MasterExternalKey.IsWellFormed(new string('a', length)).ShouldBe(expected);

    [Fact]
    public void SplitText_AnySeparator_KeepsOrder_RemovesDuplicates()
        => MasterExternalKey.SplitText(" b\r\na, c\n\nb\tA ").ShouldBe(["b", "a", "c", "A"]);

    [Theory]
    [InlineData(null)]
    [InlineData(" \n , ")]
    public void SplitText_Empty(string? text) => MasterExternalKey.SplitText(text).ShouldBeEmpty();
}
