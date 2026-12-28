using JoinRpg.DataModel;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Projects;
using JoinRpg.Services.Interfaces.Projects;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test.Projects;

/// <summary>
/// Настройку клонирования исходного проекта проверяет сервер, а не только список проектов в форме.
/// </summary>
public class CreateProjectCloneAccessTest : ProjectMetadataServiceTestBase
{
    private readonly List<Project> createdProjects = [];

    public CreateProjectCloneAccessTest() => unitOfWork.UseDbSet(createdProjects);

    [Theory]
    [InlineData(ProjectCloneSettings.CloneDisabled, true)]
    [InlineData(ProjectCloneSettings.CloneDisabled, false)]
    [InlineData(ProjectCloneSettings.CanBeClonedByMaster, false)]
    public async Task NotAllowed_FailsAndCreatesNothing(ProjectCloneSettings cloneSettings, bool byMaster)
    {
        var result = await Clone(cloneSettings, byMaster);

        result.ShouldBeOfType<FaildToCreateProjectResult>().Message
            .ShouldBe("Настройки исходного проекта не разрешают вам его клонировать");
        createdProjects.ShouldBeEmpty();
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    // Само копирование здесь не проверяем (это CloneProjectScenario): его зависимости не подключены,
    // поэтому результат — частичный успех. Важно, что проверка пропустила и проект создан.
    [Theory]
    [InlineData(ProjectCloneSettings.CanBeClonedByMaster, true)]
    [InlineData(ProjectCloneSettings.CanBeClonedByAnyone, true)]
    [InlineData(ProjectCloneSettings.CanBeClonedByAnyone, false)]
    public async Task Allowed_CreatesProject(ProjectCloneSettings cloneSettings, bool byMaster)
    {
        var result = await Clone(cloneSettings, byMaster);

        result.ShouldBeOfType<PartiallySuccessCreateProjectResult>();
        createdProjects.ShouldHaveSingleItem().Details.ClonedFromProjectId.ShouldBe(ProjectId.Value);
    }

    private Task<CreateProjectResultBase> Clone(ProjectCloneSettings cloneSettings, bool byMaster)
    {
        mock.Project.Details.ProjectCloneSettings = cloneSettings;
        mock.ReInitProjectInfo();

        return CreateService(byMaster ? mock.Master.UserId : mock.Player.UserId).CreateProject(new CloneProjectRequest(
            new ProjectName("Копия"),
            ProjectId,
            ProjectCopySettingsDto.SettingsFieldsGroupsCharactersAndPlot,
            KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
            KogdaIgraGameId: null,
            MessageForKogdaIgraEditors: null));
    }

    // Возвращаем интерфейс намеренно: CreateProject — явная реализация ICreateProjectService.
#pragma warning disable CA1859
    private ICreateProjectService CreateService(int currentUserId)
#pragma warning restore CA1859
    {
        var currentUser = CreateCurrentUser(currentUserId);
        var propsService = CreatePropsService(currentUser);
        var projectService = new ProjectService(
            currentUser,
            masterEmailService: null!,
            NullLogger<ProjectService>.Instance,
            propsService,
            new FakeCharacterInfoRepository(mock));

        return new CreateProjectService(
            projectService,
            fieldSetupService: null!,
            accommodationTypeService: null!,
            characterService: null!,
            metadataRepository,
            new FakeProjectRepository(),
            projectRolesListService: null!,
            NullLogger<CreateProjectService>.Instance,
            cloneProjectHelperFactory: null!,
            propsService,
            adminNotificationService: null!,
            projectAccessService: null!,
            roleTimeOptions: null!,
            currentUser);
    }
}
