namespace JoinRpg.Domain.Test;

public class TagExtensionsTest
{
    [Theory]
    [InlineData("Интриги Гэндальфа #мордор #гондор", "Интриги Гэндальфа")]
    [InlineData("#мордор Интриги", "Интриги")]
    [InlineData("Интриги #мордор, #гондор; #рохан", "Интриги")]
    [InlineData("Интриги #МорДор", "Интриги")]
    [InlineData("Интриги #костромская_область", "Интриги")]
    [InlineData("Интриги #мордор#гондор", "Интриги")]
    [InlineData("Интриги #мордор #мордор", "Интриги")]
    [InlineData("Без тегов, но с запятой; и точкой", "Без тегов, но с запятой; и точкой")]
    [InlineData("Дело # 5", "Дело # 5")]
    [InlineData("#мордор", "")]
    [InlineData("", "")]
    public void RemovesTags(string title, string expected) => title.RemoveTagNames().ShouldBe(expected);

    [Theory]
    [InlineData("Интриги #мор #мордор")]
    [InlineData("Интриги #мордор #мор")]
    [InlineData("Интриги #мор, #мордор;")]
    [InlineData("Интриги #Мор #МОРДОР")]
    public void TagThatStartsAnotherTagLeavesNothing(string title)
    {
        title.RemoveTagNames().ShouldBe("Интриги");
        title.ExtractTagNames().ShouldBe(["мор", "мордор"], ignoreOrder: true);
    }
}
