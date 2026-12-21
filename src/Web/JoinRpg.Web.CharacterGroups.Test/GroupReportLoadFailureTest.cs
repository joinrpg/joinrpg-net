using JoinRpg.Common.WebComponents;
using JoinRpg.Web.CharacterGroups.GroupReport;
using JoinRpg.Web.ProjectCommon;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Web.CharacterGroups.Test;

/// <summary>
/// Отчёт по группе, который не загрузился, показывает причину, а не вечное «Идёт загрузка» (#5756).
/// </summary>
public class GroupReportLoadFailureTest
{
    private static readonly CharacterGroupIdentification GroupId = new(new ProjectIdentification(1), 2);

    private sealed class FakeClient(Func<Task<GroupReportViewModel?>> load) : IGroupReportClient
    {
        public Task<GroupReportViewModel?> GetReport(CharacterGroupIdentification groupId) => load();
    }

    /// <summary>Отчёт без данных ссылок не строит — адреса не важны.</summary>
    private sealed class StubUriLocator : ICharacterGroupUriLocator
    {
        private static readonly Uri Stub = new("https://example.org/");

        public Uri GetClaimListUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetDiscussingClaimListUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetCharacterListUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetReportUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetSubscribeUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetEditUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetDeleteUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetCreateCharacterUri(CharacterGroupIdentification groupId) => Stub;
        public Uri GetAddGroupUri(CharacterGroupIdentification groupId) => Stub;
    }

    private static BunitContext CreateContext(Func<Task<GroupReportViewModel?>> load)
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton<IGroupReportClient>(new FakeClient(load));
        ctx.Services.AddSingleton<ICharacterGroupUriLocator>(new StubUriLocator());
        _ = ctx.AddBunitPersistentComponentState();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    [Fact]
    public void NotFound_ShowsErrorInsteadOfEndlessLoading()
    {
        using var ctx = CreateContext(() => Task.FromResult<GroupReportViewModel?>(null));

        var cut = ctx.Render<GroupReport.GroupReport>(p => p.Add(x => x.GroupId, GroupId));

        cut.Markup.ShouldContain("Не удалось загрузить: группа не найдена");
        cut.Markup.ShouldNotContain("загрузка");
    }

    [Fact]
    public void Refusal_ShowsReason()
    {
        using var ctx = CreateContext(() => Task.FromException<GroupReportViewModel?>(new ServerProblemException("Недостаточно прав для этого действия")));

        var cut = ctx.Render<GroupReport.GroupReport>(p => p.Add(x => x.GroupId, GroupId));

        cut.Markup.ShouldContain("Не удалось загрузить: Недостаточно прав для этого действия");
    }
}
