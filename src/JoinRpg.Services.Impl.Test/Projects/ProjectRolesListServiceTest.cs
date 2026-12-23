using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Projects.Metadata;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test.Projects;

/// <summary>
/// Тесты <see cref="ProjectRolesListService"/>: переключение и защита сетки ролей по умолчанию.
/// </summary>
public class ProjectRolesListServiceTest : ProjectMetadataServiceTestBase
{
    private ProjectRolesListService CreateService(int? currentUserId = null, bool isAdmin = false)
    {
        var currentUser = CreateCurrentUser(currentUserId, isAdmin);
        return new ProjectRolesListService(
            CreatePropsService(currentUser),
            metadataRepository,
            currentUser,
            NullLogger<ProjectRolesListService>.Instance);
    }

    /// <summary>Добавляет сохранённую сетку ролей напрямую в мок (минуя сервис создания).</summary>
    private ProjectRolesListIdentification AddRolesList(string name)
    {
        var id = mock.Project.ProjectRolesLists.Count == 0 ? 1 : mock.Project.ProjectRolesLists.Max(x => x.ProjectRolesListId) + 1;
        mock.Project.ProjectRolesLists.Add(new DataModel.ProjectRolesList
        {
            ProjectRolesListId = id,
            ProjectId = mock.Project.ProjectId,
            Project = mock.Project,
            Name = name,
            FieldsImpl = new IntList(),
        });
        mock.ReInitProjectInfo();
        return new ProjectRolesListIdentification(ProjectId, id);
    }

    [Fact]
    public async Task SetDefaultAsync_MakesRolesListDefault()
    {
        _ = AddRolesList("Первая");
        var secondId = AddRolesList("Вторая");

        await CreateService().SetDefaultAsync(secondId);

        Result.DefaultRolesListId.ShouldBe(secondId);
        mock.Project.Details.DefaultProjectRolesListId.ShouldBe(secondId.ProjectRolesListId);
    }

    [Fact]
    public async Task RemoveAsync_OnDefaultRolesList_Throws()
    {
        var id = AddRolesList("Единственная");
        await CreateService().SetDefaultAsync(id);

        await Should.ThrowAsync<InvalidOperationException>(() => CreateService().RemoveAsync(id));

        mock.Project.ProjectRolesLists.ShouldContain(x => x.ProjectRolesListId == id.ProjectRolesListId);
    }

    [Fact]
    public async Task RemoveAsync_OnNonDefaultRolesList_Removes()
    {
        var defaultId = AddRolesList("По умолчанию");
        var otherId = AddRolesList("Другая");
        await CreateService().SetDefaultAsync(defaultId);

        await CreateService().RemoveAsync(otherId);

        mock.Project.ProjectRolesLists.ShouldNotContain(x => x.ProjectRolesListId == otherId.ProjectRolesListId);
    }

    /// <summary>
    /// Проект может сразу получить несколько сеток ролей (см. CreateProjectService.SetupLarp) —
    /// сеткой по умолчанию должна стать первая из них, а не последняя.
    /// </summary>
    [Fact]
    public async Task CreateAsync_FirstRolesList_BecomesDefault()
    {
        await CreateService().CreateAsync(new DomainTypes.ProjectMetadata.ProjectRolesList(ProjectId, "Первая", [], RolesGridGroupsViewMode.None));
        await CreateService().CreateAsync(new DomainTypes.ProjectMetadata.ProjectRolesList(ProjectId, "Вторая", [], RolesGridGroupsViewMode.None));

        mock.Project.Details.DefaultProjectRolesList.ShouldNotBeNull().Name.ShouldBe("Первая");
    }

    /// <summary>
    /// #6407: поле из сетки нельзя удалить окончательно — иначе сетка молча теряет колонку.
    /// </summary>
    [Fact]
    public async Task CreateAsync_MarksFieldsAsUsed()
    {
        var field = mock.AddField(_ => { });
        var other = mock.AddField(_ => { });

        await CreateService().CreateAsync(new DomainTypes.ProjectMetadata.ProjectRolesList(ProjectId, "Сетка", [field.Id], RolesGridGroupsViewMode.None));

        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId).WasEverUsed.ShouldBeTrue();
        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == other.Id.ProjectFieldId).WasEverUsed.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateAsync_MarksAddedFieldsAsUsed()
    {
        var id = AddRolesList("Сетка");
        var field = mock.AddField(_ => { });

        await CreateService().UpdateAsync(
            new DomainTypes.ProjectMetadata.ProjectRolesList(ProjectId, "Сетка", [field.Id], RolesGridGroupsViewMode.None)
            with
            { ProjectRolesListId = id });

        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId).WasEverUsed.ShouldBeTrue();
    }

    /// <summary>
    /// Страница и webapi пускают к настройке сеток по праву «Редактировать ролевку» — сервис должен требовать
    /// его же, иначе мастер без права на заявки видит кнопку правки и получает 404.
    /// </summary>
    [Fact]
    public async Task MasterWithOnlyCanEditRoles_CanManageRolesLists()
    {
        SetMasterPermissions(canEditRoles: true, canManageClaims: false);
        var defaultId = AddRolesList("По умолчанию");
        var otherId = AddRolesList("Другая");
        var service = CreateService();

        var loaded = await service.GetByIdAsync(otherId);
        loaded.Name.ShouldBe("Другая");

        _ = await service.UpdateAsync(loaded with { Name = "Новое имя" });
        mock.Project.ProjectRolesLists.Single(x => x.ProjectRolesListId == otherId.ProjectRolesListId).Name.ShouldBe("Новое имя");

        await service.SetDefaultAsync(defaultId);
        await service.RemoveAsync(otherId);
        mock.Project.ProjectRolesLists.ShouldNotContain(x => x.ProjectRolesListId == otherId.ProjectRolesListId);

        _ = await service.CreateAsync(new DomainTypes.ProjectMetadata.ProjectRolesList(ProjectId, "Третья", [], RolesGridGroupsViewMode.None));
        mock.Project.ProjectRolesLists.ShouldContain(x => x.Name == "Третья");
    }

    [Fact]
    public async Task MasterWithoutCanEditRoles_CannotManageRolesLists()
    {
        SetMasterPermissions(canEditRoles: false, canManageClaims: true);
        var id = AddRolesList("Сетка");
        var service = CreateService();
        var model = new DomainTypes.ProjectMetadata.ProjectRolesList(ProjectId, "Новая", [], RolesGridGroupsViewMode.None);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetByIdAsync(id));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.CreateAsync(model));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.UpdateAsync(model with { ProjectRolesListId = id }));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.SetDefaultAsync(id));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.RemoveAsync(id));
    }

    private void SetMasterPermissions(bool canEditRoles, bool canManageClaims)
    {
        var acl = mock.Project.ProjectAcls.Single(a => a.UserId == mock.Master.UserId);
        acl.CanEditRoles = canEditRoles;
        acl.CanManageClaims = canManageClaims;
        mock.ReInitProjectInfo();
    }
}
