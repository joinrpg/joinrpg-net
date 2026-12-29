using Bunit;
using JoinRpg.Common.KogdaIgraClient;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.Games.Projects;
using JoinRpg.WebPortal.Managers.AdminTools;

namespace JoinRpg.Portal.Test;

public class KogdaIgraCardTest
{
    [Theory]
    [InlineData(null, "Весна")]
    [InlineData(KogdaIgraGameStatus.Ok, "Весна")]
    [InlineData(KogdaIgraGameStatus.Passed, "Весна")]
    [InlineData(KogdaIgraGameStatus.Unknown, "Весна — Статус неизвестен")]
    [InlineData(KogdaIgraGameStatus.Postponed, "Весна — Отложена")]
    [InlineData(KogdaIgraGameStatus.DateUncertain, "Весна — Дата уточняется")]
    [InlineData(KogdaIgraGameStatus.Cancelled, "Весна — Отменена")]
    [InlineData((KogdaIgraGameStatus)42, "Весна — Статус 42")]
    public void Header_ShowsOnlyWarningStatuses(KogdaIgraGameStatus? status, string expected)
    {
        var game = new KogdaIgraGameData(
            new KogdaIgraIdentification(1), "Весна", new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 3),
            "Москва", "", SiteUri: null, IsActive: true, Status: status);
        var model = game.ToViewModel(new KogdaIgraOptions { HostName = new Uri("https://kogda-igra.ru") });

        using var ctx = new BunitContext();
        var card = ctx.Render<KogdaIgraCard>(p => p.Add(c => c.Model, model));

        card.Find(".join-panel__heading").TextContent.TrimEnd().ShouldEndWith(expected);
        card.Find(".join-panel__heading a").TextContent.Trim().ShouldBe(game.Name);
    }
}
