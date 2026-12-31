using JoinRpg.Common.BastiliaRatingClient;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DomainTypes.Users;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Impl;
using JoinRpg.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Признак бастильца: джоба, сохранение профиля и чтение из базы вместе.
/// </summary>
/// <remarks>
/// Нужна настоящая БД: запрос джобы и проекция <c>UserInfoRepository</c> ломаются только при переводе в SQL.
/// </remarks>
public class BastiliaMembersScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task MemberCarriesMark_UntilLeaves()
    {
        var member = await CreateUserAsync();
        var other = await CreateUserAsync();

        await RunJob(member, other);
        await RunJob(member);

        // Знак ставит сайт, что бы человек ни написал в профиле.
        await SaveName(member, "#Вася");
        await SaveName(other, "⌗Петя");
        await ShouldBe(member, isMember: true, "⌗Вася");
        await ShouldBe(other, isMember: false, "Петя");

        await RunJob(other);
        await ShouldBe(member, isMember: false, "Вася");
        await ShouldBe(other, isMember: true, "⌗Петя");
    }

    private async Task ShouldBe(UserIdentification userId, bool isMember, string name)
    {
        using var scope = factory.Services.CreateScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var extended = (await userRepository.GetUserInfoExtended(userId)).ShouldNotBeNull();
        extended.IsBastiliaMember.ShouldBe(isMember);
        extended.DisplayName.DisplayName.ShouldBe(name);

        var fromBatch = (await userRepository.GetUserInfos([userId])).ShouldHaveSingleItem();
        fromBatch.IsBastiliaMember.ShouldBe(isMember);
    }

    private async Task RunJob(params UserIdentification[] members)
    {
        using var scope = factory.Services.CreateScope();
        var job = new BastiliaMembersSyncDailyJob(
            new FakeRatingClient([.. members.Select(m => m.Value)]),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            NullLogger<BastiliaMembersSyncDailyJob>.Instance);
        await job.RunOnce(CancellationToken.None);
    }

    private async Task<UserIdentification> CreateUserAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
    }

    private Task SaveName(UserIdentification userId, string name)
        => factory.Services.RunAsAsync(
            userId,
            sp => sp.GetRequiredService<IUserService>().UpdateProfile(
                userId.Value,
                new UserFullName(new PrefferedName(name), null, null, null),
                Gender.Unknown,
                phoneNumber: "",
                nicknames: "",
                groupNames: "",
                livejournal: "",
                ContactsAccessType.OnlyForMasters,
                passportData: "",
                registrationAddress: "",
                birthDate: null));

    private sealed class FakeRatingClient(int[] members) : IBastiliaRatingClient
    {
        public Task<int[]> GetBastiliaActualMembers() => Task.FromResult(members);
        public Task UpdateKogdaIgra(int gameId) => throw new NotSupportedException();
    }
}
