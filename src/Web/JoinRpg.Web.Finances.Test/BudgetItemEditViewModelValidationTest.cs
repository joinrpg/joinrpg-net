using System.ComponentModel.DataAnnotations;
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

    private static string[] Validate(BudgetItemEditViewModel model)
        => [.. model.Validate(new ValidationContext(model)).SelectMany(r => r.MemberNames)];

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
    public void NullPlannedQuantityFails()
    {
        var form = ValidForm();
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
