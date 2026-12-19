using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.ProjectMasterTools;

namespace JoinRpg.WebPortal.Managers.Test.ProjectMasterTools;

public class MasterProfileViewServiceTests
{
    private readonly MockedProject mock = new();

    [Fact]
    public async Task GetProfile_UnknownMaster_NotFound()
    {
        // Мастер приходит из URL: незнакомый — «не найдено» (404), а не KeyNotFoundException (500, #6504).
        // До репозитория профилей и сервиса доступа дело не доходит.
        var service = new MasterProfileViewService(
            new FakeProjectMetadataRepository(mock),
            masterProfileRepository: null!,
            projectAccessService: null!,
            new FakeCurrentUserAccessor(mock.Master.UserId));

        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => service.GetProfile(mock.ProjectInfo.ProjectId, new UserIdentification(99999)));
    }
}
