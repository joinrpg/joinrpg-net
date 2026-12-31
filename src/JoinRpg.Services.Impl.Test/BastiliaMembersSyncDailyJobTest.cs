using JoinRpg.Common.BastiliaRatingClient;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test;

public class BastiliaMembersSyncDailyJobTest
{
    private readonly FakeUnitOfWork unitOfWork = new(new MockedProject());

    [Fact]
    public async Task Joined_GetsFlagAndMark()
    {
        var user = CreateUser(1, "#Вася");

        await RunJob([user], members: [1]);

        user.IsBastiliaMember.ShouldBeTrue();
        user.PrefferedName.ShouldBe("⌗Вася");
    }

    [Fact]
    public async Task Joined_WithoutName_GetsMarkBeforeShownName()
    {
        var user = CreateUser(1, name: null);

        await RunJob([user], members: [1]);

        user.PrefferedName.ShouldBe("⌗user1");
    }

    [Fact]
    public async Task Left_LosesFlagAndMark()
    {
        var left = CreateUser(1, "⌗Вася", isMember: true);
        var stays = CreateUser(2, "⌗Петя", isMember: true);

        await RunJob([left, stays], members: [2]);

        left.IsBastiliaMember.ShouldBeFalse();
        left.PrefferedName.ShouldBe("Вася");
        stays.IsBastiliaMember.ShouldBeTrue();
        stays.PrefferedName.ShouldBe("⌗Петя");
    }

    [Fact]
    public async Task SecondRun_ChangesNothing()
    {
        var user = CreateUser(1, "Вася");

        await RunJob([user], members: [1]);
        await RunJob([user], members: [1]);

        user.PrefferedName.ShouldBe("⌗Вася");
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task MemberWithoutMark_GetsItBack()
    {
        var user = CreateUser(1, "Вася", isMember: true);

        await RunJob([user], members: [1]);

        user.PrefferedName.ShouldBe("⌗Вася");
    }

    [Fact]
    public async Task UnknownMember_DoesNotStopOthers()
    {
        var user = CreateUser(1, "Вася");

        await RunJob([user], members: [404, 1]);

        user.IsBastiliaMember.ShouldBeTrue();
    }

    [Fact]
    public async Task EmptyList_IsFailure_NobodyIsTouched()
    {
        var user = CreateUser(1, "⌗Вася", isMember: true);

        await Should.ThrowAsync<InvalidOperationException>(() => RunJob([user], members: []));

        user.IsBastiliaMember.ShouldBeTrue();
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private async Task RunJob(List<User> users, int[] members)
    {
        unitOfWork.UseDbSet(users);
        var job = new BastiliaMembersSyncDailyJob(new FakeRatingClient(members), unitOfWork, NullLogger<BastiliaMembersSyncDailyJob>.Instance);
        await job.RunOnce(CancellationToken.None);
    }

    private static User CreateUser(int id, string? name, bool isMember = false)
        => new() { UserId = id, Email = $"user{id}@example.com", PrefferedName = name, IsBastiliaMember = isMember };

    private sealed class FakeRatingClient(int[] members) : IBastiliaRatingClient
    {
        public Task<int[]> GetBastiliaActualMembers() => Task.FromResult(members);
        public Task UpdateKogdaIgra(int gameId) => throw new NotSupportedException();
    }
}
