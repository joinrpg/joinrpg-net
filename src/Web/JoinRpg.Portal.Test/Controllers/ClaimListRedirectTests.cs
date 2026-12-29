using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.Portal.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Старые списки заявок — 301-редиректы на грид (ADR027 §6). Браузер их кеширует, поэтому адрес
/// закреплён целиком: ошибку в нём у пользователей уже не исправить.
/// </summary>
public class ClaimListRedirectTests
{
    private static readonly ProjectIdentification ProjectId = new(1620);
    private static readonly CharacterGroupIdentification GroupId = new(ProjectId, 43014);
    private static readonly UserIdentification MasterId = new(51);

    private const string GroupQuery = "characterGroupId=CharacterGroupId%281620-43014%29";
    private const string MasterQuery = "responsibleMasterId=51";

    // До базы редиректы не доходят, поэтому остальные зависимости не нужны.
    private static readonly ClaimListController Controller =
        new(null!, null!, null!, null!, null!, FixedBaseUriProvider.Locator());

    private static void ShouldRedirect(ActionResult result, string query)
    {
        var redirect = result.ShouldBeOfType<RedirectResult>();
        redirect.Permanent.ShouldBeTrue();
        new Uri(redirect.Url).PathAndQuery.ShouldBe("/1620/claims" + query);
    }

    [Fact]
    public void ActiveList() => ShouldRedirect(Controller.ActiveList(ProjectId, null), "");

    [Fact]
    public void Discussing() => ShouldRedirect(Controller.Discussing(ProjectId, null), "?status=Discussion");

    [Fact]
    public void OnHoldList() => ShouldRedirect(Controller.OnHoldList(ProjectId, null), "?status=OnHold");

    [Fact]
    public void DeclinedList() => ShouldRedirect(Controller.DeclinedList(ProjectId, null), "?status=Archive");

    [Fact]
    public void Problems() => ShouldRedirect(Controller.Problems(ProjectId, null), "?status=All&problems=WithProblems");

    [Fact]
    public void WaitingForFee() => ShouldRedirect(Controller.WaitingForFee(ProjectId, null), "?status=Approved&problems=Finance");

    [Fact]
    public void SomeFieldsToFill()
        => ShouldRedirect(Controller.SomeFieldsToFill(ProjectId, null), "?status=Approved&problems=PlayerToFill");

    [Fact]
    public void ListForGroup() => ShouldRedirect(Controller.ListForGroup(ProjectId, GroupId, null), $"?{GroupQuery}");

    [Fact]
    public void DiscussingForGroup()
        => ShouldRedirect(Controller.DiscussingForGroup(ProjectId, GroupId, null), $"?status=Discussion&{GroupQuery}");

    [Fact]
    public void Responsible() => ShouldRedirect(Controller.Responsible(ProjectId, MasterId, null), $"?{MasterQuery}");

    [Fact]
    public void ResponsibleDiscussing()
        => ShouldRedirect(Controller.ResponsibleDiscussing(ProjectId, MasterId, null), $"?status=Discussion&{MasterQuery}");

    [Fact]
    public void ResponsibleOnHold()
        => ShouldRedirect(Controller.ResponsibleOnHold(ProjectId, MasterId, null), $"?status=OnHold&{MasterQuery}");

    [Fact]
    public void ResponsibleProblems()
        => ShouldRedirect(
            Controller.ResponsibleProblems(ProjectId, MasterId, null),
            $"?status=All&problems=WithProblems&{MasterQuery}");

    /// <summary>На выгрузки старых списков бывают закладки.</summary>
    [Fact]
    public void ExportIsPassedThrough()
        => ShouldRedirect(Controller.WaitingForFee(ProjectId, "csv"), "?status=Approved&problems=Finance&export=csv");
}
