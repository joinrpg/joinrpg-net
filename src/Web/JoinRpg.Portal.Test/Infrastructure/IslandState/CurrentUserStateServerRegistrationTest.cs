using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.IslandState;

namespace JoinRpg.Portal.Test.Infrastructure.IslandState;

public class CurrentUserStateServerRegistrationTest
{
    [Fact]
    public void AdminIsAdmin()
    {
        var state = CurrentUserStateServerRegistration.CreateCurrentUserState(new FakeCurrentUserAccessor(4, isAdmin: true));

        state.User.ShouldNotBeNull().UserId.ShouldBe(new UserIdentification(4));
        state.IsAdmin.ShouldBeTrue();
    }

    [Fact]
    public void RegularUserIsNotAdmin()
    {
        var state = CurrentUserStateServerRegistration.CreateCurrentUserState(new FakeCurrentUserAccessor(5));

        state.User.ShouldNotBeNull();
        state.IsAdmin.ShouldBeFalse();
    }

    [Fact]
    public void AnonymousIsNeitherUserNorAdmin()
    {
        var state = CurrentUserStateServerRegistration.CreateCurrentUserState(new AnonymousCurrentUserAccessor());

        state.User.ShouldBeNull();
        state.IsAdmin.ShouldBeFalse();
    }

    private sealed class AnonymousCurrentUserAccessor : ICurrentUserAccessor
    {
        public int? UserIdOrDefault => null;
        public UserDisplayName DisplayName => throw new NotSupportedException();
        public bool IsAdmin => throw new NotSupportedException();
        public AvatarIdentification? Avatar => null;
    }
}
