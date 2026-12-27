using JoinRpg.WebPortal.Managers.Projects;

namespace JoinRpg.WebPortal.Managers.Test.Projects;

public class ProjectMasterApiMapperTests
{
    /// <summary>
    /// Каждое право переводится в контракт с тем же именем: новое право без маппинга уронит тест, а не запрос клиента.
    /// </summary>
    [Fact]
    public void MapPermissions_MapsEveryValueExceptNone()
        => ProjectMasterApiMapper.MapPermissions(Enum.GetValues<Permission>()).Select(p => p.ToString())
            .ShouldBe(Enum.GetNames<Permission>().Where(name => name != nameof(Permission.None)));
}
