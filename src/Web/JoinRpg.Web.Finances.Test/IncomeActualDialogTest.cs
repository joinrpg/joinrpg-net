using System.ComponentModel.DataAnnotations;
using Bunit;
using JoinRpg.Web.Finances.Incomes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

/// <summary>Диалог «Получил»: только факт дохода — количество, цена, дата.</summary>
public class IncomeActualDialogTest : BunitContext
{
    public IncomeActualDialogTest()
    {
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public async Task ReturnsEditedFactAndBuildsDto()
    {
        var cut = Render<IncomeActualDialog>();
        var model = new IncomeActualEditViewModel { ActualQuantity = 2, ActualPrice = 500, OccurredAt = new DateOnly(2026, 3, 1) };
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync("Продажа мерча", model));

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Получен доход «Продажа мерча»");
        // Только факт: ни названия, ни категории, ни мастера
        cut.FindAll("input[type=text]").ShouldBeEmpty();
        cut.FindAll("details.join-typed-selector").ShouldBeEmpty();
        cut.FindAll("input[type=number]")[1].Change("450.50");

        await cut.FindAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        var saved = await task;
        saved.ShouldNotBeNull();
        saved.ToDto().ShouldBe(new IncomeActualDto(2, 450.50m, new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public async Task SubmittingEmptyFactHighlightsAllFields()
    {
        var cut = Render<IncomeActualDialog>();
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync("Грант", new IncomeActualEditViewModel()));

        await cut.FindAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());

        cut.FindAll(".validation-message").Select(message => message.TextContent).ShouldBe(
            ["Укажите фактическое количество", "Укажите фактическую цену", "Укажите дату получения"]);
        cut.FindAll("input[aria-invalid=true]").Count.ShouldBe(3);
    }

    [Theory]
    [InlineData(null, 100.0, true, nameof(IncomeActualEditViewModel.ActualQuantity))]
    [InlineData(1, null, true, nameof(IncomeActualEditViewModel.ActualPrice))]
    [InlineData(1, 0.001, true, nameof(IncomeActualEditViewModel.ActualPrice))]
    [InlineData(1, 100.0, false, nameof(IncomeActualEditViewModel.OccurredAt))]
    public void ValidationRequiresWholeFact(int? quantity, double? price, bool withDate, string invalidMember)
    {
        var model = new IncomeActualEditViewModel
        {
            ActualQuantity = quantity,
            ActualPrice = (decimal?)price,
            OccurredAt = withDate ? new DateOnly(2026, 3, 1) : null,
        };

        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        results.SelectMany(result => result.MemberNames).ShouldContain(invalidMember);
    }
}
