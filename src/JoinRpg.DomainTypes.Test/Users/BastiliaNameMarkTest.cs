using JoinRpg.DomainTypes.Users;

namespace JoinRpg.DomainTypes.Test.Users;

public class BastiliaNameMarkTest
{
    [Theory]
    [InlineData("Вася")]
    [InlineData("#Вася")]
    [InlineData("⌗Вася")]
    [InlineData("⌗⌗Вася")]
    [InlineData("  ⌗ # Вася ")]
    [InlineData("\u200B⌗\u200B⌗Вася")]
    public void Member_GetsExactlyOneMark(string name)
        => BastiliaNameMark.Apply(name, isBastiliaMember: true).ShouldBe("⌗Вася");

    [Theory]
    [InlineData("Вася")]
    [InlineData("#Вася")]
    [InlineData("⌗Вася")]
    [InlineData("⌗⌗Вася")]
    [InlineData("  ⌗ # Вася ")]
    [InlineData("\u200B⌗\u200B⌗Вася")]
    public void NotMember_LosesMarks(string name)
        => BastiliaNameMark.Apply(name, isBastiliaMember: false).ShouldBe("Вася");

    [Theory]
    [InlineData(true, "⌗Вася #1 ⌗")]
    [InlineData(false, "Вася #1 ⌗")]
    public void MarksInsideName_Stay(bool isMember, string expected)
        => BastiliaNameMark.Apply("Вася #1 ⌗", isMember).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" # ⌗ ")]
    public void NothingLeft_IsNull(string? name)
    {
        BastiliaNameMark.Apply(name, isBastiliaMember: true).ShouldBeNull();
        BastiliaNameMark.Apply(name, isBastiliaMember: false).ShouldBeNull();
    }
}
