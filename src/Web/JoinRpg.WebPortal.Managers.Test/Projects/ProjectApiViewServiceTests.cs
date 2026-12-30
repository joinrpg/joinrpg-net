using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Advertisement;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Test.Projects;

/// <summary>
/// <see cref="ProjectApiViewService"/> — общий слой над проектами для x-api и MCP (ADR012).
/// </summary>
public class ProjectApiViewServiceTests
{
    private MockedProject Mock { get; } = new MockedProject();

    private ProjectApiViewService CreateService(int userId) =>
        new(
            new FakeProjectMetadataRepository(Mock.ProjectInfo),
            new FakeProjectRepository(Mock),
            new FakeProjectMasterProfileRepository(Mock),
            new FakeCurrentUserAccessor(userId));

    [Fact]
    public async Task GetMasters_NonMaster_ThrowsNoAccessToProjectException()
    {
        var service = CreateService(userId: 12345);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetMasters(Mock.ProjectInfo.ProjectId));
    }

    [Fact]
    public async Task GetMasters_ReturnsActiveMastersIncludingHiddenFromPlayers()
    {
        var hidden = Mock.CreateMaster("Скрытый");
        var hiddenAcl = FindAcl(hidden);
        hiddenAcl.IsPublic = false;
        hiddenAcl.Role = "Бухгалтер";
        hiddenAcl.Description = new MarkdownDbValue("**Взносы**");
        hiddenAcl.SetPermissions([Permission.CanManageMoney]);
        hiddenAcl.ExternalKeys = [new("can_view_economic_data"), new("can_change_player_spells")];
        var former = Mock.CreateMaster("Бывший");
        FindAcl(former).Status = ProjectAclStatus.Removed;
        Mock.ReInitProjectInfo();
        var service = CreateService(Mock.Master.UserId);

        var masters = await service.GetMasters(Mock.ProjectInfo.ProjectId);

        masters.Select(m => m.UserId).ShouldBe([Mock.Master.UserId, hidden.UserId], ignoreOrder: true);
        var master = masters.Single(m => m.UserId == hidden.UserId);
        master.DisplayName.ShouldBe("Скрытый");
        master.Role.ShouldBe("Бухгалтер");
        master.Description.ShouldBe("**Взносы**");
        master.Permissions.ShouldBe([MasterPermissionApi.CanManageMoney]);
        master.ExternalKeys.ShouldBe(["can_view_economic_data", "can_change_player_spells"]);
        var masterWithoutProfile = masters.Single(m => m.UserId == Mock.Master.UserId);
        masterWithoutProfile.Description.ShouldBeNull();
        masterWithoutProfile.ExternalKeys.ShouldBeEmpty();
    }

    private ProjectAcl FindAcl(User user) => Mock.Project.ProjectAcls.Single(acl => acl.UserId == user.UserId);

    [Fact]
    public async Task GetOverview_NonMaster_ThrowsNoAccessToProjectException()
    {
        var service = CreateService(userId: 12345);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetOverview(Mock.ProjectInfo.ProjectId));
    }

    [Fact]
    public async Task GetOverview_Master_ReturnsGroupsAndFields()
    {
        var service = CreateService(Mock.Master.UserId);

        var overview = await service.GetOverview(Mock.ProjectInfo.ProjectId);

        overview.Groups.ShouldContain(g => g.CharacterGroupId == Mock.Group.CharacterGroupId);
        overview.Fields.ShouldContain(f => f.ProjectFieldId == Mock.CharacterFieldInfo.Id.ProjectFieldId);
    }

    [Fact]
    public async Task GetOverview_DeletedParentGroup_IsNotReferenced()
    {
        var rootId = Mock.Project.RootGroup.CharacterGroupId;
        var deleted = Mock.CreateCharacterGroup();
        deleted.ParentCharacterGroupIds = [rootId];
        deleted.IsActive = false;
        var child = Mock.CreateCharacterGroup();
        // Так выглядит подгруппа после удаления родителя: ссылка на него остаётся.
        child.ParentCharacterGroupIds = [deleted.CharacterGroupId, rootId];
        Mock.ReInitProjectInfo();
        var service = CreateService(Mock.Master.UserId);

        var groups = (await service.GetOverview(Mock.ProjectInfo.ProjectId)).Groups.ToList();

        groups.ShouldNotContain(g => g.CharacterGroupId == deleted.CharacterGroupId);
        groups.Single(g => g.CharacterGroupId == child.CharacterGroupId).DirectParentGroupIds.ShouldBe([rootId]);
    }

    [Fact]
    public async Task GetFieldsMetadata_MarksNameAndDescriptionFields()
    {
        var nameField = Mock.AddField(field =>
        {
            field.FieldName = "Имя персонажа";
            field.FieldType = ProjectFieldType.String;
            field.FieldBoundTo = FieldBoundTo.Character;
        });
        var descriptionField = Mock.AddField(field =>
        {
            field.FieldName = "Описание персонажа";
            field.FieldType = ProjectFieldType.Text;
            field.FieldBoundTo = FieldBoundTo.Character;
        });
        var regularField = Mock.AddField(field => field.FieldName = "Обычное поле");
        Mock.Project.Details.CharacterNameField = FindEntity(nameField);
        Mock.Project.Details.CharacterDescription = FindEntity(descriptionField);
        Mock.ReInitProjectInfo();
        var service = CreateService(Mock.Master.UserId);

        var fields = (await service.GetFieldsMetadata(Mock.ProjectInfo.ProjectId)).Fields.ToList();

        var name = fields.Single(f => f.ProjectFieldId == nameField.Id.ProjectFieldId);
        name.IsNameField.ShouldBeTrue();
        name.IsDescriptionField.ShouldBeFalse();
        var description = fields.Single(f => f.ProjectFieldId == descriptionField.Id.ProjectFieldId);
        description.IsDescriptionField.ShouldBeTrue();
        description.IsNameField.ShouldBeFalse();
        var regular = fields.Single(f => f.ProjectFieldId == regularField.Id.ProjectFieldId);
        regular.IsNameField.ShouldBeFalse();
        regular.IsDescriptionField.ShouldBeFalse();
    }

    [Fact]
    public async Task GetFieldsMetadata_TransfersBindingMandatoryAndVisibility()
    {
        var claimField = Mock.AddField(field =>
        {
            field.FieldName = "Поле заявки";
            field.FieldBoundTo = FieldBoundTo.Claim;
            field.MandatoryStatus = MandatoryStatus.Required;
            field.CanPlayerView = true;
            field.EditAccess = ProjectFieldEditAccess.Player;
            field.ValidForNpc = false;
        });
        var groupField = Mock.AddField(field =>
        {
            field.FieldName = "Поле группы";
            field.FieldBoundTo = FieldBoundTo.Character;
            field.MandatoryStatus = MandatoryStatus.Recommended;
            field.IsPublic = true;
            field.CanPlayerView = true;
            field.ValidForNpc = true;
            field.AvailableForCharacterGroupIds = [Mock.Group.CharacterGroupId];
        });
        var service = CreateService(Mock.Master.UserId);

        var fields = (await service.GetFieldsMetadata(Mock.ProjectInfo.ProjectId)).Fields.ToList();

        var claim = fields.Single(f => f.ProjectFieldId == claimField.Id.ProjectFieldId);
        claim.BoundTo.ShouldBe(FieldBoundToApi.Claim);
        claim.MandatoryStatus.ShouldBe(FieldMandatoryStatusApi.Required);
        claim.Visibility.ShouldBe(FieldVisibilityApi.PlayerAndMaster);
        claim.CanPlayerEdit.ShouldBeTrue();
        claim.ShowOnUnApprovedClaims.ShouldBeTrue();
        claim.ValidForNpc.ShouldBeFalse();
        claim.ShowForGroupIds.ShouldBeEmpty();

        var group = fields.Single(f => f.ProjectFieldId == groupField.Id.ProjectFieldId);
        group.BoundTo.ShouldBe(FieldBoundToApi.Character);
        group.MandatoryStatus.ShouldBe(FieldMandatoryStatusApi.Recommended);
        group.Visibility.ShouldBe(FieldVisibilityApi.Public);
        group.CanPlayerEdit.ShouldBeFalse();
        group.ValidForNpc.ShouldBeTrue();
        group.ShowForGroupIds.ShouldBe([Mock.Group.CharacterGroupId]);
    }

    /// <summary>
    /// Прежние флаги остались в контракте и вычисляются из новой настройки (ADR037 §5).
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldEditAccess.MasterOnly, FieldEditAccessApi.MasterOnly, false, false)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, FieldEditAccessApi.PlayerAfterApproval, true, false)]
    [InlineData(ProjectFieldEditAccess.Player, FieldEditAccessApi.Player, true, true)]
    public async Task GetFieldsMetadata_TransfersEditAccessAndOldFlags(
        ProjectFieldEditAccess editAccess, FieldEditAccessApi expected, bool canPlayerEdit, bool showOnUnApprovedClaims)
    {
        var field = Mock.AddField(f =>
        {
            f.CanPlayerView = true;
            f.EditAccess = editAccess;
        });

        var result = (await CreateService(Mock.Master.UserId).GetFieldsMetadata(Mock.ProjectInfo.ProjectId)).Fields
            .Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);

        result.EditAccess.ShouldBe(expected);
        result.CanPlayerEdit.ShouldBe(canPlayerEdit);
        result.ShowOnUnApprovedClaims.ShouldBe(showOnUnApprovedClaims);
    }

    private ProjectField FindEntity(DomainTypes.ProjectMetadata.ProjectFieldInfo field)
        => Mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);

    [Fact]
    public async Task ListMasterProjects_ReturnsOnlyProjectsWithMasterAccess()
    {
        var service = CreateService(Mock.Master.UserId);

        var projects = await service.ListMasterProjects(new UserIdentification(Mock.Master.UserId));

        projects.ShouldContain(p => p.ProjectId == Mock.ProjectInfo.ProjectId.Value);
        projects.ShouldNotContain(p => p.ProjectName == "Без доступа");
    }

    private sealed class FakeProjectRepository(MockedProject mock) : IProjectRepository
    {
        public Task<ProjectPersonalizedInfo[]> GetPersonalizedProjectsBySpecification(PersonalizedProjectListSpecification projectListSpecification)
            => Task.FromResult<ProjectPersonalizedInfo[]>([
                new ProjectPersonalizedInfo(mock.ProjectInfo.ProjectId, ProjectLifecycleStatus.ActiveClaimsOpen, false, new ProjectName("Мой проект"), 0, false, true, null, false),
                new ProjectPersonalizedInfo(new ProjectIdentification(mock.ProjectInfo.ProjectId.Value + 1), ProjectLifecycleStatus.ActiveClaimsOpen, false, new ProjectName("Без доступа"), 0, false, false, null, false),
            ]);

        [Obsolete]
        public Task<Project> GetProjectAsync(int project) => throw new NotImplementedException();
        public Task<CharacterGroup?> GetGroupAsync(CharacterGroupIdentification characterGroupId) => throw new NotImplementedException();
        public Task<CharacterGroup?> LoadGroupWithTreeAsync(int projectId, int? characterGroupId = null) => throw new NotImplementedException();
        public Task<IList<CharacterGroup>> LoadGroups(IReadOnlyCollection<CharacterGroupIdentification> groupIds) => throw new NotImplementedException();
        public Task<Project> GetProjectWithFinances(int projectid) => throw new NotImplementedException();
        public Task<Project> GetProjectForFinanceSetup(int projectid) => throw new NotImplementedException();
        public Task<Guid?> GetMasterExportToken(ProjectIdentification projectId, UserIdentification userId) => throw new NotImplementedException();
        public Task<bool> IsActiveMasterExportToken(ProjectIdentification projectId, Guid token) => throw new NotImplementedException();
        public Task<ICollection<Character>> GetCharacterByGroups(IReadOnlyCollection<CharacterGroupIdentification> characterGroupIds) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<ProjectIdentification, DateOnly>> GetLastUpdateDates(IReadOnlyCollection<ProjectIdentification> projectIds) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetStaleProjects(DateTime inActiveSince) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetBlockedProjects() => throw new NotImplementedException();
        public Task<IReadOnlyCollection<FormerMasterCandidate>> GetFormerMasterCandidates() => throw new NotImplementedException();
        public Task<ProjectShortInfo[]> GetProjectsBySpecification(ProjectListSpecification projectListSpecification) => throw new NotImplementedException();
        public Task<bool> HasActiveProjects() => throw new NotImplementedException();
        public Task<ProjectPersonalizedInfo[]> GetProjectsByIds(UserIdentification? userId, ProjectIdentification[] ids) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenForHotRoleAdvertisement(IReadOnlySet<JoinRpg.Common.PrimitiveTypes.Region>? regions = null) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenedForClaimsInLastWeek(IReadOnlySet<JoinRpg.Common.PrimitiveTypes.Region>? regions = null) => throw new NotImplementedException();
        public void Dispose() { }
    }
}
