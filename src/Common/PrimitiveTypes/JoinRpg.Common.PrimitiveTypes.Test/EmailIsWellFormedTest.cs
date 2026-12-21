namespace JoinRpg.Common.PrimitiveTypes.Test;

/// <summary>
/// Строгая проверка email на вводе (#4936): адреса, которые отвергает почтовый сервис,
/// не должны попадать в базу.
/// </summary>
public class EmailIsWellFormedTest
{
    [Theory]
    [InlineData("leo@bastilia.ru")]
    [InlineData("g.r.em.grin.6.1@gmail.com")]
    [InlineData("new+tag@example.com")]
    [InlineData("first_last-1@sub.example.co.uk")]
    [InlineData("o'neil@example.com")]
    [InlineData("a@b.cd")]
    [InlineData("user@xn--80aswg.xn--p1ai")]
    [InlineData("user@my-domain.com")]
    public void ValidAddress_IsWellFormed(string value) => Email.IsWellFormed(value).ShouldBeTrue();

    [Theory]
    [InlineData("g.r.em.grin.6.1.@gmail.com")] // адрес из инцидента: точка перед @
    [InlineData(".user@example.com")]
    [InlineData("us..er@example.com")]
    [InlineData("@example.com")]
    [InlineData("user@")]
    [InlineData("user")]
    [InlineData("user@@example.com")]
    [InlineData("us@er@example.com")]
    [InlineData("user@localhost")]
    [InlineData("user@example..com")]
    [InlineData("user@.example.com")]
    [InlineData("user@example.com.")]
    [InlineData("user@-example.com")]
    [InlineData("user@example-.com")]
    [InlineData("user@exa_mple.com")]
    [InlineData("us er@example.com")]
    [InlineData(" user@example.com")]
    [InlineData("user@example.com ")]
    [InlineData("\"user\"@example.com")]
    [InlineData("игрок@example.com")]
    [InlineData("user@пример.рф")]
    [InlineData("user@[127.0.0.1]")]
    [InlineData("")]
    [InlineData(null)]
    public void InvalidAddress_IsNotWellFormed(string? value) => Email.IsWellFormed(value).ShouldBeFalse();

    [Fact]
    public void LocalPartOf64Chars_IsWellFormed() => Email.IsWellFormed(new string('a', 64) + "@example.com").ShouldBeTrue();

    [Fact]
    public void LocalPartOf65Chars_IsNotWellFormed() => Email.IsWellFormed(new string('a', 65) + "@example.com").ShouldBeFalse();

    [Fact]
    public void DomainLabelOf63Chars_IsWellFormed() => Email.IsWellFormed("user@" + new string('a', 63) + ".com").ShouldBeTrue();

    [Fact]
    public void DomainLabelOf64Chars_IsNotWellFormed() => Email.IsWellFormed("user@" + new string('a', 64) + ".com").ShouldBeFalse();

    [Fact]
    public void AddressLongerThan254Chars_IsNotWellFormed()
    {
        var domain = string.Join(".", Enumerable.Repeat(new string('a', 61), 4)) + ".com"; // 251 символ
        Email.IsWellFormed("u@" + domain).ShouldBeTrue(); // 253
        Email.IsWellFormed("user@" + domain).ShouldBeFalse(); // 256
    }

    [Fact]
    public void ConstructorStaysLenient_ForAddressesAlreadyInDatabase()
        => Email.Parse("g.r.em.grin.6.1.@gmail.com").Value.ShouldBe("g.r.em.grin.6.1.@gmail.com");
}
