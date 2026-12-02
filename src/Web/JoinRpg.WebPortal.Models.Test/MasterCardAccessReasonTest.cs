using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;
using JoinRpg.Web.Models.Masters;
using JoinRpg.Web.UserProfile;

namespace JoinRpg.WebPortal.Models.Test;

/// <summary>Карточка мастера в списке и на странице правки мастера — из полного профиля.</summary>
public class MasterCardAccessReasonTest
{
    private readonly MockedProject mock = new();

    // В UserInfoExtended мастера ActiveProjects — его действующие мастерства в активных проектах; мок их не заполняет.
    private UserInfoExtended ActiveGameMaster => mock.MasterInfo with { ActiveProjects = [mock.ProjectInfo.ProjectId] };

    // У мастера архивной игры её в ActiveProjects нет.
    private UserInfoExtended ArchivedGameMaster => mock.MasterInfo with { ActiveProjects = [] };

    private MastersListViewModel ListFor(UserInfoExtended master, ICurrentUserAccessor viewer)
        => new([], viewer, mock.ProjectInfo, [], new Dictionary<UserIdentification, UserInfoExtended> { [master.UserId] = master }, new UserProfileDetailsBuilder(new FakeAvatarUriResolver()));

    private static ICurrentUserAccessor OtherMaster => new FakeCurrentUserAccessor(new UserIdentification(100500));

    [Fact]
    public void OwnCard_IsMyProfile()
        => ListFor(ActiveGameMaster, new FakeCurrentUserAccessor(mock.MasterInfo.UserId)).Masters.ShouldHaveSingleItem()
            .UserDetails.Reason.ShouldBe(AccessReasonView.ItsMe);

    [Fact]
    public void OtherMasterCard_IsCoMasterWithContacts()
    {
        var card = ListFor(ActiveGameMaster, OtherMaster).Masters.ShouldHaveSingleItem().UserDetails;

        card.Reason.ShouldBe(AccessReasonView.CoMaster);
        card.Email.ShouldBe(mock.MasterInfo.Email);
    }

    /// <summary>Архивная игра не даёт доступа к персональным данным, в том числе со-мастерам.</summary>
    [Fact]
    public void ArchivedGame_GivesNoAccessToCoMasterContacts()
    {
        var card = ListFor(ArchivedGameMaster, OtherMaster).Masters.ShouldHaveSingleItem().UserDetails;

        card.Reason.ShouldBe(AccessReasonView.NoAccess);
        card.Email.ShouldBeNull();
    }

    /// <summary>
    /// MoveItems уходит параметром в WASM-остров вместе со своим runtime-типом. Тип из этой сборки
    /// (например, compiler-generated <c>&lt;&gt;z__ReadOnlyList</c>) в браузере не находится — остров падает (#5806).
    /// У массива сборка — это сборка элемента, она в WASM есть.
    /// </summary>
    [Fact]
    public void MoveItems_HasRuntimeTypeAvailableInWasm()
        => ListFor(ActiveGameMaster, OtherMaster).MoveItems.GetType().Assembly
            .ShouldNotBe(typeof(MastersListViewModel).Assembly);

    /// <summary>Карточка в проекте (перегрузка билдера с ProjectInfo) тоже получает аватарку из UserInfoExtended.</summary>
    [Fact]
    public void MasterCard_HasAvatarFromUserInfo()
    {
        var master = ActiveGameMaster with
        {
            SelectedAvatar = new UserAvatarSource(new AvatarIdentification(5), CachedUri: null, OriginalUri: "https://www.gravatar.com/avatar/m"),
        };

        var card = ListFor(master, OtherMaster).Masters.ShouldHaveSingleItem().UserDetails;

        card.Avatar.ShouldNotBeNull().Uri.ShouldBe(new Uri("https://www.gravatar.com/avatar/m"));
    }
}
