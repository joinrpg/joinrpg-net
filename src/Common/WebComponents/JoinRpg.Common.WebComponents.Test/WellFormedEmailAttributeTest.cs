using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Атрибут проверки email на вводе (#4936): то, что отвергнет почтовый сервис, форма не пропускает.
/// </summary>
public class WellFormedEmailAttributeTest
{
    private sealed class Model
    {
        [WellFormedEmail]
        public string? Email { get; set; }
    }

    [Theory]
    [InlineData("leo@bastilia.ru")]
    [InlineData("  leo@bastilia.ru ")] // пробелы обрежет сервер
    [InlineData(null)] // обязательность — дело [Required]
    [InlineData("")]
    [InlineData("   ")]
    public void Accepts(string? email) => Validate(email).ShouldBeEmpty();

    [Theory]
    [InlineData("g.r.em.grin.6.1.@gmail.com")] // EmailAddressAttribute такой адрес пропускает
    [InlineData("us..er@example.com")]
    [InlineData("user@localhost")]
    public void Rejects_WithRussianMessage(string email)
        => Validate(email).ShouldHaveSingleItem().ErrorMessage.ShouldBe("Некорректный email");

    private static List<ValidationResult> Validate(string? email)
    {
        var model = new Model { Email = email };
        var results = new List<ValidationResult>();
        _ = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }
}
