using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.CaptainRules;
using JoinRpg.Web.ProjectMasterTools.ResponsibleMaster;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test;

/// <summary>
/// Списки правил капитанов и ответственных мастеров едут в остров по webapi — модели должны пережить
/// JSON round-trip: группа — ссылка (<see cref="CharacterGroupLinkSlimViewModel"/>), у правила
/// «если варианты исчерпаны» группы нет.
/// </summary>
public class RuleViewModelsJsonTest
{
    private static readonly ProjectIdentification ProjectId = new(123);
    private static readonly CharacterGroupLinkSlimViewModel Group =
        new(new CharacterGroupIdentification(ProjectId, 5), "Гриффиндор", IsPublic: false, IsActive: true);

    private static T RoundTrip<T>(T model) where T : class
        => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(model)).ShouldNotBeNull();

    [Fact]
    public void CaptainRuleListShouldRoundTrip()
    {
        var rule = new CaptainAccessRule(Group.CharacterGroupId, new UserIdentification(42), CanApprove: false);
        var model = new CaptainRuleListViewModel([new CaptainRuleViewModel(rule, Group, UserLinkViewModel.Hidden)], HasEditAccess: true);

        var item = RoundTrip(model).Items.ShouldHaveSingleItem();

        item.Group.ShouldBe(Group);
        item.Rule.ShouldBe(rule);
    }

    [Fact]
    public void ResponsibleMasterRuleListShouldRoundTripIncludingSpecialRule()
    {
        var model = new ResponsibleMasterRuleListViewModel(
            [
                new ResponsibleMasterRuleViewModel(5, Group, UserLinkViewModel.Hidden),
                ResponsibleMasterRuleViewModel.CreateSpecial(UserLinkViewModel.Hidden),
            ],
            HasEditAccess: true);

        var items = RoundTrip(model).Items;

        items[0].Group.ShouldBe(Group);
        items[1].IsSpecial.ShouldBeTrue();
        items[1].Group.ShouldBeNull();
    }
}
