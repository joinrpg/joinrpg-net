using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

/// <summary>
/// Границы цен в форме статьи бюджета: положительные, не более двух знаков (иначе SQL Server округлит
/// decimal(18,2) молча) и влезающие в decimal(18,2) (иначе arithmetic overflow в БД).
/// </summary>
public class BudgetItemEditViewModelValidationTest
{
    private static BudgetItemEditViewModel ValidForm() => new()
    {
        Name = "Аренда базы",
        CategoryPath = "Аренда базы",
        MasterId = new(1),
        PlannedQuantity = 2,
        PlannedPrice = 15000m,
    };

    private static BudgetItemEditViewModel ValidExistingForm()
    {
        var form = ValidForm();
        form.BudgetItemId = new BudgetItemIdentification(new ProjectIdentification(1), 42);
        return form;
    }

    private static string[] Validate(BudgetItemEditViewModel model)
    {
        var results = new List<ValidationResult>();
        _ = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return [.. results.SelectMany(r => r.MemberNames)];
    }

    /// <summary>Все незаполненные обязательные поля — за одну проверку, а не цены после названия.</summary>
    [Fact]
    public void EmptyNewFormReportsAllRequiredFieldsAtOnce()
        => Validate(new BudgetItemEditViewModel()).ShouldBe(
            [
                nameof(BudgetItemEditViewModel.Name),
                nameof(BudgetItemEditViewModel.CategoryPath),
                nameof(BudgetItemEditViewModel.MasterId),
                nameof(BudgetItemEditViewModel.PlannedPrice),
            ],
            ignoreOrder: true);

    [Theory]
    [InlineData(null, null, null, 1, null)] // план пуст — единица
    [InlineData(null, 3, 100, 3, 3)] // план пуст, факт есть — из факта
    [InlineData(null, null, 100, 1, 1)] // указана только цена факта
    [InlineData(5, null, 100, 5, 5)] // факт — из плана
    [InlineData(5, 4, 100, 5, 4)] // введённое не трогаем
    public void MissingQuantitiesOfNewItemAreFilled(
        int? planned, int? actual, int? actualPrice, int expectedPlanned, int? expectedActual)
    {
        var form = ValidForm();
        form.PlannedQuantity = planned;
        form.ActualQuantity = actual;
        form.ActualPrice = actualPrice;
        Validate(form).ShouldBeEmpty();

        form.FillMissingQuantities();

        form.PlannedQuantity.ShouldBe(expectedPlanned);
        form.ActualQuantity.ShouldBe(expectedActual);
    }

    [Fact]
    public void MissingActualQuantityOfExistingItemFails()
    {
        var form = ValidExistingForm();
        form.ActualPrice = 100;
        Validate(form).ShouldBe([nameof(BudgetItemEditViewModel.ActualQuantity)]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActualQuantityWithoutPriceFails(bool existing)
    {
        var form = existing ? ValidExistingForm() : ValidForm();
        form.ActualQuantity = 2;
        Validate(form).ShouldBe([nameof(BudgetItemEditViewModel.ActualPrice)]);
    }

    /// <summary>id доезжает до сервера: по нему он отличает правку от новой статьи.</summary>
    [Fact]
    public void ItemIdSurvivesJson()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var form = ValidExistingForm();

        var restored = JsonSerializer.Deserialize<BudgetItemEditViewModel>(JsonSerializer.Serialize(form, options), options);

        restored.ShouldNotBeNull().BudgetItemId.ShouldBe(form.BudgetItemId);
    }

    [Fact]
    public void ZeroQuantityFailsEvenForNewItem()
    {
        var form = ValidForm();
        form.PlannedQuantity = 0;
        Validate(form).ShouldBe([nameof(BudgetItemEditViewModel.PlannedQuantity)]);
    }

    [Fact]
    public void ValidFormWithKopecksPasses()
    {
        var form = ValidForm();
        form.PlannedPrice = 49.90m;
        form.ActualPrice = 14000.50m;
        form.ActualQuantity = 1;
        Validate(form).ShouldBeEmpty();
    }

    [Fact]
    public void NullPlannedQuantityOfExistingItemFails()
    {
        var form = ValidExistingForm();
        form.PlannedQuantity = null;
        Validate(form).ShouldContain(nameof(BudgetItemEditViewModel.PlannedQuantity));
    }

    [Fact]
    public void NullPlannedPriceFails()
    {
        var form = ValidForm();
        form.PlannedPrice = null;
        Validate(form).ShouldContain(nameof(BudgetItemEditViewModel.PlannedPrice));
    }

    [Fact]
    public void SubKopeckPlannedPriceFails()
    {
        var form = ValidForm();
        form.PlannedPrice = 0.001m;
        Validate(form).ShouldContain(nameof(BudgetItemEditViewModel.PlannedPrice));
    }

    [Fact]
    public void PlannedPriceBeyondDecimal182Fails()
    {
        var form = ValidForm();
        form.PlannedPrice = 10000000000000000m;
        Validate(form).ShouldContain(nameof(BudgetItemEditViewModel.PlannedPrice));
    }

    [Fact]
    public void SubKopeckActualPriceFails()
    {
        var form = ValidForm();
        form.ActualPrice = 0.001m;
        Validate(form).ShouldContain(nameof(BudgetItemEditViewModel.ActualPrice));
    }
}
