using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

/// <summary>
/// Поиск по id в <see cref="ProjectInfo"/>: id приходит из запроса, и его отсутствие —
/// «не найдено» (404), а не <see cref="KeyNotFoundException"/> (500) (#6504).
/// </summary>
public class ProjectInfoLookupTest
{
    [Fact]
    public void GetFieldById_UnknownField_ThrowsEntityNotFound()
    {
        var projectInfo = ProjectInfoFixture.Build();

        var ex = Should.Throw<JoinRpgEntityNotFoundException>(
            () => projectInfo.GetFieldById(new ProjectFieldIdentification(projectInfo.ProjectId, 999)));

        ex.Message.ShouldContain("999");
    }

    [Fact]
    public void NameFieldSetting_PointsToMissingField_IsDataCorruptionNotNotFound()
    {
        // Ссылку на поле имени берут из настроек в БД: промах — порча данных (500 в логе),
        // а не тихий 404 на всех страницах проекта.
        var ex = Should.Throw<InvalidOperationException>(
            () => ProjectInfoFixture.Build(nameField: new ProjectFieldIdentification(ProjectInfoFixture.ProjectId, 999)));

        ex.ShouldNotBeOfType<JoinRpgEntityNotFoundException>();
        ex.Message.ShouldContain("999");
    }

    [Fact]
    public void GetRolesListById_UnknownList_ThrowsEntityNotFound()
    {
        var projectInfo = ProjectInfoFixture.Build();

        var ex = Should.Throw<JoinRpgEntityNotFoundException>(
            () => projectInfo.GetRolesListById(new ProjectRolesListIdentification(projectInfo.ProjectId, 999)));

        ex.Message.ShouldContain("999");
    }
}
